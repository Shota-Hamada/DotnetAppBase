using TemplateApp.Core;

namespace TemplateApp.Infrastructure;

/// <summary>一時ファイルを同じディレクトリで作り、上書きしない移動でCSVを確定します。</summary>
public sealed class CsvFileExporter : ICsvExporter
{
    // テストは境界で競合・取消を注入する。本番には公開せず、独自ファイルシステム抽象を増やさない。
    internal Action? BeforeRecord { get; set; }
    internal Action? BeforeCommit { get; set; }
    internal Action? AfterCommit { get; set; }

    public async Task WriteAsync(QueryResult data, string outputPath, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string destination = Path.GetFullPath(outputPath);
        string temporary = Path.Combine(Path.GetDirectoryName(destination)!, "." + Guid.NewGuid().ToString("N") + ".tmp");
        bool ownsTemporary = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, true))
            {
                ownsTemporary = true;
                using (var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false, true)))
                {
                    writer.NewLine = "\r\n";
                    await WriteRecord(writer, data.Columns, data.Columns.Count, token).ConfigureAwait(false);
                    foreach (var row in data.Rows)
                        await WriteRecord(writer, row.Select(CellValue.Format), data.Columns.Count, token).ConfigureAwait(false);
                    await writer.FlushAsync().ConfigureAwait(false);
                }
            }
            BeforeCommit?.Invoke();
            token.ThrowIfCancellationRequested();
            File.Move(temporary, destination);
            ownsTemporary = false;
            // File.Move 成功後は取消を再確認しない。成功済みファイルを後始末で消さない。
            AfterCommit?.Invoke();
        }
        catch (Exception original)
        {
            if (ownsTemporary)
            {
                try { File.Delete(temporary); }
                catch (Exception cleanup) when (cleanup is IOException || cleanup is UnauthorizedAccessException)
                {
                    // 後始末も失敗した場合は両方の原因を残す。診断せず握り潰すと残存を見落とす。
                    throw new OperationFailedException("Csv", "CleanupFailed", new AggregateException(original, cleanup));
                }
            }
            if (original is IOException || original is UnauthorizedAccessException || original is System.Text.EncoderFallbackException)
                throw new OperationFailedException("Csv", "WriteFailed", original);
            throw;
        }
    }

    private async Task WriteRecord(StreamWriter writer, IEnumerable<string> cells, int columnCount, CancellationToken token)
    {
        BeforeRecord?.Invoke();
        bool first = true;
        foreach (var cell in cells)
        {
            token.ThrowIfCancellationRequested();
            if (!first) await writer.WriteAsync(',').ConfigureAwait(false);
            string escaped = cell;
            // 1列の空セルは空行と区別する。空行を無視するCSV読込でも行数を保持する。
            if ((columnCount == 1 && cell.Length == 0) || cell.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0)
                escaped = "\"" + cell.Replace("\"", "\"\"") + "\"";
            await writer.WriteAsync(escaped).ConfigureAwait(false);
            first = false;
        }
        await writer.WriteLineAsync().ConfigureAwait(false);
    }
}

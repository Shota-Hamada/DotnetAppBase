using System.Runtime.Versioning;
using System.Text;
using OmniFileAccess;
using TemplateApp.Core;

namespace TemplateApp.Infrastructure;

/// <summary>業務結果の文字列化だけを担い、CSVの生成と安全な確定はOmniFileAccessへ委譲します。</summary>
public sealed class CsvFileExporter : ICsvExporter
{
    private static readonly CsvFileWriterOptions Options = new()
    {
        Encoding = new UTF8Encoding(false, true),
        Delimiter = ',',
        NewLine = "\r\n",
        CreateNewAtomically = true,
        // 入力の再列挙や再出力を避ける。非上書き確定の失敗は呼び出し元へ返す。
        RetryCount = 0
    };

    public async Task WriteAsync(QueryResult data, string outputPath, CancellationToken token)
    {
        if (data is null) throw new ArgumentNullException(nameof(data));
        VerifyFramework();
        try
        {
            await OmniFile.WriteDynamicCsvAsync(outputPath, data.Columns, FormatRows(data, token),
                Options, token).ConfigureAwait(false);
        }
        catch (CsvFileCleanupException ex)
        {
            throw TranslateCleanup(ex);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
            ex is EncoderFallbackException)
        {
            throw new OperationFailedException("Csv", "WriteFailed", ex);
        }
    }

    /// <summary>後始末失敗時は元の例外と確定状態を保持し、Coreへ外部ライブラリの型を漏らしません。</summary>
    internal static OperationFailedException TranslateCleanup(CsvFileCleanupException ex) =>
        new("Csv", "CleanupFailed", ex, ex.DestinationCommitted);

    private static IEnumerable<IReadOnlyList<string?>> FormatRows(QueryResult data, CancellationToken token)
    {
        foreach (var row in data.Rows)
        {
            token.ThrowIfCancellationRequested();
            // QueryResultは上限を検証済み。追加の全行コピーを作らず1行ずつ変換する。
            yield return row.Select(CellValue.Format).ToArray();
        }
    }

    private static void VerifyFramework()
    {
        var attribute = (TargetFrameworkAttribute?)Attribute.GetCustomAttribute(
            typeof(OmniFile).Assembly, typeof(TargetFrameworkAttribute));
        if (attribute?.FrameworkName != ".NETFramework,Version=v4.8")
            throw new OperationFailedException("Csv", "IncompatibleDependency");
    }
}

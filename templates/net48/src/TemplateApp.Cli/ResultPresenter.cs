using TemplateApp.Core;

namespace TemplateApp.Cli;

using System.Text;
using System.Text.Json;

/// <summary>結果だけをstdoutまたは新規ファイルへ通知します。業務CSVの責務は持ちません。</summary>
internal static class ResultPresenter
{
    internal static async Task WriteAsync(ExportQueryResult result, CliArguments arguments, TextWriter stdout)
    {
        string text = arguments.Format switch
        {
            "json" => JsonSerializer.Serialize(new { result.CsvPath, result.RowCount, Mode = "Fake" }),
            "table" => "Mode\tRowCount\tCsvPath\nFake\t" + result.RowCount + "	" + result.CsvPath,
            _ => "Fake " + result.RowCount + " " + result.CsvPath
        };
        if (arguments.Output == null)
        {
            await stdout.WriteLineAsync(text).ConfigureAwait(false);
            await stdout.FlushAsync().ConfigureAwait(false);
            return;
        }
        string temporary = Path.Combine(Path.GetDirectoryName(arguments.Output)!, "." + Guid.NewGuid().ToString("N") + ".tmp");
        bool owned = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                owned = true;
                using var writer = new StreamWriter(stream, new UTF8Encoding(false, true));
                await writer.WriteLineAsync(text).ConfigureAwait(false);
                await writer.FlushAsync().ConfigureAwait(false);
            }
            File.Move(temporary, arguments.Output);
            owned = false;
        }
        finally
        {
            // 後始末失敗も呼出側へ伝え、完了を誤報しない。完成CSVへの操作は行わない。
            if (owned) File.Delete(temporary);
        }
    }
}

using TemplateApp.Core;
using TemplateApp.Infrastructure;
using System.Text;

namespace TemplateApp.Tests;

internal static partial class Program
{
    private static void RegressionCases()
    {
        foreach (object? empty in new object?[] { null, "" })
        {
            Cases.Add(("T04 1列空セル再読込 " + (empty == null ? "null" : "空文字"), async () =>
            {
                using var files = new Files();
                var data = new QueryResult(new[] { "A" },
                    new[] { new object?[] { empty }, new object?[] { "end" } }, Limits);
                await new CsvFileExporter().WriteAsync(data, files.Csv, default);
                Equal(BitConverter.ToString(new UTF8Encoding(false).GetBytes("A\r\n\"\"\r\nend\r\n")),
                    BitConverter.ToString(File.ReadAllBytes(files.Csv)));
                var records = ReadSingleColumnFixture(files.Csv);
                Equal(3, records.Count);
                Equal("A", records[0]);
                Equal("", records[1]);
                Equal("end", records[2]);
            }));
        }
        Cases.Add(("T04 1列0行再読込", async () =>
        {
            using var files = new Files();
            await new CsvFileExporter().WriteAsync(
                new QueryResult(new[] { "A" }, Array.Empty<object?[]>(), Limits), files.Csv, default);
            var records = ReadSingleColumnFixture(files.Csv);
            Equal(1, records.Count);
            Equal("A", records[0]);
        }));
        Add("T06 同期タイムアウト拒否", () =>
        {
            // 参加者を一方だけにして、戻り値 false を確実に作り、試験失敗への変換を検証する。
            using var barrier = new Barrier(2);
            Throws<TimeoutException>(() => AwaitCompetition(barrier, TimeSpan.Zero));
            Equal(0L, barrier.CurrentPhaseNumber);
        });
    }

    private static List<string> ReadSingleColumnFixture(string path)
    {
        // この回帰fixture専用。改行・カンマを含まない1列のヘッダー、空セル、end を読み直す。
        // 空行を読み飛ばす読込側を再現し、余分な列や不正引用は明示的に拒否する。
        var records = new List<string>();
        foreach (string line in File.ReadAllLines(path, new UTF8Encoding(false, true)))
        {
            if (line.Length == 0) continue;
            if (line == "\"\"") records.Add("");
            else
            {
                Equal(-1, line.IndexOfAny(new[] { ',', '"' }));
                records.Add(line);
            }
        }
        return records;
    }
}

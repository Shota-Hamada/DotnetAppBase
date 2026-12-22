using TemplateApp.Core;
using TemplateApp.Infrastructure;
using System.Globalization;
using System.Text;

namespace TemplateApp.Tests;

internal static partial class Program
{
    private static void FileCases()
    {
        RegressionCases();
        Cases.Add(("T04 空結果ヘッダー", async () =>
        {
            using var files = new Files();
            await new CsvFileExporter().WriteAsync(Result(), files.Csv, default);
            Equal("A,B\r\n", File.ReadAllText(files.Csv));
        }));
        Cases.Add(("T04 特殊文字と型のバイト一致", async () =>
        {
            using var files = new Files();
            var old = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
                var date = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Unspecified);
                var offset = new DateTimeOffset(date, TimeSpan.FromHours(9));
                var data = new QueryResult(new[] { "Z,", "日本語", "D", "O", "N", "B", "L" },
                    new[] { new object?[] { "a\"\r\nb", null, date, offset, 1.25m, true, long.MaxValue } }, Limits);
                await new CsvFileExporter().WriteAsync(data, files.Csv, default);
                string expected = "\"Z,\",日本語,D,O,N,B,L\r\n\"a\"\"\r\nb\",,2020-01-02T03:04:05.0000000,2020-01-02T03:04:05.0000000+09:00,1.25,True,9223372036854775807\r\n";
                Equal(BitConverter.ToString(new UTF8Encoding(false).GetBytes(expected)), BitConverter.ToString(File.ReadAllBytes(files.Csv)));
            }
            finally { CultureInfo.CurrentCulture = old; }
        }));
        Cases.Add(("T03 SQL不存在", async () =>
        {
            using var files = new Files();
            await ThrowsAsync<OperationFailedException>(() => new SqlFileSource().ReadAsync(files.Sql + ".missing", default));
        }));
        Cases.Add(("T02 未登録論理名", () => ThrowsAsync<InvalidRequestException>(() => new FakeQueryExecutor("db", Result()).ExecuteAsync("other", "select", Array.Empty<QueryParameter>(), default))));
        foreach (bool race in new[] { false, true })
            Cases.Add(("T06 出力競合 " + race, async () =>
            {
                using var files = new Files();
                var exporter = new CsvFileExporter();
                if (race) exporter.BeforeCommit = () => File.WriteAllText(files.Csv, "existing");
                else File.WriteAllText(files.Csv, "existing");
                await ThrowsAsync<OperationFailedException>(() => exporter.WriteAsync(Result(), files.Csv, default));
                Equal("existing", File.ReadAllText(files.Csv));
                Equal(0, Directory.GetFiles(files.Directory, "*.tmp").Length);
            }));
        Cases.Add(("T07 確定直前取消と後始末", async () =>
        {
            using var files = new Files();
            using var cancel = new CancellationTokenSource();
            var exporter = new CsvFileExporter { BeforeCommit = cancel.Cancel };
            await ThrowsAsync<OperationCanceledException>(() => exporter.WriteAsync(Result(), files.Csv, cancel.Token));
            Equal(false, File.Exists(files.Csv));
            Equal(0, Directory.GetFiles(files.Directory, "*.tmp").Length);
        }));
        Cases.Add(("T07 確定直後取消でも成功", async () =>
        {
            using var files = new Files();
            using var cancel = new CancellationTokenSource();
            var exporter = new CsvFileExporter { AfterCommit = cancel.Cancel };
            var service = new ExportQueryService(new SqlFileSource(), new FakeQueryExecutor("db", Result()), exporter, Limits);
            var result = await service.ExecuteAsync(files.Request(), null, cancel.Token);
            Equal(true, cancel.IsCancellationRequested);
            Equal(true, File.Exists(result.CsvPath));
        }));
        Cases.Add(("T07 書込途中取消", async () =>
        {
            using var files = new Files();
            using var cancel = new CancellationTokenSource();
            int record = 0;
            var exporter = new CsvFileExporter { BeforeRecord = () => { if (++record == 2) cancel.Cancel(); } };
            await ThrowsAsync<OperationCanceledException>(() => exporter.WriteAsync(Result(new object?[] { 1, 2 }), files.Csv, cancel.Token));
            Equal(false, File.Exists(files.Csv));
            Equal(0, Directory.GetFiles(files.Directory, "*.tmp").Length);
        }));
        Cases.Add(("T06 実並行競合", async () =>
        {
            using var files = new Files();
            using var barrier = new Barrier(2);
            var first = new CsvFileExporter { BeforeCommit = () => AwaitCompetition(barrier, TimeSpan.FromSeconds(10)) };
            var second = new CsvFileExporter { BeforeCommit = () => AwaitCompetition(barrier, TimeSpan.FromSeconds(10)) };
            async Task<bool> Attempt(CsvFileExporter exporter)
            {
                try { await exporter.WriteAsync(Result(), files.Csv, default); return true; }
                catch (OperationFailedException) { return false; }
            }
            var results = await Task.WhenAll(Task.Run(() => Attempt(first)), Task.Run(() => Attempt(second)));
            Equal(1L, barrier.CurrentPhaseNumber);
            Equal(1, results.Count(success => success));
            Equal("A,B\r\n", File.ReadAllText(files.Csv));
            Equal(0, Directory.GetFiles(files.Directory, "*.tmp").Length);
        }));
        Cases.Add(("T06 書込異常と後始末", async () =>
        {
            using var files = new Files();
            await ThrowsAsync<OperationFailedException>(() => new CsvFileExporter().WriteAsync(Result(new object?[] { "\uD800", null }), files.Csv, default));
            Equal(false, File.Exists(files.Csv));
            Equal(0, Directory.GetFiles(files.Directory, "*.tmp").Length);
        }));
    }

}

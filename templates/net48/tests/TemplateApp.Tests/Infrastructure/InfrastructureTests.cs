using OmniFileAccess;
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
        Cases.Add(("T06 既存ファイル保持", async () =>
        {
            using var files = new Files();
            File.WriteAllText(files.Csv, "existing");
            try
            {
                await new CsvFileExporter().WriteAsync(Result(), files.Csv, default);
                throw new Exception("既存ファイルへの書込が成功しました。");
            }
            catch (OperationFailedException ex)
            {
                Equal("Csv", ex.Stage);
                Equal("WriteFailed", ex.Code);
                Equal(false, ex.DestinationCommitted);
            }
            Equal("existing", File.ReadAllText(files.Csv));
            Equal(0, Directory.GetFiles(files.Directory, "*.tmp").Length);
        }));
        Add("T07 確定前後の後始末例外変換", () =>
        {
            foreach (bool committed in new[] { false, true })
            {
                var original = new OperationCanceledException("取消原因");
                var cleanup = new IOException("削除原因");
                var libraryError = new CsvFileCleanupException("temporary", committed, original, cleanup);
                var mapped = CsvFileExporter.TranslateCleanup(libraryError);
                Equal("Csv", mapped.Stage);
                Equal("CleanupFailed", mapped.Code);
                Equal(committed, mapped.DestinationCommitted);
                Equal(true, ReferenceEquals(libraryError, mapped.InnerException));
                Equal(true, ReferenceEquals(original, libraryError.OriginalException));
                Equal(true, ReferenceEquals(cleanup, libraryError.CleanupException));
            }
        });
        Cases.Add(("T07 開始前取消と後始末", async () =>
        {
            using var files = new Files();
            using var cancel = new CancellationTokenSource();
            cancel.Cancel();
            await ThrowsAsync<OperationCanceledException>(() => new CsvFileExporter().WriteAsync(Result(), files.Csv, cancel.Token));
            Equal(false, File.Exists(files.Csv));
            Equal(0, Directory.GetFiles(files.Directory, "*.tmp").Length);
        }));
        Cases.Add(("T07 サービス完了後の取消で完成CSV保持", async () =>
        {
            using var files = new Files();
            using var cancel = new CancellationTokenSource();
            var service = new ExportQueryService(new SqlFileSource(), new FakeQueryExecutor("db", Result()), new CsvFileExporter(), Limits);
            var result = await service.ExecuteAsync(files.Request(), null, cancel.Token);
            // 確定境界での競合はOmniFileAccess側が注入試験で担う。ここでは完了後の完成物を守る。
            cancel.Cancel();
            Equal(true, File.Exists(result.CsvPath));
            Equal("A,B\r\n", File.ReadAllText(result.CsvPath));
        }));
        Cases.Add(("T06 実並行競合", async () =>
        {
            using var files = new Files();
            using var barrier = new Barrier(2);
            async Task<OperationFailedException?> Attempt()
            {
                // 両処理が同時に同一パスへ書き始める。同期タイムアウトは試験失敗とする。
                AwaitCompetition(barrier, TimeSpan.FromSeconds(10));
                try { await new CsvFileExporter().WriteAsync(Result(), files.Csv, default); return null; }
                catch (OperationFailedException ex) { return ex; }
            }
            var results = await Task.WhenAll(Task.Run(Attempt), Task.Run(Attempt));
            Equal(1L, barrier.CurrentPhaseNumber);
            Equal(1, results.Count(failure => failure is null));
            var loser = results.Single(failure => failure is not null)!;
            Equal("Csv", loser.Stage);
            Equal("WriteFailed", loser.Code);
            Equal(false, loser.DestinationCommitted);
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

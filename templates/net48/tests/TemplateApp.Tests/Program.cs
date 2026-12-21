using TemplateApp.Core;
using TemplateApp.Infrastructure;
using System.Globalization;
using System.Text;

namespace TemplateApp.Tests;

// 追加のテスト依存を必要としない net48 実行形式。失敗を終了コードと件数に反映する。
internal static class Program
{
    private static readonly DataLimits Limits = new(10, 10, 100, 1000);
    private static readonly List<(string Name, Func<Task> Run)> Cases = new();

    private static void Add(string name, Action run) => Cases.Add((name, () => { run(); return Task.CompletedTask; }));
    private static void Equal<T>(T expected, T actual)
    {
        if (!Equals(expected, actual)) throw new Exception($"期待値 {expected}、実績 {actual}");
    }
    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new Exception(typeof(T).Name + " が発生しませんでした。");
    }
    private static async Task ThrowsAsync<T>(Func<Task> action) where T : Exception
    {
        try { await action(); } catch (T) { return; }
        throw new Exception(typeof(T).Name + " が発生しませんでした。");
    }
    private static QueryResult Result(params object?[][] rows) => new(new[] { "A", "B" }, rows, Limits);

    private static async Task<int> Main()
    {
        CoreCases();
        FileCases();
        int failed = 0;
        foreach (var test in Cases)
        {
            try { await test.Run(); Console.WriteLine("PASS " + test.Name); }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL " + test.Name + " " + ex); }
        }
        Console.WriteLine($"総数={Cases.Count} 成功={Cases.Count - failed} 失敗={failed}");
        return failed == 0 ? 0 : 1;
    }

    private static void CoreCases()
    {
        Add("T05 上限の正値", () => Throws<InvalidRequestException>(() => new DataLimits(0, 1, 1, 1)));
        Add("T05 行上限ちょうど", () => Equal(1, new QueryResult(new[] { "A" }, new[] { new object?[] { 1 } }, new(1, 1, 1, 2)).Rows.Count));
        Add("T05 行上限超過", () => Throws<OperationFailedException>(() => new QueryResult(new[] { "A" }, new[] { new object?[] { 1 }, new object?[] { 2 } }, new(1, 1, 1, 3))));
        Add("T05 列上限", () => Throws<OperationFailedException>(() => new QueryResult(new[] { "A", "B" }, Array.Empty<object?[]>(), new(1, 1, 1, 3))));
        Add("T05 セル上限", () => Throws<OperationFailedException>(() => new QueryResult(new[] { "A" }, new[] { new object?[] { "xx" } }, new(1, 1, 1, 3))));
        Add("T05 合計上限", () => Throws<OperationFailedException>(() => new QueryResult(new[] { "A" }, new[] { new object?[] { "xx" } }, new(1, 1, 2, 2))));
        foreach (var columns in new[] { Array.Empty<string>(), new[] { "" }, new[] { "A", "a" } })
            Add("T05 列名拒否 " + string.Join("/", columns), () => Throws<OperationFailedException>(() => new QueryResult(columns, Array.Empty<object?[]>(), Limits)));
        Add("T05 行幅不足", () => Throws<OperationFailedException>(() => Result(new object?[] { 1 })));
        Add("T05 行幅超過", () => Throws<OperationFailedException>(() => Result(new object?[] { 1, 2, 3 })));
        Add("T05 未対応型", () => Throws<OperationFailedException>(() => Result(new object?[] { 1.0, null })));
        Add("T02 型不一致", () => Throws<InvalidRequestException>(() => new QueryParameter("p", QueryParameterKind.Int32, "1")));
        Add("T02 null型維持", () => Equal(QueryParameterKind.Int64, new QueryParameter("p", QueryParameterKind.Int64, null).Kind));
        Add("T01 結果スナップショット", () =>
        {
            var row = new object?[] { 1, "x" };
            var result = Result(row);
            row[0] = 2;
            Equal(1, result.Rows[0][0]);
            Throws<NotSupportedException>(() => ((IList<object?>)result.Rows[0])[0] = 3);
        });
        Add("T01 Requestスナップショット", () =>
        {
            var parameters = new[] { new QueryParameter("p", QueryParameterKind.Int32, 1) };
            var request = new ExportQueryRequest("db", "/a", "/b", parameters);
            parameters[0] = new QueryParameter("p", QueryParameterKind.Int32, 2);
            Equal(1, request.Parameters[0].Value);
        });
        Add("A03 Coreのアセンブリ参照", () =>
        {
            var names = typeof(ExportQueryService).Assembly.GetReferencedAssemblies().Select(a => a.Name!).ToArray();
            Equal(false, names.Any(n => n.Contains("Infrastructure") || n.Contains("Prism") || n.Contains("DependencyInjection")));
            Equal(false, typeof(ExportQueryService).Assembly.GetTypes().Any(t => t.Namespace?.StartsWith("System.Data") == true));
        });
        foreach (string stage in new[] { "Sql", "Query", "Csv" })
        {
            Cases.Add(("T03 Port障害 " + stage, async () =>
            {
                using var files = new Files();
                var ports = new Ports { Fail = stage };
                var service = new ExportQueryService(ports, ports, ports, Limits);
                await ThrowsAsync<OperationFailedException>(() => service.ExecuteAsync(files.Request(), null, default));
                Equal(stage, ports.Calls.Last());
            }));
            Cases.Add(("T07 Port内取消 " + stage, async () =>
            {
                using var files = new Files();
                using var cancel = new CancellationTokenSource();
                var ports = new Ports { CancelStage = stage, Cancel = cancel };
                await ThrowsAsync<OperationCanceledException>(() => new ExportQueryService(ports, ports, ports, Limits).ExecuteAsync(files.Request(), null, cancel.Token));
                Equal(stage, ports.Calls.Last());
            }));
        }
        Cases.Add(("T01 順序と進捗", async () =>
        {
            using var files = new Files();
            var ports = new Ports();
            var progress = new ProgressRecorder();
            var result = await new ExportQueryService(ports, ports, ports, Limits).ExecuteAsync(files.Request(), progress, default);
            Equal("Sql,Query,Csv", string.Join(",", ports.Calls));
            Equal("Sql,Query,Csv", string.Join(",", progress.Stages));
            Equal(0, result.RowCount);
        }));
        Cases.Add(("T02 入力検証でI/O抑止", async () =>
        {
            using var files = new Files();
            var ports = new Ports();
            var service = new ExportQueryService(ports, ports, ports, Limits);
            var bad = new[]
            {
                new ExportQueryRequest("", files.Sql, files.Csv),
                new ExportQueryRequest("db", "relative.sql", files.Csv),
                new ExportQueryRequest("db", files.Sql, files.Sql),
                new ExportQueryRequest("db", files.Sql, files.Csv, new[] { new QueryParameter("p", QueryParameterKind.Int32, 1), new QueryParameter("P", QueryParameterKind.Int32, 2) })
            };
            foreach (var request in bad)
                await ThrowsAsync<InvalidRequestException>(() => service.ExecuteAsync(request, null, default));
            Equal(0, ports.Calls.Count);
        }));
        Cases.Add(("T07 開始前取消", async () =>
        {
            using var files = new Files();
            var ports = new Ports();
            await ThrowsAsync<OperationCanceledException>(() => new ExportQueryService(ports, ports, ports, Limits).ExecuteAsync(files.Request(), null, new CancellationToken(true)));
            Equal(0, ports.Calls.Count);
        }));
        Cases.Add(("T05 Service再検査", async () =>
        {
            using var files = new Files();
            var ports = new Ports();
            await ThrowsAsync<OperationFailedException>(() => new ExportQueryService(ports, ports, ports, new(1, 1, 1, 1)).ExecuteAsync(files.Request(), null, default));
            Equal(false, ports.Calls.Contains("Csv"));
        }));
    }

    private static void FileCases()
    {
        Cases.Add(("T01 Fake縦断と複数行", async () =>
        {
            using var files = new Files();
            var service = new ExportQueryService(new SqlFileSource(), new FakeQueryExecutor("db", Result(new object?[] { 1, "x" }, new object?[] { 2, null })), new CsvFileExporter(), Limits);
            var result = await service.ExecuteAsync(files.Request(), null, default);
            Equal(2, result.RowCount);
            Equal(files.Csv, result.CsvPath);
            Equal("41-2C-42-0D-0A-31-2C-78-0D-0A-32-2C-0D-0A", BitConverter.ToString(File.ReadAllBytes(files.Csv)));
        }));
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
            var first = new CsvFileExporter { BeforeCommit = () => barrier.SignalAndWait(TimeSpan.FromSeconds(10)) };
            var second = new CsvFileExporter { BeforeCommit = () => barrier.SignalAndWait(TimeSpan.FromSeconds(10)) };
            async Task<bool> Attempt(CsvFileExporter exporter)
            {
                try { await exporter.WriteAsync(Result(), files.Csv, default); return true; }
                catch (OperationFailedException) { return false; }
            }
            var results = await Task.WhenAll(Task.Run(() => Attempt(first)), Task.Run(() => Attempt(second)));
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

    private sealed class Files : IDisposable
    {
        public string Directory { get; } = Path.Combine(Path.GetTempPath(), "TemplateApp-" + Guid.NewGuid().ToString("N"));
        public string Sql => Path.Combine(Directory, "input.sql");
        public string Csv => Path.Combine(Directory, "output.csv");
        public Files()
        {
            System.IO.Directory.CreateDirectory(Directory);
            File.WriteAllText(Sql, "select fixed", new UTF8Encoding(false));
        }
        public ExportQueryRequest Request() => new("db", Sql, Csv);
        public void Dispose() => System.IO.Directory.Delete(Directory, true);
    }

    private sealed class ProgressRecorder : IProgress<OperationProgress>
    {
        public List<string> Stages { get; } = new();
        public void Report(OperationProgress value) => Stages.Add(value.Stage);
    }

    private sealed class Ports : ISqlSource, IQueryExecutor, ICsvExporter
    {
        public string? Fail { get; set; }
        public string? CancelStage { get; set; }
        public CancellationTokenSource? Cancel { get; set; }
        public List<string> Calls { get; } = new();
        private void Enter(string stage, CancellationToken token)
        {
            Calls.Add(stage);
            if (stage == Fail) throw new OperationFailedException(stage, "Injected");
            if (stage == CancelStage) Cancel!.Cancel();
            token.ThrowIfCancellationRequested();
        }
        public Task<string> ReadAsync(string path, CancellationToken token) { Enter("Sql", token); return Task.FromResult("select"); }
        public Task<QueryResult> ExecuteAsync(string db, string sql, IReadOnlyList<QueryParameter> parameters, CancellationToken token)
        { Enter("Query", token); return Task.FromResult(Result()); }
        public Task WriteAsync(QueryResult data, string path, CancellationToken token) { Enter("Csv", token); return Task.CompletedTask; }
    }
}

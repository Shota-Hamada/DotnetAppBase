using TemplateApp.Core;
using TemplateApp.Infrastructure;
using System.Globalization;
using System.Text;

namespace TemplateApp.Tests;

internal static partial class Program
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

    // タイムアウトは競合成立の証拠にならない。一般の出力競合例外へ変換せず試験全体を失敗させる。
    private static void AwaitCompetition(Barrier barrier, TimeSpan timeout)
    {
        if (!barrier.SignalAndWait(timeout))
            throw new TimeoutException("確定境界で競合する2処理が揃いませんでした。");
    }
}

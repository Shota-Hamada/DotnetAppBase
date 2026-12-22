using TemplateApp.Core;
using TemplateApp.Infrastructure;
using System.Globalization;
using System.Text;

namespace TemplateApp.Tests;

internal static partial class Program
{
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

}

using OmniFileAccess;
using TemplateApp.Core;
using TemplateApp.Infrastructure;
using TemplateApp.Bootstrap;
using TemplateApp.Cli;
using Microsoft.Extensions.DependencyInjection;

namespace TemplateApp.Tests;

internal static partial class Program
{
    private const string Configuration = """
        {"Environment":"Test","Adapters":{"QueryExecutor":"Fake"},"Database":{
          "MaxRows":10,"MaxColumns":10,"MaxCellCharacters":100,"MaxTotalCharacters":1000,
          "Connections":{"MainDb":{}}}}
        """;

    private static void CliCases()
    {
        Add("C01 設定とDI縦断", () =>
        {
            using var files = new Files();
            string config = Path.Combine(files.Directory, "settings.json");
            File.WriteAllText(config, Configuration);
            var settings = SettingsLoader.Load(config, key => key == "DOTNETAPPBASE_PROFILE" ? "Test" : null);
            var services = new ServiceCollection();
            services.AddExportQuery(settings, "MainDb");
            using var provider = services.BuildServiceProvider();
            Equal(true, ReferenceEquals(provider.GetRequiredService<ExportQueryService>(), provider.GetRequiredService<ExportQueryService>()));
            Equal(60, settings.TimeoutSeconds);
            Equal(10, settings.Limits.MaxRows);
            Throws<InvalidRequestException>(() => new ServiceCollection().AddExportQuery(settings, "Missing"));
        });
        Add("C03 許可環境変数だけ上書き", () =>
        {
            using var files = new Files();
            File.WriteAllText(files.Csv, Configuration);
            var requested = new List<string>();
            var settings = SettingsLoader.Load(files.Csv, key =>
            {
                requested.Add(key);
                return key == "DOTNETAPPBASE_PROFILE" ? "Test" : "secret-fixture";
            });
            Equal("secret-fixture", settings.ConnectionStrings["MainDb"]);
            Equal(2, requested.Count);
            Equal(true, requested.Contains("DOTNETAPPBASE__Database__Connections__MainDb__ConnectionString"));
        });
        foreach (var malformed in new[]
        {
            Configuration.Replace("\"Environment\":\"Test\"", "\"Environment\":\"Production\""),
            Configuration.Replace("\"Fake\"", "\"SqlServer\""),
            Configuration.Replace("\"Fake\"", "\"Unknown\""),
            Configuration.Replace("\"MaxRows\":10", "\"MaxRows\":0"),
            Configuration.Replace("\"MaxRows\":10", "\"MaxRows\":10,\"MaxRows\":20"),
            Configuration.Replace("\"MaxRows\":10", "\"MaxRows\":10,\"maxrows\":20"),
            Configuration.Replace("\"MaxRows\":10", "\"MaxRows\":10,\"Unknown\":20"),
            Configuration.Replace("\"MaxRows\":10", "\"MaxRows\":\"secret-fixture\""),
            Configuration.Replace("\"MainDb\":{}", "\"MainDb\":{},\"maindb\":{}"),
            Configuration.Replace("\"MainDb\":{}", "\"1bad\":{}"),
            Configuration.Replace("\"MainDb\":{}", ""),
            Configuration.Replace("\"MaxColumns\":10,", ""),
            Configuration.Replace("\"Adapters\":", "\"Execution\":{\"TimeoutSeconds\":0},\"Adapters\":")
        })
        {
            Add("C04/C05 設定拒否 " + Cases.Count, () =>
            {
                using var files = new Files();
                File.WriteAllText(files.Csv, malformed);
                Throws<ConfigurationException>(() => SettingsLoader.Load(files.Csv, _ => "Test"));
            });
        }
        Add("C05 既定ProductionでFake拒否", () =>
        {
            using var files = new Files();
            File.WriteAllText(files.Csv, Configuration.Replace("Test", "Production"));
            Throws<ConfigurationException>(() => SettingsLoader.Load(files.Csv, _ => null));
        });
        Add("T12 helpは設定不要", () => Equal(true, CliArguments.Parse(new[] { "--help" }).Help));
        foreach (var args in new[]
        {
            Array.Empty<string>(), new[] { "sql-export" }, new[] { "sql-export", "--config" },
            new[] { "sql-export", "--timeout", "0" }, new[] { "sql-export", "--bad", "value" },
            new[] { "sql-export", "--db", "x", "--db", "y" }
        })
            Add("T12 引数拒否 " + Cases.Count, () => Throws<InvalidRequestException>(() => CliArguments.Parse(args)));

        Add("T12 形式・期限・排他・パス", () =>
        {
            using var files = new Files();
            string[] args = { "sql-export", "--db", "db", "--sql", files.Sql, "--csv", files.Csv };
            Equal(1, CliArguments.Parse(args.Concat(new[] { "--timeout", "1" }).ToArray()).Timeout);
            Throws<InvalidRequestException>(() => CliArguments.Parse(args.Concat(new[] { "--quiet", "--verbose" }).ToArray()));
            Throws<InvalidRequestException>(() => CliArguments.Parse(args.Concat(new[] { "--output", files.Sql }).ToArray()));
            Throws<InvalidRequestException>(() => CliArguments.Parse(args.Concat(new[] { "--format", "bad" }).ToArray()));
        });
        Cases.Add(("T08 期限124", async () =>
        {
            int code = await CommandExecution.RunAsync(async token =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return new ExportQueryResult("", 0);
            }, _ => Task.CompletedTask, TextWriter.Null, TimeSpan.FromMilliseconds(10), default);
            Equal(124, code);
        }));
        Cases.Add(("T08 外部取消130", async () =>
        {
            Equal(130, await CommandExecution.RunAsync(_ => Task.FromResult(new ExportQueryResult("", 0)),
                _ => Task.CompletedTask, TextWriter.Null, TimeSpan.FromSeconds(1), new CancellationToken(true)));
        }));
        Cases.Add(("T08 無関係な取消は1", async () =>
        {
            Equal(1, await CommandExecution.RunAsync(_ => throw new OperationCanceledException(),
                _ => Task.CompletedTask, TextWriter.Null, TimeSpan.FromSeconds(1), default));
        }));
        Cases.Add(("T09 確定後取消と通知失敗", async () =>
        {
            using var cancel = new CancellationTokenSource();
            var result = new ExportQueryResult("confirmed.csv", 1);
            Equal(0, await CommandExecution.RunAsync(_ => { cancel.Cancel(); return Task.FromResult(result); },
                _ => Task.CompletedTask, TextWriter.Null, TimeSpan.FromSeconds(1), cancel.Token));
            using var errors = new StringWriter();
            Equal(1, await CommandExecution.RunAsync(_ => Task.FromResult(result),
                _ => throw new IOException("secret-fixture"), errors, TimeSpan.FromSeconds(1), default));
            Equal(true, errors.ToString().Contains("CSV確定済み"));
            Equal(false, errors.ToString().Contains("secret-fixture"));
        }));
        foreach (bool committedState in new[] { false, true })
            Cases.Add(("T09 CSV後始末失敗 " + committedState, async () =>
            {
                using var errors = new StringWriter();
                var cancellation = new OperationCanceledException("取消原因");
                var cleanup = new IOException("削除原因");
                var libraryError = new CsvFileCleanupException("temporary", committedState, cancellation, cleanup);
                var failure = CsvFileExporter.TranslateCleanup(libraryError);
                bool notified = false;
                OperationFailedException? diagnosed = null;
                Equal(1, await CommandExecution.RunAsync(_ => throw failure,
                    _ => { notified = true; return Task.CompletedTask; },
                    errors, TimeSpan.FromSeconds(1), default, ex => diagnosed = ex));
                Equal(false, notified);
                Equal(true, ReferenceEquals(failure, diagnosed));
                Equal(true, errors.ToString().Contains(committedState ? "CSV確定済み・後始末異常" : "CSV未確定・後始末異常"));
                Equal(false, errors.ToString().Contains("取消原因"));
                Equal(true, ReferenceEquals(libraryError, failure.InnerException));
                Equal(true, ReferenceEquals(cancellation, libraryError.OriginalException));
                Equal(true, ReferenceEquals(cleanup, libraryError.CleanupException));
            }));
        Cases.Add(("T13 メタデータ同時出力", async () =>
        {
            using var files = new Files();
            string output = Path.Combine(files.Directory, "result.json");
            var args = CliArguments.Parse(new[] { "sql-export", "--db", "db", "--sql", files.Sql,
                "--csv", files.Csv, "--output", output, "--format", "json" });
            using var stdout = new StringWriter();
            using var barrier = new Barrier(2);
            async Task<Exception?> Attempt(string csvPath)
            {
                AwaitCompetition(barrier, TimeSpan.FromSeconds(10));
                try
                {
                    await ResultPresenter.WriteAsync(new ExportQueryResult(csvPath, 1), args, stdout);
                    return null;
                }
                catch (IOException ex) { return ex; }
            }
            var results = await Task.WhenAll(Task.Run(() => Attempt("first.csv")),
                Task.Run(() => Attempt("second.csv")));
            Equal(1, results.Count(error => error is null));
            Equal(1, results.Count(error => error is IOException));
            string saved = File.ReadAllText(output);
            Equal(true, saved.Contains("first.csv") || saved.Contains("second.csv"));
            Equal(false, saved.Contains("first.csv") && saved.Contains("second.csv"));
            Equal("", stdout.ToString());
            Equal(0, Directory.GetFiles(files.Directory, "*.tmp").Length);
        }));
        Cases.Add(("T13 メタデータ既存保持", async () =>
        {
            using var files = new Files();
            string output = Path.Combine(files.Directory, "result.json");
            File.WriteAllText(output, "existing");
            var args = CliArguments.Parse(new[] { "sql-export", "--db", "db", "--sql", files.Sql, "--csv", files.Csv, "--output", output });
            await ThrowsAsync<IOException>(() => ResultPresenter.WriteAsync(new ExportQueryResult(files.Csv, 0), args, TextWriter.Null));
            Equal("existing", File.ReadAllText(output));
            Equal(0, Directory.GetFiles(files.Directory, "*.tmp").Length);
        }));
    }
}

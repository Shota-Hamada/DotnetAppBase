using TemplateApp.Core;

namespace TemplateApp.Cli;

using ApplicationLogging;
using ApplicationLogging.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TemplateApp.Bootstrap;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        try
        {
            var arguments = CliArguments.Parse(args);
            if (arguments.Help)
            {
                Console.Out.WriteLine("sql-export --db NAME --sql FILE --csv FILE [--config FILE] [--format json|text|table] [--output FILE] [--timeout SECONDS] [--quiet|--verbose] [--non-interactive] [--no-color]");
                return 0;
            }
            return await ExecuteAsync(arguments).ConfigureAwait(false);
        }
        catch (InvalidRequestException) { Console.Error.WriteLine("引数を確認してください。--help を参照してください。"); return 2; }
        catch (Exception) { Console.Error.WriteLine("設定または起動環境を確認してください。"); return 1; }
    }

    private static async Task<int> ExecuteAsync(CliArguments arguments)
    {
        var settings = SettingsLoader.Load(arguments.Config);
        var services = new ServiceCollection();
        services.AddExportQuery(settings, arguments.Database);
        string loggingPath = Path.Combine(AppContext.BaseDirectory, "applicationlogging.json");
        // 設定の読込と実際の書込先確認は処理開始前。非同期ログ全件の到達保証とは区別する。
        var logging = ApplicationLoggingConfiguration.LoadFromJson(loggingPath);
        if (!logging.File.Enabled || logging.Network.Enabled)
            throw new ConfigurationException();
        string directory = Path.IsPathRooted(logging.File.DirectoryPath)
            ? logging.File.DirectoryPath : Path.Combine(AppContext.BaseDirectory, logging.File.DirectoryPath);
        Directory.CreateDirectory(directory);
        string probe = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".probe");
        using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        File.Delete(probe);
        ServiceProvider? provider = null;
        try
        {
            services.AddLogging(builder => builder.AddApplicationLoggingFromJson(loggingPath,
                options => options.File.DirectoryPath = directory));
            // コンテナを作成・所有する場所はCLIのみ。Bootstrapは登録を追加するだけ。
            provider = services.BuildServiceProvider();
            var logger = provider.GetRequiredService<ILogger<ExportQueryService>>();
            using var scope = logger.BeginScope(new Dictionary<string, object> { ["OperationId"] = Guid.NewGuid().ToString("N") });
            using var external = new CancellationTokenSource();
            ConsoleCancelEventHandler handler = (_, e) => { e.Cancel = true; external.Cancel(); };
            Console.CancelKeyPress += handler;
            int code;
            try
            {
                Console.Error.WriteLine("Fake モードで実行します。");
                logger.LogInformation("Fake処理開始");
                var service = provider.GetRequiredService<ExportQueryService>();
                code = await CommandExecution.RunAsync(
                    token => service.ExecuteAsync(new ExportQueryRequest(arguments.Database, arguments.Sql, arguments.Csv),
                        arguments.Verbose ? new StageProgress() : null, token),
                    result => ResultPresenter.WriteAsync(result, arguments, Console.Out),
                    Console.Error, TimeSpan.FromSeconds(arguments.Timeout ?? settings.TimeoutSeconds), external.Token,
                    ex => logger.LogWarning("CSV後始末異常 Stage={Stage} Code={Code} DestinationCommitted={DestinationCommitted}",
                        ex.Stage, ex.Code, ex.DestinationCommitted)).ConfigureAwait(false);
                logger.LogInformation("処理終了 ExitCode={ExitCode}", code);
            }
            finally { Console.CancelKeyPress -= handler; }
            return code;
        }
        finally
        {
            // PR #50 の暫定順序。投入停止と最終ログの後にFlush、最後にホスト所有者を破棄する。
            // Windowsでの最終JSONL・ロック解除・binding redirectは追加検証が必要。
            try { ApplicationLoggingLifecycle.Flush(); }
            finally
            {
                if (provider != null) provider.Dispose();
                else ApplicationLoggingLifecycle.FlushAndShutdown();
            }
        }
    }

    private sealed class StageProgress : IProgress<OperationProgress>
    {
        public void Report(OperationProgress value) => Console.Error.WriteLine("段階 " + value.Stage);
    }
}

using ApplicationLogging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OmniFileAccess;
using Template.Cli.Core.Execution;
using Template.Cli.Core.Output;

// 毎回新しい作業先を使い、前回のログによる誤合格を防ぐ。
var directory = Directory.CreateDirectory(Path.Combine("results", Guid.NewGuid().ToString("N")));
var csv = Path.Combine(directory.FullName, "test.csv");
OmniFile.WriteCsv(csv, Array.Empty<Row>());
bool header = File.ReadAllText(csv) == "A,B" + Environment.NewLine;

OmniFile.WriteCsv(csv, new[] { new Row { A = "a,\"b\n" } });
bool values = File.ReadAllText(csv) == "A,B" + Environment.NewLine + "\"a,\"\"b\n\"," + Environment.NewLine;

var runner = new CommandRunner(new ConsoleOutput(Console.Out, Console.Error));
int timeout = await runner.RunAsync(new() { TimeoutSeconds = 1 }, token => Task.Delay(-1, token), default);
int cancelled = await runner.RunAsync(new(), token => Task.CompletedTask, new CancellationToken(true));

using var provider = new ServiceCollection().AddLogging(builder => builder.AddApplicationLogging(options =>
{
    options.Network.Enabled = false;
    options.File.DirectoryPath = directory.FullName;
})).BuildServiceProvider();
provider.GetRequiredService<ILogger<Row>>().LogWarning("v01-marker");
ApplicationLoggingLifecycle.FlushAndShutdown();
bool logged = directory.GetFiles("*.jsonl").Any(file => File.ReadAllText(file.FullName).Contains("v01-marker"));

Console.WriteLine($"header={header} values={values} timeout={timeout} cancelled={cancelled} logged={logged}");
return header && values && timeout == 124 && cancelled == 130 && logged ? 0 : 1;

class Row
{
    public string A { get; set; }
    public string B { get; set; }
}

using TemplateApp.Core;

namespace TemplateApp.Cli;

/// <summary>1回実行のCLI引数。上流ソースの許諾未確認のため必要な契約を独立実装しています。</summary>
internal sealed class CliArguments
{
    public bool Help { get; private set; }
    public bool Quiet { get; private set; }
    public bool Verbose { get; private set; }
    public string Format { get; private set; } = "table";
    public string Database { get; private set; } = "";
    public string Sql { get; private set; } = "";
    public string Csv { get; private set; } = "";
    public string? Output { get; private set; }
    public string Config { get; private set; } = Path.Combine(AppContext.BaseDirectory, "application.json");
    public int? Timeout { get; private set; }

    public static CliArguments Parse(string[] args)
    {
        var result = new CliArguments();
        if (args.Length == 1 && (args[0] == "--help" || args[0] == "-h")) { result.Help = true; return result; }
        if (args.Length == 0 || args[0] != "sql-export") throw new InvalidRequestException("sql-export と必須引数を指定してください。");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 1; i < args.Length; i++)
        {
            string key = args[i];
            if (!seen.Add(key)) throw new InvalidRequestException("引数が重複しています。");
            switch (key)
            {
                case "--help": case "-h": result.Help = true; continue;
                case "--quiet": result.Quiet = true; continue;
                case "--verbose": result.Verbose = true; continue;
                // 自動実行を既定とし、これらは互換引数として受け付ける。入力待ちやANSI出力は行わない。
                case "--non-interactive": case "--no-color": continue;
            }
            if (++i >= args.Length || args[i].StartsWith("--", StringComparison.Ordinal))
                throw new InvalidRequestException("引数の値が不足しています。");
            string value = args[i];
            switch (key)
            {
                case "--db": result.Database = value; break;
                case "--sql": result.Sql = FullPath(value); break;
                case "--csv": result.Csv = FullPath(value); break;
                case "--output": result.Output = FullPath(value); break;
                case "--config": result.Config = FullPath(value); break;
                case "--format": result.Format = value; break;
                case "--timeout":
                    if (!int.TryParse(value, out int seconds) || seconds < 1 || seconds > 2147483)
                        throw new InvalidRequestException("期限の指定が不正です。");
                    result.Timeout = seconds; break;
                default: throw new InvalidRequestException("未対応の引数です。");
            }
        }
        if (result.Help) return result;
        if (result.Quiet && result.Verbose) throw new InvalidRequestException("quiet と verbose は排他です。");
        if (result.Format != "json" && result.Format != "text" && result.Format != "table")
            throw new InvalidRequestException("出力形式が不正です。");
        if (string.IsNullOrWhiteSpace(result.Database) || result.Sql.Length == 0 || result.Csv.Length == 0)
            throw new InvalidRequestException("db、sql、csv が必要です。");
        var protectedPaths = new[] { result.Sql, result.Config, Path.Combine(AppContext.BaseDirectory, "applicationlogging.json") };
        if (protectedPaths.Any(path => Same(path, result.Csv)) ||
            (result.Output != null && (Same(result.Output, result.Csv) || protectedPaths.Any(path => Same(path, result.Output)))))
            throw new InvalidRequestException("入力と出力のパスが競合しています。");
        return result;
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    private static string FullPath(string value)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(value)) throw new InvalidRequestException("パスが空です。");
            return Path.GetFullPath(value);
        }
        catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
        { throw new InvalidRequestException("パス形式が不正です。"); }
    }
}

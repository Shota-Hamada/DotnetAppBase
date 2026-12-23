using TemplateApp.Core;

namespace TemplateApp.Bootstrap;

using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>単一JSONを厳密に検証し、許可された環境変数だけを適用します。</summary>
public static class SettingsLoader
{
    /// <summary>environment はテスト時のみ差替え可能。任意の環境変数一括マージを避けます。</summary>
    public static ValidatedAppSettings Load(string path, Func<string, string?>? environment = null)
    {
        environment ??= Environment.GetEnvironmentVariable;
        try
        {
            string profile = environment("DOTNETAPPBASE_PROFILE") ?? "Production";
            if (profile != "Production" && profile != "Development" && profile != "Test")
                throw new ConfigurationException();
            using var stream = File.OpenRead(path);
            using var json = JsonDocument.Parse(stream);
            var root = Object(json.RootElement, "Environment", "Adapters", "Execution", "Database");
            if (Text(root["Environment"]) != profile) throw new ConfigurationException();
            var adapters = Object(root["Adapters"], "QueryExecutor");
            // 実DBの先行実装は行わず、未知モード・未提供モードを起動時に拒否する。
            if (Text(adapters["QueryExecutor"]) != "Fake" || profile == "Production")
                throw new ConfigurationException();
            int timeout = 60;
            if (root.TryGetValue("Execution", out var execution))
            {
                var values = Object(execution, "TimeoutSeconds");
                timeout = Integer(values, "TimeoutSeconds", 60, 2147483);
            }
            var database = Object(root["Database"], "Connections", "MaxRows", "MaxColumns",
                "MaxCellCharacters", "MaxTotalCharacters", "ConnectTimeoutSeconds", "CommandTimeoutSeconds");
            // V02で承認された必須指定を維持。数値例を製品の既定上限にしない。
            var limits = new DataLimits(Integer(database, "MaxRows"), Integer(database, "MaxColumns"),
                Integer(database, "MaxCellCharacters"), Long(database["MaxTotalCharacters"]));
            Integer(database, "ConnectTimeoutSeconds", 15, 300);
            Integer(database, "CommandTimeoutSeconds", 30, 2147483);
            var connections = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in database["Connections"].EnumerateObject())
            {
                if (!Regex.IsMatch(item.Name, @"\A[A-Za-z][A-Za-z0-9_]*\z") || connections.ContainsKey(item.Name))
                    throw new ConfigurationException();
                var entry = Object(item.Value, "ConnectionString");
                string? secret = entry.TryGetValue("ConnectionString", out var value) ? Text(value) : null;
                secret = environment("DOTNETAPPBASE__Database__Connections__" + item.Name + "__ConnectionString") ?? secret;
                connections.Add(item.Name, secret);
            }
            if (connections.Count == 0) throw new ConfigurationException();
            return new ValidatedAppSettings(profile, timeout, limits, connections);
        }
        catch (Exception ex) when (ex is JsonException || ex is IOException || ex is UnauthorizedAccessException ||
            ex is InvalidOperationException || ex is KeyNotFoundException || ex is InvalidRequestException ||
            ex is ArgumentException || ex is FormatException || ex is OverflowException)
        {
            // 設定の値やJSON断片を例外に転記しない。詳細が必要なら管理者が原本を確認する。
            throw new ConfigurationException();
        }
    }

    private static Dictionary<string, JsonElement> Object(JsonElement value, params string[] allowed)
    {
        var result = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in value.EnumerateObject())
        {
            if (!allowed.Contains(property.Name, StringComparer.Ordinal) || result.ContainsKey(property.Name))
                throw new ConfigurationException();
            result.Add(property.Name, property.Value);
        }
        return result;
    }
    private static string Text(JsonElement value) => value.GetString() ?? throw new ConfigurationException();
    private static long Long(JsonElement value) => value.GetInt64();
    private static int Integer(Dictionary<string, JsonElement> values, string key, int? fallback = null, int max = int.MaxValue)
    {
        int value = values.TryGetValue(key, out var element) ? element.GetInt32() : fallback ?? throw new ConfigurationException();
        if (value < 1 || value > max) throw new ConfigurationException();
        return value;
    }
}

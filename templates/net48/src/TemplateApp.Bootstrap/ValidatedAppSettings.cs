using TemplateApp.Core;

namespace TemplateApp.Bootstrap;

/// <summary>検証済み設定の不変スナップショット。接続文字列は内部に閉じ、診断表示に使用しません。</summary>
public sealed class ValidatedAppSettings
{
    public string Profile { get; }
    public int TimeoutSeconds { get; }
    public DataLimits Limits { get; }
    public IReadOnlyList<string> DatabaseNames { get; }
    internal IReadOnlyDictionary<string, string?> ConnectionStrings { get; }

    internal ValidatedAppSettings(string profile, int timeout, DataLimits limits, IDictionary<string, string?> connections)
    {
        Profile = profile;
        TimeoutSeconds = timeout;
        Limits = limits;
        DatabaseNames = Array.AsReadOnly(connections.Keys.ToArray());
        ConnectionStrings = new System.Collections.ObjectModel.ReadOnlyDictionary<string, string?>(
            new Dictionary<string, string?>(connections, StringComparer.OrdinalIgnoreCase));
    }
}

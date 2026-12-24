using TemplateApp.Core;

namespace TemplateApp.Bootstrap;

/// <summary>設定値や秘密を含まない起動エラーです。CLIでは実行環境不備として扱います。</summary>
public sealed class ConfigurationException : Exception
{
    public ConfigurationException() : base("設定を確認してください。") { }
}

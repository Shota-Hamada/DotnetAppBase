namespace TemplateApp.Core;

/// <summary>処理段階と安全なコードを保持します。原因例外は診断専用で、画面へそのまま表示しません。</summary>
public sealed class OperationFailedException : Exception
{
    public string Stage { get; }
    public string Code { get; }
    public OperationFailedException(string stage, string code, Exception? inner = null)
        : base("処理に失敗しました。", inner)
    {
        Stage = stage;
        Code = code;
    }
}

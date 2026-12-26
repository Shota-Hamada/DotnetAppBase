namespace TemplateApp.Core;

/// <summary>処理段階と安全なコードを保持します。原因例外は診断専用で、画面へそのまま表示しません。</summary>
public sealed class OperationFailedException : Exception
{
    public string Stage { get; }
    public string Code { get; }
    /// <summary>CSVの完成名が確定した後の異常だけtrueです。再出力や完成CSVの削除を避けます。</summary>
    public bool DestinationCommitted { get; }

    public OperationFailedException(string stage, string code, Exception? inner = null)
        : this(stage, code, inner, false) { }

    public OperationFailedException(string stage, string code, Exception? inner, bool destinationCommitted)
        : base("処理に失敗しました。", inner)
    {
        Stage = stage;
        Code = code;
        DestinationCommitted = destinationCommitted;
    }
}

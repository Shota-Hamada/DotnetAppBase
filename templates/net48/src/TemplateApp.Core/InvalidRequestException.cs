namespace TemplateApp.Core;

/// <summary>利用者が訂正できる入力契約の違反を示します。秘密値をメッセージに含めません。</summary>
public sealed class InvalidRequestException : Exception
{
    public InvalidRequestException(string message) : base(message) { }
}

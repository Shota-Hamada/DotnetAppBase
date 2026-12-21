namespace TemplateApp.Core;

/// <summary>SQL の取得境界。取消と取得障害を呼出側へ伝えます。</summary>
public interface ISqlSource
{
    Task<string> ReadAsync(string sqlPath, CancellationToken token);
}

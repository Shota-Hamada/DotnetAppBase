namespace TemplateApp.Core;

/// <summary>正常復帰は非上書き確定の完了を意味します。確定後の取消で成功を覆しません。</summary>
public interface ICsvExporter
{
    Task WriteAsync(QueryResult data, string outputPath, CancellationToken token);
}

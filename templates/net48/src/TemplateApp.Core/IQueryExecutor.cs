namespace TemplateApp.Core;

/// <summary>論理接続先から単一の結果を取得します。接続情報を公開契約に含めません。</summary>
public interface IQueryExecutor
{
    Task<QueryResult> ExecuteAsync(string databaseName, string sql, IReadOnlyList<QueryParameter> parameters, CancellationToken token);
}

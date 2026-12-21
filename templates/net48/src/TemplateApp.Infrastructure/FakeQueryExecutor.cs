using TemplateApp.Core;

namespace TemplateApp.Infrastructure;

/// <summary>明示指定した不変の固定結果を返します。SQL置換・DB接続・障害時の切替は行いません。</summary>
public sealed class FakeQueryExecutor : IQueryExecutor
{
    private readonly string _databaseName;
    private readonly QueryResult _result;
    public FakeQueryExecutor(string databaseName, QueryResult result)
    {
        if (string.IsNullOrWhiteSpace(databaseName)) throw new InvalidRequestException("論理接続先名が必要です。");
        _databaseName = databaseName;
        _result = result ?? throw new ArgumentNullException(nameof(result));
    }

    public Task<QueryResult> ExecuteAsync(string databaseName, string sql,
        IReadOnlyList<QueryParameter> parameters, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!string.Equals(databaseName, _databaseName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidRequestException("論理接続先が未登録です。");
        if (string.IsNullOrWhiteSpace(sql)) throw new OperationFailedException("Query", "EmptySql");
        return Task.FromResult(_result);
    }
}

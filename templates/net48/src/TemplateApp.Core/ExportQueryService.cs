namespace TemplateApp.Core;

/// <summary>入力検証、SQL取得、問い合わせ、CSV確定の順序を管理する業務Serviceです。</summary>
public sealed class ExportQueryService
{
    private readonly ISqlSource _sql;
    private readonly IQueryExecutor _query;
    private readonly ICsvExporter _csv;
    private readonly DataLimits _limits;

    public ExportQueryService(ISqlSource sql, IQueryExecutor query, ICsvExporter csv, DataLimits limits)
    {
        _sql = sql ?? throw new ArgumentNullException(nameof(sql));
        _query = query ?? throw new ArgumentNullException(nameof(query));
        _csv = csv ?? throw new ArgumentNullException(nameof(csv));
        _limits = limits ?? throw new ArgumentNullException(nameof(limits));
    }

    /// <summary>成功時は確定済み結果を返します。取消・Portの障害時は後続処理を実行しません。</summary>
    public async Task<ExportQueryResult> ExecuteAsync(ExportQueryRequest request,
        IProgress<OperationProgress>? progress, CancellationToken cancellationToken)
    {
        if (request == null) throw new InvalidRequestException("入力が必要です。");
        request.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(new OperationProgress("Sql", 0, null));
        string sql = await _sql.ReadAsync(request.SqlPath, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(sql)) throw new OperationFailedException("Sql", "EmptySql");
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(new OperationProgress("Query", 0, null));
        var data = await _query.ExecuteAsync(request.DatabaseName, sql, request.Parameters, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (data == null) throw new OperationFailedException("Query", "MissingResult");
        data.Validate(_limits, cancellationToken);
        progress?.Report(new OperationProgress("Csv", 0, data.Rows.Count));
        await _csv.WriteAsync(data, request.CsvPath, cancellationToken).ConfigureAwait(false);
        // Port の正常復帰が確定境界。ここで取消や通知を追加すると成功済み出力を失敗と誤認し得る。
        return new ExportQueryResult(request.CsvPath, data.Rows.Count);
    }
}

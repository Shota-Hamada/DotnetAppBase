namespace TemplateApp.Core;

/// <summary>列順と行を固定し、コピー中に上限を検査します。無制限の入力を先に列挙しません。</summary>
public sealed class QueryResult
{
    public IReadOnlyList<string> Columns { get; }
    public IReadOnlyList<IReadOnlyList<object?>> Rows { get; }

    public QueryResult(IEnumerable<string> columns, IEnumerable<IEnumerable<object?>> rows, DataLimits limits)
    {
        if (columns == null || rows == null || limits == null) throw new ArgumentNullException();
        var columnCopy = new List<string>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        foreach (var column in columns)
        {
            if (columnCopy.Count >= limits.MaxColumns || string.IsNullOrWhiteSpace(column) || !names.Add(column))
                throw new OperationFailedException("Result", "InvalidColumns");
            AddSize(column.Length, limits, ref total);
            columnCopy.Add(column);
        }
        if (columnCopy.Count == 0) throw new OperationFailedException("Result", "InvalidColumns");
        var rowCopy = new List<IReadOnlyList<object?>>();
        foreach (var row in rows)
        {
            if (row == null || rowCopy.Count >= limits.MaxRows)
                throw new OperationFailedException("Result", "RowLimit");
            var cells = new List<object?>();
            foreach (var cell in row)
            {
                if (cells.Count >= columnCopy.Count) throw new OperationFailedException("Result", "RowWidth");
                AddSize(CellValue.Format(cell).Length, limits, ref total);
                cells.Add(cell);
            }
            if (cells.Count != columnCopy.Count) throw new OperationFailedException("Result", "RowWidth");
            rowCopy.Add(cells.AsReadOnly());
        }
        Columns = columnCopy.AsReadOnly();
        Rows = rowCopy.AsReadOnly();
    }

    /// <summary>Port が異なる上限で作った結果も Service の上限で再検査します。</summary>
    public void Validate(DataLimits limits, CancellationToken token)
    {
        if (Columns.Count > limits.MaxColumns || Rows.Count > limits.MaxRows)
            throw new OperationFailedException("Result", "DataLimit");
        long total = 0;
        foreach (var column in Columns) AddSize(column.Length, limits, ref total);
        foreach (var row in Rows)
        {
            token.ThrowIfCancellationRequested();
            foreach (var cell in row) AddSize(CellValue.Format(cell).Length, limits, ref total);
        }
    }

    private static void AddSize(int length, DataLimits limits, ref long total)
    {
        if (length > limits.MaxCellCharacters || length > limits.MaxTotalCharacters - total)
            throw new OperationFailedException("Result", "DataLimit");
        total += length;
    }
}

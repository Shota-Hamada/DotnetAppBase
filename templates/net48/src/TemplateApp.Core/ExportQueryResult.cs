namespace TemplateApp.Core;

/// <summary>CSV の確定に成功した場合だけ返す結果です。</summary>
public sealed class ExportQueryResult
{
    public string CsvPath { get; }
    public int RowCount { get; }
    public ExportQueryResult(string csvPath, int rowCount)
    {
        CsvPath = csvPath;
        RowCount = rowCount;
    }
}

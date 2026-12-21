namespace TemplateApp.Core;

/// <summary>呼出側が必ず指定する上限。文字数は UTF-16 コード単位で、実メモリ量を表しません。</summary>
public sealed class DataLimits
{
    public int MaxRows { get; }
    public int MaxColumns { get; }
    public int MaxCellCharacters { get; }
    public long MaxTotalCharacters { get; }

    /// <summary>既定値を設けず、すべて正の値を要求します。ヘッダーも文字数に算入します。</summary>
    public DataLimits(int maxRows, int maxColumns, int maxCellCharacters, long maxTotalCharacters)
    {
        if (maxRows <= 0 || maxColumns <= 0 || maxCellCharacters <= 0 || maxTotalCharacters <= 0)
            throw new InvalidRequestException("データ上限は正の値が必要です。");
        MaxRows = maxRows;
        MaxColumns = maxColumns;
        MaxCellCharacters = maxCellCharacters;
        MaxTotalCharacters = maxTotalCharacters;
    }
}

namespace TemplateApp.Core;

using System.Globalization;

/// <summary>許可型の検査と、サイズ計測にも利用する機械処理用の文字列表現です。</summary>
public static class CellValue
{
    /// <summary>null は空、日時は O 形式、他の値は InvariantCulture で表します。</summary>
    public static string Format(object? value)
    {
        if (value == null) return string.Empty;
        if (value is string text) return text;
        if (value is DateTime date) return date.ToString("O", CultureInfo.InvariantCulture);
        if (value is DateTimeOffset offset) return offset.ToString("O", CultureInfo.InvariantCulture);
        if (value is int || value is long || value is decimal || value is bool)
            return Convert.ToString(value, CultureInfo.InvariantCulture)!;
        throw new OperationFailedException("Result", "UnsupportedValue");
    }

    internal static bool Matches(QueryParameterKind kind, object value)
    {
        return kind switch
        {
            QueryParameterKind.String => value is string,
            QueryParameterKind.Int32 => value is int,
            QueryParameterKind.Int64 => value is long,
            QueryParameterKind.Decimal => value is decimal,
            QueryParameterKind.Boolean => value is bool,
            QueryParameterKind.DateTime => value is DateTime,
            QueryParameterKind.DateTimeOffset => value is DateTimeOffset,
            _ => false
        };
    }
}

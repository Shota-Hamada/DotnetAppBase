namespace TemplateApp.Core;

/// <summary>名前・明示型・値の不変スナップショット。null でも型を保持します。</summary>
public sealed class QueryParameter
{
    public string Name { get; }
    public QueryParameterKind Kind { get; }
    public object? Value { get; }

    public QueryParameter(string name, QueryParameterKind kind, object? value)
    {
        if (string.IsNullOrWhiteSpace(name) || !Enum.IsDefined(typeof(QueryParameterKind), kind)
            || (value != null && !CellValue.Matches(kind, value)))
            throw new InvalidRequestException("パラメーターの名前または型が不正です。");
        Name = name;
        Kind = kind;
        Value = value;
    }
}

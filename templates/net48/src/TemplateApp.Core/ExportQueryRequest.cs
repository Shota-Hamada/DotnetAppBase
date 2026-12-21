namespace TemplateApp.Core;

/// <summary>操作開始時の入力を保持します。パラメーター配列はコピーし、UI からの後続変更を防ぎます。</summary>
public sealed class ExportQueryRequest
{
    public string DatabaseName { get; }
    public string SqlPath { get; }
    public string CsvPath { get; }
    public IReadOnlyList<QueryParameter> Parameters { get; }

    public ExportQueryRequest(string databaseName, string sqlPath, string csvPath,
        IEnumerable<QueryParameter>? parameters = null)
    {
        DatabaseName = databaseName;
        SqlPath = sqlPath;
        CsvPath = csvPath;
        Parameters = Array.AsReadOnly((parameters ?? Array.Empty<QueryParameter>()).ToArray());
    }

    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(DatabaseName))
            throw new InvalidRequestException("論理接続先名が必要です。");
        string sql = FullPath(SqlPath);
        string csv = FullPath(CsvPath);
        if (string.Equals(sql, csv, StringComparison.OrdinalIgnoreCase))
            throw new InvalidRequestException("SQL と CSV は異なるパスが必要です。");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var parameter in Parameters)
            if (parameter == null || !names.Add(parameter.Name))
                throw new InvalidRequestException("パラメーター名が重複または不正です。");
    }

    private static string FullPath(string path)
    {
        try
        {
            // Windows ではドライブ相対・ルート相対を拒否する。ファイルへのアクセスは行わない。
            if (string.IsNullOrWhiteSpace(path) || !System.IO.Path.IsPathRooted(path)
                || (System.IO.Path.DirectorySeparatorChar == '\\' &&
                    !path.StartsWith(@"\\") && (path.Length < 3 || path[1] != ':' ||
                    (path[2] != '\\' && path[2] != '/'))))
                throw new InvalidRequestException("解決済み絶対パスが必要です。");
            return System.IO.Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is System.IO.PathTooLongException)
        {
            throw new InvalidRequestException("パス形式が不正です。");
        }
    }
}

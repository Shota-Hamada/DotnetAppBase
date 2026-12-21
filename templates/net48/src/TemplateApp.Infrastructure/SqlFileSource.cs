using TemplateApp.Core;

namespace TemplateApp.Infrastructure;

/// <summary>呼出しごとにSQLファイルを所有・解放するUTF-8読込Adapterです。</summary>
public sealed class SqlFileSource : ISqlSource
{
    public async Task<string> ReadAsync(string sqlPath, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            using var stream = new FileStream(sqlPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, true);
            using var reader = new StreamReader(stream, new System.Text.UTF8Encoding(false, true), false);
            var text = new System.Text.StringBuilder();
            var buffer = new char[4096];
            int count;
            // net48 の TextReader は token を受け取らないため、各読み取りの前後で確認する。
            while ((count = await reader.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) != 0)
            {
                token.ThrowIfCancellationRequested();
                text.Append(buffer, 0, count);
            }
            token.ThrowIfCancellationRequested();
            return text.ToString().TrimStart('\uFEFF');
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Text.DecoderFallbackException)
        {
            throw new OperationFailedException("Sql", "ReadFailed", ex);
        }
    }
}

using TemplateApp.Core;

namespace TemplateApp.Cli;

/// <summary>取消・期限と、業務出力確定後の結果通知を区別します。</summary>
internal static class CommandExecution
{
    internal static async Task<int> RunAsync(Func<CancellationToken, Task<ExportQueryResult>> action,
        Func<ExportQueryResult, Task> notify, TextWriter errors, TimeSpan timeout, CancellationToken external,
        Action<OperationFailedException>? cleanupDiagnostic = null)
    {
        using var deadline = new CancellationTokenSource();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(external, deadline.Token);
        bool committed = false;
        try
        {
            deadline.CancelAfter(timeout);
            linked.Token.ThrowIfCancellationRequested();
            var result = await action(linked.Token).ConfigureAwait(false);
            committed = true;
            // 成功済みCSVを取消に戻さない。通知が例外を投げた場合だけ1を返しCSV保持を伝える。
            await notify(result).ConfigureAwait(false);
            return 0;
        }
        catch (OperationCanceledException ex) when (!committed && ex.CancellationToken == linked.Token && external.IsCancellationRequested)
        { errors.WriteLine("取消により中断しました。"); return 130; }
        catch (OperationCanceledException ex) when (!committed && ex.CancellationToken == linked.Token && deadline.IsCancellationRequested)
        { errors.WriteLine("期限により中断しました。"); return 124; }
        catch (InvalidRequestException) when (!committed)
        { errors.WriteLine("入力を確認してください。"); return 2; }
        catch (OperationFailedException ex) when (!committed && ex.Stage == "Csv" && ex.Code == "CleanupFailed")
        {
            // 診断には分類と確定状態だけを渡す。例外全文やパスを無条件に出力しない。
            try { cleanupDiagnostic?.Invoke(ex); }
            catch { /* 診断の失敗で終了コードとstderrの分類を変えない。 */ }
            // 確定前の取消も後始末に失敗した場合は例外内に保持し、正常な取消として扱わない。
            errors.WriteLine(ex.DestinationCommitted
                ? "CSV確定済み・後始末異常。"
                : "CSV未確定・後始末異常。");
            return 1;
        }
        catch (Exception)
        {
            errors.WriteLine(committed ? "CSV確定済み・結果通知失敗。" : "処理に失敗しました。");
            return 1;
        }
    }
}

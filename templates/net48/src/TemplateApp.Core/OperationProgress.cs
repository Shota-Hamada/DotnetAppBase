namespace TemplateApp.Core;

/// <summary>業務段階と件数を通知します。総数不明は null で表します。</summary>
public sealed class OperationProgress
{
    public string Stage { get; }
    public int Completed { get; }
    public int? Total { get; }
    public OperationProgress(string stage, int completed, int? total)
    {
        Stage = stage;
        Completed = completed;
        Total = total;
    }
}

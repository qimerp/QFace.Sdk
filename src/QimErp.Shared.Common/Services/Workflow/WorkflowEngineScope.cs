namespace QimErp.Shared.Common.Services.Workflow;

/// <summary>Workflow-engine writes only: makes the audit interceptor skip workflow initiation and edit/delete validation for the save.</summary>
public static class WorkflowEngineScope
{
    private static readonly AsyncLocal<bool> Active = new();

    public static bool IsActive => Active.Value;

    public static IDisposable Enter()
    {
        var previous = Active.Value;
        Active.Value = true;
        return new Restorer(previous);
    }

    private sealed class Restorer(bool previous) : IDisposable
    {
        public void Dispose() => Active.Value = previous;
    }
}

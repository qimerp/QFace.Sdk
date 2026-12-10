namespace QFace.Sdk.Temporal.Abstractions;

public sealed record WorkflowStartLimits(TimeSpan? ExecutionTimeout = null, TimeSpan? RunTimeout = null);

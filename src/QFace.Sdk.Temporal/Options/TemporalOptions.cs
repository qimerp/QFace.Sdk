using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Hosting;

namespace QFace.Sdk.Temporal.Options;

public sealed class TemporalOptions
{
    public const string SectionName = "Temporal";


    /// <summary>host:port; for Temporal Cloud use the gRPC endpoint.</summary>
    [Required(ErrorMessage = "Temporal:Address is required when Temporal is enabled.")]
    public string Address { get; set; } = "localhost:7233";

    [Required]
    public string Namespace { get; set; } = "default";

    /// <summary>When set, TLS is enabled and the key is sent as a Bearer token; also read from TEMPORAL_API_KEY.</summary>
    public string? ApiKey { get; set; }

    /// <summary>null = auto (on for Temporal Cloud, non-localhost or when ApiKey is set); false with an ApiKey sends the key over plaintext gRPC.</summary>
    public bool? EnableTls { get; set; }

    /// <summary>Null uses default TLS (system CA, SNI from Address); only applies when TLS is enabled.</summary>
    public TemporalTlsOptions? Tls { get; set; }


    public string TaskQueue { get; set; } = string.Empty;

    /// <summary>Appended to every task queue this app uses (workers, IWorkflowStarter, WithTaskQueueSuffix); empty means no suffix.</summary>
    public string TaskQueueSuffix { get; set; } = string.Empty;

    public string WithTaskQueueSuffix(string baseQueue)
    {
        if (string.IsNullOrEmpty(TaskQueueSuffix)) return baseQueue;
        return baseQueue.EndsWith(TaskQueueSuffix, StringComparison.Ordinal) ? baseQueue : baseQueue + TaskQueueSuffix;
    }

    /// <summary>When false, all tasks are delivered to this worker regardless of build ID.</summary>
    public bool UseWorkerVersioning { get; set; } = false;

    /// <summary>Null defaults to "unversioned" when UseWorkerVersioning is false; set a real version when it is true.</summary>
    public string? BuildId { get; set; }

    /// <summary>Null uses the Temporalio default.</summary>
    public int? MaxConcurrentActivityExecutions { get; set; }

    /// <summary>Null uses the Temporalio default.</summary>
    public int? MaxConcurrentWorkflowTaskExecutions { get; set; }


    /// <summary>Maps to HostOptions.BackgroundServiceExceptionBehavior when the worker fails to connect at startup.</summary>
    public WorkerFailureBehavior WorkerFailureBehavior { get; set; } =
        WorkerFailureBehavior.StopHost;
}

public enum WorkerFailureBehavior
{
    /// <summary>Host shuts down. Use for dedicated worker processes.</summary>
    StopHost,

    /// <summary>Host stays up with the worker unhealthy; needs a health check to surface it.</summary>
    ContinueWithUnhealthy
}

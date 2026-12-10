namespace QimErp.Shared.Common.Services.Cache;

public class CacheOptions
{
    public const string SectionName = "Cache";
    
    /// <summary>When false no Redis connection is attempted.</summary>
    public bool Enabled { get; set; } = true;
    
    /// <summary>Falls back to ConnectionStrings:Redis when not set.</summary>
    public string? ConnectionString { get; set; }
}


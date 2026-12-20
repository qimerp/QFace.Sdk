namespace QFace.Sdk.MongoDb.MultiTenant.Core;

public interface ITenantAccessor
{
    string? GetCurrentTenantId();
        
    void SetCurrentTenantId(string? tenantId);
        
    void ClearCurrentTenant();
        
    /// <summary>Runs the action as the given tenant, then restores the previous tenant context.</summary>
    void ExecuteWithTenant(string tenantId, Action action);
        
    /// <summary>Runs the function as the given tenant, then restores the previous tenant context.</summary>
    T ExecuteWithTenant<T>(string tenantId, Func<T> func);
        
    /// <summary>Runs the async function as the given tenant, then restores the previous tenant context.</summary>
    Task<T> ExecuteWithTenantAsync<T>(string tenantId, Func<Task<T>> func);
        
    /// <summary>Runs the async action as the given tenant, then restores the previous tenant context.</summary>
    Task ExecuteWithTenantAsync(string tenantId, Func<Task> func);
}

public class TenantAccessor : ITenantAccessor
{
    private static readonly AsyncLocal<string?> _currentTenantId = new();
        
    public string? GetCurrentTenantId()
    {
        return _currentTenantId.Value;
    }
        
    public void SetCurrentTenantId(string? tenantId)
    {
        _currentTenantId.Value = tenantId;
    }
        
    public void ClearCurrentTenant()
    {
        _currentTenantId.Value = null;
    }
        
    public void ExecuteWithTenant(string tenantId, Action action)
    {
        if (action == null)
            throw new ArgumentNullException(nameof(action));
                
        var originalTenant = _currentTenantId.Value;
            
        try
        {
            _currentTenantId.Value = tenantId;
                
            action();
        }
        finally
        {
            _currentTenantId.Value = originalTenant;
        }
    }
        
    public T ExecuteWithTenant<T>(string tenantId, Func<T> func)
    {
        if (func == null)
            throw new ArgumentNullException(nameof(func));
                
        var originalTenant = _currentTenantId.Value;
            
        try
        {
            _currentTenantId.Value = tenantId;
                
            return func();
        }
        finally
        {
            _currentTenantId.Value = originalTenant;
        }
    }
        
    public async Task<T> ExecuteWithTenantAsync<T>(string tenantId, Func<Task<T>> func)
    {
        if (func == null)
            throw new ArgumentNullException(nameof(func));
                
        var originalTenant = _currentTenantId.Value;
            
        try
        {
            _currentTenantId.Value = tenantId;
                
            return await func();
        }
        finally
        {
            _currentTenantId.Value = originalTenant;
        }
    }
        
    public async Task ExecuteWithTenantAsync(string tenantId, Func<Task> func)
    {
        if (func == null)
            throw new ArgumentNullException(nameof(func));
                
        var originalTenant = _currentTenantId.Value;
            
        try
        {
            _currentTenantId.Value = tenantId;
                
            await func();
        }
        finally
        {
            _currentTenantId.Value = originalTenant;
        }
    }
}
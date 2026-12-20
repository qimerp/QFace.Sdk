using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace QFace.Sdk.Extensions;

public static class HttpExtensions
{
    public static string GetClientIpAddress(this HttpContext context)
    {
        string ip = context.Request.Headers["X-Forwarded-For"];
        
        if (string.IsNullOrEmpty(ip))
        {
            ip = context.Request.Headers["REMOTE_ADDR"];
        }
        
        if (string.IsNullOrEmpty(ip))
        {
            ip = context.Connection.RemoteIpAddress?.ToString();
        }
        
        return ip ?? "0.0.0.0";
    }
    
    public static string? GetQueryString(this HttpContext context, string key)
    {
        if (context.Request.Query.TryGetValue(key, out StringValues values))
        {
            return values.FirstOrDefault();
        }
        
        return null;
    }
    
    public static T GetQueryString<T>(this HttpContext context, string key, T defaultValue)
    {
        var value = context.GetQueryString(key);
        if (string.IsNullOrEmpty(value)) return defaultValue;
        
        try
        {
            return (T)Convert.ChangeType(value, typeof(T));
        }
        catch
        {
            return defaultValue;
        }
    }
    
    public static string? GetHeaderValue(this HttpContext context, string key)
    {
        if (context.Request.Headers.TryGetValue(key, out StringValues values))
        {
            return values.FirstOrDefault();
        }
        
        return null;
    }
    
    public static string GetBaseUrl(this HttpContext context)
    {
        var request = context.Request;
        var host = request.Host.ToUriComponent();
        var pathBase = request.PathBase.ToUriComponent();
        var scheme = request.Scheme;
        
        return $"{scheme}://{host}{pathBase}";
    }
    
    public static string GetCurrentUrl(this HttpContext context, bool includeQueryString = true)
    {
        var request = context.Request;
        var host = request.Host.ToUriComponent();
        var pathBase = request.PathBase.ToUriComponent();
        var path = request.Path.ToUriComponent();
        var queryString = includeQueryString ? request.QueryString.ToUriComponent() : string.Empty;
        var scheme = request.Scheme;
        
        return $"{scheme}://{host}{pathBase}{path}{queryString}";
    }
    
    public static void SetCookie(this HttpContext context, string key, string value, int expiresDays = 30, 
        bool isEssential = true, bool isSecure = true, bool httpOnly = true)
    {
        var options = new CookieOptions
        {
            Expires = DateTime.UtcNow.AddDays(expiresDays),
            IsEssential = isEssential,
            Secure = isSecure,
            HttpOnly = httpOnly,
            SameSite = SameSiteMode.Lax
        };
        
        context.Response.Cookies.Append(key, value, options);
    }
    
    public static string? GetCookie(this HttpContext context, string key)
    {
        return context.Request.Cookies[key];
    }
    
    public static void DeleteCookie(this HttpContext context, string key)
    {
        context.Response.Cookies.Delete(key);
    }
    
    public static void Redirect(this HttpContext context, string url, bool permanent = false)
    {
        context.Response.Redirect(url, permanent);
    }
    
    public static async Task WriteStringAsync(this HttpContext context, string content, 
        string contentType = "text/plain", int statusCode = 200)
    {
        context.Response.ContentType = contentType;
        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsync(content);
    }
    
    public static async Task WriteJsonAsync<T>(this HttpContext context, T obj, int statusCode = 200)
    {
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsync(obj.Serialize());
    }
    
    public static Task NotFoundAsync(this HttpContext context, string message = "Resource not found")
    {
        return context.WriteJsonAsync(new { error = message }, 404);
    }
    
    public static Task BadRequestAsync(this HttpContext context, string message = "Invalid request")
    {
        return context.WriteJsonAsync(new { error = message }, 400);
    }
    
    public static Task ServerErrorAsync(this HttpContext context, string message = "An error occurred")
    {
        return context.WriteJsonAsync(new { error = message }, 500);
    }
}
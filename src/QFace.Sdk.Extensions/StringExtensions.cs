using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace QFace.Sdk.Extensions;

public static class StringExtensions
{
    public static bool IsEmpty(this string? str)
    {
        return string.IsNullOrEmpty(str) || string.IsNullOrWhiteSpace(str);
    }
    
    public static bool IsNotEmpty(this string? str)
    {
        return !IsEmpty(str);
    }
    
    public static Guid ToGuid(this string str)
    {
        return Guid.Parse(str);
    }
    
    public static bool TryToGuid(this string? str, out Guid result)
    {
        if (str.IsEmpty())
        {
            result = Guid.Empty;
            return false;
        }
        
        return Guid.TryParse(str, out result);
    }
    
    public static string Truncate(this string? str, int maxLength, string suffix = "...")
    {
        if (str == null) return string.Empty;
        if (str.Length <= maxLength) return str;
        
        return str.Substring(0, maxLength) + suffix;
    }
    
    public static string ToTitleCase(this string? str)
    {
        if (str.IsEmpty()) return string.Empty;
        
        return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(str.ToLower());
    }
    
    public static string StripHtml(this string? html)
    {
        if (html.IsEmpty()) return string.Empty;
        
        return Regex.Replace(html, "<.*?>", string.Empty);
    }
    
    public static string ToSlug(this string? str)
    {
        if (str.IsEmpty()) return string.Empty;
        
        str = str.ToLowerInvariant();
        str = RemoveDiacritics(str);
        
        str = Regex.Replace(str, @"[^a-z0-9\s-]", "");
        str = Regex.Replace(str, @"\s+", "-");
        str = Regex.Replace(str, @"-+", "-");
        
        return str.Trim('-');
    }
    
    private static string RemoveDiacritics(string text)
    {
        var normalizedString = text.Normalize(NormalizationForm.FormD);
        var stringBuilder = new StringBuilder();

        foreach (var c in normalizedString)
        {
            var unicodeCategory = CharUnicodeInfo.GetUnicodeCategory(c);
            if (unicodeCategory != UnicodeCategory.NonSpacingMark)
            {
                stringBuilder.Append(c);
            }
        }

        return stringBuilder.ToString().Normalize(NormalizationForm.FormC);
    }
    
    public static string ToMd5Hash(this string? str)
    {
        if (str.IsEmpty()) return string.Empty;
        
        using var md5 = MD5.Create();
        var inputBytes = Encoding.UTF8.GetBytes(str);
        var hashBytes = md5.ComputeHash(inputBytes);
        
        var sb = new StringBuilder();
        foreach (var hashByte in hashBytes)
        {
            sb.Append(hashByte.ToString("x2"));
        }
        
        return sb.ToString();
    }
    
    public static string FirstParagraph(this string? text)
    {
        if (text.IsEmpty()) return string.Empty;
        
        var match = Regex.Match(text, @"^\s*(.+?)(\r\n|\n|$)");
        return match.Success ? match.Groups[1].Value.Trim() : text;
    }
    
    public static bool IsValidEmail(this string? email)
    {
        if (email.IsEmpty()) return false;
        
        var pattern = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";
        return Regex.IsMatch(email, pattern);
    }
    
    public static string ToSnakeCase(this string? str)
    {
        if (str.IsEmpty()) return string.Empty;
        
        return Regex.Replace(str, "([a-z])([A-Z])", "$1_$2").ToLower();
    }
    
    public static string ToPascalCase(this string? str)
    {
        if (str.IsEmpty()) return string.Empty;
        
        return string.Join("", str.Split('_')
            .Select(word => char.ToUpper(word[0]) + word.Substring(1).ToLower()));
    }
    
    public static string ToCamelCase(this string? str)
    {
        if (str.IsEmpty()) return string.Empty;
        
        var pascal = ToPascalCase(str);
        return char.ToLower(pascal[0]) + pascal.Substring(1);
    }
    
    /// <summary>Pattern uses * and ? as wildcards.</summary>
    public static bool MatchesWildcard(this string? str, string pattern, bool ignoreCase = true)
    {
        if (str == null) return false;
        if (pattern == null) return false;
        
        pattern = Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".");
        
        var regexOptions = RegexOptions.Singleline;
        if (ignoreCase)
        {
            regexOptions |= RegexOptions.IgnoreCase;
        }
        
        return Regex.IsMatch(str, $"^{pattern}$", regexOptions);
    }
    
    public static bool IsValidUrl(this string? url)
    {
        if (url.IsEmpty()) return false;
        
        return Uri.TryCreate(url, UriKind.Absolute, out var uriResult) 
               && (uriResult.Scheme == Uri.UriSchemeHttp || uriResult.Scheme == Uri.UriSchemeHttps);
    }
    
    public static bool IsNotFound(this object? obj)
    {
        return obj == null;
    }
    
    public static string DefaultIfEmpty(this string? str, string defaultValue)
    {
        return str.IsEmpty() ? defaultValue : str;
    }

    /// <summary>A null list means every metric should be fetched.</summary>
    public static bool ShouldFetchMetrics(this List<string>? metrics, string metricName)
    {
        return metrics == null || metrics.Contains(metricName);
    }
    
}


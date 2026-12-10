namespace QFace.Sdk.Extensions;

public static class DateTimeExtensions
{
    public static bool IsBetween(this DateTime date, DateTime startDate, DateTime endDate)
    {
        return date >= startDate && date <= endDate;
    }
    
    public static DateTime FirstDayOfMonth(this DateTime date)
    {
        return new DateTime(date.Year, date.Month, 1);
    }
    
    public static DateTime LastDayOfMonth(this DateTime date)
    {
        return new DateTime(date.Year, date.Month, DateTime.DaysInMonth(date.Year, date.Month));
    }
    
    public static DateTime NextWeekday(this DateTime date, DayOfWeek dayOfWeek)
    {
        int daysToAdd = ((int)dayOfWeek - (int)date.DayOfWeek + 7) % 7;
        if (daysToAdd == 0) daysToAdd = 7;
        return date.AddDays(daysToAdd);
    }
    
    public static DateTime PreviousWeekday(this DateTime date, DayOfWeek dayOfWeek)
    {
        int daysToSubtract = ((int)date.DayOfWeek - (int)dayOfWeek + 7) % 7;
        if (daysToSubtract == 0) daysToSubtract = 7;
        return date.AddDays(-daysToSubtract);
    }
    
    public static bool IsWeekday(this DateTime date)
    {
        return date.DayOfWeek != DayOfWeek.Saturday && date.DayOfWeek != DayOfWeek.Sunday;
    }
    
    public static bool IsWeekend(this DateTime date)
    {
        return date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday;
    }
    
    public static DateTime StartOfDay(this DateTime date)
    {
        return new DateTime(date.Year, date.Month, date.Day, 0, 0, 0);
    }
    
    public static DateTime EndOfDay(this DateTime date)
    {
        return new DateTime(date.Year, date.Month, date.Day, 23, 59, 59, 999);
    }
    
    public static DateTime StartOfWeek(this DateTime date, DayOfWeek startOfWeek = DayOfWeek.Sunday)
    {
        int diff = (7 + (date.DayOfWeek - startOfWeek)) % 7;
        return date.AddDays(-diff).StartOfDay();
    }
    
    public static DateTime EndOfWeek(this DateTime date, DayOfWeek startOfWeek = DayOfWeek.Sunday)
    {
        return date.StartOfWeek(startOfWeek).AddDays(6).EndOfDay();
    }
    
    public static int DaysInMonth(this DateTime date)
    {
        return DateTime.DaysInMonth(date.Year, date.Month);
    }
    
    public static int DaysUntil(this DateTime startDate, DateTime endDate)
    {
        return (int)(endDate.Date - startDate.Date).TotalDays;
    }
    
    public static int GetAge(this DateTime dateOfBirth)
    {
        var today = DateTime.UtcNow.Date;
        int age = today.Year - dateOfBirth.Year;
        if (dateOfBirth > today.AddYears(-age)) age--;
        return age;
    }
    
    public static string ToRelativeTime(this DateTime dateTime, DateTime? referenceDate = null)
    {
        var reference = referenceDate ?? DateTime.UtcNow;
        var ts = reference - dateTime;
        var delta = Math.Abs(ts.TotalSeconds);

        if (delta < 60)
        {
            return ts.Seconds == 1 
                ? ts.Seconds >= 0 ? "1 second ago" : "in 1 second" 
                : ts.Seconds >= 0 ? $"{ts.Seconds} seconds ago" : $"in {Math.Abs(ts.Seconds)} seconds";
        }
        if (delta < 3600)
        {
            int minutes = (int)Math.Floor(ts.TotalMinutes);
            return minutes == 1
                ? ts.TotalMinutes >= 0 ? "1 minute ago" : "in 1 minute"
                : ts.TotalMinutes >= 0 ? $"{minutes} minutes ago" : $"in {Math.Abs(minutes)} minutes";
        }
        if (delta < 86400)
        {
            int hours = (int)Math.Floor(ts.TotalHours);
            return hours == 1
                ? ts.TotalHours >= 0 ? "1 hour ago" : "in 1 hour"
                : ts.TotalHours >= 0 ? $"{hours} hours ago" : $"in {Math.Abs(hours)} hours";
        }
        if (delta < 2592000)
        {
            int days = (int)Math.Floor(ts.TotalDays);
            return days == 1
                ? ts.TotalDays >= 0 ? "1 day ago" : "in 1 day"
                : ts.TotalDays >= 0 ? $"{days} days ago" : $"in {Math.Abs(days)} days";
        }
        if (delta < 31104000)
        {
            int months = (int)Math.Floor(ts.TotalDays / 30);
            return months == 1
                ? ts.TotalDays >= 0 ? "1 month ago" : "in 1 month"
                : ts.TotalDays >= 0 ? $"{months} months ago" : $"in {Math.Abs(months)} months";
        }
        
        int years = (int)Math.Floor(ts.TotalDays / 365);
        return years == 1
            ? ts.TotalDays >= 0 ? "1 year ago" : "in 1 year"
            : ts.TotalDays >= 0 ? $"{years} years ago" : $"in {Math.Abs(years)} years";
    }
    
    /// <summary>Seconds since the Unix epoch.</summary>
    public static long ToUnixTimestamp(this DateTime date)
    {
        var epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        return (long)(date.ToUniversalTime() - epoch).TotalSeconds;
    }
    
    /// <summary>Expects seconds since the Unix epoch.</summary>
    public static DateTime FromUnixTimestamp(this long timestamp)
    {
        var epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        return epoch.AddSeconds(timestamp);
    }
}
using PhoneNumbers;

namespace QimErp.Shared.Common.Extensions;
public static class StringHelpers
{
    private static readonly PhoneNumberUtil PhoneNumberUtil = PhoneNumberUtil.GetInstance();
   
    /// <summary>Returns E.164 digits without "+" (e.g. 233543459509), or null if invalid; region defaults to GH.</summary>
    public static string ToStandardPhoneNumber(this string? phone, string region = "GH")
    {
        if (phone.IsEmpty()) return string.Empty;
    
        try
        {
            var parsedPhone = PhoneNumberUtil.Parse(phone, region);
            if (PhoneNumberUtil.IsValidNumber(parsedPhone))
            {
                return PhoneNumberUtil.Format(parsedPhone, PhoneNumberFormat.E164).TrimStart('+');
            }
        }
        catch (NumberParseException)
        {
        }
    
        return string.Empty;
    }
   

    public static IResult ToIResult<T>(this Result<T> result)
    {
        if (!result.IsFailure) return Results.Ok(result.ToResponse());

        if (result.Code == "404")
        {
            return Results.NotFound(result.Error);
        }

        if (result.Code == "409")
        {
            return Results.Json(result.ToResponse(), statusCode: StatusCodes.Status409Conflict);
        }

        if (result.Code == "401")
        {
            return Results.Json(result.ToResponse(), statusCode: StatusCodes.Status401Unauthorized);
        }

        if (result.Code == "403")
        {
            return Results.Json(result.ToResponse(), statusCode: StatusCodes.Status403Forbidden);
        }

        return Results.BadRequest(result.Error);
    }

    public static DateOnly ToDateOnly(this DateTime dateTime)
    {
        return DateOnly.FromDateTime(dateTime);
    }
}

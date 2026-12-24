using PhoneNumbers;

namespace QimErp.Shared.Common.Validations;

public static class SharedValidationExtensions
{
    private static readonly PhoneNumberUtil PhoneNumberUtil = PhoneNumberUtil.GetInstance();
    private static readonly Regex FullNameRegex =
        new("^[a-z ,.'-]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex EmailRegex =
        new("^[\\w!#$%&'*+/=?`{|}~^-]+(?:\\.[\\w!#$%&'*+/=?`{|}~^-]+)*@(?:[a-zA-Z0-9-]+\\.)+[a-zA-Z]{2,63}\\z",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

    internal static bool IsValidEmail(string? email) =>
        !string.IsNullOrWhiteSpace(email) && EmailRegex.IsMatch(email);

    public static IRuleBuilderOptions<T, string> MustBeValidPhoneNumber<T>(this IRuleBuilder<T, string> ruleBuilder, string region = "GH")
    {
        return ruleBuilder.Must(phone =>
        {
            try
            {
                var parsedPhone = PhoneNumberUtil.Parse(phone, region);
                return PhoneNumberUtil.IsValidNumber(parsedPhone);
            }
            catch (NumberParseException)
            {
                return false;
            }
        }).WithMessage((model, phone) => $"Invalid phone number: '{phone}'.");
    }

    public static IRuleBuilderOptions<T, string> MustBeValidPhoneNumberForRegion<T>(
        this IRuleBuilder<T, string> ruleBuilder, Func<T, string?> regionSelector)
    {
        return ruleBuilder.Must((model, phone) =>
        {
            var region = regionSelector(model);
            if (string.IsNullOrWhiteSpace(region)) region = "GH";
            try
            {
                var parsedPhone = PhoneNumberUtil.Parse(phone, region);
                return PhoneNumberUtil.IsValidNumber(parsedPhone);
            }
            catch (NumberParseException)
            {
                return false;
            }
        }).WithMessage((model, phone) => $"Invalid phone number: '{phone}'.");
    }

    private static readonly Regex BareGhanaMobileMoneyPhone = new("^0[2-9][0-9]{8}$", RegexOptions.Compiled);
    private static readonly Regex IntlGhanaMobileMoneyPhone = new("^\\+?233[2-9][0-9]{8}$", RegexOptions.Compiled);

    /// <summary>Returns the bare 10-digit local form, or null unless the input is that form or +233/233; stricter than general phone validation.</summary>
    public static string? NormaliseGhanaMobileMoneyPhone(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var trimmed = new string(input.Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray());

        if (BareGhanaMobileMoneyPhone.IsMatch(trimmed)) return trimmed;
        if (IntlGhanaMobileMoneyPhone.IsMatch(trimmed))
        {
            var afterCountryCode = trimmed.StartsWith("+233") ? trimmed[4..] : trimmed[3..];
            return "0" + afterCountryCode;
        }
        return null;
    }

    public static IRuleBuilderOptions<T, string> MustBeValidGhanaMobileMoneyNumber<T>(this IRuleBuilder<T, string> ruleBuilder)
    {
        return ruleBuilder.Must(phone => NormaliseGhanaMobileMoneyPhone(phone) != null)
            .WithMessage((model, phone) => $"Invalid Ghana mobile money number: '{phone}'.");
    }

    public static IRuleBuilderOptions<T, string> MustBeValidCurrency<T>(this IRuleBuilder<T, string> ruleBuilder)
    {
        return ruleBuilder.Must(code =>
        {
            try
            {
                Currency.Get(code);
                return true;
            }
            catch (DomainException)
            {
                return false;
            }
        }).WithMessage((model, code) => $"Invalid currency code: '{code}'.");
    }

    public static IRuleBuilderOptions<T, string[]?> MustContainValidEmails<T>(this IRuleBuilder<T, string[]?> ruleBuilder)
    {
        return ruleBuilder.Must(emails => emails == null || emails.All(email => EmailRegex.IsMatch(email)))
            .WithMessage("All email addresses must be valid.");
    }

    public static IRuleBuilderOptions<T, string> MustBeValidMeasurement<T>(this IRuleBuilder<T, string> ruleBuilder)
    {
        return ruleBuilder.Must(code =>
        {
            try
            {
                Measurement.Get(code);
                return true;
            }
            catch (DomainException)
            {
                return false;
            }
        }).WithMessage((model, code) => $"Invalid measurement code: '{code}'.");
    }

    public static IRuleBuilderOptions<T, string> MustBeValidFullName<T>(this IRuleBuilder<T, string> ruleBuilder)
    {
        return ruleBuilder.Must(name => FullNameRegex.IsMatch(name))
            .WithMessage((model, name) => $"Invalid full name format: '{name}'.");
    }

    public static IRuleBuilderOptions<T, string> MustBeValidEmail<T>(this IRuleBuilder<T, string> ruleBuilder)
    {
        return ruleBuilder.Must(email => EmailRegex.IsMatch(email))
            .WithMessage((model, email) => $"Invalid email format: '{email}'.");
    }
}

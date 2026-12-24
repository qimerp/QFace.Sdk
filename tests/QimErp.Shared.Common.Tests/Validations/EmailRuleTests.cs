using FluentValidation;
using QimErp.Shared.Common.Validations;
using Xunit;

namespace QimErp.Shared.Common.Tests.Validations;

public sealed class EmailRuleTests
{
    [Theory]
    [InlineData("accounts@asokwa.edu.gh")]
    [InlineData("accounts@adomshelfprint.company")]
    [InlineData("billing@kumasi.finance")]
    [InlineData("claims@volta.international")]
    [InlineData("ama.o'brien@accra-traders.com")]
    public void Accepts_real_addresses(string email) => Assert.True(IsAccepted(email));

    [Theory]
    [InlineData("accounts")]
    [InlineData("accounts@asokwa")]
    [InlineData("accounts@asokwa.g")]
    [InlineData("accounts@asokwa.c0m")]
    [InlineData("accounts@@asokwa.com")]
    [InlineData("ac counts@asokwa.com")]
    [InlineData("accounts@asokwa.com\n")]
    [InlineData("accounts@asokwa.com\r\nBcc: other@asokwa.com")]
    public void Refuses_broken_addresses(string email) => Assert.False(IsAccepted(email));

    private static bool IsAccepted(string email)
    {
        var form = new Form(email, [email]);
        var single = new InlineValidator<Form>();
        single.RuleFor(x => x.Email).MustBeValidEmail();
        var list = new InlineValidator<Form>();
        list.RuleFor(x => x.SendTo).MustContainValidEmails();

        var accepted = single.Validate(form).IsValid;
        Assert.Equal(accepted, list.Validate(form).IsValid);
        return accepted;
    }

    private sealed record Form(string Email, string[]? SendTo);
}

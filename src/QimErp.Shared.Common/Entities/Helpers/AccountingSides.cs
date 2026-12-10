namespace QimErp.Shared.Common.Entities.Helpers;

public class AccountProperty
{
    public string? Code { get; set; }

    public string? Name { get; set; }

    public string? AccountId { get; set; }

    public static AccountProperty Create(string? accountId, string? name, string? code = "")
    {
        return new AccountProperty
        {
            AccountId = accountId,
            Name = name,
            Code = code
        };
    }

    public AccountProperty WithCode(string code)
    {
        Code = code;
        return this;
    }

    public AccountProperty WithName(string name)
    {
        Name = name;
        return this;
    }

    public AccountProperty WithAccountId(string accountId)
    {
        AccountId = accountId;
        return this;
    }
}


public class AccountingSides
{
    public string? DebitAccountId { get; set; } = string.Empty;
    public string? DebitAccount { get; set; } = string.Empty;
    public string DebitNote { get; set; } = string.Empty;
    public string? CreditAccountId { get; set; } = string.Empty;
    public string? CreditAccount { get; set; } = string.Empty;
    public string CreditNote { get; set; } = string.Empty;

    public static AccountingSides Create()
    {
        return new AccountingSides();
    }
    public AccountingSides OnDebit(string? accountId, string? account)
    {
        DebitAccountId = accountId;
        DebitAccount = account;
        return this;
    }
    public AccountingSides OnCredit(string? accountId, string? account)
    {
        CreditAccountId = accountId;
        CreditAccount = account;
        return this;
    }

    public AccountingSides WithNote(string credit, string debit)
    {
        CreditNote = credit;
        DebitNote = debit;
        return this;
    }

}
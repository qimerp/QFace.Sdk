namespace QimErp.Shared.Common.Entities.ValueObjects;

public class ChartOfAccountValueObject
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    
    // Stored as int to avoid cross-module enum dependencies
    public int AccountType { get; set; } // GlAccountType as int (0=Asset, 1=Liability, 2=Equity, 3=Revenue, 4=Expense)
    public int NormalBalance { get; set; } // NormalBalance as int (0=Debit, 1=Credit)
    
    public bool IsPostingAccount { get; set; }
    
    public bool IsContraAccount { get; set; }
    
    public string? AccountCategoryName { get; set; }
    
    public ChartOfAccountValueObject() { }
    
    public ChartOfAccountValueObject(
        Guid id,
        string code,
        string name,
        int accountType,
        int normalBalance,
        bool isPostingAccount = true,
        bool isContraAccount = false,
        string? accountCategoryName = null)
    {
        Id = id;
        Code = code;
        Name = name;
        AccountType = accountType;
        NormalBalance = normalBalance;
        IsPostingAccount = isPostingAccount;
        IsContraAccount = isContraAccount;
        AccountCategoryName = accountCategoryName;
    }
}

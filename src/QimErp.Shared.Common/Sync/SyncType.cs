namespace QimErp.Shared.Common.Sync;

public enum SyncType
{
    Employee,
    AdminData,
    TenantConfig,
    /// <summary>GL Core → modules with local COA/cost-center/fiscal read models.</summary>
    GlReference,
    /// <summary>CoreHR assignment changes → Payroll (extensible).</summary>
    AssignmentChanged,
    /// <summary>GL journal posted → Budget Planning actuals sync.</summary>
    JournalEntryPosted,
    /// <summary>IAM master tenant reference data → module local copies (currency, FX, calendar, holidays).</summary>
    TenantReference,
    /// <summary>AR/POS invoice shipped → Inventory stock deduction.</summary>
    StockIssue,
    /// <summary>AR customer create/update/delete → Inventory local customer cache.</summary>
    Customer,
    /// <summary>AP vendor create/update/delete → Inventory local vendor cache.</summary>
    Vendor,
    /// <summary>Person erasure fan-out → module PseudonymisePerson activities (DATA-23).</summary>
    PersonErasure,
    /// <summary>Platform company profile → Accounting document header copy.</summary>
    CompanyProfile,
    /// <summary>Inventory stock movement → Core GL valuation journal.</summary>
    InventoryValuationGl,
    /// <summary>POS shift close / office refund → Core GL revenue, tax and tender journal.</summary>
    PosSalesGl,
    /// <summary>Inventory vendor return → Finance AP purchase-order returns and draft debit memo.</summary>
    InventoryVendorReturn,
    /// <summary>Inventory landed cost → Core GL landed cost journal.</summary>
    InventoryLandedCostGl,
    /// <summary>Inventory product create/change/delete → Finance AP product snapshot.</summary>
    ProductCatalog,
}

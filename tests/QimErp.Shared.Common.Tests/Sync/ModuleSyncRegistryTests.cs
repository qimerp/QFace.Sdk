using FluentAssertions;
using QimErp.Shared.Common.Activities.Inventory;
using QimErp.Shared.Common.Activities.Procurement;
using QimErp.Shared.Common.Sync;
using QimErp.Shared.Common.TenantSetup;
using Xunit;

namespace QimErp.Shared.Common.Tests.Sync;

public class ModuleSyncRegistryTests
{
    [Fact]
    public void FilterByInstalled_Employee_OnlyPayrollWhenPayrollSelected()
    {
        var modules = new List<string> { ModuleKeys.CoreHR, ModuleKeys.Payroll };

        var subscribers = ModuleSyncRegistry.FilterByInstalled(SyncType.Employee, modules);

        subscribers.Should().Contain(s => s.ModuleKey == ModuleKeys.Payroll);
        subscribers.Should().Contain(s => s.ModuleKey == ModuleKeys.Leave);
        subscribers.Should().NotContain(s => s.ModuleKey == ModuleKeys.Recruitment);
        subscribers.Should().Contain(s => s.ActivitySuffix == "IAM");
        subscribers.Should().Contain(s => s.ActivitySuffix == "TenantBilling");
        subscribers.Should().Contain(s => s.ActivitySuffix == "TenantBilling");
    }

    [Fact]
    public void FilterByInstalled_Employee_IncludesFinanceWhenCoreAccountingSelected()
    {
        var withAccounting = ModuleSyncRegistry.FilterByInstalled(
            SyncType.Employee,
            [ModuleKeys.CoreAccounting]);
        withAccounting.Should().ContainSingle(s =>
            s.ModuleKey == ModuleKeys.CoreAccounting
            && s.TaskQueue == "qimerp-finance-cash-management-employee-sync"
            && s.ActivitySuffix == "CashManagement");

        var withCash = ModuleSyncRegistry.FilterByInstalled(
            SyncType.Employee,
            [ModuleKeys.CoreAccounting, ModuleKeys.CashManagement]);
        withCash.Should().ContainSingle(s => s.TaskQueue == "qimerp-finance-cash-management-employee-sync");
        withCash.Should().NotContain(s => s.ModuleKey == ModuleKeys.CashManagement);

        var withoutAccounting = ModuleSyncRegistry.FilterByInstalled(
            SyncType.Employee,
            [ModuleKeys.CoreHR, ModuleKeys.Payroll]);
        withoutAccounting.Should().NotContain(s => s.TaskQueue == "qimerp-finance-cash-management-employee-sync");
    }

    [Fact]
    public void ResolveEmployeeBackfillStep_FinanceStepBelongsToCoreAccounting()
    {
        ModuleSyncRegistry.ResolveEmployeeBackfillStep("core-accounting")
            .Should().Be("EnsureEmployeeInCashManagement");
        ModuleSyncRegistry.ResolveEmployeeBackfillStep("cash-management").Should().BeNull();

        var subscription = ModuleSyncRegistry.TryResolveEmployeeBackfillStep("EnsureEmployeeInCashManagement");
        subscription.Should().NotBeNull();
        subscription!.ModuleKey.Should().Be(ModuleKeys.CoreAccounting);
        subscription.TaskQueue.Should().Be("qimerp-finance-cash-management-employee-sync");
        ModuleSyncRegistry.ResolveSetupStepQueue("EnsureEmployeeInCashManagement")
            .Should().Be("qimerp-finance-cash-management-employee-sync");
    }

    [Fact]
    public void ResolveEmployeeBackfillStep_InventoryRoutesToOperationsEmployeeSync()
    {
        ModuleSyncRegistry.ResolveEmployeeBackfillStep("inventory").Should().Be("EnsureEmployeeInInventory");

        var subscription = ModuleSyncRegistry.TryResolveEmployeeBackfillStep("EnsureEmployeeInInventory");
        subscription.Should().NotBeNull();
        subscription!.ModuleKey.Should().Be(ModuleKeys.Inventory);
        subscription.TaskQueue.Should().Be("qimerp-operations-project-employee-sync");
        ModuleSyncRegistry.ResolveSetupStepQueue("EnsureEmployeeInInventory")
            .Should().Be("qimerp-operations-project-employee-sync");

        ModuleSyncRegistry.FilterByInstalled(SyncType.Employee, [ModuleKeys.CoreHR])
            .Should().NotContain(s => s.ModuleKey == ModuleKeys.Inventory);
    }

    [Fact]
    public void ResolveEmployeeBackfillStep_WorkflowRoutesToWorkflowActorSync()
    {
        ModuleSyncRegistry.ResolveEmployeeBackfillStep("workflows").Should().Be("EnsureEmployeeInWorkflow");

        var subscription = ModuleSyncRegistry.TryResolveEmployeeBackfillStep("EnsureEmployeeInWorkflow");
        subscription.Should().NotBeNull();
        subscription!.ModuleKey.Should().Be(ModuleKeys.Workflow);
        subscription.TaskQueue.Should().Be("qimerp-platform-workflow-actor-sync");
        ModuleSyncRegistry.ResolveSetupStepQueue("EnsureEmployeeInWorkflow")
            .Should().Be("qimerp-platform-workflow-actor-sync");
    }

    [Fact]
    public void FilterByInstalled_GlReference_RequiresModuleInstall()
    {
        var modules = new List<string> { ModuleKeys.CoreAccounting, ModuleKeys.Project };

        var subscribers = ModuleSyncRegistry.FilterByInstalled(SyncType.GlReference, modules);

        subscribers.Should().ContainSingle(s => s.ModuleKey == ModuleKeys.Project);
        subscribers.Should().NotContain(s => s.ModuleKey == ModuleKeys.BudgetPlanning);
    }

    [Fact]
    public void FilterByInstalled_StockIssue_InventoryOnlyWhenSelected()
    {
        var withInventory = ModuleSyncRegistry.FilterByInstalled(
            SyncType.StockIssue,
            [ModuleKeys.AccountsReceivable, ModuleKeys.Inventory]);
        withInventory.Should().ContainSingle(s => s.ModuleKey == ModuleKeys.Inventory);
        withInventory[0].TaskQueue.Should().Be("qimerp-inventory-stock-issue-sync");
        withInventory[0].ActivitySuffix.Should().Be("Inventory");

        var withoutInventory = ModuleSyncRegistry.FilterByInstalled(
            SyncType.StockIssue,
            [ModuleKeys.AccountsReceivable, ModuleKeys.CoreAccounting]);
        withoutInventory.Should().BeEmpty();
    }

    [Fact]
    public void FilterByInstalled_Customer_InventoryOnlyWhenSelected()
    {
        var withInventory = ModuleSyncRegistry.FilterByInstalled(
            SyncType.Customer,
            [ModuleKeys.AccountsReceivable, ModuleKeys.Inventory]);
        withInventory.Should().ContainSingle(s => s.ModuleKey == ModuleKeys.Inventory);
        withInventory[0].TaskQueue.Should().Be("qimerp-inventory-customer-sync");
        withInventory[0].ActivitySuffix.Should().Be("Inventory");

        var withoutInventory = ModuleSyncRegistry.FilterByInstalled(
            SyncType.Customer,
            [ModuleKeys.AccountsReceivable, ModuleKeys.CoreAccounting]);
        withoutInventory.Should().BeEmpty();
    }

    [Fact]
    public void FilterByInstalled_Customer_ProjectRoutesToOperationsCustomerSync()
    {
        var withProject = ModuleSyncRegistry.FilterByInstalled(
            SyncType.Customer,
            [ModuleKeys.AccountsReceivable, ModuleKeys.Project]);
        withProject.Should().ContainSingle(s => s.ModuleKey == ModuleKeys.Project);
        withProject[0].TaskQueue.Should().Be("qimerp-inventory-customer-sync");
        withProject[0].ActivitySuffix.Should().Be("Project");

        var withBoth = ModuleSyncRegistry.FilterByInstalled(
            SyncType.Customer,
            [ModuleKeys.Inventory, ModuleKeys.Project]);
        withBoth.Select(s => s.ActivitySuffix).Should().BeEquivalentTo(["Inventory", "Project"]);
    }

    [Fact]
    public void FilterByInstalled_Vendor_InventoryOnlyWhenSelected()
    {
        var withInventory = ModuleSyncRegistry.FilterByInstalled(
            SyncType.Vendor,
            [ModuleKeys.AccountsPayable, ModuleKeys.Inventory]);
        withInventory.Should().ContainSingle(s => s.ModuleKey == ModuleKeys.Inventory);
        withInventory[0].TaskQueue.Should().Be("qimerp-inventory-vendor-sync");
        withInventory[0].ActivitySuffix.Should().Be("Inventory");

        var withoutInventory = ModuleSyncRegistry.FilterByInstalled(
            SyncType.Vendor,
            [ModuleKeys.AccountsPayable, ModuleKeys.CoreAccounting]);
        withoutInventory.Should().BeEmpty();
    }

    [Fact]
    public void FilterByInstalled_AssignmentChanged_PayrollOnlyWhenSelected()
    {
        var withPayroll = ModuleSyncRegistry.FilterByInstalled(
            SyncType.AssignmentChanged,
            [ModuleKeys.CoreHR, ModuleKeys.Payroll]);
        withPayroll.Should().ContainSingle(s => s.ModuleKey == ModuleKeys.Payroll);

        var withoutPayroll = ModuleSyncRegistry.FilterByInstalled(
            SyncType.AssignmentChanged,
            [ModuleKeys.CoreHR, ModuleKeys.Leave]);
        withoutPayroll.Should().BeEmpty();
    }

    [Fact]
    public void FilterByInstalled_PersonErasure_includes_all_external_employee_mirror_modules_and_CoreHr()
    {
        var runtime = ModuleSyncRegistry.GetRuntimeSubscribers(SyncType.PersonErasure);
        runtime.Should().HaveCount(13);
        runtime.Should().Contain(s => s.ModuleKey == ModuleKeys.CoreHR);
        runtime.Should().Contain(s => s.ModuleKey == ModuleKeys.CoreAccounting);
        runtime.Should().NotContain(s => s.ModuleKey == ModuleKeys.CashManagement);
        runtime.Should().Contain(s => s.ModuleKey == ModuleKeys.Workflow);
        runtime.Should().Contain(s => s.ModuleKey == ModuleKeys.Leave);
        runtime.Should().Contain(s => s.ModuleKey == ModuleKeys.Payroll);
        runtime.Should().Contain(s => s.ModuleKey == ModuleKeys.Learning);
        runtime.Should().Contain(s => s.ModuleKey == ModuleKeys.Performance);
        runtime.Should().Contain(s => s.ModuleKey == ModuleKeys.Project);
        runtime.Should().Contain(s => s.ModuleKey == ModuleKeys.Inventory);
        runtime.Should().Contain(s => s.ModuleKey == ModuleKeys.Procurement);
        runtime.Should().Contain(s => s.ModuleKey == ModuleKeys.Fleet);
        runtime.Should().Contain(s => s.ActivitySuffix == "IAM" && !s.RequiresModuleSelection);
        runtime.Should().Contain(s => s.ActivitySuffix == "TenantBilling" && !s.RequiresModuleSelection);

        var subscribers = ModuleSyncRegistry.FilterByInstalled(
            SyncType.PersonErasure,
            [
                ModuleKeys.CoreHR,
                ModuleKeys.CoreAccounting,
                ModuleKeys.Workflow,
                ModuleKeys.Leave,
                ModuleKeys.Payroll,
                ModuleKeys.Learning,
                ModuleKeys.Performance,
                ModuleKeys.Project,
                ModuleKeys.Inventory,
                ModuleKeys.Procurement,
                ModuleKeys.Fleet,
            ]);
        subscribers.Should().HaveCount(13);
        subscribers.Should().Contain(s =>
            s.ModuleKey == ModuleKeys.CoreHR
            && s.TaskQueue == ModuleSyncWorkflowQueues.PersonErasureParent
            && s.ActivitySuffix == "CoreHR");
        subscribers.Should().Contain(s =>
            s.ModuleKey == ModuleKeys.CoreAccounting
            && s.TaskQueue == "qimerp-finance-cash-management-employee-sync"
            && s.ActivitySuffix == "CashManagement");
        subscribers.Should().Contain(s =>
            s.ModuleKey == ModuleKeys.Workflow
            && s.TaskQueue == "qimerp-platform-workflow-actor-sync"
            && s.ActivitySuffix == "Workflow");
        subscribers.Should().Contain(s =>
            s.ModuleKey == ModuleKeys.Leave
            && s.TaskQueue == "qimerp-leave-employee-sync"
            && s.ActivitySuffix == "Leave");
        subscribers.Should().Contain(s =>
            s.ModuleKey == ModuleKeys.Payroll
            && s.TaskQueue == "qimerp-payroll-employee-sync"
            && s.ActivitySuffix == "Payroll");
        subscribers.Should().Contain(s =>
            s.ModuleKey == ModuleKeys.Learning
            && s.TaskQueue == "qimerp-learning-employee-sync"
            && s.ActivitySuffix == "Learning");
        subscribers.Should().Contain(s =>
            s.ModuleKey == ModuleKeys.Performance
            && s.TaskQueue == "qimerp-performance-employee-sync"
            && s.ActivitySuffix == "Performance");
        subscribers.Should().Contain(s =>
            s.ModuleKey == ModuleKeys.Project
            && s.TaskQueue == "qimerp-operations-project-employee-sync"
            && s.ActivitySuffix == "Project");
        subscribers.Should().Contain(s =>
            s.ModuleKey == ModuleKeys.Inventory
            && s.TaskQueue == "qimerp-operations-project-employee-sync"
            && s.ActivitySuffix == "Inventory");
        subscribers.Should().Contain(s =>
            s.ActivitySuffix == "IAM"
            && s.TaskQueue == "qimerp-platform-employee-sync"
            && !s.RequiresModuleSelection);
        subscribers.Should().Contain(s =>
            s.ActivitySuffix == "TenantBilling"
            && s.TaskQueue == "qimerp-platform-tenantbilling-employee-sync"
            && !s.RequiresModuleSelection);

        var minimal = ModuleSyncRegistry.FilterByInstalled(SyncType.PersonErasure, [ModuleKeys.CoreHR]);
        minimal.Select(s => s.ActivitySuffix).Should().Contain(["CoreHR", "IAM", "TenantBilling"]);
        minimal.Should().NotContain(s => s.ModuleKey == ModuleKeys.Learning);
        minimal.Should().NotContain(s => s.ModuleKey == ModuleKeys.Performance);
        minimal.Should().NotContain(s => s.ModuleKey == ModuleKeys.Project);
        minimal.Should().NotContain(s => s.ModuleKey == ModuleKeys.Inventory);
    }

    [Fact]
    public void TryResolveItemKey_MapsModuleKeysToCatalogSlugs()
    {
        ModuleSyncRegistry.TryResolveItemKey(ModuleKeys.Payroll).Should().Be("payroll");
        ModuleSyncRegistry.TryResolveItemKey(ModuleKeys.BudgetPlanning).Should().Be("budget-planning");
    }

    [Fact]
    public void ResolveAdminDataBackfillStep_ReturnsStepForPayroll()
    {
        ModuleSyncRegistry.ResolveAdminDataBackfillStep("payroll")
            .Should().Be("EnsureAdminDataInPayroll");
    }

    [Fact]
    public void TryResolveAdminBackfillStep_Benefit_ResolvesToBenefitAdminSync()
    {
        var subscription = ModuleSyncRegistry.TryResolveAdminBackfillStep("EnsureAdminDataInBenefit");

        subscription.Should().NotBeNull();
        subscription!.ModuleKey.Should().Be(ModuleKeys.Benefits);
        subscription.ActivitySuffix.Should().Be("Benefit");
    }

    [Fact]
    public void ResolveSetupStepQueue_SyncSubscriptionModules_RoutesToTenantBillingSetup()
    {
        ModuleSyncRegistry.ResolveSetupStepQueue("SyncSubscriptionModules")
            .Should().Be("qimerp-platform-tenant-setup");
    }

    [Fact]
    public void IsPlugin_AllNineCatalogPlugins_ReturnTrue()
    {
        foreach (var key in PluginKeys.All)
        {
            ModuleSyncRegistry.IsPlugin(key).Should().BeTrue($"expected plugin for {key}");
        }
    }

    [Fact]
    public void ResolveDisableStep_Workflows_ReturnsDisableWorkflowModule()
    {
        ModuleSyncRegistry.ResolveDisableStep("workflows")
            .Should().Be("DisableWorkflowModule");
        ModuleSyncRegistry.ResolveSetupStepQueue("DisableWorkflowModule")
            .Should().Be("qimerp-workflow-tenant-setup");
    }

    [Fact]
    public void ResolveDisableStep_ConferenceNotify_ReturnsDisableActivity()
    {
        ModuleSyncRegistry.ResolveDisableStep(PluginKeys.ConferenceNotify)
            .Should().Be("DisablePluginConferenceNotify");
    }

    [Fact]
    public void ResolveSetupStepQueue_EnablePluginWebhookNotify_RoutesToWorkflowSetup()
    {
        ModuleSyncRegistry.ResolveSetupStepQueue("EnablePluginWebhookNotify")
            .Should().Be("qimerp-workflow-tenant-setup");
    }

    [Fact]
    public void ResolveDisableStep_ChatNotify_ReturnsDisableActivity()
    {
        ModuleSyncRegistry.ResolveDisableStep(PluginKeys.ChatNotify)
            .Should().Be("DisablePluginChatNotify");
    }

    [Fact]
    public void ResolveDisableStep_WebhookNotify_ReturnsDisableActivity()
    {
        ModuleSyncRegistry.ResolveDisableStep(PluginKeys.WebhookNotify)
            .Should().Be("DisablePluginWebhookNotify");
    }

    [Fact]
    public void ResolveSetupStepQueue_EnablePluginChatNotify_RoutesToWorkflowSetup()
    {
        ModuleSyncRegistry.ResolveSetupStepQueue("EnablePluginChatNotify")
            .Should().Be("qimerp-workflow-tenant-setup");
    }

    [Fact]
    public void ResolveDisableStep_SsnitFiling_ReturnsDisableActivity()
    {
        ModuleSyncRegistry.ResolveDisableStep(PluginKeys.SsnitFiling)
            .Should().Be("DisablePluginSsnitFiling");
    }

    [Fact]
    public void ResolveSetupStepQueue_EnablePluginEsign_RoutesToCoreHrSetup()
    {
        ModuleSyncRegistry.ResolveSetupStepQueue("EnablePluginEsign")
            .Should().Be("qimerp-corehr-employee-tenant-setup");
    }

    [Fact]
    public void TryResolveItemKey_Attendance_ReturnsCatalogSlug()
    {
        ModuleSyncRegistry.TryResolveItemKey(ModuleKeys.Attendance).Should().Be("attendance");
    }

    [Fact]
    public void Attendance_InstallRunsSetupStubOnCoreHrQueue_WithoutPrerequisites()
    {
        ModuleSyncRegistry.ResolveSetupSteps("attendance").Should().Equal("SetupAttendanceTenant");
        ModuleSyncRegistry.ResolveSetupStepQueue("SetupAttendanceTenant").Should().Be("qimerp-corehr-employee-tenant-setup");
        ModuleSyncRegistry.ResolvePrerequisites("attendance").Should().BeEmpty();
    }

    [Fact]
    public void BiometricSyncPlugin_RequiresAttendanceModule()
    {
        ModuleSyncRegistry.GetAllModules()
            .Single(d => d.ItemKey == PluginKeys.BiometricSync)
            .RequiresItemKey.Should().Be(ModuleSyncRegistry.TryResolveItemKey(ModuleKeys.Attendance));
    }

    [Fact]
    public void Reporting_IsCatalogued_But_Is_Not_A_Runtime_Subscriber()
    {
        ModuleSyncRegistry.TryResolveItemKey(ModuleKeys.Reporting).Should().Be("reporting");
        ModuleSyncRegistry.ResolveSetupSteps("reporting").Should().BeEmpty();
        ModuleSyncRegistry.ResolveEmployeeBackfillStep("reporting").Should().BeNull();
        ModuleSyncRegistry.ResolveAdminDataBackfillStep("reporting").Should().BeNull();

        ModuleSyncRegistry.GetRuntimeSubscribers(SyncType.Employee)
            .Should().NotContain(s => s.ModuleKey == ModuleKeys.Reporting);
        ModuleSyncRegistry.GetRuntimeSubscribers(SyncType.AdminData)
            .Should().NotContain(s => s.ModuleKey == ModuleKeys.Reporting);
    }
    [Fact]
    public void FilterByInstalled_InventoryValuationGl_OnlyWhenCoreAccountingSelected()
    {
        var withAccounting = ModuleSyncRegistry.FilterByInstalled(
            SyncType.InventoryValuationGl,
            [ModuleKeys.Inventory, ModuleKeys.CoreAccounting]);
        withAccounting.Should().ContainSingle(s =>
            s.TaskQueue == ModuleSyncWorkflowQueues.InventoryValuationGlParent && s.ActivitySuffix == "Gl");

        ModuleSyncRegistry.FilterByInstalled(SyncType.InventoryValuationGl, [ModuleKeys.Inventory, ModuleKeys.POS])
            .Should().BeEmpty();
    }

    [Fact]
    public void FilterByInstalled_PosSalesGl_RoutesToFinanceActivityQueue()
    {
        var withAccounting = ModuleSyncRegistry.FilterByInstalled(
            SyncType.PosSalesGl,
            [ModuleKeys.Inventory, ModuleKeys.POS, ModuleKeys.CoreAccounting]);
        withAccounting.Should().ContainSingle();
        withAccounting[0].TaskQueue.Should().Be(PosSalesGlPosting.ActivityTaskQueue);
        $"PostPosSales:{withAccounting[0].ActivitySuffix}".Should().Be(PosSalesGlPosting.ActivityName);

        ModuleSyncRegistry.FilterByInstalled(SyncType.PosSalesGl, [ModuleKeys.Inventory, ModuleKeys.POS])
            .Should().BeEmpty();
    }

    [Fact]
    public void Procurement_RegistersPrerequisitesAndFinanceSyncRoutes()
    {
        ModuleSyncRegistry.TryResolveItemKey(ModuleKeys.Procurement).Should().Be("procurement");
        ModuleSyncRegistry.ResolveSetupSteps("procurement").Should().Equal("SetupOperationsProcurementTenant");
        ModuleSyncRegistry.ResolveSetupStepQueue("SetupOperationsProcurementTenant")
            .Should().Be("qimerp-operations-procurement-tenant-setup");
        ModuleSyncRegistry.ResolvePrerequisites("procurement")
            .Select(p => p.ItemKey)
            .Should().BeEquivalentTo(["core-accounting", "accounts-payable"]);

        var poSubs = ModuleSyncRegistry.FilterByInstalled(
            SyncType.PurchaseOrderCommitted,
            [ModuleKeys.Procurement, ModuleKeys.AccountsPayable]);
        poSubs.Should().ContainSingle(s =>
            s.TaskQueue == PurchaseOrderCommittedSync.ActivityTaskQueue
            && s.ActivitySuffix == "Finance");

        ModuleSyncRegistry.FilterByInstalled(SyncType.PurchaseOrderCommitted, [ModuleKeys.Inventory])
            .Should().BeEmpty();

        var vendorSubs = ModuleSyncRegistry.FilterByInstalled(
            SyncType.Vendor,
            [ModuleKeys.AccountsPayable, ModuleKeys.Procurement]);
        vendorSubs.Should().ContainSingle(s =>
            s.ModuleKey == ModuleKeys.Procurement
            && s.TaskQueue == "qimerp-inventory-vendor-sync");
    }

    [Fact]
    public void Fleet_InstallsAloneInAnyCountry()
    {
        ModuleSyncRegistry.TryResolveItemKey(ModuleKeys.Fleet).Should().Be("fleet");
        ModuleSyncRegistry.GetRequiredModule("fleet").RequiresItemKey.Should().BeNull();
        ModuleSyncRegistry.ResolvePrerequisites("fleet").Should().BeEmpty();
        ModuleSyncRegistry.IsCountrySupported("fleet", "KE").Should().BeTrue();

        ModuleSyncRegistry.ResolveSetupSteps("fleet").Should().Equal("SetupOperationsFleetTenant");
        ModuleSyncRegistry.ResolveSetupStepQueue("SetupOperationsFleetTenant")
            .Should().Be("qimerp-operations-fleet-tenant-setup");
        ModuleSyncRegistry.ResolveSetupStepQueue("EnsureEmployeeInFleet")
            .Should().Be("qimerp-operations-project-employee-sync");
        ModuleSyncRegistry.TryResolveEmployeeBackfillStep(
                ModuleSyncRegistry.ResolveEmployeeBackfillStep("fleet")!)!
            .ModuleKey.Should().Be(ModuleKeys.Fleet);
        ModuleSyncRegistry.TryResolveAdminBackfillStep(
                ModuleSyncRegistry.ResolveAdminDataBackfillStep("fleet")!)!
            .ModuleKey.Should().Be(ModuleKeys.Fleet);
    }

    [Fact]
    public void Fleet_SubscribesOnlyToEmployeeAdminVendorAndErasureSyncs()
    {
        var fleet = Enum.GetValues<SyncType>()
            .SelectMany(type => ModuleSyncRegistry.FilterByInstalled(type, [ModuleKeys.Fleet]))
            .Where(s => s.ModuleKey == ModuleKeys.Fleet);

        fleet.Should().BeEquivalentTo(new SyncSubscription[]
        {
            new(SyncType.Employee, ModuleKeys.Fleet, "qimerp-operations-project-employee-sync", "Fleet"),
            new(SyncType.AdminData, ModuleKeys.Fleet, "qimerp-operations-project-employee-sync", "Fleet"),
            new(SyncType.Vendor, ModuleKeys.Fleet, "qimerp-inventory-vendor-sync", "Fleet"),
            new(SyncType.PersonErasure, ModuleKeys.Fleet, "qimerp-operations-project-employee-sync", "Fleet"),
        });

        Enum.GetValues<SyncType>()
            .SelectMany(type => ModuleSyncRegistry.FilterByInstalled(type, [ModuleKeys.Inventory]))
            .Should().NotContain(s => s.ModuleKey == ModuleKeys.Fleet);
    }
}

using QimErp.Shared.Common.TenantSetup;

namespace QimErp.Shared.Common.Services.Notifications.Unified;

public static partial class NotificationEventCatalog
{
    // A method, not a static field: field initializer order across partial files is undefined.
    private static NotificationEventDefinition[] FleetDefinitions() =>
    [
        new("operations.fleet.vehicle_blocked", "operations", "Fleet", "Vehicle blocked",
            "A vehicle was blocked from use.",
            NotificationEventTier.CompanyConfigurable, InAppOnly, NotificationDeliveryMode.Instant, true, false,
            RequiredModuleKey: ModuleKeys.Fleet),
        new("operations.fleet.driver_changed", "operations", "Fleet", "Driver changed",
            "The driver assigned to a vehicle changed.",
            NotificationEventTier.CompanyConfigurable, InAppAndEmail, NotificationDeliveryMode.Instant, true, false,
            RequiredModuleKey: ModuleKeys.Fleet),
        new("operations.fleet.document_expiring", "operations", "Fleet", "Document or licence expiring",
            "A vehicle document or driving licence is close to its expiry date.",
            NotificationEventTier.CompanyConfigurable, InAppAndEmail, NotificationDeliveryMode.Instant, true, true,
            RequiredModuleKey: ModuleKeys.Fleet),
        new("operations.fleet.incident_reported", "operations", "Fleet", "Incident reported",
            "A vehicle incident was reported.",
            NotificationEventTier.CompanyConfigurable, InAppAndEmail, NotificationDeliveryMode.Instant, true, false,
            RequiredModuleKey: ModuleKeys.Fleet),
        new("operations.fleet.disposal_requested", "operations", "Fleet", "Disposal requested",
            "A vehicle was sent to Finance for disposal.",
            NotificationEventTier.CompanyConfigurable, InAppAndEmail, NotificationDeliveryMode.Instant, true, true,
            RequiredModuleKey: ModuleKeys.Fleet)
    ];
}

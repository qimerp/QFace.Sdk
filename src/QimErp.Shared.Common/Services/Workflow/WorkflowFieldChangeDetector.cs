using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace QimErp.Shared.Common.Services.Workflow;

public static class WorkflowFieldChangeDetector
{
    private static readonly HashSet<string> ExcludedProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        "WorkflowStatus",
        "CurrentWorkflowHistoryId",
        "CurrentWorkflowInstanceId",
        "WorkflowCode",
        "WorkflowComments",
        "WorkflowInitiatedAt",
        "WorkflowInitiatedByEmail",
        "WorkflowInitiatedByEmployeeId",
        "WorkflowInitiatedByName",
        "WorkflowCompletedAt",
        "WorkflowCompletedByEmail",
        "WorkflowCompletedByEmployeeId",
        "WorkflowCompletedByName",
        "WorkflowRejectionReason",
        "WorkflowAutoApproved",
        "TenantId",
        "ReferenceNumber",
        "Created",
        "LastModified",
        "CreatedByUserId",
        "CreatedByEmail",
        "CreatedByName",
        "LastModifiedByUserId",
        "LastModifiedByEmail",
        "LastModifiedByName",
        "PreviousDataStatus",
        "DataStatus",
    };

    private static readonly HashSet<string> SaveStamps = new(StringComparer.OrdinalIgnoreCase)
    {
        "LastModified",
        "LastModifiedByUserId",
        "LastModifiedByEmail",
        "LastModifiedByName",
        "Version",
    };

    private static readonly HashSet<string> BaseProperties =
        typeof(WorkflowEnabledEntity).GetProperties().Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>False for bookkeeping fields, which are never reported as changed, so a route watching one would never match.</summary>
    public static bool CanWatch(string field) => !ExcludedProperties.Contains(field) && !BaseProperties.Contains(field);

    /// <summary>Scans everything tracked: read it once per save, not once per document.</summary>
    public static List<EntityEntry> RemovedOwnedValues(DbContext context) =>
        context.ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Deleted && e.Metadata.IsOwned())
            .ToList();

    /// <summary>True when a save touches only <see cref="SystemMaintainedAttribute"/> fields. Any other change, approval status included, makes it false.</summary>
    public static bool ChangesOnlySystemMaintained(EntityEntry entry, List<EntityEntry> removedValues)
    {
        var changed = ModifiedProperties(entry)
            .Select(p => p.Metadata.Name)
            .Where(name => !SaveStamps.Contains(name))
            .Concat(ChangedOwnedValues(entry, removedValues))
            .ToList();

        return changed.Count > 0
               && changed.All(name => entry.Metadata.ClrType.GetProperty(name)?.IsDefined(typeof(SystemMaintainedAttribute), true) == true);
    }

    /// <summary>Names the top-level fields that changed. Calculated fields are not stored, so they are named whenever anything else changed.</summary>
    public static HashSet<string> DetectChangedFields(EntityEntry entry, List<EntityEntry> removedValues)
    {
        var changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        changed.UnionWith(ChangedProperties(entry, isDocument: true));
        changed.UnionWith(ChangedOwnedValues(entry, removedValues));
        if (changed.Count > 0)
            changed.UnionWith(CalculatedFields(entry));

        return changed;
    }

    private static bool HasChanges(EntityEntry owned, List<EntityEntry> removedValues)
    {
        if (owned.State == EntityState.Added && FindReplaced(owned, removedValues) is { } replaced)
            return !HasSameValues(owned, replaced) || ChangedOwnedValues(owned, removedValues).Any();

        return ChangedProperties(owned, isDocument: false).Any() || ChangedOwnedValues(owned, removedValues).Any();
    }

    private static IEnumerable<string> ChangedProperties(EntityEntry entry, bool isDocument) =>
        entry.Properties
            .Where(p => !p.Metadata.IsPrimaryKey()
                        && !(isDocument ? ExcludedProperties.Contains(p.Metadata.Name) : IsLinkToOwner(p)))
            .Where(p => entry.State switch
            {
                EntityState.Added => p.CurrentValue is not null,
                EntityState.Deleted => true,
                _ => IsDifferent(p)
            })
            .Select(p => p.Metadata.Name);

    private static IEnumerable<PropertyEntry> ModifiedProperties(EntityEntry entry) => entry.Properties.Where(IsDifferent);

    private static bool IsDifferent(PropertyEntry property) =>
        property.IsModified && !property.Metadata.GetValueComparer().Equals(property.OriginalValue, property.CurrentValue);

    private static IEnumerable<string> ChangedOwnedValues(EntityEntry entry, List<EntityEntry> removedValues)
    {
        foreach (var reference in entry.References.Where(r => r.Metadata.TargetEntityType.IsOwned()))
        {
            if (reference.TargetEntry is { } value ? HasChanges(value, removedValues) : IsRemovedFrom(entry, reference.Metadata, removedValues))
                yield return reference.Metadata.Name;
        }

        foreach (var collection in entry.Collections.Where(c => c.Metadata.TargetEntityType.IsOwned()))
        {
            if (IsRemovedFrom(entry, collection.Metadata, removedValues)
                || (collection.CurrentValue?.Cast<object>().Any(item => HasChanges(entry.Context.Entry(item), removedValues)) ?? false))
                yield return collection.Metadata.Name;
        }
    }

    private static bool IsLinkToOwner(PropertyEntry property) =>
        property.EntityEntry.Metadata.FindOwnership()!.Properties.Contains(property.Metadata);

    private static bool IsRemovedFrom(EntityEntry owner, INavigationBase navigation, List<EntityEntry> removedValues) =>
        removedValues.Any(removed =>
            removed.Metadata.FindOwnership() is { } ownership
            && ownership.PrincipalToDependent == navigation
            && ownership.Properties.Zip(ownership.PrincipalKey.Properties)
                .All(key => Equals(removed.Property(key.First.Name).OriginalValue, owner.Property(key.Second.Name).CurrentValue)));

    private static EntityEntry? FindReplaced(EntityEntry added, List<EntityEntry> removedValues) =>
        added.Metadata.FindPrimaryKey() is not { } key
            ? null
            : removedValues.FirstOrDefault(removed =>
                removed.Metadata == added.Metadata
                && key.Properties.All(p => Equals(removed.Property(p.Name).OriginalValue, added.Property(p.Name).CurrentValue)));

    private static bool HasSameValues(EntityEntry added, EntityEntry replaced) =>
        added.Properties
            .Where(p => !p.Metadata.IsPrimaryKey() && !IsLinkToOwner(p))
            .All(p => p.Metadata.GetValueComparer().Equals(replaced.Property(p.Metadata.Name).OriginalValue, p.CurrentValue));

    private static IEnumerable<string> CalculatedFields(EntityEntry entry) =>
        entry.Metadata.ClrType.GetProperties()
            .Select(p => p.Name)
            .Where(name => !BaseProperties.Contains(name)
                           && entry.Metadata.FindProperty(name) is null
                           && entry.Metadata.FindNavigation(name) is null
                           && entry.Metadata.FindSkipNavigation(name) is null
                           && entry.Metadata.FindComplexProperty(name) is null);
}

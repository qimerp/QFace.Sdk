using QimErp.Shared.Common.Database.Configurations;

namespace QimErp.Shared.Common.Workflow.Configurations;

public class EntityWorkflowStepConfiguration : AuditableEntityConfiguration<EntityWorkflowStep>
{
    public override void Configure(EntityTypeBuilder<EntityWorkflowStep> builder)
    {
        base.Configure(builder);
        builder.ToTable("EntityWorkflowSteps");

        builder.Property(e => e.WorkflowCode)
            .IsRequired();

        builder.Property(e => e.EntityType)
            .IsRequired();

        builder.Property(e => e.Category)
            .IsRequired();

        builder.Property(e => e.IsActive)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(e => e.DefinitionVersion)
            .IsRequired()
            .HasDefaultValue(1);

        builder.OwnsOne(e => e.WorkflowDefinition, wd =>
        {
            wd.ToJson("WorkflowDefinition");

            wd.OwnsMany(w => w.Steps, step =>
            {
                step.OwnsMany(s => s.RequiredApprovers, approver =>
                {
                });
                step.OwnsMany(s => s.Conditions, condition =>
                {
                });

                step.OwnsOne(s => s.OnApproval, action =>
                {
                });

                step.OwnsOne(s => s.OnRejection, action =>
                {
                });
            });

            // Must be OwnsOne so EF treats it as a JSON-owned type, not an entity needing a key.
            wd.OwnsOne(w => w.Notifications, notif =>
            {
                notif.Property(n => n.SendEmailNotifications);
                notif.Property(n => n.SendSmsNotifications);
            });

            wd.OwnsOne(w => w.Escalation, esc =>
            {
            });

            // Must be OwnsOne, same as Notifications.
            wd.OwnsOne(w => w.Timeout, timeout =>
            {
            });

            wd.OwnsOne(w => w.AutoApproval, auto =>
            {
                auto.OwnsMany(a => a.Conditions, condition =>
                {
                });
            });
        });

        builder.HasIndex(e => e.WorkflowCode);
        builder.HasIndex(e => e.EntityType);
        builder.HasIndex(e => e.Category);
        builder.HasIndex(e => e.IsActive);
        builder.HasIndex(e => new { e.WorkflowCode, e.EntityType });
        builder.HasIndex(e => new { e.EntityType, e.IsActive });
        builder.HasIndex(e => new { e.WorkflowCode, e.IsActive });
        builder.HasIndex(e => new { e.WorkflowCode, e.EntityType, e.IsActive });

        builder.HasIndex(e => new { e.DataStatus, e.IsActive });
    }
}


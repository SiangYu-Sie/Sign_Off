using ApprovalFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApprovalFlow.Infrastructure.Persistence.Configurations;

public sealed class WorkflowDefinitionConfiguration
    : IEntityTypeConfiguration<WorkflowDefinition>
{
    public void Configure(EntityTypeBuilder<WorkflowDefinition> builder)
    {
        builder.ToTable("WorkflowDefinitions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.FormType).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.HasIndex(x => x.Code).IsUnique();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.FormType, x.IsActive, x.IsSelectable });
        builder.HasIndex(x => new { x.FormType, x.IsDefault })
            .HasFilter("[IsDefault] = 1");
    }
}

public sealed class WorkflowVersionConfiguration : IEntityTypeConfiguration<WorkflowVersion>
{
    public void Configure(EntityTypeBuilder<WorkflowVersion> builder)
    {
        builder.ToTable("WorkflowVersions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(x => new { x.WorkflowDefinitionId, x.VersionNumber }).IsUnique();
        builder.HasIndex(x => x.WorkflowDefinitionId).IsUnique()
            .HasDatabaseName("UX_WorkflowVersions_Published")
            .HasFilter("[Status] = N'Published'");
        builder.HasOne(x => x.WorkflowDefinition)
            .WithMany(x => x.Versions)
            .HasForeignKey(x => x.WorkflowDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WorkflowStepConfiguration : IEntityTypeConfiguration<WorkflowStep>
{
    public void Configure(EntityTypeBuilder<WorkflowStep> builder)
    {
        builder.ToTable("WorkflowSteps");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.AssigneeType).HasConversion<string>().HasMaxLength(40);
        builder.HasIndex(x => new { x.WorkflowVersionId, x.Sequence }).IsUnique();
        builder.HasOne(x => x.WorkflowVersion)
            .WithMany(x => x.Steps)
            .HasForeignKey(x => x.WorkflowVersionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.AssigneeUser)
            .WithMany()
            .HasForeignKey(x => x.AssigneeUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WorkflowConditionConfiguration
    : IEntityTypeConfiguration<WorkflowCondition>
{
    public void Configure(EntityTypeBuilder<WorkflowCondition> builder)
    {
        builder.ToTable("WorkflowConditions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.FieldKey).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Operator).HasConversion<string>().HasMaxLength(40);
        builder.Property(x => x.ComparisonValue).HasMaxLength(500);
        builder.HasOne(x => x.WorkflowStep)
            .WithMany(x => x.Conditions)
            .HasForeignKey(x => x.WorkflowStepId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

using ApprovalFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApprovalFlow.Infrastructure.Persistence.Configurations;

public sealed class FormDefinitionConfiguration : IEntityTypeConfiguration<FormDefinition>
{
    public void Configure(EntityTypeBuilder<FormDefinition> builder)
    {
        builder.ToTable("FormDefinitions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.HasIndex(x => x.Code).IsUnique();
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}

public sealed class FormVersionConfiguration : IEntityTypeConfiguration<FormVersion>
{
    public void Configure(EntityTypeBuilder<FormVersion> builder)
    {
        builder.ToTable("FormVersions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.HasIndex(x => new { x.FormDefinitionId, x.VersionNumber }).IsUnique();
        builder.HasIndex(x => x.FormDefinitionId).IsUnique()
            .HasDatabaseName("UX_FormVersions_Published")
            .HasFilter("[Status] = N'Published'");
        builder.HasOne(x => x.FormDefinition)
            .WithMany(x => x.Versions)
            .HasForeignKey(x => x.FormDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FormFieldConfiguration : IEntityTypeConfiguration<FormField>
{
    public void Configure(EntityTypeBuilder<FormField> builder)
    {
        builder.ToTable("FormFields");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Key).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Label).HasMaxLength(120).IsRequired();
        builder.Property(x => x.FieldType).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.HelpText).HasMaxLength(300);
        builder.Property(x => x.OptionsJson).HasColumnType("nvarchar(max)");
        builder.HasIndex(x => new { x.FormVersionId, x.Key }).IsUnique();
        builder.HasIndex(x => new { x.FormVersionId, x.Sequence }).IsUnique();
        builder.HasOne(x => x.FormVersion)
            .WithMany(x => x.Fields)
            .HasForeignKey(x => x.FormVersionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class FormWorkflowBindingConfiguration
    : IEntityTypeConfiguration<FormWorkflowBinding>
{
    public void Configure(EntityTypeBuilder<FormWorkflowBinding> builder)
    {
        builder.ToTable("FormWorkflowBindings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.WorkflowName).HasMaxLength(120).IsRequired();
        builder.HasIndex(x => new { x.FormVersionId, x.WorkflowDefinitionId }).IsUnique();
        builder.HasOne(x => x.FormVersion)
            .WithMany(x => x.WorkflowBindings)
            .HasForeignKey(x => x.FormVersionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.WorkflowDefinition)
            .WithMany()
            .HasForeignKey(x => x.WorkflowDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DynamicFormDataConfiguration : IEntityTypeConfiguration<DynamicFormData>
{
    public void Configure(EntityTypeBuilder<DynamicFormData> builder)
    {
        builder.ToTable("DynamicFormData");
        builder.HasQueryFilter(x => x.FormRequest.DeletedAtUtc == null);
        builder.HasKey(x => x.FormRequestId);
        builder.Property(x => x.ValuesJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.HasOne(x => x.FormRequest)
            .WithOne(x => x.DynamicFormData)
            .HasForeignKey<DynamicFormData>(x => x.FormRequestId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

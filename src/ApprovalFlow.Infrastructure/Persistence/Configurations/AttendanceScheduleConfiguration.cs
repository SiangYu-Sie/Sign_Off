using ApprovalFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApprovalFlow.Infrastructure.Persistence.Configurations;

public sealed class AttendanceShiftTemplateConfiguration : IEntityTypeConfiguration<AttendanceShiftTemplate>
{
    public void Configure(EntityTypeBuilder<AttendanceShiftTemplate> builder)
    {
        builder.ToTable("AttendanceShiftTemplates");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.Code, x.Revision }).IsUnique();
        builder.HasIndex(x => new { x.EffectiveFrom, x.EffectiveTo });
    }
}

public sealed class AttendanceScheduleAssignmentConfiguration : IEntityTypeConfiguration<AttendanceScheduleAssignment>
{
    public void Configure(EntityTypeBuilder<AttendanceScheduleAssignment> builder)
    {
        builder.ToTable("AttendanceScheduleAssignments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.CancellationReason).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.EmployeeId, x.EffectiveFrom, x.EffectiveTo, x.IsCancelled });
        builder.HasIndex(x => new { x.ShiftTemplateId, x.EffectiveFrom });
        builder.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ShiftTemplate).WithMany().HasForeignKey(x => x.ShiftTemplateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

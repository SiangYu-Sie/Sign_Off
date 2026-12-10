using ApprovalFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApprovalFlow.Infrastructure.Persistence.Configurations;

public sealed class ApprovalTimingSettingsConfiguration(bool sqlite = false) : IEntityTypeConfiguration<ApprovalTimingSettings>
{
    public void Configure(EntityTypeBuilder<ApprovalTimingSettings> builder)
    {
        builder.ToTable("ApprovalTimingSettings", table => table.HasCheckConstraint("CK_ApprovalTimingSettings_Singleton", "[Id] = 1"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.PolicyJson).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        // Freeze the original seed so adding policy fields never overwrites an administrator's settings.
        const string policy = """{"DeadlineDays":3,"UseWorkingDays":false,"WorkingDays":[1,2,3,4,5],"DateOverrides":[],"RemindersEnabled":false,"ReminderIntervalHours":24}""";
        var updated = new DateTime(2026, 10, 24, 0, 0, 0, DateTimeKind.Utc);
        if (sqlite) builder.HasData(new { Id = 1, PolicyJson = policy, UpdatedAtUtc = updated, RowVersion = new byte[] { 1, 0, 0, 0, 0, 0, 0, 0 } });
        else builder.HasData(new { Id = 1, PolicyJson = policy, UpdatedAtUtc = updated });
    }
}

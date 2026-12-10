using ApprovalFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApprovalFlow.Infrastructure.Persistence.Configurations;

public sealed class ScheduledApprovalProxyConfiguration : IEntityTypeConfiguration<ScheduledApprovalProxy>
{
    public void Configure(EntityTypeBuilder<ScheduledApprovalProxy> builder)
    {
        builder.ToTable("ScheduledApprovalProxies", table =>
        {
            table.HasCheckConstraint("CK_ScheduledApprovalProxies_Dates", "[EndDate] >= [StartDate]");
            table.HasCheckConstraint("CK_ScheduledApprovalProxies_People", "[PrincipalId] <> [ProxyId]");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.Property(x => x.CancellationReason).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.PrincipalId, x.StartDate, x.EndDate });
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(x => x.PrincipalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(x => x.ProxyId).OnDelete(DeleteBehavior.Restrict);
    }
}

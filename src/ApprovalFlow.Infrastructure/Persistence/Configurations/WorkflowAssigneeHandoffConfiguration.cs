using ApprovalFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApprovalFlow.Infrastructure.Persistence.Configurations;

public sealed class WorkflowAssigneeHandoffConfiguration : IEntityTypeConfiguration<WorkflowAssigneeHandoff>
{
    public void Configure(EntityTypeBuilder<WorkflowAssigneeHandoff> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasQueryFilter(x => x.WorkflowInstance.Request.DeletedAtUtc == null);
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.HasIndex(x => new { x.WorkflowInstanceId, x.PreviousUserId }).IsUnique();
        builder.HasOne(x => x.WorkflowInstance).WithMany(x => x.AssigneeHandoffs)
            .HasForeignKey(x => x.WorkflowInstanceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(x => x.PreviousUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(x => x.SuccessorUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
    }
}

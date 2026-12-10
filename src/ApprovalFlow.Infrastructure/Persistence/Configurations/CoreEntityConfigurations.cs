using ApprovalFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApprovalFlow.Infrastructure.Persistence.Configurations;

public sealed class OrganizationUnitConfiguration : IEntityTypeConfiguration<OrganizationUnit>
{
    public void Configure(EntityTypeBuilder<OrganizationUnit> builder)
    {
        builder.ToTable("OrganizationUnits");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.HasIndex(x => x.Code).IsUnique();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasOne(x => x.Parent)
            .WithMany(x => x.Children)
            .HasForeignKey(x => x.ParentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Manager)
            .WithMany()
            .HasForeignKey(x => x.ManagerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EntraObjectId).HasMaxLength(64);
        builder.Property(x => x.EmployeeNumber).HasMaxLength(30);
        builder.Property(x => x.Extension).HasMaxLength(30);
        builder.Property(x => x.WorkLocation).HasMaxLength(100);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Property(x => x.PasswordHash).HasMaxLength(512);
        builder.Property(x => x.Email).HasMaxLength(256).IsRequired();
        builder.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
        builder.HasIndex(x => x.EntraObjectId).IsUnique();
        builder.HasIndex(x => x.EmployeeNumber).IsUnique();
        builder.HasIndex(x => x.Email);
        builder.HasOne(x => x.OrganizationUnit)
            .WithMany()
            .HasForeignKey(x => x.OrganizationUnitId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Manager)
            .WithMany()
            .HasForeignKey(x => x.ManagerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FormRequestConfiguration : IEntityTypeConfiguration<FormRequest>
{
    public void Configure(EntityTypeBuilder<FormRequest> builder)
    {
        builder.ToTable("FormRequests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RequestNo).HasMaxLength(24).IsRequired();
        builder.Property(x => x.RequestType).HasConversion<string>().HasMaxLength(20);
        builder.HasQueryFilter(x => x.DeletedAtUtc == null);
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(x => x.DeletedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.WithdrawalReason).HasMaxLength(500);
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(x => x.WithdrawnByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.RequestNo).IsUnique();
        builder.HasIndex(x => new { x.ApplicantId, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.ApplicantId, x.UpdatedAtUtc });
        builder.HasIndex(x => new
        {
            x.ApplicantId,
            x.RequestType,
            x.Status,
            x.CreatedAtUtc
        });
        builder.HasIndex(x => new { x.DepartmentId, x.RequestType, x.Status });
        builder.HasOne(x => x.Applicant)
            .WithMany()
            .HasForeignKey(x => x.ApplicantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Department)
            .WithMany()
            .HasForeignKey(x => x.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.SelectedWorkflowDefinition)
            .WithMany()
            .HasForeignKey(x => x.SelectedWorkflowDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.FormDefinition)
            .WithMany()
            .HasForeignKey(x => x.FormDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.FormVersion)
            .WithMany()
            .HasForeignKey(x => x.FormVersionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> builder)
    {
        builder.ToTable("LeaveRequests");
        builder.HasQueryFilter(x => x.FormRequest.DeletedAtUtc == null);
        builder.HasKey(x => x.FormRequestId);
        builder.Property(x => x.LeaveType).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.LeaveHours).HasPrecision(6, 2);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.HasOne(x => x.FormRequest)
            .WithOne(x => x.LeaveRequest)
            .HasForeignKey<LeaveRequest>(x => x.FormRequestId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.DelegateUser)
            .WithMany()
            .HasForeignKey(x => x.DelegateUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PurchaseRequestConfiguration : IEntityTypeConfiguration<PurchaseRequest>
{
    public void Configure(EntityTypeBuilder<PurchaseRequest> builder)
    {
        builder.ToTable("PurchaseRequests");
        builder.HasQueryFilter(x => x.FormRequest.DeletedAtUtc == null);
        builder.HasKey(x => x.FormRequestId);
        builder.Property(x => x.Purpose).HasMaxLength(500);
        builder.Property(x => x.VendorName).HasMaxLength(200);
        builder.Property(x => x.TotalAmount).HasPrecision(18, 2);
        builder.HasOne(x => x.FormRequest)
            .WithOne(x => x.PurchaseRequest)
            .HasForeignKey<PurchaseRequest>(x => x.FormRequestId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class PurchaseItemConfiguration : IEntityTypeConfiguration<PurchaseItem>
{
    public void Configure(EntityTypeBuilder<PurchaseItem> builder)
    {
        builder.ToTable("PurchaseItems");
        builder.HasQueryFilter(x => x.PurchaseRequest.FormRequest.DeletedAtUtc == null);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Specification).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Quantity).HasPrecision(12, 2);
        builder.Property(x => x.Unit).HasMaxLength(20).IsRequired();
        builder.Property(x => x.UnitPrice).HasPrecision(18, 2);
        builder.Property(x => x.LineTotal).HasPrecision(18, 2);
        builder.HasIndex(x => new { x.FormRequestId, x.LineNo }).IsUnique();
        builder.HasOne(x => x.PurchaseRequest)
            .WithMany(x => x.Items)
            .HasForeignKey(x => x.FormRequestId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class WorkflowInstanceConfiguration : IEntityTypeConfiguration<WorkflowInstance>
{
    public void Configure(EntityTypeBuilder<WorkflowInstance> builder)
    {
        builder.ToTable("WorkflowInstances");
        builder.HasQueryFilter(x => x.Request.DeletedAtUtc == null);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.WorkflowName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.CurrentRound).IsRequired();
        builder.Property(x => x.LastSubmittedConditionHash).HasMaxLength(64);
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(x => x.OriginalDirectManagerId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(x => x.OriginalDepartmentManagerId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(x => x.OriginalRootManagerId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.LastReturnedTask)
            .WithMany()
            .HasForeignKey(x => x.LastReturnedTaskId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.RequestId).IsUnique();
        builder.HasOne(x => x.Request)
            .WithOne(x => x.WorkflowInstance)
            .HasForeignKey<WorkflowInstance>(x => x.RequestId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.WorkflowDefinition)
            .WithMany()
            .HasForeignKey(x => x.WorkflowDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.WorkflowVersion)
            .WithMany()
            .HasForeignKey(x => x.WorkflowVersionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ApprovalTaskConfiguration : IEntityTypeConfiguration<ApprovalTask>
{
    public void Configure(EntityTypeBuilder<ApprovalTask> builder)
    {
        builder.ToTable("ApprovalTasks");
        builder.Property(x => x.ScheduledProxyDecision).HasMaxLength(100);
        builder.HasOne<ScheduledApprovalProxy>().WithMany().HasForeignKey(x => x.ScheduledProxySettingId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(x => x.ScheduledProxyOriginalUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => x.WorkflowInstance.Request.DeletedAtUtc == null);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Round).IsRequired();
        builder.Property(x => x.StepName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.AssigneeId, x.Status, x.DueAtUtc });
        builder.HasIndex(x => new { x.WorkflowInstanceId, x.Round, x.Sequence });
        builder.HasOne(x => x.WorkflowStep)
            .WithMany()
            .HasForeignKey(x => x.WorkflowStepId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.DelegatedFromTask)
            .WithMany()
            .HasForeignKey(x => x.DelegatedFromTaskId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ResubmittedFromTask)
            .WithMany()
            .HasForeignKey(x => x.ResubmittedFromTaskId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.WorkflowInstance)
            .WithMany(x => x.Tasks)
            .HasForeignKey(x => x.WorkflowInstanceId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Assignee)
            .WithMany()
            .HasForeignKey(x => x.AssigneeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ApprovalActionConfiguration : IEntityTypeConfiguration<ApprovalAction>
{
    public void Configure(EntityTypeBuilder<ApprovalAction> builder)
    {
        builder.ToTable("ApprovalActions");
        builder.HasQueryFilter(x => x.ApprovalTask.WorkflowInstance.Request.DeletedAtUtc == null);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ActionType).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Comment).HasMaxLength(1000);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(100);
        builder.Property(x => x.CommandHash).HasMaxLength(64);
        builder.Property(x => x.ResultJson).HasMaxLength(4000);
        builder.HasIndex(x => new { x.ActorId, x.IdempotencyKey })
            .IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL");
        builder.HasOne(x => x.ApprovalTask)
            .WithMany(x => x.Actions)
            .HasForeignKey(x => x.ApprovalTaskId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Actor)
            .WithMany()
            .HasForeignKey(x => x.ActorId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Principal)
            .WithMany()
            .HasForeignKey(x => x.PrincipalId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        builder.ToTable("Attachments");
        builder.HasQueryFilter(x => x.Request.DeletedAtUtc == null);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.StorageKey).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
        builder.Property(x => x.ScanStatus)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(x => x.ScanDetail).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new
        {
            x.ScanStatus,
            x.NextScanAtUtc,
            x.ScanLockedUntilUtc
        });
        builder.HasOne(x => x.Request)
            .WithMany(x => x.Attachments)
            .HasForeignKey(x => x.RequestId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EventType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityId).HasMaxLength(100).IsRequired();
        builder.Property(x => x.PayloadJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.IpAddress).HasMaxLength(45);
        builder.HasIndex(x => x.CreatedAtUtc);
        builder.HasIndex(x => new { x.ActorId, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.EventType, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.EntityType, x.EntityId, x.CreatedAtUtc });
    }
}

public sealed class EmailNotificationConfiguration
    : IEntityTypeConfiguration<EmailNotification>
{
    public void Configure(EntityTypeBuilder<EmailNotification> builder)
    {
        builder.ToTable("EmailNotifications");
        builder.HasOne<ApprovalTask>().WithMany().HasForeignKey(x => x.ApprovalTaskId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ApprovalTaskId, x.TemplateKey, x.ReminderSequence, x.RecipientUserId })
            .IsUnique().HasFilter("[ApprovalTaskId] IS NOT NULL AND [ReminderSequence] IS NOT NULL AND [RecipientUserId] IS NOT NULL");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RecipientEmail).HasMaxLength(256).IsRequired();
        builder.Property(x => x.TemplateKey).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Subject).HasMaxLength(300).IsRequired();
        builder.Property(x => x.BodyHtml).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.LastError).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new
        {
            x.Status,
            x.NextAttemptAtUtc,
            x.LockedUntilUtc
        });
        builder.HasIndex(x => new { x.RequestId, x.CreatedAtUtc });
        builder.HasOne(x => x.Request)
            .WithMany()
            .HasForeignKey(x => x.RequestId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.RecipientUser)
            .WithMany()
            .HasForeignKey(x => x.RecipientUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

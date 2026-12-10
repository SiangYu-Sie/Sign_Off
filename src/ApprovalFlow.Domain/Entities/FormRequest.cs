using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Domain.Entities;

public sealed class FormRequest
{
    private FormRequest() { }

    public FormRequest(
        string requestNo,
        RequestType requestType,
        Guid applicantId,
        Guid departmentId,
        DateTime createdAtUtc)
    {
        Id = Guid.NewGuid();
        RequestNo = requestNo.Trim();
        RequestType = requestType;
        ApplicantId = applicantId;
        DepartmentId = departmentId;
        Status = FormRequestStatus.Draft;
        CurrentVersion = 1;
        CreatedAtUtc = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);
        UpdatedAtUtc = CreatedAtUtc;
    }

    public Guid Id { get; private set; }
    public string RequestNo { get; private set; } = string.Empty;
    public RequestType RequestType { get; private set; }
    public Guid ApplicantId { get; private set; }
    public UserProfile Applicant { get; private set; } = null!;
    public Guid DepartmentId { get; private set; }
    public OrganizationUnit Department { get; private set; } = null!;
    public FormRequestStatus Status { get; private set; }
    public int CurrentVersion { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public DateTime? SubmittedAtUtc { get; private set; }
    public DateTime? DeletedAtUtc { get; private set; }
    public Guid? DeletedByUserId { get; private set; }
    public DateTime? WithdrawnAtUtc { get; private set; }
    public Guid? WithdrawnByUserId { get; private set; }
    public string? WithdrawalReason { get; private set; }
    public Guid? SelectedWorkflowDefinitionId { get; private set; }
    public WorkflowDefinition? SelectedWorkflowDefinition { get; private set; }
    public Guid? FormDefinitionId { get; private set; }
    public FormDefinition? FormDefinition { get; private set; }
    public Guid? FormVersionId { get; private set; }
    public FormVersion? FormVersion { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public LeaveRequest? LeaveRequest { get; private set; }
    public PurchaseRequest? PurchaseRequest { get; private set; }
    public DynamicFormData? DynamicFormData { get; private set; }
    public WorkflowInstance? WorkflowInstance { get; private set; }
    public ICollection<Attachment> Attachments { get; private set; } = [];
    public bool IsEditable => DeletedAtUtc is null && Status is (FormRequestStatus.Draft or FormRequestStatus.Returned);

    public void DeleteDraft(Guid actorId, DateTime now)
    {
        if (actorId != ApplicantId || Status != FormRequestStatus.Draft || SubmittedAtUtc is not null || DeletedAtUtc is not null)
            throw new DomainException("只有申請人可以刪除從未送出的草稿。");
        DeletedAtUtc = DateTime.SpecifyKind(now, DateTimeKind.Utc);
        DeletedByUserId = actorId;
        UpdatedAtUtc = DeletedAtUtc.Value;
    }

    public void Submit(DateTime submittedAtUtc)
    {
        if (!IsEditable)
        {
            throw new DomainException("Only draft or returned requests can be submitted.");
        }

        Status = FormRequestStatus.InReview;
        SubmittedAtUtc = DateTime.SpecifyKind(submittedAtUtc, DateTimeKind.Utc);
        UpdatedAtUtc = SubmittedAtUtc.Value;
    }

    public void Withdraw(Guid actorId, string reason, DateTime now)
    {
        if (actorId != ApplicantId || DeletedAtUtc is not null
            || Status is not (FormRequestStatus.InReview or FormRequestStatus.Returned))
            throw new DomainException("只有申請人可以撤回未結案的案件，已核准或駁回案件不能撤回。");
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (reason.Trim().Length > 500) throw new DomainException("撤回原因不可超過 500 字元。");
        Status = FormRequestStatus.Cancelled;
        WithdrawnAtUtc = DateTime.SpecifyKind(now, DateTimeKind.Utc);
        WithdrawnByUserId = actorId;
        WithdrawalReason = reason.Trim();
        UpdatedAtUtc = WithdrawnAtUtc.Value;
    }

    public void MarkReturned(DateTime occurredAtUtc)
    {
        if (Status != FormRequestStatus.InReview)
        {
            throw new DomainException("Only requests in review can be returned.");
        }

        Status = FormRequestStatus.Returned;
        CurrentVersion++;
        UpdatedAtUtc = DateTime.SpecifyKind(occurredAtUtc, DateTimeKind.Utc);
    }

    public void MarkApproved(DateTime occurredAtUtc)
    {
        ChangeReviewStatus(FormRequestStatus.Approved, occurredAtUtc);
    }

    public void MarkRejected(DateTime occurredAtUtc)
    {
        ChangeReviewStatus(FormRequestStatus.Rejected, occurredAtUtc);
    }

    public void EnsureEditable()
    {
        if (!IsEditable)
        {
            throw new DomainException("Only draft or returned requests can be edited.");
        }
    }

    public void Touch(DateTime updatedAtUtc)
    {
        EnsureEditable();
        UpdatedAtUtc = DateTime.SpecifyKind(updatedAtUtc, DateTimeKind.Utc);
    }

    public void RecordWorkflowChange(DateTime now)
    {
        if (DeletedAtUtc is not null || Status is not (FormRequestStatus.InReview or FormRequestStatus.Returned))
            throw new DomainException("只有未結案案件可更新簽核工作。");
        UpdatedAtUtc = DateTime.SpecifyKind(now, DateTimeKind.Utc);
    }

    public void SelectWorkflow(Guid? workflowDefinitionId)
    {
        EnsureEditable();
        SelectedWorkflowDefinitionId = workflowDefinitionId;
    }

    public void UseFormVersion(Guid formDefinitionId, Guid formVersionId)
    {
        EnsureEditable();
        if (RequestType != RequestType.Dynamic)
        {
            throw new DomainException("Only dynamic requests can use a form version.");
        }

        FormDefinitionId = formDefinitionId;
        FormVersionId = formVersionId;
    }

    private void ChangeReviewStatus(
        FormRequestStatus status,
        DateTime occurredAtUtc)
    {
        if (Status != FormRequestStatus.InReview)
        {
            throw new DomainException("Only requests in review can be completed.");
        }

        Status = status;
        UpdatedAtUtc = DateTime.SpecifyKind(occurredAtUtc, DateTimeKind.Utc);
    }
}

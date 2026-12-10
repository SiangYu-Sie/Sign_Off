using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Domain.Entities;

public sealed class WorkflowCondition
{
    private WorkflowCondition() { }

    public WorkflowCondition(
        Guid workflowStepId,
        string fieldKey,
        WorkflowConditionOperator @operator,
        string? comparisonValue)
    {
        Id = Guid.NewGuid();
        WorkflowStepId = workflowStepId;
        FieldKey = Require(fieldKey, 100);
        Operator = @operator;
        ComparisonValue = Normalize(comparisonValue, 500);
        if (@operator is not (
                WorkflowConditionOperator.IsEmpty
                or WorkflowConditionOperator.IsNotEmpty)
            && ComparisonValue is null)
        {
            throw new DomainException("This workflow condition requires a comparison value.");
        }
    }

    public Guid Id { get; private set; }
    public Guid WorkflowStepId { get; private set; }
    public WorkflowStep WorkflowStep { get; private set; } = null!;
    public string FieldKey { get; private set; } = string.Empty;
    public WorkflowConditionOperator Operator { get; private set; }
    public string? ComparisonValue { get; private set; }

    private static string Require(string value, int maxLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var normalized = value.Trim();
        return normalized.Length <= maxLength
            ? normalized
            : throw new DomainException($"Field key cannot exceed {maxLength} characters.");
    }

    private static string? Normalize(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim();
        return normalized.Length <= maxLength
            ? normalized
            : throw new DomainException($"Comparison value cannot exceed {maxLength} characters.");
    }
}

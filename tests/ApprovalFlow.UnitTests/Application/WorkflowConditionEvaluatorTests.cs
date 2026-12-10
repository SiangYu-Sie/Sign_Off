using ApprovalFlow.Application.Routing;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.UnitTests.Application;

public sealed class WorkflowConditionEvaluatorTests
{
    private readonly WorkflowConditionEvaluator _evaluator = new();

    [Theory]
    [InlineData(WorkflowConditionOperator.GreaterThan, "100", true)]
    [InlineData(WorkflowConditionOperator.LessThanOrEqual, "120.5", true)]
    [InlineData(WorkflowConditionOperator.Equals, "120.5", true)]
    [InlineData(WorkflowConditionOperator.NotEquals, "120.5", false)]
    public void Evaluate_ComparesNumbers(
        WorkflowConditionOperator @operator,
        string expected,
        bool result)
    {
        Assert.Equal(result, _evaluator.Evaluate(
            new WorkflowRouteCondition("custom.number", @operator, expected),
            new Dictionary<string, object?> { ["custom.number"] = 120.5m }));
    }

    [Fact]
    public void Evaluate_SupportsTextAndEmptyOperators()
    {
        var values = new Dictionary<string, object?>
        {
            ["custom.category"] = "Notebook",
            ["custom.note"] = null
        };

        Assert.True(_evaluator.Evaluate(
            new("custom.category", WorkflowConditionOperator.Contains, "book"),
            values));
        Assert.True(_evaluator.Evaluate(
            new("custom.note", WorkflowConditionOperator.IsEmpty, null),
            values));
    }
}

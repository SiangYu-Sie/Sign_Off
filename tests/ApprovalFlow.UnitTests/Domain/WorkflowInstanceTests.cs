using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.UnitTests.Domain;

public sealed class WorkflowInstanceTests
{
    [Fact]
    public void ReturnedWorkflow_CanStartNextRound()
    {
        var workflow = new WorkflowInstance(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "標準流程",
            1,
            DateTime.UtcNow);
        workflow.MarkReturned();

        var round = workflow.StartNextRound();

        Assert.Equal(2, round);
        Assert.Equal(2, workflow.CurrentRound);
        Assert.Equal(FormRequestStatus.InReview, workflow.Status);
    }

    [Fact]
    public void ActiveWorkflow_CannotStartNextRound()
    {
        var workflow = new WorkflowInstance(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "標準流程",
            1,
            DateTime.UtcNow);

        Assert.Throws<DomainException>(() => workflow.StartNextRound());
    }
}

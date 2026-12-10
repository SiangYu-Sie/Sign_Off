using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.UnitTests.Domain;

public sealed class FormDesignerTests
{
    [Fact]
    public void Definition_NormalizesCodeAndCanBeDisabled()
    {
        var now = DateTime.UtcNow;
        var form = new FormDefinition(
            " remote-work ", "遠端工作申請", "說明", now);

        Assert.Equal("REMOTE-WORK", form.Code);
        Assert.True(form.IsActive);

        form.Disable(now.AddMinutes(1));

        Assert.False(form.IsActive);
    }

    [Fact]
    public void Version_RequiresAtLeastOneFieldBeforePublishing()
    {
        var version = new FormVersion(Guid.NewGuid(), 1, DateTime.UtcNow, "Original form", "Original description");

        Assert.Throws<DomainException>(() => version.Publish(DateTime.UtcNow));
    }

    [Fact]
    public void Version_PublishCreatesImmutableStatusSnapshot()
    {
        var version = new FormVersion(Guid.NewGuid(), 2, DateTime.UtcNow, "Original form", "Original description");
        version.Fields.Add(new FormField(
            version.Id, 1, "workDate", "遠端日期",
            FormFieldType.Date, true, true, null, null));

        version.Publish(DateTime.UtcNow);

        Assert.Equal(FormVersionStatus.Published, version.Status);
        Assert.NotNull(version.PublishedAtUtc);
        Assert.Throws<DomainException>(() => version.Publish(DateTime.UtcNow));
    }

    [Fact]
    public void Field_NormalizesStableKey()
    {
        var field = new FormField(
            Guid.NewGuid(), 1, "RiskScore", "風險分數",
            FormFieldType.Number, true, true, "0 到 100", null);

        Assert.Equal("riskscore", field.Key);
        Assert.True(field.IsWorkflowReadable);
    }

    [Fact]
    public void DynamicRequest_CanLockFormVersion()
    {
        var request = new FormRequest(
            "DYN-20260725-TEST", RequestType.Dynamic,
            Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow);
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();

        request.UseFormVersion(definitionId, versionId);

        Assert.Equal(definitionId, request.FormDefinitionId);
        Assert.Equal(versionId, request.FormVersionId);
    }
}

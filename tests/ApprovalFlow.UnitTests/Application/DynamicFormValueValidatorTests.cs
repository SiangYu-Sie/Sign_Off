using System.Text.Json;
using ApprovalFlow.Application.DynamicForms;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.UnitTests.Application;

public sealed class DynamicFormValueValidatorTests
{
    [Theory]
    [InlineData(FormFieldType.ShortText, "123", false)]
    [InlineData(FormFieldType.LongText, "[]", false)]
    [InlineData(FormFieldType.Number, "0", true)]
    [InlineData(FormFieldType.Number, "-12.75", true)]
    [InlineData(FormFieldType.Number, "\"12.75\"", false)]
    [InlineData(FormFieldType.Number, "1e100", false)]
    [InlineData(FormFieldType.Date, "\"2028-02-29\"", true)]
    [InlineData(FormFieldType.Date, "\"2026-02-29\"", false)]
    [InlineData(FormFieldType.Date, "\"2026-1-2\"", false)]
    [InlineData(FormFieldType.Date, "\"2026-10-21T09:30\"", false)]
    [InlineData(FormFieldType.DateTime, "\"2026-10-21T09:30\"", true)]
    [InlineData(FormFieldType.DateTime, "\"2026-10-21T09:30:15.1234567\"", true)]
    [InlineData(FormFieldType.DateTime, "\"2026-10-21T09:30:15Z\"", true)]
    [InlineData(FormFieldType.DateTime, "\"2026-10-21T09:30+08:00\"", true)]
    [InlineData(FormFieldType.DateTime, "\"2026-10-21T24:01\"", false)]
    [InlineData(FormFieldType.DateTime, "\"2026-10-21\"", false)]
    [InlineData(FormFieldType.YesNo, "false", true)]
    [InlineData(FormFieldType.YesNo, "\"false\"", false)]
    [InlineData(FormFieldType.YesNo, "0", false)]
    [InlineData(FormFieldType.SingleChoice, "\"甲\"", true)]
    [InlineData(FormFieldType.SingleChoice, "\"丙\"", false)]
    [InlineData(FormFieldType.SingleChoice, "[\"甲\"]", false)]
    public void ValidatesJsonTypesEvenInDrafts(FormFieldType type, string json, bool valid)
    {
        var field = Field(type);
        var values = new Dictionary<string, object?> { [field.Key] = JsonSerializer.Deserialize<JsonElement>(json) };
        Assert.Equal(valid, DynamicFormValueValidator.Validate(values, [field], false).Count == 0);
        Assert.Equal(valid, DynamicFormValueValidator.Validate(values, [field], true).Count == 0);
    }

    [Theory]
    [InlineData(FormFieldType.ShortText, 200)]
    [InlineData(FormFieldType.LongText, 4000)]
    public void EnforcesTextLengthBoundary(FormFieldType type, int limit)
    {
        var field = Field(type);
        Assert.Empty(DynamicFormValueValidator.Validate(new Dictionary<string, object?> { [field.Key] = new string('字', limit) }, [field], false));
        Assert.Contains(field.Key, DynamicFormValueValidator.Validate(new Dictionary<string, object?> { [field.Key] = new string('字', limit + 1) }, [field], false).Keys);
        Assert.Contains(field.Key, DynamicFormValueValidator.Validate(new Dictionary<string, object?> { [field.Key] = new string(' ', limit + 1) }, [field], false).Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void DraftMayBeIncompleteButSubmissionRequiresValues(string? value)
    {
        var field = Field(FormFieldType.ShortText);
        var values = new Dictionary<string, object?> { [field.Key] = value };
        Assert.Empty(DynamicFormValueValidator.Validate(values, [field], false));
        Assert.Contains(field.Key, DynamicFormValueValidator.Validate(values, [field], true).Keys);
        Assert.Contains(field.Key, DynamicFormValueValidator.Validate(new Dictionary<string, object?>(), [field], true).Keys);
    }

    [Fact]
    public void RejectsMissingPayloadUnknownKeysAndCaseVariants()
    {
        var field = Field(FormFieldType.ShortText);
        Assert.Contains("values", DynamicFormValueValidator.Validate(null, [field], false).Keys);
        Assert.Contains("values", DynamicFormValueValidator.Validate(new Dictionary<string, object?> { ["VALUE"] = "text" }, [field], false).Keys);
        Assert.Contains("values", DynamicFormValueValidator.Validate(new Dictionary<string, object?> { ["unknown"] = "text" }, [field], false).Keys);
    }

    [Fact]
    public void OptionalFieldsStillRejectMalformedFilledValuesAndInvalidChoiceConfiguration()
    {
        var optional = new FormField(Guid.NewGuid(), 1, "value", "測試", FormFieldType.Date, false, false, null, null);
        Assert.Empty(DynamicFormValueValidator.Validate(new Dictionary<string, object?>(), [optional], true));
        Assert.NotEmpty(DynamicFormValueValidator.Validate(new Dictionary<string, object?> { ["value"] = "tomorrow" }, [optional], false));
        var choice = new FormField(Guid.NewGuid(), 1, "value", "測試", FormFieldType.SingleChoice, false, false, null, "{}");
        Assert.NotEmpty(DynamicFormValueValidator.Validate(new Dictionary<string, object?> { ["value"] = "甲" }, [choice], false));
    }

    private static FormField Field(FormFieldType type) =>
        new(Guid.NewGuid(), 1, "value", "測試", type, true, false, null, "[\"甲\",\"乙\"]");
}

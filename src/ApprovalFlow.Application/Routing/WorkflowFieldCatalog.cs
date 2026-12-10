namespace ApprovalFlow.Application.Routing;

public sealed record WorkflowFieldDefinition(
    string Key,
    string DisplayName,
    string DataType,
    IReadOnlyList<string> Operators);

public static class WorkflowFieldCatalog
{
    private static readonly IReadOnlyList<string> TextOperators =
        ["Equals", "NotEquals", "Contains", "IsEmpty", "IsNotEmpty"];
    private static readonly IReadOnlyList<string> BooleanOperators =
        ["Equals", "NotEquals", "IsEmpty", "IsNotEmpty"];

    private static readonly IReadOnlyList<string> ComparableOperators =
        [
            "Equals",
            "NotEquals",
            "GreaterThan",
            "GreaterThanOrEqual",
            "LessThan",
            "LessThanOrEqual",
            "IsEmpty",
            "IsNotEmpty"
        ];

    public static IReadOnlyList<WorkflowFieldDefinition> Get(string formType) =>
        formType.Trim().ToUpperInvariant() switch
        {
            "LEAVE" =>
            [
                new("leave.type", "假別", "Text", TextOperators),
                new("leave.hours", "請假時數", "Number", ComparableOperators),
                new("leave.startAt", "開始時間", "DateTime", ComparableOperators),
                new("leave.endAt", "結束時間", "DateTime", ComparableOperators)
            ],
            "PURCHASE" =>
            [
                new("purchase.totalAmount", "請購總額", "Number", ComparableOperators),
                new("purchase.requiredDate", "需求日期", "Date", ComparableOperators),
                new("purchase.vendorName", "建議供應商", "Text", TextOperators)
            ],
            _ => []
        };

    public static bool Supports(string formType, string fieldKey) =>
        Get(formType).Any(x =>
            string.Equals(x.Key, fieldKey, StringComparison.OrdinalIgnoreCase));

    public static WorkflowFieldDefinition FromDynamicField(
        string key,
        string displayName,
        string fieldType)
    {
        var comparable = fieldType is "Number" or "Date" or "DateTime";
        return new WorkflowFieldDefinition(
            key,
            displayName,
            fieldType,
            fieldType == "YesNo" ? BooleanOperators : comparable ? ComparableOperators : TextOperators);
    }
}

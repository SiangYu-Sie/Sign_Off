namespace ApprovalFlow.Domain.Entities;

public sealed class DynamicFormData
{
    private DynamicFormData() { }

    public DynamicFormData(Guid formRequestId, string valuesJson)
    {
        FormRequestId = formRequestId;
        ValuesJson = valuesJson;
    }

    public Guid FormRequestId { get; private set; }
    public FormRequest FormRequest { get; private set; } = null!;
    public string ValuesJson { get; private set; } = "{}";

    public void Update(string valuesJson) => ValuesJson = valuesJson;
}

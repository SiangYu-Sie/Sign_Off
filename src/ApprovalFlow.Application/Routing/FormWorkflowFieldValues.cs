using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using System.Text.Json;
using System.Globalization;
using ApprovalFlow.Application.DynamicForms;

namespace ApprovalFlow.Application.Routing;

public static class FormWorkflowFieldValues
{
    public static IReadOnlyDictionary<string, object?> From(FormRequest request)
    {
        var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (request.RequestType == RequestType.Leave && request.LeaveRequest is not null)
        {
            values["leave.type"] = request.LeaveRequest.LeaveType?.ToString();
            values["leave.hours"] = request.LeaveRequest.LeaveHours;
            values["leave.startAt"] = request.LeaveRequest.StartAtUtc;
            values["leave.endAt"] = request.LeaveRequest.EndAtUtc;
        }

        if (request.RequestType == RequestType.Purchase
            && request.PurchaseRequest is not null)
        {
            values["purchase.totalAmount"] = request.PurchaseRequest.TotalAmount;
            values["purchase.requiredDate"] = request.PurchaseRequest.RequiredDate;
            values["purchase.vendorName"] = request.PurchaseRequest.VendorName;
        }

        if (request.RequestType == RequestType.Dynamic
            && request.DynamicFormData is not null)
        {
            using var document = JsonDocument.Parse(
                request.DynamicFormData.ValuesJson);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                var field = request.FormVersion?.Fields.FirstOrDefault(x => x.Key == property.Name);
                values[property.Name] = Convert(property.Value, field?.FieldType);
            }
        }

        return values;
    }

    private static object? Convert(JsonElement value, FormFieldType? fieldType) =>
        value.ValueKind switch
        {
            JsonValueKind.String when fieldType == FormFieldType.Date && DateOnly.TryParseExact(
                value.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) => date,
            JsonValueKind.String when fieldType == FormFieldType.DateTime
                && DynamicFormValueValidator.TryParseDateTime(value.GetString(), out var dateTime) => dateTime,
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number when value.TryGetDecimal(out var number) => number,
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            _ => value.ToString()
        };
}

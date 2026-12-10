namespace ApprovalFlow.Web.Endpoints;

internal static class AdministrationVersion
{
    public static IResult? Validate(HttpRequest request, byte[] version)
        => Concurrency.ConcurrencyResponses.ValidateVersion(request, version);
}

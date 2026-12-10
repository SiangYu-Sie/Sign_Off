using ApprovalFlow.Infrastructure.Persistence;

namespace ApprovalFlow.Web.Concurrency;

public sealed class SqliteWriteMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ApprovalFlowDbContext db)
    {
        if (!context.Request.Path.StartsWithSegments("/api") || HttpMethods.IsGet(context.Request.Method)
            || HttpMethods.IsHead(context.Request.Method) || HttpMethods.IsOptions(context.Request.Method))
        { await next(context); return; }
        await using var lease = await SqliteWriteLease.AcquireAsync(db, context.RequestAborted);
        await next(context);
    }
}

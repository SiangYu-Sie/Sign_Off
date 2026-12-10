using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Notifications;

public static class ApprovalEscalationRecipients
{
    public static async Task<List<UserProfile>> ResolveAsync(ApprovalTask task, ApprovalFlowDbContext db, CancellationToken token = default)
    {
        var eligible = db.Users.AsNoTracking().Where(x => x.IsActive && !x.PersonnelReviewRequired && !x.IsOffboarded
            && x.Id != task.AssigneeId && x.Id != task.WorkflowInstance.Request.ApplicantId);
        var manager = await eligible.SingleOrDefaultAsync(x => x.Id == task.Assignee.ManagerId, token);
        return manager is not null ? [manager] : await eligible.Where(x => x.IsSystemAdministrator).OrderBy(x => x.Id).ToListAsync(token);
    }
}

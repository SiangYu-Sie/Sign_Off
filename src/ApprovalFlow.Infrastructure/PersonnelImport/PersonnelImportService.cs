using System.Data;
using System.Text.Json;
using ApprovalFlow.Application.PersonnelImport;
using ApprovalFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Infrastructure.PersonnelImport;

public sealed record PersonnelImportResult(
    Guid BatchId, int CreatedOrganizations, int CreatedPeople, int UpdatedPeople, int UnchangedPeople,
    int ReviewPeople, string SourceSha256);

public sealed class PersonnelImportService(ApprovalFlow.Infrastructure.Persistence.ApprovalFlowDbContext db)
{
    public async Task<PersonnelImportResult> ApplyAsync(PersonnelImportPreview preview,
        OrganizationImportMap map, string operatorName, CancellationToken cancellationToken = default)
    {
        if (!preview.DatabaseCompared || preview.People.Count == 0)
            throw new InvalidOperationException("必須先產生完整且已比對資料庫的預覽。");
        var checkedPreview = PersonnelImportPlanner.Create(preview.People.Select(p => new PersonnelSourceRow(
            p.SourceRow, p.SourceDepartment, p.EmployeeNumber, p.DisplayName, p.Email, p.Extension, p.WorkLocation)).ToList(),
            map, [], [], [], preview.SourceFile, preview.SourceSheet, preview.SourceSha256,
            preview.OrganizationSourceSha256, preview.OrganizationMapSha256, 0, true, DateTime.UtcNow);
        if (checkedPreview.People.Any(p => p.Issues.Any(i => i.Severity == "Error")))
            throw new InvalidOperationException("預覽存在資料衝突，不能套用。");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var organizations = await db.OrganizationUnits.ToListAsync(cancellationToken);
        var users = await db.Users.ToListAsync(cancellationToken);
        var byCode = organizations.ToDictionary(x => x.Code, StringComparer.OrdinalIgnoreCase);
        var createdOrganizations = 0;
        foreach (var node in map.Nodes)
        {
            var nameMatches = organizations.Where(x => node.Aliases.Prepend(node.Name)
                .Contains(x.Name, StringComparer.OrdinalIgnoreCase)).ToList();
            if (byCode.TryGetValue(node.Code, out var existing))
            {
                if (!node.Aliases.Prepend(node.Name).Contains(existing.Name, StringComparer.OrdinalIgnoreCase)
                    || nameMatches.Any(x => x.Id != existing.Id))
                    throw new InvalidOperationException($"組織「{node.Name}」的代碼或名稱有衝突，已取消整批套用。");
                continue; // Preserve subsequent manager, parent and confirmed-name changes.
            }
            if (nameMatches.Count != 0)
                throw new InvalidOperationException($"組織「{node.Name}」已存在其他代碼，請先處理對照。");
            var unit = new OrganizationUnit(node.Code, node.Name);
            unit.SetStructureReviewRequired(node.ParentNeedsConfirmation);
            db.OrganizationUnits.Add(unit);
            byCode.Add(node.Code, unit);
            createdOrganizations++;
        }
        foreach (var node in map.Nodes)
        {
            var unit = byCode[node.Code];
            if (db.Entry(unit).State == EntityState.Added && node.ParentCode is not null && !node.ParentNeedsConfirmation)
                unit.Update(unit.Code, unit.Name, byCode[node.ParentCode].Id, null);
        }

        var created = 0;
        var updated = 0;
        var unchanged = 0;
        foreach (var person in checkedPreview.People)
        {
            var numberMatches = users.Where(x => x.EmployeeNumber == person.EmployeeNumber).ToList();
            if (numberMatches.Count > 1) throw new InvalidOperationException("現有員工編號重複，已取消整批套用。");
            var user = numberMatches.SingleOrDefault();
            if (users.Any(x => x.Id != user?.Id && string.Equals(x.Email, person.Email, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException($"來源第 {person.SourceRow} 列 Email 已用於其他帳號，需人工配對，已取消整批套用。");
            var organizationId = byCode[person.OrganizationCode!].Id;
            var review = person.Issues.Any(x => x.Code == "EmployeeNumberFormat");
            if (user is null)
            {
                user = UserProfile.CreateUnpaired(person.EmployeeNumber, person.Email, person.DisplayName,
                    organizationId, person.Extension, person.WorkLocation, review);
                db.Users.Add(user);
                users.Add(user);
                created++;
            }
            else
            {
                if (user.EntraObjectId is not null && !string.Equals(user.Email, person.Email, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"來源第 {person.SourceRow} 列已綁定帳號的 Email 有異動，需人工處理。");
                var differs = !string.Equals(user.Email, person.Email, StringComparison.OrdinalIgnoreCase)
                    || user.DisplayName != person.DisplayName || user.OrganizationUnitId != organizationId
                    || (user.Extension ?? "") != person.Extension || (user.WorkLocation ?? "") != person.WorkLocation
                    || user.PersonnelReviewRequired != review;
                if (differs)
                {
                    user.UpdatePersonnel(person.EmployeeNumber, person.Email, person.DisplayName,
                        organizationId, person.Extension, person.WorkLocation, review);
                    updated++;
                }
                else unchanged++;
            }
        }
        var result = new PersonnelImportResult(Guid.NewGuid(), createdOrganizations, created, updated, unchanged,
            checkedPreview.People.Count(x => x.Issues.Any(i => i.Code == "EmployeeNumberFormat")), preview.SourceSha256);
        db.AuditLogs.Add(new AuditLog(null, "PersonnelImport.Applied", "PersonnelImportBatch", result.BatchId.ToString(),
            JsonSerializer.Serialize(new
            {
                result, operatorName, preview.SourceFile, preview.SourceSheet, preview.OrganizationSourceSha256,
                preview.OrganizationMapSha256, pendingIdentity = created,
                unresolvedOrganizationCodes = map.Nodes.Where(x => x.ParentNeedsConfirmation).Select(x => x.Code).ToArray(),
                sourceRows = checkedPreview.People.Select(x => new { x.EmployeeNumber, x.SourceRow }).ToArray()
            }), null, DateTime.UtcNow));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}

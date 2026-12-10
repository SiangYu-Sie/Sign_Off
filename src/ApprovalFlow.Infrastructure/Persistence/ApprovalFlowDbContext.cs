using ApprovalFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using ApprovalFlow.Infrastructure.Persistence.Configurations;

namespace ApprovalFlow.Infrastructure.Persistence;

public class ApprovalFlowDbContext : DbContext
{
    public ApprovalFlowDbContext(DbContextOptions<ApprovalFlowDbContext> options) : base(options) { }
    protected ApprovalFlowDbContext(DbContextOptions options) : base(options) { }
    public DbSet<OrganizationUnit> OrganizationUnits => Set<OrganizationUnit>();
    public DbSet<UserProfile> Users => Set<UserProfile>();
    public DbSet<FormRequest> FormRequests => Set<FormRequest>();
    public DbSet<FormDefinition> FormDefinitions => Set<FormDefinition>();
    public DbSet<FormVersion> FormVersions => Set<FormVersion>();
    public DbSet<FormField> FormFields => Set<FormField>();
    public DbSet<FormWorkflowBinding> FormWorkflowBindings => Set<FormWorkflowBinding>();
    public DbSet<DynamicFormData> DynamicFormData => Set<DynamicFormData>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<PurchaseRequest> PurchaseRequests => Set<PurchaseRequest>();
    public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();
    public DbSet<WorkflowDefinition> WorkflowDefinitions => Set<WorkflowDefinition>();
    public DbSet<WorkflowVersion> WorkflowVersions => Set<WorkflowVersion>();
    public DbSet<WorkflowStep> WorkflowSteps => Set<WorkflowStep>();
    public DbSet<WorkflowCondition> WorkflowConditions => Set<WorkflowCondition>();
    public DbSet<WorkflowInstance> WorkflowInstances => Set<WorkflowInstance>();
    public DbSet<WorkflowAssigneeHandoff> WorkflowAssigneeHandoffs => Set<WorkflowAssigneeHandoff>();
    public DbSet<ApprovalTask> ApprovalTasks => Set<ApprovalTask>();
    public DbSet<ScheduledApprovalProxy> ScheduledApprovalProxies => Set<ScheduledApprovalProxy>();
    public DbSet<ApprovalTimingSettings> ApprovalTimingSettings => Set<ApprovalTimingSettings>();
    public DbSet<AttendancePunchEvent> AttendancePunchEvents => Set<AttendancePunchEvent>();
    public DbSet<AttendanceShiftTemplate> AttendanceShiftTemplates => Set<AttendanceShiftTemplate>();
    public DbSet<AttendanceScheduleAssignment> AttendanceScheduleAssignments => Set<AttendanceScheduleAssignment>();
    public DbSet<ApprovalAction> ApprovalActions => Set<ApprovalAction>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<EmailNotification> EmailNotifications =>
        Set<EmailNotification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApprovalFlowDbContext).Assembly,
            type => type != typeof(ApprovalTimingSettingsConfiguration));
        modelBuilder.ApplyConfiguration(new ApprovalTimingSettingsConfiguration(Database.IsSqlite()));
        if (Database.IsSqlite())
        {
            foreach (var entity in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var property in entity.GetProperties())
                {
                    if (property.ClrType == typeof(string)) property.SetColumnType("TEXT");
                    if (property.Name == "RowVersion") { property.IsConcurrencyToken = true; property.ValueGenerated = ValueGenerated.Never; }
                }
                foreach (var index in entity.GetIndexes())
                    if (index.GetFilter() is { } filter) index.SetFilter(filter.Replace("N'", "'", StringComparison.Ordinal));
            }
        }
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        GenerateSqliteVersions(); return base.SaveChanges(acceptAllChangesOnSuccess);
    }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        GenerateSqliteVersions(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
    private void GenerateSqliteVersions()
    {
        if (!Database.IsSqlite()) return;
        ChangeTracker.DetectChanges();
        foreach (var entry in ChangeTracker.Entries().Where(x => x.State is EntityState.Added or EntityState.Modified))
            if (entry.Metadata.FindProperty("RowVersion") is not null)
                entry.Property("RowVersion").CurrentValue = System.Security.Cryptography.RandomNumberGenerator.GetBytes(8);
    }
}

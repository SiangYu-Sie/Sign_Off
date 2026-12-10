using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApprovalFlow.Infrastructure.Persistence.SqliteMigrations
{
    /// <inheritdoc />
    public partial class SqliteInitial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApprovalTimingSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    PolicyJson = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "BLOB", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalTimingSettings", x => x.Id);
                    table.CheckConstraint("CK_ApprovalTimingSettings_Singleton", "[Id] = 1");
                });

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ActorId = table.Column<Guid>(type: "TEXT", nullable: true),
                    EventType = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    EntityType = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    EntityId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    PayloadJson = table.Column<string>(type: "TEXT", nullable: false),
                    IpAddress = table.Column<string>(type: "TEXT", maxLength: 45, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FormDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "BLOB", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FormDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    FormType = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    IsDefault = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsSelectable = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "BLOB", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FormVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    FormDefinitionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    VersionNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PublishedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FormVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FormVersions_FormDefinitions_FormDefinitionId",
                        column: x => x.FormDefinitionId,
                        principalTable: "FormDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    WorkflowDefinitionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    VersionNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PublishedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkflowVersions_WorkflowDefinitions_WorkflowDefinitionId",
                        column: x => x.WorkflowDefinitionId,
                        principalTable: "WorkflowDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FormFields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    FormVersionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Sequence = table.Column<int>(type: "INTEGER", nullable: false),
                    Key = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Label = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    FieldType = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    IsRequired = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsWorkflowReadable = table.Column<bool>(type: "INTEGER", nullable: false),
                    HelpText = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    OptionsJson = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FormFields", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FormFields_FormVersions_FormVersionId",
                        column: x => x.FormVersionId,
                        principalTable: "FormVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FormWorkflowBindings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    FormVersionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    WorkflowDefinitionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    WorkflowName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    IsDefault = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsSelectable = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FormWorkflowBindings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FormWorkflowBindings_FormVersions_FormVersionId",
                        column: x => x.FormVersionId,
                        principalTable: "FormVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FormWorkflowBindings_WorkflowDefinitions_WorkflowDefinitionId",
                        column: x => x.WorkflowDefinitionId,
                        principalTable: "WorkflowDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ApprovalActions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ApprovalTaskId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ActorId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PrincipalId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ActionType = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Comment = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    IdempotencyKey = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    CommandHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    ResultJson = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalActions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ApprovalTasks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    WorkflowInstanceId = table.Column<Guid>(type: "TEXT", nullable: false),
                    WorkflowStepId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DelegatedFromTaskId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ResubmittedFromTaskId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RestartedForConditionChange = table.Column<bool>(type: "INTEGER", nullable: false),
                    AssigneeId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Sequence = table.Column<int>(type: "INTEGER", nullable: false),
                    Round = table.Column<int>(type: "INTEGER", nullable: false),
                    StepName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DueAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ActivatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "BLOB", nullable: false),
                    ScheduledProxySettingId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ScheduledProxyOriginalUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ScheduledProxyDecision = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApprovalTasks_ApprovalTasks_DelegatedFromTaskId",
                        column: x => x.DelegatedFromTaskId,
                        principalTable: "ApprovalTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalTasks_ApprovalTasks_ResubmittedFromTaskId",
                        column: x => x.ResubmittedFromTaskId,
                        principalTable: "ApprovalTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Attachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    RequestId = table.Column<Guid>(type: "TEXT", nullable: false),
                    FileName = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Size = table.Column<long>(type: "INTEGER", nullable: false),
                    StorageKey = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Sha256 = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    ScanStatus = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ScanAttemptCount = table.Column<int>(type: "INTEGER", nullable: false),
                    NextScanAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ScanLockedUntilUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ScannedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ScanDetail = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "BLOB", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Attachments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DynamicFormData",
                columns: table => new
                {
                    FormRequestId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ValuesJson = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DynamicFormData", x => x.FormRequestId);
                });

            migrationBuilder.CreateTable(
                name: "EmailNotifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    RequestId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RecipientUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RecipientEmail = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    TemplateKey = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Subject = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    BodyHtml = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    AttemptCount = table.Column<int>(type: "INTEGER", nullable: false),
                    NextAttemptAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    LockedUntilUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SentAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastError = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "BLOB", nullable: false),
                    ApprovalTaskId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ReminderSequence = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmailNotifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmailNotifications_ApprovalTasks_ApprovalTaskId",
                        column: x => x.ApprovalTaskId,
                        principalTable: "ApprovalTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FormRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    RequestNo = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    RequestType = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ApplicantId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CurrentVersion = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SubmittedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    DeletedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    WithdrawnAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    WithdrawnByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    WithdrawalReason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    SelectedWorkflowDefinitionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    FormDefinitionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    FormVersionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "BLOB", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FormRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FormRequests_FormDefinitions_FormDefinitionId",
                        column: x => x.FormDefinitionId,
                        principalTable: "FormDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FormRequests_FormVersions_FormVersionId",
                        column: x => x.FormVersionId,
                        principalTable: "FormVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FormRequests_WorkflowDefinitions_SelectedWorkflowDefinitionId",
                        column: x => x.SelectedWorkflowDefinitionId,
                        principalTable: "WorkflowDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseRequests",
                columns: table => new
                {
                    FormRequestId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Purpose = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    RequiredDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    VendorName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    TotalAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseRequests", x => x.FormRequestId);
                    table.ForeignKey(
                        name: "FK_PurchaseRequests_FormRequests_FormRequestId",
                        column: x => x.FormRequestId,
                        principalTable: "FormRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    FormRequestId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LineNo = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Specification = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", precision: 12, scale: 2, nullable: false),
                    Unit = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    LineTotal = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseItems_PurchaseRequests_FormRequestId",
                        column: x => x.FormRequestId,
                        principalTable: "PurchaseRequests",
                        principalColumn: "FormRequestId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LeaveRequests",
                columns: table => new
                {
                    FormRequestId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LeaveType = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    StartAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    EndAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LeaveHours = table.Column<decimal>(type: "TEXT", precision: 6, scale: 2, nullable: true),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    DelegateUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeaveRequests", x => x.FormRequestId);
                    table.ForeignKey(
                        name: "FK_LeaveRequests_FormRequests_FormRequestId",
                        column: x => x.FormRequestId,
                        principalTable: "FormRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OrganizationUnits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    ParentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ManagerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    StructureReviewRequired = table.Column<bool>(type: "INTEGER", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "BLOB", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationUnits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrganizationUnits_OrganizationUnits_ParentId",
                        column: x => x.ParentId,
                        principalTable: "OrganizationUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    EntraObjectId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    EmployeeNumber = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    Extension = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    WorkLocation = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    PersonnelReviewRequired = table.Column<bool>(type: "INTEGER", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "BLOB", nullable: false),
                    PasswordHash = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    MustChangePassword = table.Column<bool>(type: "INTEGER", nullable: false),
                    FailedLoginCount = table.Column<int>(type: "INTEGER", nullable: false),
                    LocalLoginLockedUntilUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsSystemAdministrator = table.Column<bool>(type: "INTEGER", nullable: false),
                    AuthenticationVersion = table.Column<Guid>(type: "TEXT", nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    DisplayName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    OrganizationUnitId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ManagerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsOffboarded = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Users_OrganizationUnits_OrganizationUnitId",
                        column: x => x.OrganizationUnitId,
                        principalTable: "OrganizationUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Users_Users_ManagerId",
                        column: x => x.ManagerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ScheduledApprovalProxies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PrincipalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProxyId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CancelledAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CancellationReason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "BLOB", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduledApprovalProxies", x => x.Id);
                    table.CheckConstraint("CK_ScheduledApprovalProxies_Dates", "[EndDate] >= [StartDate]");
                    table.CheckConstraint("CK_ScheduledApprovalProxies_People", "[PrincipalId] <> [ProxyId]");
                    table.ForeignKey(
                        name: "FK_ScheduledApprovalProxies_Users_PrincipalId",
                        column: x => x.PrincipalId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduledApprovalProxies_Users_ProxyId",
                        column: x => x.ProxyId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowInstances",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    RequestId = table.Column<Guid>(type: "TEXT", nullable: false),
                    WorkflowDefinitionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    WorkflowVersionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    WorkflowName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    DefinitionVersion = table.Column<int>(type: "INTEGER", nullable: false),
                    CurrentRound = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DeadlinePolicyJson = table.Column<string>(type: "TEXT", nullable: true),
                    LastReturnedTaskId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ApproverSnapshotCaptured = table.Column<bool>(type: "INTEGER", nullable: false),
                    OriginalDirectManagerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    OriginalDepartmentManagerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    OriginalRootManagerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    LastSubmittedConditionHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowInstances", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkflowInstances_ApprovalTasks_LastReturnedTaskId",
                        column: x => x.LastReturnedTaskId,
                        principalTable: "ApprovalTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowInstances_FormRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "FormRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowInstances_Users_OriginalDepartmentManagerId",
                        column: x => x.OriginalDepartmentManagerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowInstances_Users_OriginalDirectManagerId",
                        column: x => x.OriginalDirectManagerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowInstances_Users_OriginalRootManagerId",
                        column: x => x.OriginalRootManagerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowInstances_WorkflowDefinitions_WorkflowDefinitionId",
                        column: x => x.WorkflowDefinitionId,
                        principalTable: "WorkflowDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowInstances_WorkflowVersions_WorkflowVersionId",
                        column: x => x.WorkflowVersionId,
                        principalTable: "WorkflowVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowSteps",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    WorkflowVersionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Sequence = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    AssigneeType = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    AssigneeUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowSteps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkflowSteps_Users_AssigneeUserId",
                        column: x => x.AssigneeUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowSteps_WorkflowVersions_WorkflowVersionId",
                        column: x => x.WorkflowVersionId,
                        principalTable: "WorkflowVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowAssigneeHandoffs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    WorkflowInstanceId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PreviousUserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SuccessorUserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ActorId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowAssigneeHandoffs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkflowAssigneeHandoffs_Users_ActorId",
                        column: x => x.ActorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowAssigneeHandoffs_Users_PreviousUserId",
                        column: x => x.PreviousUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowAssigneeHandoffs_Users_SuccessorUserId",
                        column: x => x.SuccessorUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowAssigneeHandoffs_WorkflowInstances_WorkflowInstanceId",
                        column: x => x.WorkflowInstanceId,
                        principalTable: "WorkflowInstances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowConditions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    WorkflowStepId = table.Column<Guid>(type: "TEXT", nullable: false),
                    FieldKey = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Operator = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    ComparisonValue = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowConditions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkflowConditions_WorkflowSteps_WorkflowStepId",
                        column: x => x.WorkflowStepId,
                        principalTable: "WorkflowSteps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "ApprovalTimingSettings",
                columns: new[] { "Id", "PolicyJson", "RowVersion", "UpdatedAtUtc" },
                values: new object[] { 1, "{\"DeadlineDays\":3,\"UseWorkingDays\":false,\"WorkingDays\":[1,2,3,4,5],\"DateOverrides\":[],\"RemindersEnabled\":false,\"ReminderIntervalHours\":24}", new byte[] { 1, 0, 0, 0, 0, 0, 0, 0 }, new DateTime(2026, 10, 24, 0, 0, 0, 0, DateTimeKind.Utc) });

            // Match the SQL Server baseline's system workflows; no company personnel or case data is copied.
            var seededAt = new DateTime(2026, 7, 25, 0, 0, 0, DateTimeKind.Utc);
            var leave = new Guid("70000000-0000-0000-0000-000000000001");
            var purchase = new Guid("70000000-0000-0000-0000-000000000002");
            var leaveVersion = new Guid("71000000-0000-0000-0000-000000000001");
            var purchaseVersion = new Guid("71000000-0000-0000-0000-000000000002");
            migrationBuilder.InsertData(table: "WorkflowDefinitions",
                columns: new[] { "Id", "Code", "Name", "FormType", "Description", "IsDefault", "IsSelectable", "IsActive", "RowVersion", "CreatedAtUtc", "UpdatedAtUtc" },
                values: new object[,] {
                    { leave, "LEAVE-STANDARD", "請假標準流程", "Leave", "直屬主管與部門主管依序簽核。", true, true, true, new byte[] { 2, 0, 0, 0, 0, 0, 0, 0 }, seededAt, seededAt },
                    { purchase, "PURCHASE-STANDARD", "請購標準流程", "Purchase", "一般請購由主管簽核；符合表單欄位條件時加入最高組織主管。", true, true, true, new byte[] { 3, 0, 0, 0, 0, 0, 0, 0 }, seededAt, seededAt }
                });
            migrationBuilder.InsertData(table: "WorkflowVersions",
                columns: new[] { "Id", "WorkflowDefinitionId", "VersionNumber", "Status", "CreatedAtUtc", "PublishedAtUtc" },
                values: new object[,] { { leaveVersion, leave, 1, "Published", seededAt, seededAt }, { purchaseVersion, purchase, 1, "Published", seededAt, seededAt } });
            migrationBuilder.InsertData(table: "WorkflowSteps",
                columns: new[] { "Id", "WorkflowVersionId", "Sequence", "Name", "AssigneeType", "AssigneeUserId" },
                values: new object[,] {
                    { new Guid("72000000-0000-0000-0000-000000000001"), leaveVersion, 1, "直屬主管", "DirectManager", null },
                    { new Guid("72000000-0000-0000-0000-000000000002"), leaveVersion, 2, "部門主管", "DepartmentManager", null },
                    { new Guid("72000000-0000-0000-0000-000000000003"), purchaseVersion, 1, "直屬主管", "DirectManager", null },
                    { new Guid("72000000-0000-0000-0000-000000000004"), purchaseVersion, 2, "部門主管", "DepartmentManager", null },
                    { new Guid("72000000-0000-0000-0000-000000000005"), purchaseVersion, 3, "最高組織主管", "RootOrganizationManager", null }
                });
            migrationBuilder.InsertData(table: "WorkflowConditions",
                columns: new[] { "Id", "WorkflowStepId", "FieldKey", "Operator", "ComparisonValue" },
                values: new object[] { new Guid("73000000-0000-0000-0000-000000000001"),
                    new Guid("72000000-0000-0000-0000-000000000005"), "purchase.totalAmount", "GreaterThan", "50000" });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalActions_ActorId_IdempotencyKey",
                table: "ApprovalActions",
                columns: new[] { "ActorId", "IdempotencyKey" },
                unique: true,
                filter: "[IdempotencyKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalActions_ApprovalTaskId",
                table: "ApprovalActions",
                column: "ApprovalTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalActions_PrincipalId",
                table: "ApprovalActions",
                column: "PrincipalId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_AssigneeId_Status_DueAtUtc",
                table: "ApprovalTasks",
                columns: new[] { "AssigneeId", "Status", "DueAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_DelegatedFromTaskId",
                table: "ApprovalTasks",
                column: "DelegatedFromTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_ResubmittedFromTaskId",
                table: "ApprovalTasks",
                column: "ResubmittedFromTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_ScheduledProxyOriginalUserId",
                table: "ApprovalTasks",
                column: "ScheduledProxyOriginalUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_ScheduledProxySettingId",
                table: "ApprovalTasks",
                column: "ScheduledProxySettingId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_WorkflowInstanceId_Round_Sequence",
                table: "ApprovalTasks",
                columns: new[] { "WorkflowInstanceId", "Round", "Sequence" });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_WorkflowStepId",
                table: "ApprovalTasks",
                column: "WorkflowStepId");

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_RequestId",
                table: "Attachments",
                column: "RequestId");

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_ScanStatus_NextScanAtUtc_ScanLockedUntilUtc",
                table: "Attachments",
                columns: new[] { "ScanStatus", "NextScanAtUtc", "ScanLockedUntilUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_ActorId_CreatedAtUtc",
                table: "AuditLogs",
                columns: new[] { "ActorId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_CreatedAtUtc",
                table: "AuditLogs",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EntityType_EntityId_CreatedAtUtc",
                table: "AuditLogs",
                columns: new[] { "EntityType", "EntityId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EventType_CreatedAtUtc",
                table: "AuditLogs",
                columns: new[] { "EventType", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_EmailNotifications_ApprovalTaskId_TemplateKey_ReminderSequence_RecipientUserId",
                table: "EmailNotifications",
                columns: new[] { "ApprovalTaskId", "TemplateKey", "ReminderSequence", "RecipientUserId" },
                unique: true,
                filter: "[ApprovalTaskId] IS NOT NULL AND [ReminderSequence] IS NOT NULL AND [RecipientUserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EmailNotifications_RecipientUserId",
                table: "EmailNotifications",
                column: "RecipientUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EmailNotifications_RequestId_CreatedAtUtc",
                table: "EmailNotifications",
                columns: new[] { "RequestId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_EmailNotifications_Status_NextAttemptAtUtc_LockedUntilUtc",
                table: "EmailNotifications",
                columns: new[] { "Status", "NextAttemptAtUtc", "LockedUntilUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FormDefinitions_Code",
                table: "FormDefinitions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FormFields_FormVersionId_Key",
                table: "FormFields",
                columns: new[] { "FormVersionId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FormFields_FormVersionId_Sequence",
                table: "FormFields",
                columns: new[] { "FormVersionId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FormRequests_ApplicantId_CreatedAtUtc",
                table: "FormRequests",
                columns: new[] { "ApplicantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FormRequests_ApplicantId_RequestType_Status_CreatedAtUtc",
                table: "FormRequests",
                columns: new[] { "ApplicantId", "RequestType", "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FormRequests_ApplicantId_UpdatedAtUtc",
                table: "FormRequests",
                columns: new[] { "ApplicantId", "UpdatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FormRequests_DeletedByUserId",
                table: "FormRequests",
                column: "DeletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FormRequests_DepartmentId_RequestType_Status",
                table: "FormRequests",
                columns: new[] { "DepartmentId", "RequestType", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_FormRequests_FormDefinitionId",
                table: "FormRequests",
                column: "FormDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_FormRequests_FormVersionId",
                table: "FormRequests",
                column: "FormVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_FormRequests_RequestNo",
                table: "FormRequests",
                column: "RequestNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FormRequests_SelectedWorkflowDefinitionId",
                table: "FormRequests",
                column: "SelectedWorkflowDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_FormRequests_WithdrawnByUserId",
                table: "FormRequests",
                column: "WithdrawnByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FormVersions_FormDefinitionId_VersionNumber",
                table: "FormVersions",
                columns: new[] { "FormDefinitionId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_FormVersions_Published",
                table: "FormVersions",
                column: "FormDefinitionId",
                unique: true,
                filter: "[Status] = 'Published'");

            migrationBuilder.CreateIndex(
                name: "IX_FormWorkflowBindings_FormVersionId_WorkflowDefinitionId",
                table: "FormWorkflowBindings",
                columns: new[] { "FormVersionId", "WorkflowDefinitionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FormWorkflowBindings_WorkflowDefinitionId",
                table: "FormWorkflowBindings",
                column: "WorkflowDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_DelegateUserId",
                table: "LeaveRequests",
                column: "DelegateUserId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationUnits_Code",
                table: "OrganizationUnits",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationUnits_ManagerId",
                table: "OrganizationUnits",
                column: "ManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationUnits_ParentId",
                table: "OrganizationUnits",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseItems_FormRequestId_LineNo",
                table: "PurchaseItems",
                columns: new[] { "FormRequestId", "LineNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledApprovalProxies_PrincipalId_StartDate_EndDate",
                table: "ScheduledApprovalProxies",
                columns: new[] { "PrincipalId", "StartDate", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledApprovalProxies_ProxyId",
                table: "ScheduledApprovalProxies",
                column: "ProxyId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_Users_EmployeeNumber",
                table: "Users",
                column: "EmployeeNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_EntraObjectId",
                table: "Users",
                column: "EntraObjectId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_ManagerId",
                table: "Users",
                column: "ManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_OrganizationUnitId",
                table: "Users",
                column: "OrganizationUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowAssigneeHandoffs_ActorId",
                table: "WorkflowAssigneeHandoffs",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowAssigneeHandoffs_PreviousUserId",
                table: "WorkflowAssigneeHandoffs",
                column: "PreviousUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowAssigneeHandoffs_SuccessorUserId",
                table: "WorkflowAssigneeHandoffs",
                column: "SuccessorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowAssigneeHandoffs_WorkflowInstanceId_PreviousUserId",
                table: "WorkflowAssigneeHandoffs",
                columns: new[] { "WorkflowInstanceId", "PreviousUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowConditions_WorkflowStepId",
                table: "WorkflowConditions",
                column: "WorkflowStepId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowDefinitions_Code",
                table: "WorkflowDefinitions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowDefinitions_FormType_IsActive_IsSelectable",
                table: "WorkflowDefinitions",
                columns: new[] { "FormType", "IsActive", "IsSelectable" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowDefinitions_FormType_IsDefault",
                table: "WorkflowDefinitions",
                columns: new[] { "FormType", "IsDefault" },
                filter: "[IsDefault] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstances_LastReturnedTaskId",
                table: "WorkflowInstances",
                column: "LastReturnedTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstances_OriginalDepartmentManagerId",
                table: "WorkflowInstances",
                column: "OriginalDepartmentManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstances_OriginalDirectManagerId",
                table: "WorkflowInstances",
                column: "OriginalDirectManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstances_OriginalRootManagerId",
                table: "WorkflowInstances",
                column: "OriginalRootManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstances_RequestId",
                table: "WorkflowInstances",
                column: "RequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstances_WorkflowDefinitionId",
                table: "WorkflowInstances",
                column: "WorkflowDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstances_WorkflowVersionId",
                table: "WorkflowInstances",
                column: "WorkflowVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowSteps_AssigneeUserId",
                table: "WorkflowSteps",
                column: "AssigneeUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowSteps_WorkflowVersionId_Sequence",
                table: "WorkflowSteps",
                columns: new[] { "WorkflowVersionId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowVersions_WorkflowDefinitionId_VersionNumber",
                table: "WorkflowVersions",
                columns: new[] { "WorkflowDefinitionId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_WorkflowVersions_Published",
                table: "WorkflowVersions",
                column: "WorkflowDefinitionId",
                unique: true,
                filter: "[Status] = 'Published'");

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalActions_ApprovalTasks_ApprovalTaskId",
                table: "ApprovalActions",
                column: "ApprovalTaskId",
                principalTable: "ApprovalTasks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalActions_Users_ActorId",
                table: "ApprovalActions",
                column: "ActorId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalActions_Users_PrincipalId",
                table: "ApprovalActions",
                column: "PrincipalId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalTasks_ScheduledApprovalProxies_ScheduledProxySettingId",
                table: "ApprovalTasks",
                column: "ScheduledProxySettingId",
                principalTable: "ScheduledApprovalProxies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalTasks_Users_AssigneeId",
                table: "ApprovalTasks",
                column: "AssigneeId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalTasks_Users_ScheduledProxyOriginalUserId",
                table: "ApprovalTasks",
                column: "ScheduledProxyOriginalUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalTasks_WorkflowInstances_WorkflowInstanceId",
                table: "ApprovalTasks",
                column: "WorkflowInstanceId",
                principalTable: "WorkflowInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalTasks_WorkflowSteps_WorkflowStepId",
                table: "ApprovalTasks",
                column: "WorkflowStepId",
                principalTable: "WorkflowSteps",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Attachments_FormRequests_RequestId",
                table: "Attachments",
                column: "RequestId",
                principalTable: "FormRequests",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DynamicFormData_FormRequests_FormRequestId",
                table: "DynamicFormData",
                column: "FormRequestId",
                principalTable: "FormRequests",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EmailNotifications_FormRequests_RequestId",
                table: "EmailNotifications",
                column: "RequestId",
                principalTable: "FormRequests",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EmailNotifications_Users_RecipientUserId",
                table: "EmailNotifications",
                column: "RecipientUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FormRequests_OrganizationUnits_DepartmentId",
                table: "FormRequests",
                column: "DepartmentId",
                principalTable: "OrganizationUnits",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FormRequests_Users_ApplicantId",
                table: "FormRequests",
                column: "ApplicantId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FormRequests_Users_DeletedByUserId",
                table: "FormRequests",
                column: "DeletedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FormRequests_Users_WithdrawnByUserId",
                table: "FormRequests",
                column: "WithdrawnByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LeaveRequests_Users_DelegateUserId",
                table: "LeaveRequests",
                column: "DelegateUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OrganizationUnits_Users_ManagerId",
                table: "OrganizationUnits",
                column: "ManagerId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowInstances_ApprovalTasks_LastReturnedTaskId",
                table: "WorkflowInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_OrganizationUnits_Users_ManagerId",
                table: "OrganizationUnits");

            migrationBuilder.DropTable(
                name: "ApprovalActions");

            migrationBuilder.DropTable(
                name: "ApprovalTimingSettings");

            migrationBuilder.DropTable(
                name: "Attachments");

            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "DynamicFormData");

            migrationBuilder.DropTable(
                name: "EmailNotifications");

            migrationBuilder.DropTable(
                name: "FormFields");

            migrationBuilder.DropTable(
                name: "FormWorkflowBindings");

            migrationBuilder.DropTable(
                name: "LeaveRequests");

            migrationBuilder.DropTable(
                name: "PurchaseItems");

            migrationBuilder.DropTable(
                name: "WorkflowAssigneeHandoffs");

            migrationBuilder.DropTable(
                name: "WorkflowConditions");

            migrationBuilder.DropTable(
                name: "PurchaseRequests");

            migrationBuilder.DropTable(
                name: "ApprovalTasks");

            migrationBuilder.DropTable(
                name: "ScheduledApprovalProxies");

            migrationBuilder.DropTable(
                name: "WorkflowInstances");

            migrationBuilder.DropTable(
                name: "WorkflowSteps");

            migrationBuilder.DropTable(
                name: "FormRequests");

            migrationBuilder.DropTable(
                name: "WorkflowVersions");

            migrationBuilder.DropTable(
                name: "FormVersions");

            migrationBuilder.DropTable(
                name: "WorkflowDefinitions");

            migrationBuilder.DropTable(
                name: "FormDefinitions");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "OrganizationUnits");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCorrespondence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CorrespondenceAuditLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CorrespondenceId = table.Column<int>(type: "int", nullable: false),
                    EmpCode = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CorrespondenceAuditLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CorrespondenceSequences",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Prefix = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LastNumber = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CorrespondenceSequences", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DelegationRules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DelegatorEmpCode = table.Column<int>(type: "int", nullable: false),
                    DelegateEmpCode = table.Column<int>(type: "int", nullable: false),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CanApproveConfidential = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DelegationRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExternalOrganizations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    NameAr = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    NameFr = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Category = table.Column<int>(type: "int", nullable: false),
                    CountryCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    CountryNameAr = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CountryNameEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ProtocolSalutationAr = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ProtocolSalutationEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OfficialEmail = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Address = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExternalOrganizations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Correspondences",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReferenceNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ExternalReferenceNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ExternalLetterDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Direction = table.Column<int>(type: "int", nullable: false),
                    DocumentType = table.Column<int>(type: "int", nullable: false),
                    Classification = table.Column<int>(type: "int", nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Language = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "ar"),
                    SubjectAr = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SubjectEn = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SubjectFr = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Summary = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BodyHtml = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    HandlingCaveats = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    RetentionYears = table.Column<int>(type: "int", nullable: true),
                    IsPermanentArchive = table.Column<bool>(type: "bit", nullable: false),
                    ExternalOrganizationId = table.Column<int>(type: "int", nullable: true),
                    ExternalContactPerson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OriginDepartmentId = table.Column<int>(type: "int", nullable: true),
                    CurrentDepartmentId = table.Column<int>(type: "int", nullable: true),
                    CurrentAssignedEmpCode = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByEmpCode = table.Column<int>(type: "int", nullable: false),
                    DueDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ApprovedByEmpCode = table.Column<int>(type: "int", nullable: true),
                    DispatchedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DispatchMethod = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    VerificationQrToken = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Correspondences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Correspondences_ExternalOrganizations_ExternalOrganizationId",
                        column: x => x.ExternalOrganizationId,
                        principalTable: "ExternalOrganizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CorrespondenceActions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CorrespondenceId = table.Column<int>(type: "int", nullable: false),
                    FromEmpCode = table.Column<int>(type: "int", nullable: false),
                    FromDepartmentId = table.Column<int>(type: "int", nullable: true),
                    ActingOnBehalfOfEmpCode = table.Column<int>(type: "int", nullable: true),
                    ToEmpCode = table.Column<int>(type: "int", nullable: true),
                    ToDepartmentId = table.Column<int>(type: "int", nullable: true),
                    ActionType = table.Column<int>(type: "int", nullable: false),
                    Instructions = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DueDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsRead = table.Column<bool>(type: "bit", nullable: false),
                    ReadAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsCompleted = table.Column<bool>(type: "bit", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletionNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CorrespondenceActions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CorrespondenceActions_Correspondences_CorrespondenceId",
                        column: x => x.CorrespondenceId,
                        principalTable: "Correspondences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CorrespondenceAttachments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CorrespondenceId = table.Column<int>(type: "int", nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    StoragePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    AttachmentRole = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Language = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Sha256Hash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    UploadedByEmpCode = table.Column<int>(type: "int", nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CorrespondenceAttachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CorrespondenceAttachments_Correspondences_CorrespondenceId",
                        column: x => x.CorrespondenceId,
                        principalTable: "Correspondences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CorrespondenceRecipients",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CorrespondenceId = table.Column<int>(type: "int", nullable: false),
                    IsCopyTo = table.Column<bool>(type: "bit", nullable: false),
                    ExternalOrganizationId = table.Column<int>(type: "int", nullable: true),
                    InternalDepartmentId = table.Column<int>(type: "int", nullable: true),
                    InternalEmpCode = table.Column<int>(type: "int", nullable: true),
                    IsAcknowledged = table.Column<bool>(type: "bit", nullable: false),
                    AcknowledgedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CorrespondenceRecipients", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CorrespondenceRecipients_Correspondences_CorrespondenceId",
                        column: x => x.CorrespondenceId,
                        principalTable: "Correspondences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CorrespondenceRecipients_ExternalOrganizations_ExternalOrganizationId",
                        column: x => x.ExternalOrganizationId,
                        principalTable: "ExternalOrganizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CorrespondenceRelations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ParentCorrespondenceId = table.Column<int>(type: "int", nullable: false),
                    ChildCorrespondenceId = table.Column<int>(type: "int", nullable: false),
                    RelationType = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CorrespondenceRelations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CorrespondenceRelations_Correspondences_ChildCorrespondenceId",
                        column: x => x.ChildCorrespondenceId,
                        principalTable: "Correspondences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CorrespondenceRelations_Correspondences_ParentCorrespondenceId",
                        column: x => x.ParentCorrespondenceId,
                        principalTable: "Correspondences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CorrespondenceActions_CorrespondenceId",
                table: "CorrespondenceActions",
                column: "CorrespondenceId");

            migrationBuilder.CreateIndex(
                name: "IX_CorrespondenceActions_ToDepartmentId_IsCompleted",
                table: "CorrespondenceActions",
                columns: new[] { "ToDepartmentId", "IsCompleted" });

            migrationBuilder.CreateIndex(
                name: "IX_CorrespondenceActions_ToEmpCode_IsCompleted",
                table: "CorrespondenceActions",
                columns: new[] { "ToEmpCode", "IsCompleted" });

            migrationBuilder.CreateIndex(
                name: "IX_CorrespondenceAttachments_CorrespondenceId",
                table: "CorrespondenceAttachments",
                column: "CorrespondenceId");

            migrationBuilder.CreateIndex(
                name: "IX_CorrespondenceAuditLogs_CorrespondenceId_Timestamp",
                table: "CorrespondenceAuditLogs",
                columns: new[] { "CorrespondenceId", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_CorrespondenceRecipients_CorrespondenceId",
                table: "CorrespondenceRecipients",
                column: "CorrespondenceId");

            migrationBuilder.CreateIndex(
                name: "IX_CorrespondenceRecipients_ExternalOrganizationId",
                table: "CorrespondenceRecipients",
                column: "ExternalOrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_CorrespondenceRelations_ChildCorrespondenceId",
                table: "CorrespondenceRelations",
                column: "ChildCorrespondenceId");

            migrationBuilder.CreateIndex(
                name: "IX_CorrespondenceRelations_ParentCorrespondenceId",
                table: "CorrespondenceRelations",
                column: "ParentCorrespondenceId");

            migrationBuilder.CreateIndex(
                name: "IX_Correspondences_CurrentDepartmentId_CurrentAssignedEmpCode",
                table: "Correspondences",
                columns: new[] { "CurrentDepartmentId", "CurrentAssignedEmpCode" });

            migrationBuilder.CreateIndex(
                name: "IX_Correspondences_Direction_Status_CreatedAt",
                table: "Correspondences",
                columns: new[] { "Direction", "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Correspondences_ExternalOrganizationId",
                table: "Correspondences",
                column: "ExternalOrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_Correspondences_ReferenceNumber",
                table: "Correspondences",
                column: "ReferenceNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CorrespondenceSequences_Year_Prefix",
                table: "CorrespondenceSequences",
                columns: new[] { "Year", "Prefix" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DelegationRules_DelegateEmpCode_IsActive",
                table: "DelegationRules",
                columns: new[] { "DelegateEmpCode", "IsActive" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CorrespondenceActions");

            migrationBuilder.DropTable(
                name: "CorrespondenceAttachments");

            migrationBuilder.DropTable(
                name: "CorrespondenceAuditLogs");

            migrationBuilder.DropTable(
                name: "CorrespondenceRecipients");

            migrationBuilder.DropTable(
                name: "CorrespondenceRelations");

            migrationBuilder.DropTable(
                name: "CorrespondenceSequences");

            migrationBuilder.DropTable(
                name: "DelegationRules");

            migrationBuilder.DropTable(
                name: "Correspondences");

            migrationBuilder.DropTable(
                name: "ExternalOrganizations");
        }
    }
}

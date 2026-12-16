using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediLink.Migrations
{
    /// <inheritdoc />
    public partial class AddBreakGlassQrLifecycleAndConcurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ConcurrencyStamp",
                table: "TemporaryEmergencyCases",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "DuplicateOfCaseId",
                table: "TemporaryEmergencyCases",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LinkVerificationNotes",
                table: "TemporaryEmergencyCases",
                type: "TEXT",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LinkedAtUtc",
                table: "TemporaryEmergencyCases",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LinkedByUserId",
                table: "TemporaryEmergencyCases",
                type: "TEXT",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ConcurrencyStamp",
                table: "Referrals",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<DateTime>(
                name: "ArchivedAtUtc",
                table: "PreviousSurgeries",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchivedByUserId",
                table: "PreviousSurgeries",
                type: "TEXT",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "PreviousSurgeries",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsVerified",
                table: "PreviousSurgeries",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "ConcurrencyStamp",
                table: "Patients",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<DateTime>(
                name: "EmergencyTokenExpiresAtUtc",
                table: "Patients",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EmergencyTokenIssuedAtUtc",
                table: "Patients",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmergencyTokenRevokedReason",
                table: "Patients",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsEmergencyTokenRevoked",
                table: "Patients",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ArchivedAtUtc",
                table: "PatientAllergies",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchivedByUserId",
                table: "PatientAllergies",
                type: "TEXT",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "PatientAllergies",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ArchivedAtUtc",
                table: "CurrentMedications",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchivedByUserId",
                table: "CurrentMedications",
                type: "TEXT",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "CurrentMedications",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsVerified",
                table: "CurrentMedications",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ArchivedAtUtc",
                table: "ChronicConditions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchivedByUserId",
                table: "ChronicConditions",
                type: "TEXT",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "ChronicConditions",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsVerified",
                table: "ChronicConditions",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "BreakGlassAccesses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    AccessNumber = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    PatientId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TemporaryEmergencyCaseId = table.Column<Guid>(type: "TEXT", nullable: true),
                    HospitalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RequestedByUserId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: false),
                    RequestedByRole = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 400, nullable: false),
                    Scope = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    AccessedCategoriesSummary = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    GrantedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ReviewStatus = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    ReviewedByUserId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ReviewNotes = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BreakGlassAccesses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BreakGlassAccesses_AspNetUsers_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BreakGlassAccesses_AspNetUsers_ReviewedByUserId",
                        column: x => x.ReviewedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BreakGlassAccesses_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BreakGlassAccesses_Patients_PatientId",
                        column: x => x.PatientId,
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BreakGlassAccesses_TemporaryEmergencyCases_TemporaryEmergencyCaseId",
                        column: x => x.TemporaryEmergencyCaseId,
                        principalTable: "TemporaryEmergencyCases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TemporaryEmergencyCases_DuplicateOfCaseId",
                table: "TemporaryEmergencyCases",
                column: "DuplicateOfCaseId");

            migrationBuilder.CreateIndex(
                name: "IX_TemporaryEmergencyCases_LinkedByUserId",
                table: "TemporaryEmergencyCases",
                column: "LinkedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_BreakGlassAccesses_AccessNumber",
                table: "BreakGlassAccesses",
                column: "AccessNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BreakGlassAccesses_GrantedAtUtc",
                table: "BreakGlassAccesses",
                column: "GrantedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_BreakGlassAccesses_HospitalId",
                table: "BreakGlassAccesses",
                column: "HospitalId");

            migrationBuilder.CreateIndex(
                name: "IX_BreakGlassAccesses_PatientId",
                table: "BreakGlassAccesses",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_BreakGlassAccesses_RequestedByUserId",
                table: "BreakGlassAccesses",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_BreakGlassAccesses_ReviewedByUserId",
                table: "BreakGlassAccesses",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_BreakGlassAccesses_ReviewStatus",
                table: "BreakGlassAccesses",
                column: "ReviewStatus");

            migrationBuilder.CreateIndex(
                name: "IX_BreakGlassAccesses_TemporaryEmergencyCaseId",
                table: "BreakGlassAccesses",
                column: "TemporaryEmergencyCaseId");

            migrationBuilder.AddForeignKey(
                name: "FK_TemporaryEmergencyCases_AspNetUsers_LinkedByUserId",
                table: "TemporaryEmergencyCases",
                column: "LinkedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TemporaryEmergencyCases_TemporaryEmergencyCases_DuplicateOfCaseId",
                table: "TemporaryEmergencyCases",
                column: "DuplicateOfCaseId",
                principalTable: "TemporaryEmergencyCases",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TemporaryEmergencyCases_AspNetUsers_LinkedByUserId",
                table: "TemporaryEmergencyCases");

            migrationBuilder.DropForeignKey(
                name: "FK_TemporaryEmergencyCases_TemporaryEmergencyCases_DuplicateOfCaseId",
                table: "TemporaryEmergencyCases");

            migrationBuilder.DropTable(
                name: "BreakGlassAccesses");

            migrationBuilder.DropIndex(
                name: "IX_TemporaryEmergencyCases_DuplicateOfCaseId",
                table: "TemporaryEmergencyCases");

            migrationBuilder.DropIndex(
                name: "IX_TemporaryEmergencyCases_LinkedByUserId",
                table: "TemporaryEmergencyCases");

            migrationBuilder.DropColumn(
                name: "ConcurrencyStamp",
                table: "TemporaryEmergencyCases");

            migrationBuilder.DropColumn(
                name: "DuplicateOfCaseId",
                table: "TemporaryEmergencyCases");

            migrationBuilder.DropColumn(
                name: "LinkVerificationNotes",
                table: "TemporaryEmergencyCases");

            migrationBuilder.DropColumn(
                name: "LinkedAtUtc",
                table: "TemporaryEmergencyCases");

            migrationBuilder.DropColumn(
                name: "LinkedByUserId",
                table: "TemporaryEmergencyCases");

            migrationBuilder.DropColumn(
                name: "ConcurrencyStamp",
                table: "Referrals");

            migrationBuilder.DropColumn(
                name: "ArchivedAtUtc",
                table: "PreviousSurgeries");

            migrationBuilder.DropColumn(
                name: "ArchivedByUserId",
                table: "PreviousSurgeries");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "PreviousSurgeries");

            migrationBuilder.DropColumn(
                name: "IsVerified",
                table: "PreviousSurgeries");

            migrationBuilder.DropColumn(
                name: "ConcurrencyStamp",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "EmergencyTokenExpiresAtUtc",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "EmergencyTokenIssuedAtUtc",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "EmergencyTokenRevokedReason",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "IsEmergencyTokenRevoked",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "ArchivedAtUtc",
                table: "PatientAllergies");

            migrationBuilder.DropColumn(
                name: "ArchivedByUserId",
                table: "PatientAllergies");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "PatientAllergies");

            migrationBuilder.DropColumn(
                name: "ArchivedAtUtc",
                table: "CurrentMedications");

            migrationBuilder.DropColumn(
                name: "ArchivedByUserId",
                table: "CurrentMedications");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "CurrentMedications");

            migrationBuilder.DropColumn(
                name: "IsVerified",
                table: "CurrentMedications");

            migrationBuilder.DropColumn(
                name: "ArchivedAtUtc",
                table: "ChronicConditions");

            migrationBuilder.DropColumn(
                name: "ArchivedByUserId",
                table: "ChronicConditions");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "ChronicConditions");

            migrationBuilder.DropColumn(
                name: "IsVerified",
                table: "ChronicConditions");
        }
    }
}

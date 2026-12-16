using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediLink.Migrations
{
    /// <inheritdoc />
    public partial class AddEmergencyIntakeAndTemporaryCases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IntakeContext",
                table: "Encounters",
                type: "TEXT",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsEmergencyIntake",
                table: "Encounters",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RecordedByRole",
                table: "Encounters",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "TemporaryEmergencyCases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TempCaseNumber = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    HospitalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: false),
                    CreatedByRole = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    IdentityStatus = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    ApproximateLabel = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    EstimatedAgeOrDobNote = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    Gender = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    TriageChiefComplaint = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    ActiveCareContext = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    InitialCareNotes = table.Column<string>(type: "TEXT", maxLength: 1500, nullable: true),
                    IsResolved = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TemporaryEmergencyCases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TemporaryEmergencyCases_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TemporaryEmergencyCases_Hospitals_HospitalId",
                        column: x => x.HospitalId,
                        principalTable: "Hospitals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TemporaryEmergencyCases_CreatedByUserId",
                table: "TemporaryEmergencyCases",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_TemporaryEmergencyCases_HospitalId",
                table: "TemporaryEmergencyCases",
                column: "HospitalId");

            migrationBuilder.CreateIndex(
                name: "IX_TemporaryEmergencyCases_TempCaseNumber",
                table: "TemporaryEmergencyCases",
                column: "TempCaseNumber",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TemporaryEmergencyCases");

            migrationBuilder.DropColumn(
                name: "IntakeContext",
                table: "Encounters");

            migrationBuilder.DropColumn(
                name: "IsEmergencyIntake",
                table: "Encounters");

            migrationBuilder.DropColumn(
                name: "RecordedByRole",
                table: "Encounters");
        }
    }
}

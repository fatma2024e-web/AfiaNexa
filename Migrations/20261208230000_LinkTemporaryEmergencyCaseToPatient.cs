using MediLink.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MediLink.Migrations;

[DbContext(typeof(MediLinkDbContext))]
[Migration("20261208230000_LinkTemporaryEmergencyCaseToPatient")]
public partial class LinkTemporaryEmergencyCaseToPatient : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE "__new_TemporaryEmergencyCases" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_TemporaryEmergencyCases" PRIMARY KEY,
                "TempCaseNumber" TEXT NOT NULL,
                "HospitalId" TEXT NOT NULL,
                "CreatedByUserId" TEXT NOT NULL,
                "CreatedByRole" TEXT NOT NULL,
                "IdentityStatus" TEXT NOT NULL,
                "ApproximateLabel" TEXT NOT NULL,
                "EstimatedAgeOrDobNote" TEXT NULL,
                "Gender" TEXT NOT NULL,
                "TriageChiefComplaint" TEXT NOT NULL,
                "ActiveCareContext" TEXT NOT NULL,
                "InitialCareNotes" TEXT NULL,
                "IsResolved" INTEGER NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                "LinkedPatientId" TEXT NULL,
                CONSTRAINT "FK_TemporaryEmergencyCases_AspNetUsers_CreatedByUserId"
                    FOREIGN KEY ("CreatedByUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_TemporaryEmergencyCases_Hospitals_HospitalId"
                    FOREIGN KEY ("HospitalId") REFERENCES "Hospitals" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_TemporaryEmergencyCases_Patients_LinkedPatientId"
                    FOREIGN KEY ("LinkedPatientId") REFERENCES "Patients" ("Id") ON DELETE RESTRICT
            );

            INSERT INTO "__new_TemporaryEmergencyCases" (
                "Id", "TempCaseNumber", "HospitalId", "CreatedByUserId", "CreatedByRole",
                "IdentityStatus", "ApproximateLabel", "EstimatedAgeOrDobNote", "Gender",
                "TriageChiefComplaint", "ActiveCareContext", "InitialCareNotes", "IsResolved", "CreatedAtUtc")
            SELECT "Id", "TempCaseNumber", "HospitalId", "CreatedByUserId", "CreatedByRole",
                "IdentityStatus", "ApproximateLabel", "EstimatedAgeOrDobNote", "Gender",
                "TriageChiefComplaint", "ActiveCareContext", "InitialCareNotes", "IsResolved", "CreatedAtUtc"
            FROM "TemporaryEmergencyCases";

            DROP TABLE "TemporaryEmergencyCases";
            ALTER TABLE "__new_TemporaryEmergencyCases" RENAME TO "TemporaryEmergencyCases";

            CREATE INDEX "IX_TemporaryEmergencyCases_CreatedByUserId" ON "TemporaryEmergencyCases" ("CreatedByUserId");
            CREATE INDEX "IX_TemporaryEmergencyCases_HospitalId" ON "TemporaryEmergencyCases" ("HospitalId");
            CREATE INDEX "IX_TemporaryEmergencyCases_LinkedPatientId" ON "TemporaryEmergencyCases" ("LinkedPatientId");
            CREATE UNIQUE INDEX "IX_TemporaryEmergencyCases_TempCaseNumber" ON "TemporaryEmergencyCases" ("TempCaseNumber");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE "__old_TemporaryEmergencyCases" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_TemporaryEmergencyCases" PRIMARY KEY,
                "TempCaseNumber" TEXT NOT NULL,
                "HospitalId" TEXT NOT NULL,
                "CreatedByUserId" TEXT NOT NULL,
                "CreatedByRole" TEXT NOT NULL,
                "IdentityStatus" TEXT NOT NULL,
                "ApproximateLabel" TEXT NOT NULL,
                "EstimatedAgeOrDobNote" TEXT NULL,
                "Gender" TEXT NOT NULL,
                "TriageChiefComplaint" TEXT NOT NULL,
                "ActiveCareContext" TEXT NOT NULL,
                "InitialCareNotes" TEXT NULL,
                "IsResolved" INTEGER NOT NULL,
                "CreatedAtUtc" TEXT NOT NULL,
                CONSTRAINT "FK_TemporaryEmergencyCases_AspNetUsers_CreatedByUserId"
                    FOREIGN KEY ("CreatedByUserId") REFERENCES "AspNetUsers" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_TemporaryEmergencyCases_Hospitals_HospitalId"
                    FOREIGN KEY ("HospitalId") REFERENCES "Hospitals" ("Id") ON DELETE RESTRICT
            );

            INSERT INTO "__old_TemporaryEmergencyCases" (
                "Id", "TempCaseNumber", "HospitalId", "CreatedByUserId", "CreatedByRole",
                "IdentityStatus", "ApproximateLabel", "EstimatedAgeOrDobNote", "Gender",
                "TriageChiefComplaint", "ActiveCareContext", "InitialCareNotes", "IsResolved", "CreatedAtUtc")
            SELECT "Id", "TempCaseNumber", "HospitalId", "CreatedByUserId", "CreatedByRole",
                "IdentityStatus", "ApproximateLabel", "EstimatedAgeOrDobNote", "Gender",
                "TriageChiefComplaint", "ActiveCareContext", "InitialCareNotes", "IsResolved", "CreatedAtUtc"
            FROM "TemporaryEmergencyCases";

            DROP TABLE "TemporaryEmergencyCases";
            ALTER TABLE "__old_TemporaryEmergencyCases" RENAME TO "TemporaryEmergencyCases";

            CREATE INDEX "IX_TemporaryEmergencyCases_CreatedByUserId" ON "TemporaryEmergencyCases" ("CreatedByUserId");
            CREATE INDEX "IX_TemporaryEmergencyCases_HospitalId" ON "TemporaryEmergencyCases" ("HospitalId");
            CREATE UNIQUE INDEX "IX_TemporaryEmergencyCases_TempCaseNumber" ON "TemporaryEmergencyCases" ("TempCaseNumber");
            """);
    }
}

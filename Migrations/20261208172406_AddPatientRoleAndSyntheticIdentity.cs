using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediLink.Migrations
{
    /// <inheritdoc />
    public partial class AddPatientRoleAndSyntheticIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AccountActivatedAtUtc",
                table: "Patients",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AccountActivatedByUserId",
                table: "Patients",
                type: "TEXT",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LinkedUserId",
                table: "Patients",
                type: "TEXT",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SyntheticIdentityNumber",
                table: "Patients",
                type: "TEXT",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Patients_LinkedUserId",
                table: "Patients",
                column: "LinkedUserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Patients_SyntheticIdentityNumber",
                table: "Patients",
                column: "SyntheticIdentityNumber",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Patients_AspNetUsers_LinkedUserId",
                table: "Patients",
                column: "LinkedUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Patients_AspNetUsers_LinkedUserId",
                table: "Patients");

            migrationBuilder.DropIndex(
                name: "IX_Patients_LinkedUserId",
                table: "Patients");

            migrationBuilder.DropIndex(
                name: "IX_Patients_SyntheticIdentityNumber",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "AccountActivatedAtUtc",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "AccountActivatedByUserId",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "LinkedUserId",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "SyntheticIdentityNumber",
                table: "Patients");
        }
    }
}

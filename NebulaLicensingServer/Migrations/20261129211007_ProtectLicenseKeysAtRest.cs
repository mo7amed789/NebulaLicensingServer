using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NebulaLicensingServer.Migrations
{
    /// <inheritdoc />
    public partial class ProtectLicenseKeysAtRest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Licenses_LicenseKey",
                table: "Licenses");

            migrationBuilder.AlterColumn<string>(
                name: "LicenseKey",
                table: "Licenses",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AddColumn<string>(
                name: "LicenseKeyHash",
                table: "Licenses",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LicenseKeyPrefix",
                table: "Licenses",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Licenses_LicenseKeyHash",
                table: "Licenses",
                column: "LicenseKeyHash",
                unique: true,
                filter: "[LicenseKeyHash] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Licenses_LicenseKeyHash",
                table: "Licenses");

            migrationBuilder.DropColumn(
                name: "LicenseKeyHash",
                table: "Licenses");

            migrationBuilder.DropColumn(
                name: "LicenseKeyPrefix",
                table: "Licenses");

            migrationBuilder.AlterColumn<string>(
                name: "LicenseKey",
                table: "Licenses",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(256)",
                oldMaxLength: 256);

            migrationBuilder.CreateIndex(
                name: "IX_Licenses_LicenseKey",
                table: "Licenses",
                column: "LicenseKey",
                unique: true);
        }
    }
}

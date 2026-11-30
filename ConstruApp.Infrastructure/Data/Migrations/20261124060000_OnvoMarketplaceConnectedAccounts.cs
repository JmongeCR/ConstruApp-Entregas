using ConstruApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConstruApp.Infrastructure.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261124060000_OnvoMarketplaceConnectedAccounts")]
public partial class OnvoMarketplaceConnectedAccounts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "OnvoAccountSyncUtc",
            table: "PerfilesConstructor",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "OnvoConnectedAccountId",
            table: "PerfilesConstructor",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "OnvoConnectedAccountStatus",
            table: "PerfilesConstructor",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_PerfilesConstructor_OnvoConnectedAccountId",
            table: "PerfilesConstructor",
            column: "OnvoConnectedAccountId",
            unique: true,
            filter: "[OnvoConnectedAccountId] IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_PerfilesConstructor_OnvoConnectedAccountId",
            table: "PerfilesConstructor");

        migrationBuilder.DropColumn(name: "OnvoAccountSyncUtc", table: "PerfilesConstructor");
        migrationBuilder.DropColumn(name: "OnvoConnectedAccountId", table: "PerfilesConstructor");
        migrationBuilder.DropColumn(name: "OnvoConnectedAccountStatus", table: "PerfilesConstructor");
    }
}

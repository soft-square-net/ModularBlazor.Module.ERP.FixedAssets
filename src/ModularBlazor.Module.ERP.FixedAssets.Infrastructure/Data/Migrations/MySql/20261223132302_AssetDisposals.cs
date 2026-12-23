using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.FixedAssets.Infrastructure.Data.Migrations.MySql
{
    /// <inheritdoc />
    public partial class AssetDisposals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_fixedassets_asset_disposals",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    AssetNumber = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    ClassCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Kind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Currency = table.Column<string>(type: "varchar(3)", maxLength: 3, nullable: false),
                    Cost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Accumulated = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CatchUp = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Proceeds = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Note = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    LedgerStatus = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    LedgerAttempt = table.Column<int>(type: "int", nullable: false),
                    LedgerEntry = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true),
                    LedgerCode = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true),
                    LedgerReason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_fixedassets_asset_disposals", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_erp_fixedassets_asset_disposals_TenantId",
                table: "erp_fixedassets_asset_disposals",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_fixedassets_asset_disposals_TenantId_CompanyCode_AssetNu~",
                table: "erp_fixedassets_asset_disposals",
                columns: new[] { "TenantId", "CompanyCode", "AssetNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_fixedassets_asset_disposals");
        }
    }
}

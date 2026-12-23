using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.FixedAssets.Infrastructure.Data.Migrations.Oracle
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
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    AssetNumber = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    ClassCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Kind = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Date = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    Currency = table.Column<string>(type: "NVARCHAR2(3)", maxLength: 3, nullable: false),
                    Cost = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    Accumulated = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CatchUp = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    Proceeds = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    Note = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LedgerStatus = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    LedgerAttempt = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LedgerEntry = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    LedgerCode = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    LedgerReason = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_fixedassets_asset_disposals", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_fixedassets_asset_disposals_TenantId",
                table: "erp_fixedassets_asset_disposals",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_fixedassets_asset_disposals_TenantId_CompanyCode_AssetNumber",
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

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.FixedAssets.Infrastructure.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class DepreciationRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "depreciation_runs",
                schema: "erp_fixedassets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    CalculatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CalculatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ApprovedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    LedgerStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LedgerAttempt = table.Column<int>(type: "int", nullable: false),
                    LedgerEntry = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    LedgerCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    LedgerReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_depreciation_runs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "depreciation_lines",
                schema: "erp_fixedassets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AssetNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ClassCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AccumulatedAfter = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RunId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_depreciation_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_depreciation_lines_depreciation_runs_RunId",
                        column: x => x.RunId,
                        principalSchema: "erp_fixedassets",
                        principalTable: "depreciation_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_depreciation_lines_RunId_AssetNumber",
                schema: "erp_fixedassets",
                table: "depreciation_lines",
                columns: new[] { "RunId", "AssetNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_depreciation_runs_TenantId",
                schema: "erp_fixedassets",
                table: "depreciation_runs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_depreciation_runs_TenantId_CompanyCode_Year_Month",
                schema: "erp_fixedassets",
                table: "depreciation_runs",
                columns: new[] { "TenantId", "CompanyCode", "Year", "Month" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "depreciation_lines",
                schema: "erp_fixedassets");

            migrationBuilder.DropTable(
                name: "depreciation_runs",
                schema: "erp_fixedassets");
        }
    }
}

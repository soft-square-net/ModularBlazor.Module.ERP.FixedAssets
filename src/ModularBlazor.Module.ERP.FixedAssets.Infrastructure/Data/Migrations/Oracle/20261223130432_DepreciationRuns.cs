using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.FixedAssets.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class DepreciationRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_fixedassets_depreciation_runs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Year = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Month = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Status = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Currency = table.Column<string>(type: "NVARCHAR2(3)", maxLength: 3, nullable: false),
                    CalculatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    CalculatedBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    ApprovedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    ApprovedBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LedgerStatus = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    LedgerAttempt = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LedgerEntry = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    LedgerCode = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    LedgerReason = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_fixedassets_depreciation_runs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "depreciation_lines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    AssetNumber = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    ClassCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Amount = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    AccumulatedAfter = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    RunId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_depreciation_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_depreciation_lines_erp_fixedassets_depreciation_runs_RunId",
                        column: x => x.RunId,
                        principalTable: "erp_fixedassets_depreciation_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_depreciation_lines_RunId_AssetNumber",
                table: "depreciation_lines",
                columns: new[] { "RunId", "AssetNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_fixedassets_depreciation_runs_TenantId",
                table: "erp_fixedassets_depreciation_runs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_fixedassets_depreciation_runs_TenantId_CompanyCode_Year_Month",
                table: "erp_fixedassets_depreciation_runs",
                columns: new[] { "TenantId", "CompanyCode", "Year", "Month" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "depreciation_lines");

            migrationBuilder.DropTable(
                name: "erp_fixedassets_depreciation_runs");
        }
    }
}

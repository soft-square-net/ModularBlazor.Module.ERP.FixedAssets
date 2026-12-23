using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.FixedAssets.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AssetDisposals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "asset_disposals",
                schema: "erp_fixedassets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AssetNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ClassCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    Cost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Accumulated = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CatchUp = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Proceeds = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    LedgerStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    LedgerAttempt = table.Column<int>(type: "integer", nullable: false),
                    LedgerEntry = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LedgerCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LedgerReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_asset_disposals", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_asset_disposals_TenantId",
                schema: "erp_fixedassets",
                table: "asset_disposals",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_asset_disposals_TenantId_CompanyCode_AssetNumber",
                schema: "erp_fixedassets",
                table: "asset_disposals",
                columns: new[] { "TenantId", "CompanyCode", "AssetNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "asset_disposals",
                schema: "erp_fixedassets");
        }
    }
}

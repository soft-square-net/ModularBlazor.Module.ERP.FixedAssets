using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.FixedAssets.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AssetRegister : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_fixedassets_asset_classes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Method = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LifeMonths = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RatePercent = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_fixedassets_asset_classes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_fixedassets_assets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Number = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    ClassCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Cost = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    ResidualValue = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    InServiceDate = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    Method = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LifeMonths = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RatePercent = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    Location = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    Reference = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    Status = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_fixedassets_assets", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_fixedassets_asset_classes_TenantId",
                table: "erp_fixedassets_asset_classes",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_fixedassets_asset_classes_TenantId_CompanyCode_Code",
                table: "erp_fixedassets_asset_classes",
                columns: new[] { "TenantId", "CompanyCode", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_fixedassets_assets_TenantId",
                table: "erp_fixedassets_assets",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_fixedassets_assets_TenantId_CompanyCode_Number",
                table: "erp_fixedassets_assets",
                columns: new[] { "TenantId", "CompanyCode", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_fixedassets_asset_classes");

            migrationBuilder.DropTable(
                name: "erp_fixedassets_assets");
        }
    }
}

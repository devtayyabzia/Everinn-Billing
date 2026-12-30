using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ApplicationModules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ModuleId",
                table: "ApplicationFeatures",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "ApplicationModules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    IsMandatory = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationModules", x => x.Id);
                    table.UniqueConstraint("AK_ApplicationModules_Id_ApplicationId", x => new { x.Id, x.ApplicationId });
                    table.ForeignKey(
                        name: "FK_ApplicationModules_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ApplicationModuleDependencies",
                columns: table => new
                {
                    ModuleId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequiredModuleId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationModuleDependencies", x => new { x.ModuleId, x.RequiredModuleId });
                    table.CheckConstraint("CK_ApplicationModuleDependencies_Self", "\"ModuleId\" <> \"RequiredModuleId\"");
                    table.ForeignKey(
                        name: "FK_ApplicationModuleDependencies_ApplicationModules_ModuleId_A~",
                        columns: x => new { x.ModuleId, x.ApplicationId },
                        principalTable: "ApplicationModules",
                        principalColumns: new[] { "Id", "ApplicationId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ApplicationModuleDependencies_ApplicationModules_RequiredMo~",
                        columns: x => new { x.RequiredModuleId, x.ApplicationId },
                        principalTable: "ApplicationModules",
                        principalColumns: new[] { "Id", "ApplicationId" },
                        onDelete: ReferentialAction.Restrict);
                });

            // Existing features start in their application's always-included module. The applications seeder adds the other
            // modules at startup and moves each feature to its own.
            migrationBuilder.Sql("""
                INSERT INTO "ApplicationModules" ("Id", "ApplicationId", "Code", "Name", "Description", "IsMandatory", "SortOrder")
                SELECT
                    CASE "Id"
                        WHEN '4f8c2a10-6b3e-4d91-9c27-1a5e8f0b2d44' THEN '3cd4cbb4-7015-46d8-ae53-c36fa128a010'::uuid
                        WHEN '7c1e9b32-0d54-4a68-b7f1-3e6a9c2d8f10' THEN '0ddb86cc-b267-46d8-be57-f47b00129185'::uuid
                        WHEN '9e2d4c76-5a18-4f03-8b6e-2c7d1a9f4e55' THEN 'e49bcdcd-d101-4917-a018-dca5f46403c5'::uuid
                        ELSE gen_random_uuid()
                    END,
                    "Id",
                    CASE "Id" WHEN '4f8c2a10-6b3e-4d91-9c27-1a5e8f0b2d44' THEN 'core' ELSE 'app' END,
                    CASE "Id" WHEN '4f8c2a10-6b3e-4d91-9c27-1a5e8f0b2d44' THEN 'Core' ELSE 'App' END,
                    '', TRUE, 0
                FROM "Applications";

                UPDATE "ApplicationFeatures" feature
                SET "ModuleId" = module."Id"
                FROM "ApplicationModules" module
                WHERE module."ApplicationId" = feature."ApplicationId";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationFeatures_ModuleId_ApplicationId",
                table: "ApplicationFeatures",
                columns: new[] { "ModuleId", "ApplicationId" });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationModuleDependencies_ModuleId_ApplicationId",
                table: "ApplicationModuleDependencies",
                columns: new[] { "ModuleId", "ApplicationId" });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationModuleDependencies_RequiredModuleId_ApplicationId",
                table: "ApplicationModuleDependencies",
                columns: new[] { "RequiredModuleId", "ApplicationId" });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationModules_ApplicationId_Code",
                table: "ApplicationModules",
                columns: new[] { "ApplicationId", "Code" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ApplicationFeatures_ApplicationModules_ModuleId_Application~",
                table: "ApplicationFeatures",
                columns: new[] { "ModuleId", "ApplicationId" },
                principalTable: "ApplicationModules",
                principalColumns: new[] { "Id", "ApplicationId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ApplicationFeatures_ApplicationModules_ModuleId_Application~",
                table: "ApplicationFeatures");

            migrationBuilder.DropTable(
                name: "ApplicationModuleDependencies");

            migrationBuilder.DropTable(
                name: "ApplicationModules");

            migrationBuilder.DropIndex(
                name: "IX_ApplicationFeatures_ModuleId_ApplicationId",
                table: "ApplicationFeatures");

            migrationBuilder.DropColumn(
                name: "ModuleId",
                table: "ApplicationFeatures");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ModulePrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BillingPlanPriceModules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingPlanPriceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ModuleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingPlanPriceModules", x => x.Id);
                    table.CheckConstraint("CK_BillingPlanPriceModules_Amount", "\"Amount\" >= 0");
                    table.ForeignKey(
                        name: "FK_BillingPlanPriceModules_ApplicationModules_ModuleId",
                        column: x => x.ModuleId,
                        principalTable: "ApplicationModules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingPlanPriceModules_BillingPlanPrices_BillingPlanPriceId",
                        column: x => x.BillingPlanPriceId,
                        principalTable: "BillingPlanPrices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPriceModules_BillingPlanPriceId_ModuleId",
                table: "BillingPlanPriceModules",
                columns: new[] { "BillingPlanPriceId", "ModuleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPriceModules_ModuleId",
                table: "BillingPlanPriceModules",
                column: "ModuleId");

            // "Per seat" (0) was only a label: every plan charged one amount, whatever the number of seats. That is what a
            // bundle (1) is now, so relabelling keeps what everyone pays. The module prices are filled in at startup.
            migrationBuilder.Sql("""
                UPDATE "BillingPlanVersions" SET "SeatBillingModel" = 1 WHERE "SeatBillingModel" = 0;
                UPDATE "SubscriptionPlanFeatures" SET "SeatBillingModel" = 1 WHERE "SeatBillingModel" = 0;
                """);

            // Plans no longer sell packs of anything but users. Running subscriptions keep their copy until they renew.
            migrationBuilder.Sql("""
                DELETE FROM "BillingPlanPriceFeatureExtras" extra
                USING "BillingPlanFeatures" plan_feature, "ApplicationFeatures" feature
                WHERE plan_feature."Id" = extra."BillingPlanFeatureId"
                    AND feature."Id" = plan_feature."ApplicationFeatureId"
                    AND feature."Code" <> 'users';

                UPDATE "BillingPlanFeatures" plan_feature
                SET "MaxAdditionalQuantity" = 0, "AdditionalQuantityStep" = 1
                FROM "ApplicationFeatures" feature
                WHERE feature."Id" = plan_feature."ApplicationFeatureId"
                    AND feature."Code" <> 'users'
                    AND (plan_feature."MaxAdditionalQuantity" <> 0 OR plan_feature."AdditionalQuantityStep" <> 1);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BillingPlanPriceModules");
        }
    }
}

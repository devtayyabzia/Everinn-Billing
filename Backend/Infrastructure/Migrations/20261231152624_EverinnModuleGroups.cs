using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EverinnModuleGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Core is replaced by Miscellaneous, which keeps its row. What Core cost moves to Employee Management, so no plan's total
            // changes. The seeder renames the modules and features and moves features between modules at startup.
            migrationBuilder.Sql("""
                UPDATE "BillingPlanPriceModules" employees SET "Amount" = employees."Amount" + core."Amount"
                FROM "BillingPlanPriceModules" core
                WHERE core."BillingPlanPriceId" = employees."BillingPlanPriceId"
                    AND employees."ModuleId" = '633870fd-36be-4c41-b370-02fcbc56d6df' AND core."ModuleId" = '3cd4cbb4-7015-46d8-ae53-c36fa128a010';

                UPDATE "BillingPlanPriceModules" core SET "Amount" = 0
                FROM "BillingPlanPriceModules" employees
                WHERE core."BillingPlanPriceId" = employees."BillingPlanPriceId"
                    AND employees."ModuleId" = '633870fd-36be-4c41-b370-02fcbc56d6df' AND core."ModuleId" = '3cd4cbb4-7015-46d8-ae53-c36fa128a010';
                """);

            // The single Integrations feature becomes TimeLinks Integration. Whoever had it keeps the other integrations as
            // features of their own; ZKTeco only with Attendance, which it can't work without.
            migrationBuilder.Sql("""
                INSERT INTO "ApplicationFeatures" ("Id", "ApplicationId", "ModuleId", "Code", "Name", "Description", "Kind", "UnitLabel", "IsMandatory", "SortOrder", "IsDisabled")
                SELECT added.id::uuid, old."ApplicationId", old."ModuleId", added.code, added.name, '', old."Kind", old."UnitLabel", false, old."SortOrder", false
                FROM "ApplicationFeatures" old
                CROSS JOIN (VALUES
                    ('5d0c8a3e-91b7-4f26-8e4d-7a2b6c1f0e93', 'google_calendar_integration', 'Google Calendar Integration'),
                    ('a7e4f912-3c5b-4d80-b6a9-0f8d2e7c4b15', 'mattermost_integration', 'Mattermost Integration'),
                    ('e2b96d74-08fa-4c13-9d57-6b3e1a8f5c20', 'zkteco_integration', 'ZKTeco Integration')) AS added (id, code, name)
                WHERE old."Id" = 'fc102d41-8cd0-4d5b-bc0c-6531c5b20cd3';

                INSERT INTO "BillingPlanFeatures" ("Id", "ApplicationFeatureId", "IsEnabled", "ApplicationId", "BillingPlanApplicationId", "IsUnlimited", "Quantity", "MaxAdditionalQuantity", "AdditionalQuantityStep")
                SELECT gen_random_uuid(), added."Id",
                    old."IsEnabled" AND (added."Id" <> 'e2b96d74-08fa-4c13-9d57-6b3e1a8f5c20' OR EXISTS (
                        SELECT 1 FROM "BillingPlanFeatures" attendance
                        WHERE attendance."BillingPlanApplicationId" = old."BillingPlanApplicationId" AND attendance."ApplicationFeatureId" = 'f1f97683-73ad-43ad-b725-1009f6a9e8a1' AND attendance."IsEnabled")),
                    old."ApplicationId", old."BillingPlanApplicationId", old."IsUnlimited", old."Quantity", old."MaxAdditionalQuantity", old."AdditionalQuantityStep"
                FROM "BillingPlanFeatures" old
                CROSS JOIN "ApplicationFeatures" added
                WHERE old."ApplicationFeatureId" = 'fc102d41-8cd0-4d5b-bc0c-6531c5b20cd3' AND added."Id" IN ('5d0c8a3e-91b7-4f26-8e4d-7a2b6c1f0e93', 'a7e4f912-3c5b-4d80-b6a9-0f8d2e7c4b15', 'e2b96d74-08fa-4c13-9d57-6b3e1a8f5c20');

                INSERT INTO "SubscriptionPlanFeatures" ("Id", "ApplicationFeatureId", "IsEnabled", "ApplicationId", "SubscriptionPlanApplicationId", "TenantId", "TenantSubscriptionId", "SeatBillingModel", "IsUnlimited", "Quantity", "MaxAdditionalQuantity", "AdditionalQuantityStep")
                SELECT gen_random_uuid(), added."Id",
                    old."IsEnabled" AND (added."Id" <> 'e2b96d74-08fa-4c13-9d57-6b3e1a8f5c20' OR EXISTS (
                        SELECT 1 FROM "SubscriptionPlanFeatures" attendance
                        WHERE attendance."SubscriptionPlanApplicationId" = old."SubscriptionPlanApplicationId" AND attendance."ApplicationFeatureId" = 'f1f97683-73ad-43ad-b725-1009f6a9e8a1' AND attendance."IsEnabled")),
                    old."ApplicationId", old."SubscriptionPlanApplicationId", old."TenantId", old."TenantSubscriptionId", old."SeatBillingModel", old."IsUnlimited", old."Quantity", old."MaxAdditionalQuantity", old."AdditionalQuantityStep"
                FROM "SubscriptionPlanFeatures" old
                CROSS JOIN "ApplicationFeatures" added
                WHERE old."ApplicationFeatureId" = 'fc102d41-8cd0-4d5b-bc0c-6531c5b20cd3' AND added."Id" IN ('5d0c8a3e-91b7-4f26-8e4d-7a2b6c1f0e93', 'a7e4f912-3c5b-4d80-b6a9-0f8d2e7c4b15', 'e2b96d74-08fa-4c13-9d57-6b3e1a8f5c20');
                """);

            // Employee Records is now part of Employees, the counted feature that was called Users. It was only a switch that
            // every plan had on, so its rows hold nothing to keep; anything else that points at it moves to Employees.
            migrationBuilder.Sql("""
                UPDATE "ApplicationFeatureHistory" SET "ApplicationFeatureId" = 'b3f1c6a2-8d47-4e15-9a0c-5e2d7f4b1a91' WHERE "ApplicationFeatureId" = '8e042be7-2d9d-4623-8606-24ec52ace582';
                UPDATE "BillingPlanPresentationItems" SET "ApplicationFeatureId" = 'b3f1c6a2-8d47-4e15-9a0c-5e2d7f4b1a91' WHERE "ApplicationFeatureId" = '8e042be7-2d9d-4623-8606-24ec52ace582';
                DELETE FROM "BillingPlanFeatures" WHERE "ApplicationFeatureId" = '8e042be7-2d9d-4623-8606-24ec52ace582';
                DELETE FROM "SubscriptionPlanFeatures" WHERE "ApplicationFeatureId" = '8e042be7-2d9d-4623-8606-24ec52ace582';
                DELETE FROM "ApplicationFeatures" WHERE "Id" = '8e042be7-2d9d-4623-8606-24ec52ace582';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Only data changed, and which amount came from Core is not kept, so there is nothing to undo.
        }
    }
}

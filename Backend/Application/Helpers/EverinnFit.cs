using Billing.Application.DTO;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.Application.Helpers;

/// <summary>Whether what Everinn already uses is covered by what the organization has: the plan plus the extras it has paid for.</summary>
public static class EverinnFit
{
    /// <param name="subscription">Loaded with its plan copy and extras; null when there is none.</param>
    /// <param name="usage">Units in use, by feature code.</param>
    public static List<EverinnFeatureUsageDto> Compare(
        ProductApplication everinn, TenantSubscription? subscription, IReadOnlyDictionary<string, int> usage)
    {
        var planApplication = subscription?.PlanApplications.FirstOrDefault(item => item.ApplicationId == everinn.Id);
        var isUnrestricted = subscription?.BillingPlanVersion.Plan.IsUnrestricted == true;

        var rows = new List<EverinnFeatureUsageDto>();
        foreach (var feature in everinn.Features.OrderBy(FeatureModules.OrderOf).ThenBy(item => item.SortOrder))
        {
            if (!usage.TryGetValue(feature.Code, out var used))
                continue;
            var row = new EverinnFeatureUsageDto { ApplicationFeatureId = feature.Id, Name = feature.Name, ModuleName = FeatureModules.NameOf(feature), Used = used, Fits = true };
            rows.Add(row);
            if (isUnrestricted)
            {
                row.InPlan = true;
                row.IsUnlimited = true;
                continue;
            }

            // A feature the plan leaves out is not checked, as when choosing a plan.
            var planFeature = planApplication?.Features.FirstOrDefault(item => item.ApplicationFeatureId == feature.Id && item.IsEnabled);
            if (planFeature == null)
                continue;
            row.InPlan = true;
            row.IsUnlimited = planFeature.IsUnlimited;
            if (planFeature.IsUnlimited)
                continue;

            var paidExtras = subscription!.FeatureAdjustments
                .Where(extra => extra.ApplicationFeatureId == feature.Id && extra.Status == FeatureAdjustmentStatus.Active)
                .Sum(extra => extra.Quantity);
            row.Included = planFeature.Quantity ?? 0;
            // A per-seat plan without a cap has no maximum worth showing.
            row.Max = planFeature.MaxAdditionalQuantity >= PlanPriceAmounts.NoSeatCap ? null : row.Included + planFeature.MaxAdditionalQuantity;
            row.Limit = row.Included + paidExtras;
            row.Fits = used <= row.Limit;

            var limit = new FeatureLimit(planFeature.Quantity, planFeature.IsUnlimited, planFeature.MaxAdditionalQuantity, planFeature.AdditionalQuantityStep);
            var needed = BillingPricing.ExtraUnitsFor(limit, used);
            if (!row.Fits && needed.Fits)
                row.ExtraNeeded = needed.Units - paidExtras;
        }
        return rows;
    }

    /// <returns>Why this feature stops the organization being linked; null when it fits.</returns>
    public static string? Problem(EverinnFeatureUsageDto row)
    {
        if (row.Fits)
            return null;
        return row.ExtraNeeded > 0
            ? $"{row.Name}: {row.Used} in use, but this organization has {row.Limit}. Buy at least {row.ExtraNeeded} extra first."
            : $"{row.Name}: {row.Used} in use, but this plan allows at most {row.Max}.";
    }
}

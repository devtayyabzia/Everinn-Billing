using Billing.Application.DTO;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.Application.Helpers;

/// <summary>Compares an application's current usage with a plan.</summary>
public static class UsageExtras
{
    /// <param name="usage">Units in use, by feature code.</param>
    /// <returns>Extras by application feature, or null when the usage is above what the plan allows with every extra bought.</returns>
    public static Dictionary<Guid, int>? Needed(
        BillingPlanVersion version, ProductApplication application, IReadOnlyDictionary<string, int> usage)
    {
        var needed = new Dictionary<Guid, int>();
        foreach (var (planFeature, _, used) in FeaturesInUse(version, application, usage))
        {
            var extra = ExtraUnitsFor(planFeature, used);
            if (!extra.Fits)
                return null;
            if (extra.Units > 0)
                needed[planFeature.ApplicationFeatureId] = extra.Units;
        }
        return needed;
    }

    /// <param name="usage">Units in use, by feature code.</param>
    /// <returns>One message for each feature whose usage is above the plan with the chosen extras. Empty when it all fits.</returns>
    public static List<string> FindProblems(
        BillingPlanVersion version, ProductApplication application, IReadOnlyDictionary<string, int> usage,
        IReadOnlyCollection<OrganizationExtraRequest> chosenExtras)
        => FindProblemsByModule(version, application, usage, chosenExtras).SelectMany(module => module.Errors).ToList();

    /// <summary>The same messages under their modules, in module order. A module with none is left out.</summary>
    public static List<FitCheckModuleDto> FindProblemsByModule(
        BillingPlanVersion version, ProductApplication application, IReadOnlyDictionary<string, int> usage,
        IReadOnlyCollection<OrganizationExtraRequest> chosenExtras)
    {
        var modules = new List<FitCheckModuleDto>();
        var inModuleOrder = FeaturesInUse(version, application, usage)
            .OrderBy(item => FeatureModules.OrderOf(item.Feature))
            .ThenBy(item => item.Feature.SortOrder);
        foreach (var (planFeature, feature, used) in inModuleOrder)
        {
            var needed = ExtraUnitsFor(planFeature, used);
            var chosen = chosenExtras.Where(extra => extra.ApplicationFeatureId == feature.Id).Sum(extra => extra.Quantity);

            string problem;
            if (!needed.Fits)
                problem = $"{feature.Name}: {used} in use, but this plan allows at most {planFeature.Quantity + planFeature.MaxAdditionalQuantity}.";
            else if (chosen < needed.Units)
                problem = $"{feature.Name}: {used} in use, but this plan includes {planFeature.Quantity}. Add at least {needed.Units} extra.";
            else
                continue;

            var name = FeatureModules.NameOf(feature);
            if (modules.LastOrDefault()?.Name != name)
                modules.Add(new FitCheckModuleDto { Name = name });
            modules[^1].Errors.Add(problem);
        }
        return modules;
    }

    #region Private helpers

    // The switched-on features of the plan that the application reported usage for.
    private static IEnumerable<(BillingPlanFeature PlanFeature, ApplicationFeature Feature, int Used)> FeaturesInUse(
        BillingPlanVersion version, ProductApplication application, IReadOnlyDictionary<string, int> usage)
    {
        var planFeatures = version.Applications
            .Where(item => item.ApplicationId == application.Id)
            .SelectMany(item => item.Features)
            .Where(item => item.IsEnabled);

        foreach (var planFeature in planFeatures)
        {
            var feature = application.Features.FirstOrDefault(item => item.Id == planFeature.ApplicationFeatureId);
            if (feature != null && usage.TryGetValue(feature.Code, out var used))
                yield return (planFeature, feature, used);
        }
    }

    private static ExtraUnits ExtraUnitsFor(BillingPlanFeature planFeature, int used)
    {
        var limit = new FeatureLimit(
            planFeature.Quantity, planFeature.IsUnlimited, planFeature.MaxAdditionalQuantity, planFeature.AdditionalQuantityStep);
        return BillingPricing.ExtraUnitsFor(limit, used);
    }

    #endregion
}

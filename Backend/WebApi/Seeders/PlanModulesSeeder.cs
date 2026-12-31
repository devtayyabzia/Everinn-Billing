using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Billing.WebApi.Seeders;

/// <summary>
/// Switches on the mandatory features that plans and current subscriptions lack, so a mandatory feature added to a module
/// in code reaches everyone who already has that module. It only switches features on, and never changes a total or a limit.
/// Then gives a price to modules that plan prices lack, without changing what any plan costs.
/// Runs after the applications seeder.
/// </summary>
public static class PlanModulesSeeder
{
    public static void SeedPlanModules(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        Seed(scope.ServiceProvider.GetRequiredService<AppDbContext>(), scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(PlanModulesSeeder)));
    }

    public static void Seed(AppDbContext context, ILogger logger)
    {
        var catalog = context.Applications.AsNoTracking().AsSplitQuery()
            .Include(application => application.Modules).ThenInclude(module => module.Dependencies)
            .Include(application => application.Features)
            .ToDictionary(application => application.Id);

        var planApplications = context.BillingPlanApplications
            .Include(application => application.Features)
            .Where(application => application.Version.IsCurrent && !application.Version.Plan.IsUnrestricted)
            .ToList();
        foreach (var planApplication in planApplications)
        {
            var enabled = planApplication.Features.Where(feature => feature.IsEnabled).Select(feature => feature.ApplicationFeatureId).ToList();
            foreach (var missing in FindMissing(catalog[planApplication.ApplicationId], enabled, "Plan application", planApplication.Id, logger))
            {
                var feature = planApplication.Features.FirstOrDefault(existing => existing.ApplicationFeatureId == missing);
                if (feature == null)
                    context.Add(feature = new BillingPlanFeature
                    {
                        BillingPlanApplicationId = planApplication.Id,
                        ApplicationId = planApplication.ApplicationId,
                        ApplicationFeatureId = missing
                    });
                feature.IsEnabled = true;
            }
        }

        // The seeder runs with no current organization, so the tenant filter is off.
        var subscriptionApplications = context.SubscriptionPlanApplications.IgnoreQueryFilters()
            .Include(application => application.Features)
            .Where(application => application.Subscription.IsCurrent)
            .ToList();
        foreach (var planApplication in subscriptionApplications)
        {
            var enabled = planApplication.Features.Where(feature => feature.IsEnabled).Select(feature => feature.ApplicationFeatureId).ToList();
            // Everything off means the last renewal dropped the application from the subscription.
            if (enabled.Count == 0)
                continue;
            foreach (var missing in FindMissing(catalog[planApplication.ApplicationId], enabled, "Subscription application", planApplication.Id, logger))
            {
                var feature = planApplication.Features.FirstOrDefault(existing => existing.ApplicationFeatureId == missing);
                if (feature == null)
                    context.Add(feature = new SubscriptionPlanFeature
                    {
                        TenantId = planApplication.TenantId,
                        TenantSubscriptionId = planApplication.TenantSubscriptionId,
                        SubscriptionPlanApplicationId = planApplication.Id,
                        ApplicationId = planApplication.ApplicationId,
                        ApplicationFeatureId = missing
                    });
                feature.IsEnabled = true;
            }
        }

        context.SaveChanges();
        AddModulePrices(context);
    }

    // A price from before modules had prices keeps its whole amount on one module, for an admin to divide. A module that
    // reached a published plan later costs 0 there; a draft is left for the admin, because publishing asks for the price.
    private static void AddModulePrices(AppDbContext context)
    {
        var versions = context.BillingPlanVersions.AsSplitQuery()
            .Include(version => version.Applications).ThenInclude(application => application.Features).ThenInclude(feature => feature.ApplicationFeature)
            .Include(version => version.Prices).ThenInclude(price => price.Modules)
            .Where(version => !version.Plan.IsUnrestricted)
            .ToList();
        foreach (var version in versions)
        {
            var included = version.Applications
                .OrderBy(application => application.SortOrder)
                .SelectMany(application => application.Features
                    .Where(feature => feature.IsEnabled)
                    .OrderByDescending(feature => feature.ApplicationFeature.Code == ApplicationFeatures.UsersCode)
                    .Select(feature => feature.ApplicationFeature.ModuleId))
                .Distinct()
                .ToList();
            foreach (var price in version.Prices)
            {
                var fromBeforeModules = price.Modules.Count == 0 && price.Amount > 0;
                if (!fromBeforeModules && version.Status == BillingPlanVersionStatus.Draft)
                    continue;
                foreach (var moduleId in included.Where(id => price.Modules.All(module => module.ModuleId != id)).ToList())
                    price.Modules.Add(new BillingPlanPriceModule
                    {
                        ModuleId = moduleId,
                        Amount = fromBeforeModules && moduleId == included[0] ? price.Amount : 0
                    });
            }
        }
        context.SaveChanges();
    }

    // A counted feature needs a limit that only an admin can choose, so it is reported and left off.
    private static List<Guid> FindMissing(
        Core.Domain.Entities.Application application, List<Guid> enabled, string kind, Guid id, ILogger logger)
    {
        var missing = ModuleRules.FindMissing(
            application.Modules.Select(PlanModule.From).ToList(), application.Features.Select(PlanModuleFeature.From).ToList(), enabled);
        var counted = application.Features.Where(feature => missing.Contains(feature.Id) && feature.Kind == FeatureKind.Quota).ToList();
        foreach (var feature in counted)
            logger.LogWarning("{Kind} {Id} lacks {Feature} of {Application}, which needs a limit. It was left off.", kind, id, feature.Name, application.Name);
        return missing.Except(counted.Select(feature => feature.Id)).ToList();
    }
}

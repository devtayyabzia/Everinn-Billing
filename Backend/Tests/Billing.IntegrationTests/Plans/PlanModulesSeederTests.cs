using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Subscriptions;
using Billing.WebApi.Seeders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Billing.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public class PlanModulesSeederTests
{
    private readonly BillingApiFactory _factory;

    public PlanModulesSeederTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    // As if Documents and Leaves had just been added to the module: the plan lacks one row and has the other switched off.
    [Fact]
    public async Task MissingMandatoryFeatures_ReachExistingPlansAndSubscriptions_AndNothingElseChanges()
    {
        var organizationId = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var versionId = await context.TenantSubscriptions.IgnoreQueryFilters()
            .Where(item => item.TenantId == organizationId).Select(item => item.BillingPlanVersionId).SingleAsync();
        var planFeatures = context.BillingPlanFeatures.Where(feature => feature.PlanApplication.BillingPlanVersionId == versionId);
        var copiedFeatures = context.SubscriptionPlanFeatures.IgnoreQueryFilters().Where(feature => feature.TenantId == organizationId);
        await planFeatures.Where(feature => feature.ApplicationFeatureId == ApplicationFeatures.EverinnDocumentsId).ExecuteDeleteAsync();
        await copiedFeatures.Where(feature => feature.ApplicationFeatureId == ApplicationFeatures.EverinnDocumentsId).ExecuteDeleteAsync();
        await planFeatures.Where(feature => feature.ApplicationFeatureId == ApplicationFeatures.EverinnLeavesId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(feature => feature.IsEnabled, false));
        await copiedFeatures.Where(feature => feature.ApplicationFeatureId == ApplicationFeatures.EverinnLeavesId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(feature => feature.IsEnabled, false));

        PlanModulesSeeder.Seed(context, NullLogger.Instance);
        PlanModulesSeeder.Seed(context, NullLogger.Instance);

        Guid[] expected =
        [
            .. EverinnPlanFeatures.AlwaysOn, ApplicationFeatures.EverinnUsersId,
            ApplicationFeatures.EverinnProjectsId, ApplicationFeatures.EverinnClientManagementId
        ];
        var inPlan = await planFeatures.AsNoTracking().Where(feature => feature.IsEnabled).ToListAsync();
        var inCopy = await copiedFeatures.AsNoTracking().Where(feature => feature.IsEnabled).ToListAsync();
        Assert.Equal(expected.Order(), inPlan.Select(feature => feature.ApplicationFeatureId).Order());
        Assert.Equal(expected.Order(), inCopy.Select(feature => feature.ApplicationFeatureId).Order());
        Assert.Equal(10, inPlan.Single(feature => feature.ApplicationFeatureId == ApplicationFeatures.EverinnUsersId).Quantity);
        Assert.Equal(3, inCopy.Single(feature => feature.ApplicationFeatureId == ApplicationFeatures.EverinnProjectsId).Quantity);
    }

    [Fact]
    public async Task APriceFromBeforeModules_KeepsItsAmountOnOneModule_AndTheOthersCostNothing()
    {
        var organizationId = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var versionId = await context.TenantSubscriptions.IgnoreQueryFilters()
            .Where(item => item.TenantId == organizationId).Select(item => item.BillingPlanVersionId).SingleAsync();
        var rows = context.BillingPlanPriceModules.Where(module => module.Price.BillingPlanVersionId == versionId);
        await rows.ExecuteDeleteAsync();

        PlanModulesSeeder.Seed(context, NullLogger.Instance);
        PlanModulesSeeder.Seed(context, NullLogger.Instance);

        var price = await context.BillingPlanPrices.AsNoTracking().Include(item => item.Modules)
            .SingleAsync(item => item.BillingPlanVersionId == versionId);
        Assert.Equal(3, price.Modules.Count);
        Assert.Equal(price.Amount, price.Modules.Single(module => module.ModuleId == ApplicationModules.EverinnCoreId).Amount);
        Assert.Equal(price.Amount, price.Modules.Sum(module => module.Amount));
    }
}

using System.Net.Http.Json;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Subscriptions;

// The plan includes 10 users and sells up to 5 more in one pack. It includes 3 projects and sells no more.
[Collection(ApiCollection.Name)]
public class EverinnUsageRenewalTests
{
    private readonly BillingApiFactory _factory;

    public EverinnUsageRenewalTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task UsageWithinThePlan_Renews_WithoutExtras()
    {
        var organizationId = await DueOrganizationAsync(_factory);
        SetUsage(organizationId, users: 10, projects: 3);

        await RenewAsync();

        var current = await ReadAsync(organizationId);
        Assert.Equal(SubscriptionStatus.Grace, current.Status);
        Assert.Equal(InvoiceLineType.Plan, Assert.Single(RenewalInvoice(current).Lines).LineType);
    }

    [Fact]
    public async Task UsageThatExtrasCanCover_Renews_AndBillsThem()
    {
        var organizationId = await DueOrganizationAsync(_factory);
        SetUsage(organizationId, users: 12, projects: 3);

        await RenewAsync();

        var current = await ReadAsync(organizationId);
        Assert.Equal(SubscriptionStatus.Grace, current.Status);
        var line = Assert.Single(RenewalInvoice(current).Lines, line => line.LineType == InvoiceLineType.ExtraUnits);
        Assert.Equal((1, 300m), (line.Quantity, line.LineTotal));
        Assert.Contains("your usage needs 5", line.Description);
    }

    [Theory]
    [InlineData(16, 3)]
    // Projects sells no extras, so one too many is enough.
    [InlineData(10, 4)]
    public async Task UsageAboveThePlansMaximum_CancelsTheSubscription_WithoutAnInvoice(int users, int projects)
    {
        var organizationId = await DueOrganizationAsync(_factory);
        SetUsage(organizationId, users, projects);

        await RenewAsync();

        var current = await ReadAsync(organizationId);
        Assert.Equal((SubscriptionStatus.Cancelled, SubscriptionCancellationReason.PlanDoesNotFit, false), (current.Status, current.CancellationReason, current.IsCurrent));
        Assert.DoesNotContain(current.Invoices, invoice => invoice.Kind == InvoiceKind.Renewal);
    }

    [Fact]
    public async Task WhenEverinnDoesNotAnswer_NothingChanges_AndTheNextRunRenews()
    {
        var organizationId = await DueOrganizationAsync(_factory);

        await RenewAsync();

        var waiting = await ReadAsync(organizationId);
        Assert.Equal(SubscriptionStatus.Active, waiting.Status);
        Assert.DoesNotContain(waiting.Invoices, invoice => invoice.Kind == InvoiceKind.Renewal);

        SetUsage(organizationId, users: 1, projects: 0);
        await RenewAsync();

        Assert.Equal(SubscriptionStatus.Grace, (await ReadAsync(organizationId)).Status);
    }

    [Fact]
    public async Task AnOrganizationNotLinkedToEverinn_RenewsWithoutAskingForUsage()
    {
        var organizationId = await DueOrganizationAsync(_factory, linked: false);

        await RenewAsync();

        Assert.Equal(SubscriptionStatus.Grace, (await ReadAsync(organizationId)).Status);
    }

    private void SetUsage(Guid organizationId, int users, int projects)
        => _factory.Everinn.Usage[EverinnId(organizationId)] = new Dictionary<string, int> { ["users"] = users, ["projects"] = projects, ["boards"] = 0 };

    private static string EverinnId(Guid organizationId) => organizationId.ToString();

    // Paid, linked to Everinn (with the same id there), and its cycle ends today.
    internal static async Task<Guid> DueOrganizationAsync(BillingApiFactory factory, bool linked = true)
    {
        var admin = await factory.CreateSystemAdminClientAsync();
        var planId = await EverinnPlanAsync(factory, admin);
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, "Everinn Co", NewEmail(), []));
        var organizationId = (await DataAsync(response)).GetProperty("id").GetGuid();

        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoiceId = await context.BillingInvoices.IgnoreQueryFilters().Where(invoice => invoice.TenantId == organizationId).Select(invoice => invoice.Id).SingleAsync();
        using var form = new MultipartFormDataContent { { new StringContent(Today.ToString("yyyy-MM-dd")), "PaymentDate" } };
        (await admin.PostAsync($"/api/admin/invoices/{invoiceId}/payments", form)).EnsureSuccessStatusCode();

        if (linked)
        {
            context.OrganizationApplications.Add(new OrganizationApplication
            {
                Id = Guid.NewGuid(),
                OrganizationId = organizationId,
                ApplicationId = Applications.EverinnId,
                ExternalOrganizationId = EverinnId(organizationId),
                ProvisionedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
        }
        await context.TenantSubscriptions.IgnoreQueryFilters().Where(item => item.TenantId == organizationId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.CurrentPeriodStart, Today.AddDays(-31)).SetProperty(item => item.CurrentPeriodEnd, Today));
        return organizationId;
    }

    internal static async Task<Guid> EverinnPlanAsync(BillingApiFactory factory, HttpClient admin)
    {
        var template = await PlanPublishTests.CreateCompletePlanAsync(factory, admin);
        using var created = await admin.PostAsJsonAsync("/api/admin/plans", new { name = $"Everinn {Guid.NewGuid():N}"[..20], interval = "Monthly" });
        var planId = (await DataAsync(created)).GetProperty("id").GetGuid();
        (await admin.PutAsJsonAsync($"/api/admin/plans/{planId}/applications", new
        {
            applications = new[]
            {
                new
                {
                    applicationId = Applications.EverinnId,
                    features = EverinnPlanFeatures.WithAlwaysOn(
                        new { applicationFeatureId = ApplicationFeatures.EverinnUsersId, isEnabled = true, quantity = 10, maxAdditionalQuantity = 5, additionalQuantityStep = 5 },
                        new { applicationFeatureId = ApplicationFeatures.EverinnProjectsId, isEnabled = true, quantity = 3, maxAdditionalQuantity = 0, additionalQuantityStep = 1 },
                        EverinnPlanFeatures.On(ApplicationFeatures.EverinnClientManagementId))
                }
            }
        })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/admin/plans/{planId}/prices", new
        {
            prices = new[]
            {
                new
                {
                    regionId = template.DefaultRegionId, gatewayId = template.CashId,
                    modules = new[]
                    {
                        new { moduleId = ApplicationModules.EverinnCoreId, amount = 0m },
                        new { moduleId = ApplicationModules.EverinnEmployeeManagementId, amount = 3000m },
                        new { moduleId = ApplicationModules.EverinnWorkManagementId, amount = 2000m }
                    },
                    extras = new[] { new { applicationFeatureId = ApplicationFeatures.EverinnUsersId, amount = 300m } }
                }
            }
        })).EnsureSuccessStatusCode();
        (await admin.PostAsJsonAsync($"/api/admin/plans/{planId}/publish", new { })).EnsureSuccessStatusCode();
        return planId;
    }

    private async Task RenewAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<RenewalService>().RenewDueSubscriptions();
    }

    private static BillingInvoice RenewalInvoice(TenantSubscription subscription) =>
        Assert.Single(subscription.Invoices, invoice => invoice.Kind == InvoiceKind.Renewal);

    private async Task<TenantSubscription> ReadAsync(Guid organizationId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Include(item => item.Invoices).ThenInclude(invoice => invoice.Lines)
            .SingleAsync(item => item.TenantId == organizationId);
    }
}

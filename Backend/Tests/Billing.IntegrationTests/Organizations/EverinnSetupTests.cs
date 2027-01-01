using System.Net;
using System.Net.Http.Json;
using Billing.Application.AppJobs;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Subscriptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Organizations;

// The Everinn plan includes 10 users (up to 5 more in one pack) and 3 projects.
[Collection(ApiCollection.Name)]
public class EverinnSetupTests
{
    private readonly BillingApiFactory _factory;

    public EverinnSetupTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Creating_WithAEverinnPlan_QueuesTheSetup_ForTheAdminWhoCreatedIt()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await EverinnUsageRenewalTests.EverinnPlanAsync(_factory, admin);

        var organizationId = await CreateAsync(admin, planId, NewEmail());

        var queued = Assert.Single(_factory.Jobs.EverinnSetups, item => item.OrganizationId == organizationId);
        Assert.Equal(await AdminIdAsync(), queued.StartedByUserId);
        Assert.Null(await ReadLinkAsync(organizationId));
    }

    [Fact]
    public async Task Creating_WithAPlanWithoutEverinn_QueuesNothing()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);

        var organizationId = await CreateAsync(admin, planId, NewEmail());

        Assert.DoesNotContain(_factory.Jobs.EverinnSetups, item => item.OrganizationId == organizationId);
    }

    [Fact]
    public async Task Creating_WhenTheOwnerIsAEverinnAdmin_IsRefusedOnTheEmailField_AndSavesNothing()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await EverinnUsageRenewalTests.EverinnPlanAsync(_factory, admin);
        var email = NewEmail();
        _factory.Everinn.AdminEmails.Add(email);

        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, $"Admin {UniqueWord()}", email));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = Assert.Single(await ErrorsAsync(response));
        Assert.Equal("Owner.Email", error.GetProperty("key").GetString());
        Assert.Equal("This email belongs to an Everinn admin. Use another email for the owner.", error.GetProperty("message").GetString());
        using var scope = _factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.IgnoreQueryFilters().AnyAsync(user => user.Email == email));
    }

    [Fact]
    public async Task Creating_WhenEverinnDoesNotAnswer_StillCreatesTheOrganization_AndQueuesTheSetup()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await EverinnUsageRenewalTests.EverinnPlanAsync(_factory, admin);
        var email = NewEmail();
        _factory.Everinn.UnreachableEmails.Add(email);

        var organizationId = await CreateAsync(admin, planId, email);

        Assert.Contains(_factory.Jobs.EverinnSetups, item => item.OrganizationId == organizationId);
    }

    [Fact]
    public async Task SetUp_CreatesTheOrganizationInEverinn_WithItsSubscription_AndSavesTheLink()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await EverinnUsageRenewalTests.EverinnPlanAsync(_factory, admin);
        var email = NewEmail();
        var name = $"Setup {UniqueWord()}";
        var organizationId = await CreateAsync(admin, planId, email, name);
        var adminId = await AdminIdAsync();

        await SetUpAsync(organizationId, adminId);

        var (request, everinnId) = Assert.Single(_factory.Everinn.Created, item => item.Request.BillingOrganizationId == organizationId);
        Assert.Equal(name, request.Name);
        Assert.Equal(await SlugAsync(organizationId), request.Slug);
        Assert.Equal(CreateOrganizationTests.Country, request.CountryCode);
        // The currency it is billed in, which Everinn starts the organization with.
        Assert.Equal("PKR", request.Currency);
        Assert.Equal(("Ayesha", "Khan", email), (request.Owner.FirstName, request.Owner.LastName, request.Owner.Email));
        Assert.Equal(organizationId, request.Subscription.OrganizationId);
        var users = request.Subscription.Features.Single(feature => feature.Code == "users");
        Assert.True(users.IsEnabled);
        Assert.Equal(10, users.Limit);

        var link = await ReadLinkAsync(organizationId);
        Assert.NotNull(link);
        Assert.Equal(everinnId, link.ExternalOrganizationId);
        Assert.Equal(adminId, link.LinkedBy);
        Assert.NotNull(link.SyncedAt);
        Assert.True(link.IsActive);
    }

    [Fact]
    public async Task SetUp_WhenTheSlugIsTakenInEverinn_UsesTheNextFreeNumber()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await EverinnUsageRenewalTests.EverinnPlanAsync(_factory, admin);
        var organizationId = await CreateAsync(admin, planId, NewEmail());
        var slug = await SlugAsync(organizationId);
        _factory.Everinn.TakenSlugs.Add(slug);
        _factory.Everinn.TakenSlugs.Add($"{slug}-2");

        await SetUpAsync(organizationId, null);

        var (request, _) = Assert.Single(_factory.Everinn.Created, item => item.Request.BillingOrganizationId == organizationId);
        Assert.Equal($"{slug}-3", request.Slug);
        Assert.Equal(slug, await SlugAsync(organizationId));
    }

    [Fact]
    public async Task SetUp_RunTwice_CreatesAndLinksOnce()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await EverinnUsageRenewalTests.EverinnPlanAsync(_factory, admin);
        var organizationId = await CreateAsync(admin, planId, NewEmail());

        await SetUpAsync(organizationId, null);
        await SetUpAsync(organizationId, null);

        Assert.Single(_factory.Everinn.Created, item => item.Request.BillingOrganizationId == organizationId);
        using var scope = _factory.Services.CreateScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<AppDbContext>().OrganizationApplications
            .CountAsync(link => link.OrganizationId == organizationId && link.ApplicationId == Applications.EverinnId));
    }

    [Fact]
    public async Task SetUp_WhenEverinnDoesNotAnswer_Fails_AndSavesNoLink()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await EverinnUsageRenewalTests.EverinnPlanAsync(_factory, admin);
        var organizationId = await CreateAsync(admin, planId, NewEmail());
        _factory.Everinn.Unreachable.Add(organizationId);

        await Assert.ThrowsAsync<HttpRequestException>(() => SetUpAsync(organizationId, null));

        Assert.Null(await ReadLinkAsync(organizationId));
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(12, false)]
    public async Task SetUp_WhenEverinnAlreadyHasTheOrganization_LinksOnlyWhenItsUsageFits(int users, bool linked)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await EverinnUsageRenewalTests.EverinnPlanAsync(_factory, admin);
        var organizationId = await CreateAsync(admin, planId, NewEmail());
        var everinnId = Guid.NewGuid().ToString();
        _factory.Everinn.Existing[organizationId] = everinnId;
        _factory.Everinn.Usage[everinnId] = new Dictionary<string, int> { ["users"] = users, ["projects"] = 0, ["boards"] = 0 };

        await SetUpAsync(organizationId, null);

        Assert.Equal(linked, await ReadLinkAsync(organizationId) != null);
    }

    [Fact]
    public async Task SetUpAgain_QueuesTheSetup()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await EverinnUsageRenewalTests.EverinnPlanAsync(_factory, admin);
        var organizationId = await CreateAsync(admin, planId, NewEmail());

        using var response = await admin.PostAsync($"/api/admin/organizations/{organizationId}/everinn/setup", null);

        response.EnsureSuccessStatusCode();
        Assert.Equal(2, _factory.Jobs.EverinnSetups.Count(item => item.OrganizationId == organizationId));
    }

    [Fact]
    public async Task SetUpAgain_WhenAlreadyLinked_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var organizationId = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);
        var queuedBefore = _factory.Jobs.EverinnSetups.Count(item => item.OrganizationId == organizationId);

        using var response = await admin.PostAsync($"/api/admin/organizations/{organizationId}/everinn/setup", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Everinn Co is already linked to Everinn.", Assert.Single(await ErrorsAsync(response)).GetProperty("message").GetString());
        Assert.Equal(queuedBefore, _factory.Jobs.EverinnSetups.Count(item => item.OrganizationId == organizationId));
    }

    [Fact]
    public async Task SetUpAgain_WhenThePlanHasNoEverinn_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        var name = $"NoEverinn {UniqueWord()}";
        var organizationId = await CreateAsync(admin, planId, NewEmail(), name);

        using var response = await admin.PostAsync($"/api/admin/organizations/{organizationId}/everinn/setup", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal($"{name}'s plan does not include Everinn.", Assert.Single(await ErrorsAsync(response)).GetProperty("message").GetString());
        Assert.DoesNotContain(_factory.Jobs.EverinnSetups, item => item.OrganizationId == organizationId);
    }

    #region Private helpers

    private static string UniqueWord() => "w" + Guid.NewGuid().ToString("N")[..10];

    private static async Task<Guid> CreateAsync(HttpClient admin, Guid planId, string ownerEmail, string? name = null)
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, name ?? $"Org {UniqueWord()}", ownerEmail));
        response.EnsureSuccessStatusCode();
        return (await DataAsync(response)).GetProperty("id").GetGuid();
    }

    private async Task SetUpAsync(Guid organizationId, Guid? startedByUserId)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<EverinnSetupService>().SetUpAsync(organizationId, startedByUserId);
    }

    private async Task<Guid> AdminIdAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.IgnoreQueryFilters()
            .Where(user => user.Email == TestSettings.AdminEmail).Select(user => user.Id).SingleAsync();
    }

    private async Task<string> SlugAsync(Guid organizationId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Organizations.IgnoreQueryFilters()
            .Where(organization => organization.Id == organizationId).Select(organization => organization.Slug).SingleAsync();
    }

    private async Task<OrganizationApplication?> ReadLinkAsync(Guid organizationId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().OrganizationApplications.AsNoTracking()
            .SingleOrDefaultAsync(link => link.OrganizationId == organizationId && link.ApplicationId == Applications.EverinnId);
    }

    #endregion
}

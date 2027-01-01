using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Application.Abstractions;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Subscriptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Organizations;

// The plan includes 10 users and sells up to 5 more in one pack. It includes 3 projects and sells no more. Boards are not in it.
[Collection(ApiCollection.Name)]
public class EverinnLinkTests
{
    private readonly BillingApiFactory _factory;

    public EverinnLinkTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Searching_ListsEverinnOrganizations_AndShowsWhichAreLinkedElsewhere()
    {
        var word = UniqueWord();
        var other = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);
        var free = AddEverinnOrganization($"{word} Free");
        AddEverinnOrganization($"{word} Taken", id: other.ToString());
        var (admin, organizationId) = await UnlinkedOrganizationAsync();

        var data = await DataAsync(await admin.GetAsync($"/api/admin/organizations/{organizationId}/everinn/organizations?search={word}"));

        var items = data.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, data.GetProperty("totalItems").GetInt32());
        var freeItem = items.Single(item => item.GetProperty("id").GetString() == free);
        Assert.False(freeItem.TryGetProperty("linkedOrganizationId", out var linkedTo) && linkedTo.ValueKind != JsonValueKind.Null);
        var takenItem = items.Single(item => item.GetProperty("id").GetString() == other.ToString());
        Assert.Equal(other, takenItem.GetProperty("linkedOrganizationId").GetGuid());
        Assert.Equal("Everinn Co", takenItem.GetProperty("linkedOrganizationName").GetString());
    }

    [Fact]
    public async Task Usage_ComparesEveryReportedFeatureWithThePlan()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var everinnId = AddEverinnOrganization("Usage Ltd");
        SetUsage(everinnId, users: 10, projects: 3, boards: 7);

        var data = await DataAsync(await admin.GetAsync(UsagePath(organizationId, everinnId)));

        Assert.True(data.GetProperty("canLink").GetBoolean());
        Assert.Empty(data.GetProperty("problems").EnumerateArray());
        Assert.Equal("Active", data.GetProperty("status").GetString());
        var features = data.GetProperty("features").EnumerateArray().ToDictionary(feature => feature.GetProperty("name").GetString()!);
        Assert.Equal((10, 10, 15, true, true), Feature(features["Employees"]));
        Assert.Equal((3, 3, 3, true, true), Feature(features["Projects"]));
        Assert.Equal(7, features["Boards"].GetProperty("used").GetInt32());
        Assert.False(features["Boards"].GetProperty("inPlan").GetBoolean());
    }

    [Fact]
    public async Task Usage_OverThePlansMaximum_CannotBeLinked()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var everinnId = AddEverinnOrganization("Crowded Ltd");
        SetUsage(everinnId, users: 16);

        var data = await DataAsync(await admin.GetAsync(UsagePath(organizationId, everinnId)));

        Assert.False(data.GetProperty("canLink").GetBoolean());
        Assert.Equal(["Employees: 16 in use, but this plan allows at most 15."], Problems(data));
        Assert.False(data.GetProperty("features").EnumerateArray().Single(feature => feature.GetProperty("name").GetString() == "Employees").GetProperty("fits").GetBoolean());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(FeatureAdjustmentStatus.PendingPayment)]
    public async Task Linking_AboveTheIncludedAmountWithoutPaidExtras_IsRefused(FeatureAdjustmentStatus? unpaid)
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var everinnId = AddEverinnOrganization("Unpaid Extras Ltd");
        if (unpaid is { } status)
            await AddExtraUsersAsync(organizationId, 5, status);
        SetUsage(everinnId, users: 12);

        using var response = await LinkAsync(admin, organizationId, everinnId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Employees: 12 in use, but this organization has 10. Buy at least 5 extra first.", await response.Content.ReadAsStringAsync());
        Assert.Null(await ReadLinkAsync(organizationId));
    }

    [Fact]
    public async Task Linking_SavesTheLink_AndSyncsEverinnRightAway()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var everinnId = AddEverinnOrganization("Linked Ltd");
        await AddExtraUsersAsync(organizationId, 5, FeatureAdjustmentStatus.Active);
        SetUsage(everinnId, users: 12);

        var data = await DataAsync(await LinkAsync(admin, organizationId, everinnId));

        Assert.True(data.GetProperty("synced").GetBoolean());
        Assert.Contains(everinnId, _factory.Everinn.Synced);
        var link = await ReadLinkAsync(organizationId);
        Assert.Equal(everinnId, link!.ExternalOrganizationId);
        Assert.NotNull(link.LinkedBy);
        Assert.NotNull(link.SyncedAt);
        Assert.Null(link.SyncFailedAt);
        var everinn = (await DataAsync(await admin.GetAsync($"/api/admin/organizations/{organizationId}")))
            .GetProperty("applications").EnumerateArray().Single(item => item.GetProperty("applicationId").GetGuid() == Applications.EverinnId);
        Assert.Equal(everinnId, everinn.GetProperty("externalOrganizationId").GetString());
    }

    [Fact]
    public async Task Linking_OverThePlansMaximum_IsRefused_AndNothingIsSaved()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var everinnId = AddEverinnOrganization("Too Big Ltd");
        SetUsage(everinnId, users: 16);

        using var response = await LinkAsync(admin, organizationId, everinnId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Employees: 16 in use, but this plan allows at most 15.", await response.Content.ReadAsStringAsync());
        Assert.Null(await ReadLinkAsync(organizationId));
        Assert.DoesNotContain(everinnId, _factory.Everinn.Synced);
    }

    [Fact]
    public async Task Linking_AEverinnOrganizationLinkedElsewhere_IsRefused()
    {
        var other = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        SetUsage(other.ToString(), users: 2);

        using var response = await LinkAsync(admin, organizationId, other.ToString());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("already linked to Everinn Co", await response.Content.ReadAsStringAsync());
        Assert.Null(await ReadLinkAsync(organizationId));
    }

    [Fact]
    public async Task Linking_AnOrganizationAlreadyLinked_IsRefused()
    {
        var organizationId = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);
        var admin = await _factory.CreateSystemAdminClientAsync();
        var everinnId = AddEverinnOrganization("Second Ltd");
        SetUsage(everinnId, users: 2);

        using var response = await LinkAsync(admin, organizationId, everinnId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(organizationId.ToString(), (await ReadLinkAsync(organizationId))!.ExternalOrganizationId);
    }

    [Fact]
    public async Task Linking_WhenEverinnDoesNotAnswerAboutUsage_IsRefused()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var everinnId = AddEverinnOrganization("Silent Ltd");

        using var response = await LinkAsync(admin, organizationId, everinnId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Everinn did not answer", await response.Content.ReadAsStringAsync());
        Assert.Null(await ReadLinkAsync(organizationId));
    }

    [Fact]
    public async Task Linking_WhenTheSyncFails_KeepsTheLink_AndSaysSo()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var everinnId = AddEverinnOrganization("Unsynced Ltd");
        SetUsage(everinnId, users: 2);
        _factory.Everinn.SyncFails.Add(everinnId);

        var data = await DataAsync(await LinkAsync(admin, organizationId, everinnId));

        Assert.False(data.GetProperty("synced").GetBoolean());
        var link = await ReadLinkAsync(organizationId);
        Assert.Equal(everinnId, link!.ExternalOrganizationId);
        Assert.Null(link.SyncedAt);
        Assert.NotNull(link.SyncFailedAt);
    }

    [Fact]
    public async Task SyncNow_SendsTheSubscriptionAgain()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var everinnId = AddEverinnOrganization("Resync Ltd");
        SetUsage(everinnId, users: 2);
        _factory.Everinn.SyncFails.Add(everinnId);
        (await LinkAsync(admin, organizationId, everinnId)).EnsureSuccessStatusCode();
        _factory.Everinn.SyncFails.Remove(everinnId);

        var data = await DataAsync(await admin.PostAsJsonAsync($"/api/admin/organizations/{organizationId}/everinn/sync", new { }));

        Assert.True(data.GetProperty("synced").GetBoolean());
        var link = await ReadLinkAsync(organizationId);
        Assert.NotNull(link!.SyncedAt);
        Assert.Contains(everinnId, _factory.Everinn.Synced);
    }

    [Fact]
    public async Task SyncNow_WhenEverinnDoesNotAnswer_IsAnError_AndTheFailureIsKept()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var everinnId = AddEverinnOrganization("Still Silent Ltd");
        SetUsage(everinnId, users: 2);
        (await LinkAsync(admin, organizationId, everinnId)).EnsureSuccessStatusCode();
        _factory.Everinn.SyncFails.Add(everinnId);

        using var response = await admin.PostAsJsonAsync($"/api/admin/organizations/{organizationId}/everinn/sync", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Everinn did not answer", await response.Content.ReadAsStringAsync());
        var link = await ReadLinkAsync(organizationId);
        Assert.NotNull(link!.SyncFailedAt);
        Assert.True(link.SyncFailedAt > link.SyncedAt);
    }

    [Fact]
    public async Task TheOrganizationPage_ListsEveryApplication_InThePlanOrNot()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();

        var applications = (await DataAsync(await admin.GetAsync($"/api/admin/organizations/{organizationId}")))
            .GetProperty("applications").EnumerateArray().ToDictionary(item => item.GetProperty("applicationId").GetGuid());

        Assert.True(applications[Applications.EverinnId].GetProperty("inPlan").GetBoolean());
        Assert.True(applications[Applications.EverinnId].GetProperty("canLink").GetBoolean());
        Assert.False(applications[Applications.TimeLinksId].GetProperty("inPlan").GetBoolean());
        Assert.False(applications[Applications.TimeLinksId].GetProperty("canLink").GetBoolean());
    }

    [Fact]
    public async Task Linking_SavesTheIdInOneFormat_HoweverItWasTyped()
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();
        var everinnId = AddEverinnOrganization("Shouting Ltd");
        SetUsage(everinnId, users: 1);

        (await LinkAsync(admin, organizationId, $"  {everinnId.ToUpperInvariant()} ")).EnsureSuccessStatusCode();

        Assert.Equal(everinnId, (await ReadLinkAsync(organizationId))!.ExternalOrganizationId);
    }

    [Theory]
    [InlineData("not-an-id")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task Linking_AnIdThatIsNotValid_IsRefused(string everinnId)
    {
        var (admin, organizationId) = await UnlinkedOrganizationAsync();

        var response = await LinkAsync(admin, organizationId, everinnId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(await ReadLinkAsync(organizationId));
    }

    [Fact]
    public async Task TheQueuedSync_AsksEverinnToSync_OnlyForALinkedOrganization()
    {
        var linked = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);
        var (_, unlinked) = await UnlinkedOrganizationAsync();
        var everinnId = (await ReadLinkAsync(linked))!.ExternalOrganizationId;

        await SyncAfterChangeAsync(linked);
        await SyncAfterChangeAsync(unlinked);

        Assert.Single(_factory.Everinn.Synced, id => id == everinnId);
        Assert.NotNull((await ReadLinkAsync(linked))!.SyncedAt);
        Assert.Null(await ReadLinkAsync(unlinked));
    }

    [Fact]
    public async Task TheQueuedSync_Fails_WhenEverinnDoesNotAnswer_SoItIsTriedAgain()
    {
        var organizationId = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);
        var everinnId = (await ReadLinkAsync(organizationId))!.ExternalOrganizationId;
        _factory.Everinn.SyncFails.Add(everinnId);

        await Assert.ThrowsAsync<HttpRequestException>(() => SyncAfterChangeAsync(organizationId));

        Assert.NotNull((await ReadLinkAsync(organizationId))!.SyncFailedAt);
    }

    [Fact]
    public async Task ASubscriptionChange_QueuesASync_OnceItIsCommitted()
    {
        var organizationId = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var subscription = await context.TenantSubscriptions.IgnoreQueryFilters().SingleAsync(item => item.TenantId == organizationId);
        int Queued() => _factory.Jobs.EverinnSyncs.Count(id => id == organizationId);
        var before = Queued();

        await using (var rolledBack = await context.Database.BeginTransactionAsync())
        {
            subscription.Status = SubscriptionStatus.Grace;
            await context.SaveChangesAsync();
            await rolledBack.RollbackAsync();
        }
        await context.Entry(subscription).ReloadAsync();
        Assert.Equal(before, Queued());

        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            subscription.Status = SubscriptionStatus.Unpaid;
            await context.SaveChangesAsync();
            Assert.Equal(before, Queued());
            await transaction.CommitAsync();
        }
        Assert.Equal(before + 1, Queued());
    }

    #region Private helpers

    private async Task SyncAfterChangeAsync(Guid organizationId)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<EverinnLinkService>().SyncAfterChange(organizationId);
    }

    private static string UniqueWord() => "w" + Guid.NewGuid().ToString("N")[..10];

    private static string UsagePath(Guid organizationId, string everinnId)
        => $"/api/admin/organizations/{organizationId}/everinn/usage?everinnOrganizationId={everinnId}";

    private async Task<(HttpClient Admin, Guid OrganizationId)> UnlinkedOrganizationAsync()
    {
        var organizationId = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory, linked: false);
        return (await _factory.CreateSystemAdminClientAsync(), organizationId);
    }

    private string AddEverinnOrganization(string name, string? id = null)
    {
        id ??= Guid.NewGuid().ToString();
        _factory.Everinn.Organizations.Add(new EverinnOrganization(id, name, name.ToLowerInvariant().Replace(' ', '-'), true, DateTime.UtcNow, "Ayesha Khan", "ayesha@example.com"));
        return id;
    }

    private void SetUsage(string everinnId, int users, int projects = 3, int boards = 0)
        => _factory.Everinn.Usage[everinnId] = new Dictionary<string, int> { ["users"] = users, ["projects"] = projects, ["boards"] = boards };

    private async Task AddExtraUsersAsync(Guid organizationId, int quantity, FeatureAdjustmentStatus status)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var subscription = await context.TenantSubscriptions.IgnoreQueryFilters().SingleAsync(item => item.TenantId == organizationId);
        context.Add(new TenantFeatureAdjustment
        {
            Id = Guid.NewGuid(),
            TenantId = organizationId,
            TenantSubscriptionId = subscription.Id,
            ApplicationFeatureId = ApplicationFeatures.EverinnUsersId,
            Quantity = quantity,
            BillingPlanPriceId = subscription.BillingPlanPriceId,
            Status = status,
            EffectiveFrom = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();
    }

    private static Task<HttpResponseMessage> LinkAsync(HttpClient admin, Guid organizationId, string everinnId)
        => admin.PostAsJsonAsync($"/api/admin/organizations/{organizationId}/everinn/link", new { everinnOrganizationId = everinnId });

    private static (int Used, int Included, int Max, bool InPlan, bool Fits) Feature(JsonElement feature) => (
        feature.GetProperty("used").GetInt32(), feature.GetProperty("included").GetInt32(), feature.GetProperty("max").GetInt32(),
        feature.GetProperty("inPlan").GetBoolean(), feature.GetProperty("fits").GetBoolean());

    private static List<string> Problems(JsonElement data)
        => data.GetProperty("problems").EnumerateArray().Select(problem => problem.GetString()!).ToList();

    private async Task<OrganizationApplication?> ReadLinkAsync(Guid organizationId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().OrganizationApplications.AsNoTracking()
            .SingleOrDefaultAsync(link => link.OrganizationId == organizationId && link.ApplicationId == Applications.EverinnId);
    }

    #endregion
}

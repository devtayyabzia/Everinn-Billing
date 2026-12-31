using System.Net;
using System.Text.Json;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.Infrastructure.Products;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Subscriptions;

// The plan includes 10 users, 3 projects with clients, and the mandatory modules of Everinn. The organization has the same id in both applications.
// The API leaves out fields that are null.
[Collection(ApiCollection.Name)]
public class EverinnSubscriptionEndpointTests
{
    private readonly BillingApiFactory _factory;

    public EverinnSubscriptionEndpointTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ReturnsThePlanAndItsLimits()
    {
        var organizationId = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);

        var subscription = await ReadAsync(organizationId);

        Assert.Equal((organizationId, "Active"), (subscription.GetProperty("organizationId").GetGuid(), subscription.GetProperty("status").GetString()));
        Assert.StartsWith("Everinn ", subscription.GetProperty("planName").GetString());
        Assert.Equal((true, false, 10), Limits(subscription, "users"));
        Assert.Equal((true, false, 3), Limits(subscription, "projects"));
        Assert.Equal((false, false, (int?)null), Limits(subscription, "boards"));
        Assert.Equal((true, false, (int?)null), Limits(subscription, "leaves"));
        Assert.Equal((false, false, (int?)null), Limits(subscription, "jobs"));
        Assert.Equal((true, false, (int?)null), Limits(subscription, "client_management"));
        // Every Everinn feature in the catalogue, which other tests may add to, and the two older codes.
        Assert.Equal(await EverinnFeatureCountAsync() + 2, subscription.GetProperty("features").GetArrayLength());
    }

    // Everinn gives access to employee and integration pages by these codes until it knows the new features.
    [Fact]
    public async Task TheOlderCodes_AreStillSent_AndOneIntegrationBeingDownDoesNotStopTheOthers()
    {
        var organizationId = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);
        await ChangeAsync(context => context.SubscriptionPlanFeatures.IgnoreQueryFilters()
            .Where(feature => feature.TenantId == organizationId && feature.ApplicationFeatureId == ApplicationFeatures.EverinnMattermostIntegrationId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(feature => feature.IsEnabled, true)));

        var before = await ReadAsync(organizationId);
        JsonElement oneDown, bothDown;
        try
        {
            await SetDisabledAsync(ApplicationFeatures.EverinnMattermostIntegrationId, true);
            oneDown = await ReadAsync(organizationId);
            await SetDisabledAsync(ApplicationFeatures.EverinnTimeLinksIntegrationId, true);
            bothDown = await ReadAsync(organizationId);
        }
        finally
        {
            await SetDisabledAsync(ApplicationFeatures.EverinnMattermostIntegrationId, false);
            await SetDisabledAsync(ApplicationFeatures.EverinnTimeLinksIntegrationId, false);
        }

        Assert.Equal((true, false, (int?)null), Limits(before, "employees"));
        Assert.Equal((true, false, (int?)null), Limits(before, "integrations"));
        Assert.Equal((false, false, (int?)null), Limits(before, "google_calendar_integration"));
        Assert.True(Feature(oneDown, "mattermost_integration").TryGetProperty("unavailableMessage", out _));
        Assert.False(Feature(oneDown, "integrations").TryGetProperty("unavailableMessage", out _));
        Assert.Equal("Back soon", Feature(bothDown, "integrations").GetProperty("unavailableMessage").GetString());
    }

    [Fact]
    public async Task OnlyPaidExtrasRaiseTheLimit()
    {
        var organizationId = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);
        await ChangeAsync(async context =>
        {
            var subscription = await context.TenantSubscriptions.IgnoreQueryFilters().SingleAsync(item => item.TenantId == organizationId);
            context.Add(Extra(subscription, 5, FeatureAdjustmentStatus.Active));
            context.Add(Extra(subscription, 100, FeatureAdjustmentStatus.PendingPayment));
            await context.SaveChangesAsync();
        });

        Assert.Equal((true, false, 15), Limits(await ReadAsync(organizationId), "users"));
    }

    [Fact]
    public async Task ACancelledSubscription_IsStillReported()
    {
        var organizationId = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);
        await ChangeAsync(async context =>
        {
            var subscription = await context.TenantSubscriptions.IgnoreQueryFilters().SingleAsync(item => item.TenantId == organizationId);
            subscription.Cancel(SubscriptionCancellationReason.StoppedByAdmin, DateTime.UtcNow);
            await context.SaveChangesAsync();
        });

        Assert.Equal("Cancelled", (await ReadAsync(organizationId)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task AFeatureDisabledForEveryone_StaysInThePlan_WithTheMessage()
    {
        var organizationId = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);
        await SetProjectsDisabledAsync(true);
        try
        {
            var subscription = await ReadAsync(organizationId);

            Assert.Equal((true, false, 3), Limits(subscription, "projects"));
            Assert.Equal("Back soon", Feature(subscription, "projects").GetProperty("unavailableMessage").GetString());
            Assert.False(Feature(subscription, "users").TryGetProperty("unavailableMessage", out _));
        }
        finally
        {
            await SetProjectsDisabledAsync(false);
        }
    }

    [Fact]
    public async Task AnUnrestrictedPlan_HasEverythingOnAndUnlimited()
    {
        var organizationId = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);
        await ChangeAsync(async context =>
        {
            var versionId = await context.BillingPlanVersions.Where(version => version.Plan.IsUnrestricted && version.IsCurrent).Select(version => version.Id).SingleAsync();
            await context.TenantSubscriptions.IgnoreQueryFilters().Where(item => item.TenantId == organizationId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.BillingPlanVersionId, versionId));
        });

        var subscription = await ReadAsync(organizationId);

        Assert.Equal((true, true, (int?)null), Limits(subscription, "boards"));
        Assert.Equal((true, false, (int?)null), Limits(subscription, "leaves"));
    }

    [Fact]
    public async Task ABlockedLink_SwitchesEveryFeatureOff()
    {
        var organizationId = await EverinnUsageRenewalTests.DueOrganizationAsync(_factory);
        await ChangeAsync(context => context.OrganizationApplications.Where(link => link.OrganizationId == organizationId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(link => link.IsActive, false)));

        var subscription = await ReadAsync(organizationId);

        Assert.All(subscription.GetProperty("features").EnumerateArray(), feature => Assert.False(feature.GetProperty("isEnabled").GetBoolean()));
    }

    [Fact]
    public async Task AnOrganizationNotLinkedToEverinn_GetsASuccessWithoutData()
    {
        using var response = await SendAsync(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.True(body.GetProperty("success").GetBoolean());
        Assert.False(body.TryGetProperty("data", out _));
    }

    [Theory]
    [InlineData("another secret", 0)]
    [InlineData(TestSettings.EverinnSigningSecret, -301)]
    [InlineData(null, 0)]
    public async Task ARequestThatIsNotSignedProperly_IsRefused(string? secret, int secondsOff)
    {
        using var response = await SendAsync(Guid.NewGuid(), secret, secondsOff);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<int> EverinnFeatureCountAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().ApplicationFeatures.CountAsync(feature => feature.ApplicationId == Applications.EverinnId);
    }

    private async Task<JsonElement> ReadAsync(Guid organizationId)
    {
        using var response = await SendAsync(organizationId);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);
        return JsonDocument.Parse(body).RootElement.GetProperty("data");
    }

    private async Task<HttpResponseMessage> SendAsync(Guid organizationId, string? secret = TestSettings.EverinnSigningSecret, int secondsOff = 0)
    {
        var path = $"/api/integrations/suites/organizations/{organizationId}/subscription";
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (secret != null)
        {
            var timestamp = DateTimeOffset.UtcNow.AddSeconds(secondsOff).ToUnixTimeSeconds().ToString();
            request.Headers.Add("X-Timestamp", timestamp);
            request.Headers.Add("X-Signature", EverinnClient.Sign(secret, timestamp, "GET", path, body: ""));
        }
        return await _factory.CreateClient().SendAsync(request);
    }

    private static JsonElement Feature(JsonElement subscription, string code)
        => subscription.GetProperty("features").EnumerateArray().Single(feature => feature.GetProperty("code").GetString() == code);

    private static (bool IsEnabled, bool IsUnlimited, int? Limit) Limits(JsonElement subscription, string code)
    {
        var feature = Feature(subscription, code);
        return (feature.GetProperty("isEnabled").GetBoolean(), feature.GetProperty("isUnlimited").GetBoolean(), feature.TryGetProperty("limit", out var limit) ? limit.GetInt32() : null);
    }

    private Task SetProjectsDisabledAsync(bool isDisabled) => SetDisabledAsync(ApplicationFeatures.EverinnProjectsId, isDisabled);

    private Task SetDisabledAsync(Guid featureId, bool isDisabled)
        => ChangeAsync(async context =>
        {
            var feature = await context.ApplicationFeatures.SingleAsync(item => item.Id == featureId);
            feature.IsDisabled = isDisabled;
            feature.DisabledReason = isDisabled ? FeatureDisabledReason.Maintenance : null;
            feature.DisabledMessage = isDisabled ? "Back soon" : null;
            feature.DisabledAt = isDisabled ? DateTime.UtcNow : null;
            feature.DisabledBy = isDisabled ? await context.Users.IgnoreQueryFilters().Select(user => user.Id).FirstAsync() : null;
            await context.SaveChangesAsync();
        });

    private static TenantFeatureAdjustment Extra(TenantSubscription subscription, int quantity, FeatureAdjustmentStatus status) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = subscription.TenantId,
        TenantSubscriptionId = subscription.Id,
        ApplicationFeatureId = ApplicationFeatures.EverinnUsersId,
        Quantity = quantity,
        BillingPlanPriceId = subscription.BillingPlanPriceId,
        Status = status,
        EffectiveFrom = DateTime.UtcNow,
        CreatedAt = DateTime.UtcNow
    };

    private async Task ChangeAsync(Func<AppDbContext, Task> change)
    {
        using var scope = _factory.Services.CreateScope();
        await change(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}

using Billing.Application.DTO;
using Billing.Application.Helpers;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.UnitTests.Helpers;

// The plan includes 10 users and sells up to 20 more in packs of 5. It includes 3 projects and sells no more.
public class UsageExtrasTests
{
    private static readonly ProductApplication Everinn = new()
    {
        Id = Applications.EverinnId,
        Name = "Everinn",
        Features =
        [
            new ApplicationFeature { Id = ApplicationFeatures.EverinnUsersId, ModuleId = ApplicationModules.EverinnEmployeeManagementId, Code = "users", Name = "Users" },
            new ApplicationFeature { Id = ApplicationFeatures.EverinnProjectsId, ModuleId = ApplicationModules.EverinnWorkManagementId, Code = "projects", Name = "Projects" }
        ]
    };

    [Theory]
    [InlineData(10, 0)]
    [InlineData(14, 5)]
    [InlineData(30, 20)]
    public void UsageWithinThePlanAndItsExtras_HasNoProblems(int users, int extraUsers)
        => Assert.Empty(FindProblems(users, projects: 3, extraUsers));

    [Theory]
    [InlineData(14, 0, "Users: 14 in use, but this plan includes 10. Add at least 5 extra.")]
    [InlineData(18, 5, "Users: 18 in use, but this plan includes 10. Add at least 10 extra.")]
    [InlineData(31, 20, "Users: 31 in use, but this plan allows at most 30.")]
    public void TooManyUsers_SaysWhatToDo(int users, int extraUsers, string expected)
        => Assert.Equal(expected, Assert.Single(FindProblems(users, projects: 3, extraUsers)));

    [Fact]
    public void EveryLimitThatIsTooSmall_IsListed()
        => Assert.Equal(2, FindProblems(users: 31, projects: 4, extraUsers: 0).Count);

    [Fact]
    public void AnUnlimitedOrSwitchedOffFeature_IsNotChecked()
    {
        var plan = Plan();
        var features = plan.Applications.Single().Features.ToList();
        features[0].IsUnlimited = true;
        features[0].Quantity = null;
        features[1].IsEnabled = false;

        Assert.Empty(UsageExtras.FindProblems(plan, Everinn, Usage(users: 500, projects: 500), []));
    }

    [Fact]
    public void Problems_AreGroupedByModule()
    {
        var modules = UsageExtras.FindProblemsByModule(Plan(), Everinn, Usage(users: 31, projects: 4), []);

        Assert.Equal(["Employee Management", "Work Management"], modules.Select(module => module.Name));
        Assert.StartsWith("Users:", Assert.Single(modules[0].Errors));
        Assert.StartsWith("Projects:", Assert.Single(modules[1].Errors));
    }

    private static List<string> FindProblems(int users, int projects, int extraUsers)
    {
        var extras = new List<OrganizationExtraRequest>();
        if (extraUsers > 0)
            extras.Add(new OrganizationExtraRequest { ApplicationFeatureId = ApplicationFeatures.EverinnUsersId, Quantity = extraUsers });
        return UsageExtras.FindProblems(Plan(), Everinn, Usage(users, projects), extras);
    }

    private static Dictionary<string, int> Usage(int users, int projects) => new() { ["users"] = users, ["projects"] = projects };

    private static BillingPlanVersion Plan() => new()
    {
        Applications =
        [
            new BillingPlanApplication
            {
                ApplicationId = Applications.EverinnId,
                Features =
                [
                    new BillingPlanFeature { ApplicationFeatureId = ApplicationFeatures.EverinnUsersId, IsEnabled = true, Quantity = 10, MaxAdditionalQuantity = 20, AdditionalQuantityStep = 5 },
                    new BillingPlanFeature { ApplicationFeatureId = ApplicationFeatures.EverinnProjectsId, IsEnabled = true, Quantity = 3, MaxAdditionalQuantity = 0, AdditionalQuantityStep = 1 }
                ]
            }
        ]
    };
}

using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;

namespace Billing.UnitTests.Billing;

public class ModuleRulesTests
{
    private static readonly Dictionary<Guid, ApplicationModule> Modules = ApplicationModules.ModuleSet().ToDictionary(module => module.Id);
    private static readonly ApplicationFeature[] Features = ApplicationFeatures.FeatureSet();

    private static readonly Guid[] AlwaysIncluded =
    [
        ApplicationFeatures.EverinnUsersId, ApplicationFeatures.EverinnCalendarId, ApplicationFeatures.EverinnNoticeBoardId,
        ApplicationFeatures.EverinnClientManagementId, ApplicationFeatures.EverinnTimeLinksIntegrationId, ApplicationFeatures.EverinnDocumentsId, ApplicationFeatures.EverinnLeavesId
    ];

    [Fact]
    public void EveryFeature_IsInAModuleOfItsOwnApplication()
        => Assert.All(Features, feature => Assert.Equal(feature.ApplicationId, Modules[feature.ModuleId].ApplicationId));

    [Fact]
    public void EveryModule_HasAMandatoryFeature_SoAPlanShowsWhetherItIncludesTheModule()
        => Assert.All(Modules.Values, module => Assert.Contains(Features, feature => feature.ModuleId == module.Id && feature.IsMandatory));

    [Fact]
    public void EveryApplication_HasAMandatoryModule_WithTheUsersFeature()
        => Assert.All(Applications.ApplicationSet(), application => Assert.Contains(Features, feature =>
            feature.ApplicationId == application.Id && feature.Code == ApplicationFeatures.UsersCode && Modules[feature.ModuleId].IsMandatory));

    [Fact]
    public void Dependencies_StayInTheApplication_AndNeverLoop()
    {
        foreach (var module in Modules.Values)
        {
            var seen = new HashSet<Guid>();
            var waiting = new Queue<Guid>(module.Dependencies.Select(dependency => dependency.RequiredModuleId));
            while (waiting.TryDequeue(out var requiredId))
            {
                Assert.NotEqual(module.Id, requiredId);
                Assert.Equal(module.ApplicationId, Modules[requiredId].ApplicationId);
                // A module every plan has can't need one a plan may leave out.
                Assert.True(!module.IsMandatory || Modules[requiredId].IsMandatory);
                if (seen.Add(requiredId))
                    foreach (var next in Modules[requiredId].Dependencies)
                        waiting.Enqueue(next.RequiredModuleId);
            }
        }
    }

    [Fact]
    public void AParentAndItsChild_AreInTheSameModule()
    {
        var byId = Features.ToDictionary(feature => feature.Id);
        Assert.All(Features.Where(feature => feature.ParentFeatureId != null),
            child => Assert.Equal(child.ModuleId, byId[child.ParentFeatureId!.Value].ModuleId));
    }

    [Fact]
    public void ThePlanWithOnlyTheMandatoryModules_IsComplete()
        => Assert.Empty(Problems(AlwaysIncluded));

    [Fact]
    public void EveryEverinnPlan_HasTheFeaturesAgreedForIt()
        => Assert.Equal(
            AlwaysIncluded.Order(),
            Features.Where(feature => feature.ApplicationId == Applications.EverinnId && feature.IsMandatory && Modules[feature.ModuleId].IsMandatory)
                .Select(feature => feature.Id).Order());

    [Fact]
    public void AMandatoryModule_CannotBeLeftOut()
        => Assert.Equal(
            ["Leaves is required in every plan that includes Everinn."],
            Problems(AlwaysIncluded.Except([ApplicationFeatures.EverinnLeavesId])));

    [Fact]
    public void AnOptionalFeature_NeedsTheMandatoryOnesOfItsModule()
        => Assert.Equal(
            [
                "Projects is part of Work Management in Everinn. Include it too, or leave Work Management out."
            ],
            Problems([.. AlwaysIncluded, ApplicationFeatures.EverinnBoardsId]).Order());

    [Fact]
    public void AModuleLeftOutCompletely_IsFine()
        => Assert.Empty(Problems([.. AlwaysIncluded, ApplicationFeatures.EverinnAssetsId]));

    [Fact]
    public void AModule_NeedsTheModulesItDependsOn()
    {
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        var (firstFeature, secondFeature) = (Guid.NewGuid(), Guid.NewGuid());
        PlanModule[] modules = [new(first, "Base", false, []), new(second, "Addon", false, [first])];
        PlanModuleFeature[] features = [new(firstFeature, "Records", first, true), new(secondFeature, "Reports", second, true)];

        Assert.Equal(["Addon in Test needs Base. Include it too, or leave Addon out."], ModuleRules.FindProblems("Test", modules, features, [secondFeature]));
        Assert.Empty(ModuleRules.FindProblems("Test", modules, features, [firstFeature, secondFeature]));
        Assert.Equal([firstFeature], ModuleRules.FindMissing(modules, features, [secondFeature]));
    }

    private static List<string> Problems(IEnumerable<Guid> enabled) => ModuleRules.FindProblems(
        "Everinn",
        Modules.Values.Where(module => module.ApplicationId == Applications.EverinnId).Select(PlanModule.From).ToList(),
        Features.Where(feature => feature.ApplicationId == Applications.EverinnId).Select(PlanModuleFeature.From).ToList(),
        enabled.ToHashSet());
}

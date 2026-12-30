using Billing.Application.DTO;
using Billing.Core.Domain.Billing;

namespace Billing.Application.Helpers;

/// <summary>The module rules for a plan's features, shared by saving and publishing a plan.</summary>
public static class PlanModules
{
    public static List<string> FindProblems(PlanCatalogApplicationDto application, IReadOnlyCollection<Guid> enabledFeatureIds)
        => ModuleRules.FindProblems(
            application.Name,
            application.Modules.Select(module => new PlanModule(module.Id, module.Name, module.IsMandatory, module.RequiredModuleIds)).ToList(),
            application.Features.Select(feature => new PlanModuleFeature(feature.Id, feature.Name, feature.ModuleId, feature.IsMandatory)).ToList(),
            enabledFeatureIds);
}

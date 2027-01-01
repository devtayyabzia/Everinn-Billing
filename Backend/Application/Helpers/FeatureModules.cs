using Billing.Core.Domain.Entities;

namespace Billing.Application.Helpers;

/// <summary>The module a feature is listed under, from the catalogue.</summary>
public static class FeatureModules
{
    private static readonly Dictionary<Guid, ApplicationModule> Catalogue = ApplicationModules.ModuleSet().ToDictionary(module => module.Id);

    public static string NameOf(ApplicationFeature feature) => Catalogue.GetValueOrDefault(feature.ModuleId)?.Name ?? string.Empty;

    public static int OrderOf(ApplicationFeature feature) => Catalogue.GetValueOrDefault(feature.ModuleId)?.SortOrder ?? int.MaxValue;
}

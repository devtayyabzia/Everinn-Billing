using Billing.Core.Domain.Entities;

namespace Billing.Core.Domain.Billing;

public sealed record PlanModule(Guid Id, string Name, bool IsMandatory, IReadOnlyCollection<Guid> RequiredModuleIds)
{
    public static PlanModule From(ApplicationModule module)
        => new(module.Id, module.Name, module.IsMandatory, module.Dependencies.Select(dependency => dependency.RequiredModuleId).ToList());
}

public sealed record PlanModuleFeature(Guid Id, string Name, Guid ModuleId, bool IsMandatory)
{
    public static PlanModuleFeature From(ApplicationFeature feature) => new(feature.Id, feature.Name, feature.ModuleId, feature.IsMandatory);
}

/// <summary>
/// Which features of one application must be on together. A module is in the plan when it is mandatory or any of its
/// features is on. It then needs its own mandatory features and the modules it depends on.
/// </summary>
public static class ModuleRules
{
    /// <summary>One message for each thing missing. Empty when the enabled features fit together.</summary>
    public static List<string> FindProblems(
        string applicationName, IReadOnlyCollection<PlanModule> modules, IReadOnlyCollection<PlanModuleFeature> features, IReadOnlyCollection<Guid> enabledFeatureIds)
    {
        var problems = new List<string>();
        var enabled = enabledFeatureIds.ToHashSet();
        var included = Included(modules, features, enabled);

        foreach (var module in modules.Where(module => included.Contains(module.Id)))
        {
            foreach (var feature in features.Where(feature => feature.ModuleId == module.Id && feature.IsMandatory && !enabled.Contains(feature.Id)))
                problems.Add(module.IsMandatory
                    ? $"{feature.Name} is required in every plan that includes {applicationName}."
                    : $"{feature.Name} is part of {module.Name} in {applicationName}. Include it too, or leave {module.Name} out.");

            foreach (var required in modules.Where(required => module.RequiredModuleIds.Contains(required.Id) && !included.Contains(required.Id)))
                problems.Add($"{module.Name} in {applicationName} needs {required.Name}. Include it too, or leave {module.Name} out.");
        }
        return problems;
    }

    /// <summary>The mandatory features that must be switched on for the enabled ones to fit together, those of required modules too.</summary>
    public static List<Guid> FindMissing(
        IReadOnlyCollection<PlanModule> modules, IReadOnlyCollection<PlanModuleFeature> features, IReadOnlyCollection<Guid> enabledFeatureIds)
    {
        var enabled = enabledFeatureIds.ToHashSet();
        var included = Included(modules, features, enabled);
        var waiting = new Queue<Guid>(included);
        while (waiting.TryDequeue(out var id))
        {
            foreach (var requiredId in modules.Single(module => module.Id == id).RequiredModuleIds)
            {
                if (included.Add(requiredId))
                    waiting.Enqueue(requiredId);
            }
        }
        return features
            .Where(feature => feature.IsMandatory && included.Contains(feature.ModuleId) && !enabled.Contains(feature.Id))
            .Select(feature => feature.Id)
            .ToList();
    }

    private static HashSet<Guid> Included(IEnumerable<PlanModule> modules, IReadOnlyCollection<PlanModuleFeature> features, HashSet<Guid> enabled)
        => modules
            .Where(module => module.IsMandatory || features.Any(feature => feature.ModuleId == module.Id && enabled.Contains(feature.Id)))
            .Select(module => module.Id)
            .ToHashSet();
}

using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities;

/// <summary>
/// A group of features sold together. A plan includes a module when any of its features is on, and then its mandatory
/// features must be on too. Small applications have a single module.
/// </summary>
public class ApplicationModule : IEntity
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    /// <summary>In every plan that includes the application.</summary>
    public bool IsMandatory { get; set; }
    public int SortOrder { get; set; }

    public List<ApplicationFeature> Features { get; set; } = [];
    /// <summary>The modules a plan must include for this one to be in it.</summary>
    public List<ApplicationModuleDependency> Dependencies { get; set; } = [];
}

public class ApplicationModuleDependency
{
    public Guid ModuleId { get; set; }
    public Guid RequiredModuleId { get; set; }
    /// <summary>Keeps both modules in the same application.</summary>
    public Guid ApplicationId { get; set; }
}

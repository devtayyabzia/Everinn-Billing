namespace Billing.Core.Domain.Entities;

/// <summary>The modules of each application. The Suites ids and codes are the same in Company Suits. Do not change them here alone.</summary>
public static class ApplicationModules
{
    public static readonly Guid SuitesCoreId = Guid.Parse("3cd4cbb4-7015-46d8-ae53-c36fa128a010");
    public static readonly Guid SuitesEmployeeManagementId = Guid.Parse("633870fd-36be-4c41-b370-02fcbc56d6df");
    public static readonly Guid SuitesAttendanceId = Guid.Parse("b50dc2c0-a663-48fa-8363-7a2fcae838c5");
    public static readonly Guid SuitesRecruitmentId = Guid.Parse("df5024da-3444-4298-8308-7cbef22cc34d");
    public static readonly Guid SuitesWorkManagementId = Guid.Parse("81f4b41b-1bb0-4514-a6fa-93a5dad823e4");
    public static readonly Guid SuitesResourceManagementId = Guid.Parse("4edb93c6-0374-4fa9-a799-baae5c8ee754");
    public static readonly Guid SuitesAssetsId = Guid.Parse("82aa9433-0096-4914-8831-362ad5824d56");
    public static readonly Guid SuitesPayrollId = Guid.Parse("ee55b499-0a71-4663-9405-fefa06f524ba");
    public static readonly Guid TimeLinksAppId = Guid.Parse("0ddb86cc-b267-46d8-be57-f47b00129185");
    public static readonly Guid MattermostAppId = Guid.Parse("e49bcdcd-d101-4917-a018-dca5f46403c5");

    public static ApplicationModule[] ModuleSet() =>
    [
        Module(SuitesCoreId, Applications.SuitesId, "core", "Core", "Users, calendar and notice board. In every plan.", 0, isMandatory: true),
        Module(SuitesEmployeeManagementId, Applications.SuitesId, "employee_management", "Employee Management", "Employee records, documents and leaves. In every plan.", 1, isMandatory: true),
        Module(SuitesAttendanceId, Applications.SuitesId, "attendance", "Attendance", "Attendance, shifts and the rota.", 2, isMandatory: false, SuitesEmployeeManagementId),
        Module(SuitesRecruitmentId, Applications.SuitesId, "recruitment", "Recruitment", "Jobs and applications.", 3, isMandatory: false, SuitesEmployeeManagementId),
        Module(SuitesWorkManagementId, Applications.SuitesId, "work_management", "Work Management", "Clients, projects and boards.", 4, isMandatory: false, SuitesEmployeeManagementId),
        Module(SuitesResourceManagementId, Applications.SuitesId, "resource_management", "Resource Management", "Resource allocations and reporting.", 5, isMandatory: false, SuitesEmployeeManagementId),
        Module(SuitesAssetsId, Applications.SuitesId, "assets", "Assets", "Company assets and who holds them.", 6, isMandatory: false, SuitesEmployeeManagementId),
        Module(SuitesPayrollId, Applications.SuitesId, "payroll", "Payroll", "Salaries and loans.", 7, isMandatory: false, SuitesEmployeeManagementId),
        Module(TimeLinksAppId, Applications.TimeLinksId, "app", "App", "Everything in TimeLinks.", 0, isMandatory: true),
        Module(MattermostAppId, Applications.MattermostId, "app", "App", "Everything in Mattermost.", 0, isMandatory: true)
    ];

    private static ApplicationModule Module(
        Guid id, Guid applicationId, string code, string name, string description, int sortOrder, bool isMandatory, params Guid[] requires) => new()
    {
        Id = id,
        ApplicationId = applicationId,
        Code = code,
        Name = name,
        Description = description,
        IsMandatory = isMandatory,
        SortOrder = sortOrder,
        Dependencies = requires
            .Select(requiredId => new ApplicationModuleDependency { ModuleId = id, RequiredModuleId = requiredId, ApplicationId = applicationId })
            .ToList()
    };
}

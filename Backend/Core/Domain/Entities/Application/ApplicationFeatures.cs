namespace Billing.Core.Domain.Entities;

public static class ApplicationFeatures
{
    public const string UsersCode = "users";

    #region Everinn
    public const string ProjectsCode = "projects";
    public const string BoardsCode = "boards";
    public const string LeavesCode = "leaves";
    public const string AttendanceCode = "attendance";
    public const string ReimbursementsCode = "reimbursements";
    public const string AssetsCode = "assets";
    public const string JobsCode = "jobs";
    public const string CalendarCode = "calendar";
    public const string EvaluationsCode = "evaluations";
    public const string ResourcingCode = "resourcing";
    public const string TimeLinksIntegrationCode = "timelinks_integration";
    public const string GoogleCalendarIntegrationCode = "google_calendar_integration";
    public const string MattermostIntegrationCode = "mattermost_integration";
    public const string ZkTecoIntegrationCode = "zkteco_integration";
    public const string NoticeBoardCode = "notice_board";
    public const string DocumentsCode = "documents";
    public const string RotaCode = "rota";
    public const string SalariesCode = "salaries";
    public const string LoansCode = "loans";

    public static readonly Guid EverinnUsersId = Guid.Parse("b3f1c6a2-8d47-4e15-9a0c-5e2d7f4b1a91");
    public static readonly Guid EverinnProjectsId = Guid.Parse("9dc77ad8-f286-4b1b-8c54-d715d4dcea18");
    public static readonly Guid EverinnBoardsId = Guid.Parse("7b3eff1b-e3ee-4ccc-a677-6ad91d6a78f5");
    public static readonly Guid EverinnLeavesId = Guid.Parse("455ad1dd-e32e-442b-b437-a418c8fe0d74");
    public static readonly Guid EverinnAttendanceId = Guid.Parse("f1f97683-73ad-43ad-b725-1009f6a9e8a1");
    public static readonly Guid EverinnReimbursementsId = Guid.Parse("5aade2ae-5624-4355-b813-2a6560666928");
    public static readonly Guid EverinnAssetsId = Guid.Parse("94a2e5c4-dc0e-4a95-b054-dde907b61183");
    public static readonly Guid EverinnJobsId = Guid.Parse("914f020b-3255-49e7-9121-f0ca9d9d06fb");
    public static readonly Guid EverinnCalendarId = Guid.Parse("ca01e3eb-8c21-482f-8ebe-4bc1e63f165e");
    public static readonly Guid EverinnEvaluationsId = Guid.Parse("e045fdeb-81ca-47ad-bfb9-10a31d097cc1");
    public static readonly Guid EverinnResourcingId = Guid.Parse("4590948e-97ad-4059-963a-768a9b6bd646");
    // Was the single Integrations feature until each integration got its own.
    public static readonly Guid EverinnTimeLinksIntegrationId = Guid.Parse("fc102d41-8cd0-4d5b-bc0c-6531c5b20cd3");
    public static readonly Guid EverinnGoogleCalendarIntegrationId = Guid.Parse("5d0c8a3e-91b7-4f26-8e4d-7a2b6c1f0e93");
    public static readonly Guid EverinnMattermostIntegrationId = Guid.Parse("a7e4f912-3c5b-4d80-b6a9-0f8d2e7c4b15");
    public static readonly Guid EverinnZkTecoIntegrationId = Guid.Parse("e2b96d74-08fa-4c13-9d57-6b3e1a8f5c20");
    public static readonly Guid EverinnClientManagementId = Guid.Parse("6a1f3c9d-2b74-4e88-a5d1-7c3e9f04b812");
    public static readonly Guid EverinnNoticeBoardId = Guid.Parse("09127e6a-23aa-49fa-838f-934f118f1149");
    public static readonly Guid EverinnDocumentsId = Guid.Parse("16673135-50be-4f9d-93e6-660a42380a87");
    // The id Everinn already uses for it.
    public static readonly Guid EverinnRotaId = Guid.Parse("2d8e5b17-94c3-4f6a-8b20-e71c5a3d9f46");
    public static readonly Guid EverinnSalariesId = Guid.Parse("08501fbc-a103-4c95-a0d3-803d2de21f58");
    public static readonly Guid EverinnLoansId = Guid.Parse("a00ea7be-57c3-4afe-b7bf-a8d64f1e7a7c");
    #endregion

    #region TimeLinks
    public const string BlurScreenshotsCode = "blur_screenshots";
    public const string AiDaySummaryCode = "ai_day_summary";
    public const string RetentionPeriodCode = "retention_period";
    public const string ClientManagementCode = "client_management";
    public const string ProjectManagementCode = "project_management";

    public static readonly Guid TimeLinksUsersId = Guid.Parse("c8a4e2d1-3b69-4f70-8e5a-1d6c9b2f7e03");
    public static readonly Guid TimeLinksBlurScreenshotsId = Guid.Parse("b7e1a4c2-3f58-4d19-8a60-1c5e9b2d7f04");
    public static readonly Guid TimeLinksAiDaySummaryId = Guid.Parse("c8f2b5d3-4069-4e2a-9b71-2d6f0c3e8a15");
    public static readonly Guid TimeLinksRetentionPeriodId = Guid.Parse("d903c6e4-5170-4f3b-ac82-3e701d4f9b26");
    public static readonly Guid TimeLinksClientManagementId = Guid.Parse("ea14d7f5-6281-404c-bd93-4f812e50ac37");
    public static readonly Guid TimeLinksProjectManagementId = Guid.Parse("fb25e806-7392-415d-8e04-50923f61bd48");
    #endregion

    #region TeamLinks
    public static readonly Guid TeamLinksUsersId = Guid.Parse("d2e7b9f4-6c18-4a35-b1d0-9f3a8e5c2b47");
    #endregion

    public static ApplicationFeature[] FeatureSet() =>
    [
        #region Everinn
        // The order runs through the whole application, module by module.
        Users(EverinnUsersId, ApplicationModules.EverinnEmployeeManagementId, Applications.EverinnId, "Employees", "Employees who can sign in, with their records, departments and designations.", "employees"),
        Mandatory(Boolean(EverinnDocumentsId, ApplicationModules.EverinnEmployeeManagementId, Applications.EverinnId, DocumentsCode, "Documents", "Employee documents and the ones each employee must provide.", 1)),
        Mandatory(Boolean(EverinnLeavesId, ApplicationModules.EverinnEmployeeManagementId, Applications.EverinnId, LeavesCode, "Leaves", "Leave policies, requests and balances.", 2)),
        Boolean(EverinnReimbursementsId, ApplicationModules.EverinnEmployeeManagementId, Applications.EverinnId, ReimbursementsCode, "Reimbursements", "Expense claims, approval and payment.", 3),
        Boolean(EverinnEvaluationsId, ApplicationModules.EverinnEmployeeManagementId, Applications.EverinnId, EvaluationsCode, "Evaluations", "Employee evaluations and templates.", 4),

        Mandatory(Boolean(EverinnNoticeBoardId, ApplicationModules.EverinnMiscellaneousId, Applications.EverinnId, NoticeBoardCode, "Notice Board", "Notices for everyone in the organization.", 5)),
        Mandatory(Boolean(EverinnCalendarId, ApplicationModules.EverinnMiscellaneousId, Applications.EverinnId, CalendarCode, "Calendar", "Company calendar and events.", 6)),
        ChildOf(EverinnCalendarId, Boolean(EverinnGoogleCalendarIntegrationId, ApplicationModules.EverinnMiscellaneousId, Applications.EverinnId, GoogleCalendarIntegrationCode, "Google Calendar Integration", "Sends events to each person's Google Calendar.", 7)),
        Mandatory(Boolean(EverinnClientManagementId, ApplicationModules.EverinnMiscellaneousId, Applications.EverinnId, ClientManagementCode, "Client Management", "Client pages: create, edit, archive and list clients.", 8)),
        Mandatory(Boolean(EverinnTimeLinksIntegrationId, ApplicationModules.EverinnMiscellaneousId, Applications.EverinnId, TimeLinksIntegrationCode, "TimeLinks Integration", "Connects to any TimeLinks organization, whatever plan it is on.", 9)),
        Boolean(EverinnMattermostIntegrationId, ApplicationModules.EverinnMiscellaneousId, Applications.EverinnId, MattermostIntegrationCode, "Mattermost Integration", "Sends messages to Mattermost and manages its accounts.", 10),

        Mandatory(Boolean(EverinnAttendanceId, ApplicationModules.EverinnAttendanceId, Applications.EverinnId, AttendanceCode, "Attendance", "Attendance and shift management.", 11)),
        ChildOf(EverinnAttendanceId, Boolean(EverinnRotaId, ApplicationModules.EverinnAttendanceId, Applications.EverinnId, RotaCode, "Rota", "Weekly staff rota with sites, split shifts and publishing.", 12)),
        ChildOf(EverinnAttendanceId, Boolean(EverinnZkTecoIntegrationId, ApplicationModules.EverinnAttendanceId, Applications.EverinnId, ZkTecoIntegrationCode, "ZKTeco Integration", "Records attendance from ZKTeco fingerprint devices.", 13)),

        Mandatory(Boolean(EverinnJobsId, ApplicationModules.EverinnRecruitmentId, Applications.EverinnId, JobsCode, "Jobs", "Job posts and applications.", 14)),

        Mandatory(Quota(EverinnProjectsId, ApplicationModules.EverinnWorkManagementId, Applications.EverinnId, ProjectsCode, "Projects", "Maximum projects.", "projects", 15)),
        ChildOf(EverinnProjectsId, Quota(EverinnBoardsId, ApplicationModules.EverinnWorkManagementId, Applications.EverinnId, BoardsCode, "Boards", "Boards and the maximum number of them.", "boards", 16)),

        Mandatory(Boolean(EverinnResourcingId, ApplicationModules.EverinnResourceManagementId, Applications.EverinnId, ResourcingCode, "Resourcing", "Resource allocations and reporting.", 17)),

        Mandatory(Boolean(EverinnAssetsId, ApplicationModules.EverinnAssetsId, Applications.EverinnId, AssetsCode, "Assets", "Company assets and who holds them.", 18)),

        Mandatory(Boolean(EverinnSalariesId, ApplicationModules.EverinnPayrollId, Applications.EverinnId, SalariesCode, "Salaries", "Employee salaries and their history.", 19)),
        Mandatory(Boolean(EverinnLoansId, ApplicationModules.EverinnPayrollId, Applications.EverinnId, LoansCode, "Loans", "Employee loans and repayments.", 20)),
        #endregion

        #region TimeLinks
        Users(TimeLinksUsersId, ApplicationModules.TimeLinksDefaultId, Applications.TimeLinksId),
        Boolean(TimeLinksBlurScreenshotsId, ApplicationModules.TimeLinksDefaultId, Applications.TimeLinksId, BlurScreenshotsCode, "Blur Screenshots", "Setting to blur captured screenshots to protect sensitive on-screen content.", 1),
        Boolean(TimeLinksAiDaySummaryId, ApplicationModules.TimeLinksDefaultId, Applications.TimeLinksId, AiDaySummaryCode, "AI Day Summary", "AI-generated summaries of each member's daily activity and work.", 2),
        Boolean(TimeLinksRetentionPeriodId, ApplicationModules.TimeLinksDefaultId, Applications.TimeLinksId, RetentionPeriodCode, "Retention Period", "Storage retention settings: how long screenshots and activity data are kept before deletion.", 3),
        Boolean(TimeLinksClientManagementId, ApplicationModules.TimeLinksDefaultId, Applications.TimeLinksId, ClientManagementCode, "Client Management", "Client pages and APIs: create, edit, archive and list clients.", 4),
        Boolean(TimeLinksProjectManagementId, ApplicationModules.TimeLinksDefaultId, Applications.TimeLinksId, ProjectManagementCode, "Project Management", "Project administration: create projects, assign members, set budgets and manage project settings.", 5),
        #endregion

        #region TeamLinks
        Users(TeamLinksUsersId, ApplicationModules.TeamLinksDefaultId, Applications.TeamLinksId)
        #endregion
    ];

    private static ApplicationFeature Mandatory(ApplicationFeature feature)
    {
        feature.IsMandatory = true;
        return feature;
    }

    private static ApplicationFeature ChildOf(Guid parentId, ApplicationFeature feature)
    {
        feature.ParentFeatureId = parentId;
        return feature;
    }

    // The counted feature that plans sell seats of. Its code is the same in every application, whatever it is called there.
    private static ApplicationFeature Users(
        Guid id, Guid moduleId, Guid applicationId, string name = "Users", string description = "People who can sign in to the application.",
        string unitLabel = "users") => new()
    {
        Id = id,
        ApplicationId = applicationId,
        ModuleId = moduleId,
        Code = UsersCode,
        Name = name,
        Description = description,
        Kind = FeatureKind.Quota,
        UnitLabel = unitLabel,
        IsMandatory = true,
        SortOrder = 0
    };

    private static ApplicationFeature Quota(
        Guid id, Guid moduleId, Guid applicationId, string code, string name, string description, string unitLabel, int sortOrder) => new()
    {
        Id = id,
        ApplicationId = applicationId,
        ModuleId = moduleId,
        Code = code,
        Name = name,
        Description = description,
        Kind = FeatureKind.Quota,
        UnitLabel = unitLabel,
        IsMandatory = false,
        SortOrder = sortOrder
    };

    private static ApplicationFeature Boolean(Guid id, Guid moduleId, Guid applicationId, string code, string name, string description, int sortOrder) => new()
    {
        Id = id,
        ApplicationId = applicationId,
        ModuleId = moduleId,
        Code = code,
        Name = name,
        Description = description,
        Kind = FeatureKind.Boolean,
        UnitLabel = string.Empty,
        IsMandatory = false,
        SortOrder = sortOrder
    };
}

# Features

This file is the map of what the billing application sells and the code that runs each part. Amounts are calculated here. Polar and Cash only collect the invoice this system already built. Plan create does not create a Polar or Stripe product.

## How a sold feature works

A feature is a limit or a switch on an application. The same feature moves through four places:

| Step | Record | What it holds |
|---|---|---|
| 1 | `ApplicationFeature` | The catalog row: code, name, kind (`Quota` or on/off), unit. Seeded in `ApplicationFeatures.cs`. |
| 2 | `BillingPlanFeature` | The plan's copy: included quantity, whether extras can be bought, step and maximum. |
| 3 | `SubscriptionPlanFeature` | The copy frozen on the running subscription. Later plan edits do not change it until renewal. |
| 4 | `TenantFeatureAdjustment` | Extra packs bought on top of the included quantity. They stay pending until the invoice is paid. |

The purchased limit is the included quantity plus the active extras. Everinn reports its live usage, and a plan or renewal that doesn't fit it is refused. TimeLinks and TeamLinks do not report usage yet.

Only extra **seats** are sold. The seat feature has the code `users` in every application; it is named Employees in Everinn and Users elsewhere. Other counted features are a fixed number or unlimited. The plan price is one line for the included quantity, worked out from the module prices. Extra seats are a second line.

- **Per seat:** the quantity is always 1. Every further seat costs the module prices again, so it has no price of its own, and an admin may set the most seats allowed.
- **Bundle:** the price includes a chosen number of seats. More are bought in packs of `AdditionalQuantityStep`, up to `MaxAdditionalQuantity`, at the extra price.

See "Seats" in the Roadmap.

Code: `Backend/Core/Domain/Entities/Application/ApplicationFeatures.cs`, `Backend/Core/Domain/Billing/BillingPricing.cs`, `Backend/Application/Helpers/SubscriptionPlanCopy.cs`, `Backend/Application/Helpers/FirstSubscription.cs`, `Backend/Application/Helpers/RenewalSubscription.cs`.

## Modules (2026-12-30, regrouped 2026-12-31)

Every feature belongs to one module of its application. Everinn has eight modules. TimeLinks and TeamLinks have a single one, **Default**.

- A plan includes a module when any of the module's features is on. There is no separate plan or subscription row for a module.
- `IsMandatory` on a module: every plan with the application includes it. For Everinn these are Employee Management and Miscellaneous.
- `IsMandatory` on a feature: every plan with its **module** includes it. Before 2026-12-30 it meant every plan with the application.
- A module can need other modules. Every optional Everinn module needs Employee Management.
- `ParentFeatureId` still ties a feature to one it can't work without, inside a module: disabling Projects for everyone also stops Boards. Prices belong to modules, never to a single feature.
- Saving and publishing a plan both check these rules (`ModuleRules`, `PlanModules`).
- Any feature except the seat feature can be disabled for everyone, mandatory ones too.
- `PlanModulesSeeder` runs at startup and switches on mandatory features that existing plans and current subscriptions lack. A mandatory feature added in code therefore reaches everyone who has the module. A counted feature needs a limit from an admin, so it is logged and left off.

To add a feature, give it a module in `ApplicationFeatures.cs`. To add a module, add it to `ApplicationModules.cs` with at least one mandatory feature. The Everinn ids and codes must match Everinn.

Each integration is a feature of the module it belongs with, because some cost us more than others. TimeLinks Integration is in every Everinn plan and works with any TimeLinks organization, whatever plan that organization is on.

Everinn has the same modules and features on its branch `feature/application-modules` (2027-01-01), not yet deployed. Until it is, the subscription endpoint also sends the two older codes it gives access by: `employees` (on when Employees is) and `integrations` (on when any integration is). The two older codes can be removed once it is deployed. Everinn does not yet gate Documents, Notice Board, Client Management, Salaries or Loans.

## Seeded applications and features

`ApplicationsSeeder` runs at startup. It inserts any application, module or feature from code that is not in the database yet, and it updates the name, description, module, kind, unit, parent, and sort order of ones that already exist. It never deletes a row, and it never changes whether an admin has disabled a feature.

The lists below are `Applications.ApplicationSet()` and `ApplicationFeatures.FeatureSet()`.

| Application | Code | Id |
|---|---|---|
| Everinn | `everinn` | `4f8c2a10-6b3e-4d91-9c27-1a5e8f0b2d44` |
| TimeLinks | `timelinks` | `7c1e9b32-0d54-4a68-b7f1-3e6a9c2d8f10` |
| TeamLinks (not built yet, inactive) | `teamlinks` | `9e2d4c76-5a18-4f03-8b6e-2c7d1a9f4e55` |

### Everinn

| Module | Feature | Code | Kind | Parent | Mandatory in the module |
|---|---|---|---|---|---|
| **Employee Management** (always) | Employees | `users` | Quota | | Yes |
| | Documents | `documents` | On/off | | Yes |
| | Leaves | `leaves` | On/off | | Yes |
| | Reimbursements | `reimbursements` | On/off | | |
| | Evaluations | `evaluations` | On/off | | |
| **Miscellaneous** (always) | Notice Board | `notice_board` | On/off | | Yes |
| | Calendar | `calendar` | On/off | | Yes |
| | Google Calendar Integration | `google_calendar_integration` | On/off | Calendar | |
| | Client Management | `client_management` | On/off | | Yes |
| | TimeLinks Integration | `timelinks_integration` | On/off | | Yes |
| | Mattermost Integration | `mattermost_integration` | On/off | | |
| **Attendance** | Attendance | `attendance` | On/off | | Yes |
| | Rota | `rota` | On/off | Attendance | |
| | ZKTeco Integration | `zkteco_integration` | On/off | Attendance | |
| **Recruitment** | Jobs | `jobs` | On/off | | Yes |
| **Work Management** | Projects | `projects` | Quota | | Yes |
| | Boards | `boards` | Quota | Projects | |
| **Resource Management** | Resourcing | `resourcing` | On/off | | Yes |
| **Assets** | Assets | `assets` | On/off | | Yes |
| **Payroll** | Salaries | `salaries` | On/off | | Yes |
| | Loans | `loans` | On/off | | Yes |

### TimeLinks

| Feature | Code | Kind | Unit | Mandatory |
|---|---|---|---|---|
| Users | `users` | Quota | users | Yes |
| Blur Screenshots | `blur_screenshots` | On/off | | |
| AI Day Summary | `ai_day_summary` | On/off | | |
| Retention Period | `retention_period` | On/off | | |
| Client Management | `client_management` | On/off | | |
| Project Management | `project_management` | On/off | | |

Seeded descriptions:

- **Users.** People who can sign in to the application.
- **Blur Screenshots.** Setting to blur captured screenshots to protect sensitive on-screen content.
- **AI Day Summary.** AI-generated summaries of each member's daily activity and work.
- **Retention Period.** Storage retention settings: how long screenshots and activity data are kept before deletion.
- **Client Management.** Client pages and APIs: create, edit, archive and list clients.
- **Project Management.** Project administration: create projects, assign members, set budgets and manage project settings.

### TeamLinks

| Feature | Code | Kind | Unit | Mandatory |
|---|---|---|---|---|
| Users | `users` | Quota | users | Yes |

Seeded description: people who can sign in to the application.

`UnrestrictedPlanSeeder` then puts every seeded application and feature on the Unrestricted plan, switched on. Quota features are unlimited. The plan has a 0 Cash price in every region.

### Seed code

`ApplicationModules.cs` and `ApplicationFeatures.cs` in `Backend/Core/Domain/Entities/Application/` are the files the seeder copies.

Screens: `FrontEnd/src/views/admin/applications/`. API: `AdminApplicationsController` (`api/admin/applications`). Service: `ApplicationService`. A scheduled enable or disable is applied by `FeatureScheduleWorker`.

## Billing work

| Area | Where it stands | Main code |
|---|---|---|
| Sign-in, invitations, password reset | Built | `AuthController`, `InvitationController`, `PasswordController`, `AuthService`, `InvitationService`, `PasswordService` |
| Admin users and roles | Built | `AdminUsersController`, `AdminRolesController`, `AdminUserService`, `RoleService`. Screens under `FrontEnd/src/views/admin/users` and `roles` |
| Company profile | Built | `AdminCompanyProfileController`, `CompanyProfileService`. Screen `settings/pages/CompanyProfileView.vue` |
| Regions, countries, gateways | Built. Cash, Polar, and Stripe exist as gateways. Only Cash and Polar collect money | `AdminRegionsController`, `AdminGatewaysController`, `RegionService`, `GatewayService`. Screen `regions` and `gateways` |
| Plans, versions, prices, publish | Built. One active price per region and gateway. Publishing and switching a plan off are scheduled by `PlanPublishScheduleWorker` | `AdminPlansController`, `PlanService`, `PlanPriceService`, `PlanPublishService`. Screens under `FrontEnd/src/views/admin/plans` |
| Organizations and the first subscription | Built. Creating an organization issues the first invoice with the Cash price | `AdminOrganizationsController`, `OrganizationService`, `FirstSubscription`. Screens `organizations` |
| Choose or change plan | Built for Cash. Credit for unused days applies only when the old subscription was Active | `ChoosePlanService`, `PlanChangeCredit`. Screen `OrganizationChoosePlanView.vue` |
| Invoices | Built. List, PDF, receipt, extend due date, cancel, record a Cash payment, resend a Polar pay email | `AdminInvoicesController`, `InvoiceReadService`, `InvoiceActionService`, `PaymentService`. Screens `invoices` |
| Renewal | Built. The daily job is `SubscriptionLifecycleWorker` → `RenewalService`. A total of 0 is marked Paid immediately | `RenewalService`, `RenewalSubscription`, `RenewalTerms` |
| Unpaid invoices | Built. Open or Overdue First and Renewal invoices past their due date expire. The subscription is cancelled as not paid | `SubscriptionLifecycleService` |
| Plan switched off at renewal | Built. The subscription is cancelled as stopped by admin and the owner gets `SubscriptionEnded` | `RenewalService`, `SubscriptionEnded.razor` |
| Polar checkout | Built for the first card. The pay email links to `/pay/{invoiceId}`. That page creates the checkout when the customer clicks Pay | `InvoicePaymentController`, `PolarPaymentService`, `PolarClient`, `PolarInvoice.razor` |
| Polar saved-card renewal | Built. A saved card and a Polar price in the region issue the Polar invoice and charge it. No saved card, or no Polar customer, stays on the Cash invoice | `RenewalService.HasSavedPaymentMethod` path, `PolarPaymentService.ChargeRenewalAsync`, `PolarClient` |
| Polar webhook | Built. `POST /api/webhooks/polar`. Only a verified `order.paid` marks the invoice Paid | `PolarWebhookController`, `PolarWebhookService` |
| Stripe | Gateway and empty settings only. No charge, checkout, or webhook | `Payment:Stripe` in `appsettings.json` |
| Mid-cycle extras | Built. An admin buys extra seats for an Active subscription; they work once the invoice is paid. Lowering them again is not built (Roadmap T44b) | `ExtrasPurchaseService`, `ExtrasPurchase`. Dialog `BuyExtrasDialog.vue` |
| Entitlement checks against live usage | Built for Everinn when choosing a plan, linking and renewing. Nothing stops an organization from going over its limits inside Everinn yet | `UsageExtras`, `EverinnLinkService`. Roadmap T36 and M4 |
| Linking a plan to a Polar or Stripe catalog product | Paused. One reusable Polar product is used, and each order sends its own amount | `tasks/14-external-product-linking.md` |

## Renewal, in the order the job uses

`SubscriptionLifecycleWorker` calls `RenewalService.RenewDueSubscriptions` for current subscriptions whose period has ended.

1. The organization is inactive. The subscription is cancelled. No email.
2. The plan is inactive. The subscription is cancelled as stopped by admin. The owner is emailed.
3. The organization has a Polar customer id, Polar has a saved card, and the plan has a Polar price in the organization's region. The renewal invoice uses that Polar price. After it is saved, the saved card is charged.
4. Anything else. The renewal invoice uses the Cash price. The owner gets the renewal email and pays by bank transfer or cash.

A Polar charge ends in one of four ways. The invoice stays open until `order.paid`, except a zero total, which is already Paid.

| Polar result | What the owner gets |
|---|---|
| Paid | Nothing yet. The webhook marks the invoice Paid and the subscription Active |
| Bank must confirm the payment | `PolarActionRequired` with Polar's portal link. Needs `Payment:Polar:OrgSlug` |
| Card declined | `PolarPaymentFailed` with a Pay now link to `/pay/{invoiceId}` |
| Off-session charges are not enabled, or Polar cannot be reached | The ordinary Polar invoice email with the same Pay now link |

The call sequence is in [PolarPayment.md](./PolarPayment.md). When each case is used is in [PolarPaymentWorkflow.md](./PolarPaymentWorkflow.md).

## Background jobs

They run only while the API process is running. Email has its own worker; the other three are Hangfire jobs, set up in `Backend/WebApi/HangfireJobs/`. Hangfire keeps its tables in the `hangfire` schema of the billing database. There is no dashboard yet.

| Job | Runs every | What it does |
|---|---|---|
| `EmailOutboxWorker` | 5 seconds | Sends queued email |
| `enable-expired-features` | minute | Enables a disabled feature once its end time has passed |
| `publish-scheduled-plans` | minute | Publishes or switches off a plan at the scheduled time |
| `subscription-lifecycle` | hour, and at startup | Expires unpaid invoices, then renews due subscriptions |

## Where the pieces sit

```text
Backend/Core            Entities and billing rules (prices, periods, credit)
Backend/Application     Services, email models, specifications
Backend/Infrastructure  Database, Polar HTTP client, email templates and email worker
Backend/WebApi          Controllers, Hangfire jobs and appsettings
FrontEnd/src/views/admin   Admin screens
```

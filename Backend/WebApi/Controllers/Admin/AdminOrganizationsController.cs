using Billing.Application.AppJobs;
using Billing.Application.DTO;
using Billing.Application.Pagination;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Billing.WebApi.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace Billing.WebApi.Controllers.Admin;

[ApiController]
[Route("api/admin")]
public class AdminOrganizationsController : BaseController
{
    private readonly OrganizationService _organizations;
    private readonly OrganizationReadService _reads;
    private readonly ChoosePlanService _choosePlan;
    private readonly ExtrasPurchaseService _extras;
    private readonly EverinnLinkService _everinnLink;
    private readonly EverinnSetupService _everinnSetup;

    public AdminOrganizationsController(
        OrganizationService organizations, OrganizationReadService reads, ChoosePlanService choosePlan, ExtrasPurchaseService extras,
        EverinnLinkService everinnLink, EverinnSetupService everinnSetup, ControllerInjector controllerInjector)
        : base(controllerInjector)
    {
        _everinnLink = everinnLink;
        _everinnSetup = everinnSetup;
        _organizations = organizations;
        _reads = reads;
        _choosePlan = choosePlan;
        _extras = extras;
    }

    [HttpPost("organizations/list")]
    [RequiredPermissions(Permissions.OrganizationsRead)]
    public Task<PaginatedResponse<OrganizationListItemDto>> List([FromBody] PaginationRequest? request)
        => _reads.GetList(request);

    [HttpGet("organizations/{id:guid}")]
    [RequiredPermissions(Permissions.OrganizationsRead)]
    public Task<OrganizationDetailsDto> Get(Guid id, CancellationToken cancellationToken)
        => _reads.Get(id, cancellationToken);

    [HttpPost("organizations/{id:guid}/invoices/list")]
    [RequiredPermissions(Permissions.OrganizationsRead)]
    public Task<PaginatedResponse<OrganizationInvoiceDto>> Invoices(Guid id, [FromBody] PaginationRequest? request, CancellationToken cancellationToken)
        => _reads.GetInvoices(id, request, cancellationToken);

    [HttpGet("organizations/{id:guid}/invoices/{invoiceId:guid}/pdf")]
    [RequiredPermissions(Permissions.OrganizationsRead)]
    public async Task<IActionResult> InvoicePdf(Guid id, Guid invoiceId, CancellationToken cancellationToken)
    {
        var pdf = await _reads.GetInvoicePdf(id, invoiceId, cancellationToken);
        return File(pdf.Content, pdf.ContentType, pdf.FileName);
    }

    [HttpPost("organizations/{id:guid}/ledger/list")]
    [RequiredPermissions(Permissions.OrganizationsRead)]
    public Task<OrganizationLedgerDto> Ledger(Guid id, [FromBody] PaginationRequest? request, CancellationToken cancellationToken)
        => _reads.GetLedger(id, request, cancellationToken);

    [HttpGet("organizations/{id:guid}/invoices/{invoiceId:guid}")]
    [RequiredPermissions(Permissions.OrganizationsRead)]
    public Task<OrganizationInvoiceDetailsDto> Invoice(Guid id, Guid invoiceId, CancellationToken cancellationToken)
        => _reads.GetInvoice(id, invoiceId, cancellationToken);

    [HttpGet("organizations/owner-email")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<OwnerEmailCheckDto> CheckOwnerEmail([FromQuery] string? email, CancellationToken cancellationToken)
        => _reads.CheckOwnerEmail(email, cancellationToken);

    [HttpPost("organizations/plan-options/list")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<OrganizationPlanOptionsDto> PlanOptions([FromQuery] string? countryCode, [FromBody] PaginationRequest? request, CancellationToken cancellationToken)
        => _organizations.GetPlanOptions(countryCode, request, cancellationToken);

    [HttpPost("organizations")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<CreatedOrganizationDto> Create([FromBody] CreateOrganizationRequest request, CancellationToken cancellationToken)
        => _organizations.Create(request, cancellationToken);

    [HttpPost("organizations/{id:guid}/choose-plan/fit-check")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<FitCheckResultDto> CheckPlanFit(Guid id, [FromBody] FitCheckRequest request, CancellationToken cancellationToken)
        => _choosePlan.CheckFit(id, request, cancellationToken);

    [HttpGet("organizations/{id:guid}/choose-plan/unused-amount")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<UnusedAmountPreviewDto> PreviewUnusedAmount(Guid id, CancellationToken cancellationToken)
        => _choosePlan.PreviewUnusedAmount(id, cancellationToken);

    [HttpPost("organizations/{id:guid}/choose-plan")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<ChoosePlanResultDto> ChoosePlan(Guid id, [FromBody] ChoosePlanRequest request, CancellationToken cancellationToken)
        => _choosePlan.Choose(id, request, cancellationToken);

    [HttpGet("organizations/{id:guid}/extras")]
    [RequiredPermissions(Permissions.InvoicesCreate)]
    public Task<ExtrasOptionsDto> GetExtrasOptions(Guid id, CancellationToken cancellationToken)
        => _extras.GetOptions(id, cancellationToken);

    [HttpPost("organizations/{id:guid}/extras")]
    [RequiredPermissions(Permissions.InvoicesCreate)]
    public Task<BuyExtrasResultDto> BuyExtras(Guid id, [FromBody] BuyExtrasRequest request, CancellationToken cancellationToken)
        => _extras.Buy(id, request, cancellationToken);

    [HttpGet("organizations/{id:guid}/everinn/organizations")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<EverinnOrganizationListDto> EverinnOrganizations(Guid id, [FromQuery] EverinnOrganizationsRequest request, CancellationToken cancellationToken)
        => _everinnLink.GetEverinnOrganizations(id, request, cancellationToken);

    /// <summary>Without everinnOrganizationId, the usage of the Everinn organization this one is linked to.</summary>
    [HttpGet("organizations/{id:guid}/everinn/usage")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<EverinnUsageDto> EverinnUsage(Guid id, [FromQuery] string? everinnOrganizationId, CancellationToken cancellationToken)
        => _everinnLink.GetUsage(id, everinnOrganizationId, cancellationToken);

    [HttpPost("organizations/{id:guid}/everinn/link")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<EverinnSyncResultDto> LinkEverinn(Guid id, [FromBody] EverinnLinkRequest request, CancellationToken cancellationToken)
        => _everinnLink.Link(id, request, cancellationToken);

    [HttpPost("organizations/{id:guid}/everinn/sync")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<EverinnSyncResultDto> SyncEverinn(Guid id, CancellationToken cancellationToken)
        => _everinnLink.Sync(id, cancellationToken);

    /// <summary>Queues the Everinn setup again, when it failed after the organization was created.</summary>
    [HttpPost("organizations/{id:guid}/everinn/setup")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task SetUpEverinn(Guid id)
        => _everinnSetup.QueueAgainAsync(id);
}

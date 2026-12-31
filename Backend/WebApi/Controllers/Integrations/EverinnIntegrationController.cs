using Billing.Application.Services;
using Billing.Infrastructure.Injectors;
using Billing.WebApi.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Billing.WebApi.Controllers.Integrations;

/// <summary>Called by Everinn only.</summary>
[ApiController]
[Route("api/integrations/suites")]
[AllowAnonymous]
[EverinnSignedRequest]
public class EverinnIntegrationController : BaseController
{
    private readonly EverinnSubscriptionService _subscriptions;

    public EverinnIntegrationController(EverinnSubscriptionService subscriptions, ControllerInjector controllerInjector) : base(controllerInjector)
    {
        _subscriptions = subscriptions;
    }

    // "Not linked" is an answer with empty data, not a 404: a wrong address must never look like an organization without limits.
    [HttpGet("organizations/{everinnOrganizationId:guid}/subscription")]
    public async Task<IActionResult> GetSubscription(Guid everinnOrganizationId)
        => ApiResponse((await _subscriptions.GetSubscription(everinnOrganizationId.ToString()))!);
}

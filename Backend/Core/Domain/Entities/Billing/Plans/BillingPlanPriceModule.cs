using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

/// <summary>
/// What one module costs in a plan, for one region and gateway: per billing period in a bundle, per seat and period in a
/// per-seat plan. The price's Amount is worked out from these (see PlanPriceAmounts).
/// </summary>
public class BillingPlanPriceModule : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanPriceId { get; set; }
    public BillingPlanPrice Price { get; set; } = null!;
    public Guid ModuleId { get; set; }
    public ApplicationModule Module { get; set; } = null!;
    public decimal Amount { get; set; }
}

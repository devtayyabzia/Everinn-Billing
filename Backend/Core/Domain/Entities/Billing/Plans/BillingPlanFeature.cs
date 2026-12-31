using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

/// <summary>Chosen once per plan. It decides what the module prices mean (see PlanPriceAmounts).</summary>
public enum SeatBillingModel
{
    /// <summary>Module prices are per seat. Quantity is the fewest seats sold; more seats cost the same each.</summary>
    PerSeat = 0,
    /// <summary>Module prices are for the whole plan with Quantity seats in it; extra seats have their own price.</summary>
    SeatBundle = 1
}

public class BillingPlanFeature : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanApplicationId { get; set; }
    public BillingPlanApplication PlanApplication { get; set; } = null!;
    public Guid ApplicationId { get; set; }
    public Guid ApplicationFeatureId { get; set; }
    public ApplicationFeature ApplicationFeature { get; set; } = null!;

    public bool IsEnabled { get; set; }
    /// <summary>Quota features only. Unlimited has no Quantity and sells no extras.</summary>
    public bool IsUnlimited { get; set; }
    public int? Quantity { get; set; }
    /// <summary>Users only. A per-seat plan without a cap has PlanPriceAmounts.NoSeatCap.</summary>
    public int MaxAdditionalQuantity { get; set; }
    public int AdditionalQuantityStep { get; set; } = 1;
}

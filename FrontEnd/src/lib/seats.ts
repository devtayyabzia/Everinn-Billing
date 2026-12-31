/** The most extra users of a per-seat plan without a cap (PlanPriceAmounts.NoSeatCap on the server). */
export const noSeatCap = 100_000
/** Whether this many more users is really "as many as you like"; some of the allowance may be used already. */
export const isUncapped = (moreUsers: number) => moreUsers >= noSeatCap / 2

# Billing — Status

Last updated: 2027-01-01

A summary of [Roadmap.md](./Roadmap.md), which holds the decisions and the detail of every task. Task marks come from the roadmap and a code check; the task marks predate the module-pricing changes of 2026-12-30/31 and were not rechecked against them.

## Summary

83 roadmap tasks: 70 built, 7 partly built, 6 not started. This counts tasks, not effort.

| Area | Tasks | State |
|---|---|---|
| Foundation | T01, T02 | Built |
| Admin users and roles | T03–T09e | Built |
| Admin portal screens | F01–F05 | Built |
| Data model | T10–T19 | Built |
| Pricing logic | T20–T22 | Built |
| Regions, gateways, applications, plans | T23a–T29 | Built |
| Organizations | T30–T32 | T30–T30d built; T31 partly; T32 not started |
| Subscriptions and entitlements | T33–T38 | T33, T34 built; T35, T37, T38 partly; T36 not started |
| Invoicing and payments | T39–T46c, T50 | T39–T45, T46b, T46c built; T46, T50 partly; T44b, T46a not started |
| Notifications | T47–T49 | T49 partly; T47, T48 not started |

## Partly built

| Task | What is missing |
|---|---|
| T31 Link organizations to products | Only Everinn is connected; TimeLinks and TeamLinks are not |
| T35 Entitlement service | Limits for Everinn only; billing stores no usage counts |
| T37 Service-to-service authentication | Everinn only |
| T38 Entitlement endpoint | Everinn only; Everinn does not enforce the limits yet |
| T46 Plan change fit check | Real only for organizations linked to Everinn |
| T49 Plan-change notices | The email to organizations on an edited plan and the "will no longer fit" warning |
| T50 Polar online payments | A late payment on an Expired or Cancelled invoice is not put on the customer's balance or flagged; refunds and disputes are only logged |

## Not started

- T32 Organization users and their application accounts
- T36 Limit check before any increase
- T44b Reduce extras
- T46a Plan edit impact warning
- T47 Invoice notifications
- T48 Payment reminders

## Later, not numbered

Stripe checkout and the organization billing portal API.

## Not yet merged (2027-01-01)

- Billing branch `feature/linking-fit-check`: linking needs usage within the paid limit, and both fit checks are grouped by module. Billing also syncs Everinn after a subscription or extras change, and validates the linked ID. Unit, integration and front-end tests pass. A local end-to-end run of both applications passed on 2027-01-01.
- Everinn does not yet block Pending, Unpaid or Cancelled organizations: an unpaid owner can use the plan's features.
- Everinn branch `feature/application-modules`: the same modules and features as billing, and organization creation by billing (merged, committed). Accepting the owner invitation is fixed (uncommitted).

import type { EverinnOrganization, EverinnUsage } from '@/services/organizations'
import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import LinkEverinnDialog from './LinkEverinnDialog.vue'

const listEverinnOrganizations = vi.fn()
const getEverinnUsage = vi.fn()
const linkEverinn = vi.fn()
vi.mock('@/services/organizations', () => ({
  listEverinnOrganizations: (...args: unknown[]) => listEverinnOrganizations(...args),
  getEverinnUsage: (...args: unknown[]) => getEverinnUsage(...args),
  linkEverinn: (...args: unknown[]) => linkEverinn(...args),
}))
const toast = vi.hoisted(() => ({ success: vi.fn(), warning: vi.fn(), error: vi.fn() }))
vi.mock('vue-sonner', () => ({ toast }))

const indus: EverinnOrganization = {
  id: 'everinn-1', name: 'Indus Logistics', slug: 'indus-logistics', isActive: true, createdAt: '2025-11-04T00:00:00Z',
  ownerName: 'Ayesha Khan', ownerEmail: 'AYESHA@indus.pk',
}
const old: EverinnOrganization = {
  id: 'everinn-2', name: 'Indus Old', slug: 'indus-old', isActive: true, createdAt: '2024-02-12T00:00:00Z',
  ownerName: 'Imran Qureshi', ownerEmail: 'imran@indus.com', linkedOrganizationId: 'org-9', linkedOrganizationName: 'Indus Freight',
}

function usage(overrides: Partial<EverinnUsage> = {}): EverinnUsage {
  return {
    status: 'Active',
    canLink: true,
    problems: [],
    features: [
      { applicationFeatureId: 'u', moduleName: 'Employee Management', name: 'Users', used: 8, included: 10, max: 20, limit: 10, extraNeeded: 0, isUnlimited: false, inPlan: true, fits: true },
      { applicationFeatureId: 'b', moduleName: 'Work Management', name: 'Boards', used: 31, isUnlimited: true, inPlan: true, fits: true },
    ],
    ...overrides,
  }
}

const el = <T extends Element>(selector: string) => document.body.querySelector<T>(selector)
const text = (selector: string) => el(selector)?.textContent ?? ''

async function mountDialog() {
  const view = mount(LinkEverinnDialog, {
    props: { open: true, organizationId: 'org-1', organizationName: 'Indus Logistics', organizationSlug: 'indus-logistics', ownerName: 'Ayesha Khan', ownerEmail: 'ayesha@indus.pk' },
    attachTo: document.body,
  })
  await flushPromises()
  return view
}

async function click(selector: string) {
  el<HTMLButtonElement>(selector)!.click()
  await flushPromises()
}

async function pickAndContinue(slug: string) {
  await click(`[data-test="everinn-organization-${slug}"]`)
  await click('[data-test="continue"]')
}

describe('LinkEverinnDialog', () => {
  beforeEach(() => {
    listEverinnOrganizations.mockReset().mockResolvedValue({ items: [indus, old], totalItems: 2, pageNumber: 1, pageSize: 10 })
    getEverinnUsage.mockReset()
    linkEverinn.mockReset()
    toast.success.mockReset()
    toast.warning.mockReset()
    document.body.innerHTML = ''
  })

  it('lists the organizations in Everinn, saying which are linked', async () => {
    await mountDialog()

    expect(listEverinnOrganizations).toHaveBeenCalledWith('org-1', { search: undefined, pageNumber: 1, pageSize: 10 })
    expect(text('[data-test="everinn-count"]')).toBe('2 results')
    expect(text('[data-test="everinn-organization-indus-logistics"]')).toContain('Not linked')
    expect(text('[data-test="everinn-organization-indus-old"]')).toContain('Linked to Indus Freight')
    expect(el('[data-test="everinn-organization-indus-old"] [data-test="linked-lock"]')).not.toBeNull()
    expect(el('[data-test="step-1"]')!.getAttribute('aria-current')).toBe('step')
    expect(getEverinnUsage).not.toHaveBeenCalled()
  })

  it('groups the features under their modules', async () => {
    getEverinnUsage.mockResolvedValue(usage())
    await mountDialog()
    await pickAndContinue('indus-logistics')

    expect(text('[data-test="fit-module-Employee Management"]')).toContain('Users')
    expect(text('[data-test="fit-module-Employee Management"]')).not.toContain('Boards')
    expect(text('[data-test="fit-module-Work Management"]')).toContain('Boards')
  })

  it('selects an organization, reads the usage of every feature on Continue, and links it', async () => {
    getEverinnUsage.mockResolvedValue(usage())
    linkEverinn.mockResolvedValue({ synced: true })
    const view = await mountDialog()
    expect(el<HTMLButtonElement>('[data-test="continue"]')!.disabled).toBe(true)

    await click('[data-test="everinn-organization-indus-logistics"]')

    expect(el('[data-test="everinn-organization-indus-logistics"]')!.getAttribute('aria-checked')).toBe('true')
    expect(text('[data-test="selected"]')).toContain('Indus Logistics')
    expect(getEverinnUsage).not.toHaveBeenCalled()

    await click('[data-test="continue"]')

    expect(getEverinnUsage).toHaveBeenCalledWith('org-1', 'everinn-1')
    expect(el('[data-test="step-2"]')!.getAttribute('aria-current')).toBe('step')
    expect(text('[data-test="fit-Users"]')).toContain('8 / 10')
    expect(text('[data-test="fit-Users"]')).toContain('10 in the plan, 0 extra paid · up to 20')
    expect(text('[data-test="fit-Boards"]')).toContain('Unlimited')
    expect(text('[data-test="fit-summary"]')).toBe('All limits fit')
    expect(el('[data-test="owner-different"]')).toBeNull()
    expect(el('[data-test="owners-differ"]')).toBeNull()
    expect(el('[data-test="status-warning"]')).toBeNull()

    await click('[data-test="confirm-link"]')

    expect(linkEverinn).toHaveBeenCalledWith('org-1', 'everinn-1')
    expect(toast.success).toHaveBeenCalled()
    expect(view.emitted('linked')).toHaveLength(1)
  })

  it('goes back to the list with the organization still selected', async () => {
    getEverinnUsage.mockResolvedValue(usage())
    await mountDialog()
    await click('[data-test="everinn-organization-indus-logistics"]')
    await click('[data-test="continue"]')

    await click('[data-test="back"]')

    expect(el('[data-test="everinn-organization-indus-logistics"]')!.getAttribute('aria-checked')).toBe('true')
    expect(text('[data-test="selected"]')).toContain('Indus Logistics')
  })

  it('reads the usage of one already linked elsewhere too, and refuses to link it', async () => {
    getEverinnUsage.mockResolvedValue(usage({ canLink: false, problems: ['This organization in Everinn is already linked to Indus Freight.'] }))
    await mountDialog()

    await pickAndContinue('indus-old')

    expect(getEverinnUsage).toHaveBeenCalledWith('org-1', 'everinn-2')
    expect(text('[data-test="link-problems"]')).toContain('already linked to Indus Freight')
    expect(el<HTMLButtonElement>('[data-test="confirm-link"]')!.disabled).toBe(true)
  })

  it('warns when the owners differ or the subscription is unpaid, and still links', async () => {
    getEverinnUsage.mockResolvedValue(usage({ status: 'Unpaid' }))
    linkEverinn.mockResolvedValue({ synced: false })
    await mountDialog()

    await pickAndContinue('indus-old')

    expect(text('[data-test="owner-different"]')).toContain('Different')
    expect(text('[data-test="owners-differ"]')).toContain('Imran Qureshi')
    expect(text('[data-test="status-warning"]')).toContain('Unpaid')
    await click('[data-test="confirm-link"]')
    expect(toast.warning).toHaveBeenCalled()
  })

  it('asks for extras to be bought first when the usage is above what is paid for', async () => {
    getEverinnUsage.mockResolvedValue(usage({
      canLink: false,
      problems: ['Users: 12 in use, but this organization has 10. Buy at least 5 extra first.'],
      features: [{ applicationFeatureId: 'u', moduleName: 'Employee Management', name: 'Users', used: 12, included: 10, max: 15, limit: 10, extraNeeded: 5, isUnlimited: false, inPlan: true, fits: false }],
    }))
    await mountDialog()

    await pickAndContinue('indus-logistics')

    expect(text('[data-test="fit-Users"]')).toContain('12 / 10')
    expect(text('[data-test="fit-Users"]')).toContain('Buy 5 extra')
    expect(text('[data-test="fit-summary"]')).toBe('Extras needed')
    expect(text('[data-test="link-problems"]')).toContain('Buy at least 5 extra first')
    expect(el<HTMLButtonElement>('[data-test="confirm-link"]')!.disabled).toBe(true)
  })

  it('names no maximum for a per-seat plan without a cap', async () => {
    getEverinnUsage.mockResolvedValue(usage({
      features: [{ applicationFeatureId: 'u', moduleName: 'Employee Management', name: 'Employees', used: 8, included: 1, max: null, limit: 10, extraNeeded: 0, isUnlimited: false, inPlan: true, fits: true }],
    }))
    await mountDialog()

    await pickAndContinue('indus-logistics')

    expect(text('[data-test="fit-Employees"]')).toContain('1 in the plan, 9 extra paid')
    expect(text('[data-test="fit-Employees"]')).not.toContain('up to')
  })

  it('refuses when the usage is over what the plan allows', async () => {
    getEverinnUsage.mockResolvedValue(usage({
      canLink: false,
      problems: ['Users: 27 in use, but this plan allows at most 20.'],
      features: [{ applicationFeatureId: 'u', moduleName: 'Employee Management', name: 'Users', used: 27, included: 10, max: 20, limit: 10, extraNeeded: 0, isUnlimited: false, inPlan: true, fits: false }],
    }))
    await mountDialog()

    await pickAndContinue('indus-logistics')

    expect(text('[data-test="fit-Users"]')).toContain('Over by 7')
    expect(text('[data-test="fit-summary"]')).toBe('Over the plan')
    expect(el<HTMLButtonElement>('[data-test="confirm-link"]')!.disabled).toBe(true)
  })
})

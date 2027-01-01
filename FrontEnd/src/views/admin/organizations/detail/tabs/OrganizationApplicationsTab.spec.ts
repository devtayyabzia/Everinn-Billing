import type { OrganizationApplication } from '@/services/organizations'
import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import OrganizationApplicationsTab from './OrganizationApplicationsTab.vue'

const getEverinnUsage = vi.fn()
const syncEverinn = vi.fn()
vi.mock('@/services/organizations', () => ({
  getEverinnUsage: (...args: unknown[]) => getEverinnUsage(...args),
  syncEverinn: (...args: unknown[]) => syncEverinn(...args),
}))
vi.mock('vue-sonner', () => ({ toast: { success: vi.fn(), error: vi.fn() } }))

function everinn(overrides: Partial<OrganizationApplication> = {}): OrganizationApplication {
  return { applicationId: 'everinn', name: 'Everinn', inPlan: true, canLink: true, ...overrides }
}

const timeLinks: OrganizationApplication = { applicationId: 'timelinks', name: 'TimeLinks', inPlan: false, canLink: false }

async function mountTab(applications: OrganizationApplication[], canManage = true) {
  const view = mount(OrganizationApplicationsTab, { props: { organizationId: 'org-1', applications, canManage } })
  await flushPromises()
  return view
}

describe('OrganizationApplicationsTab', () => {
  beforeEach(() => {
    getEverinnUsage.mockReset()
    syncEverinn.mockReset()
  })

  it('shows every application, and offers linking only Everinn', async () => {
    const view = await mountTab([everinn(), timeLinks])

    expect(view.find('[data-test="application-Everinn"]').text()).toContain('Not linked')
    expect(view.find('[data-test="link-everinn"]').exists()).toBe(true)
    const other = view.find('[data-test="application-TimeLinks"]').text()
    expect(other).toContain('Not in the plan')
    expect(other).toContain('Not connected yet')
    expect(view.findAll('[data-test="link-everinn"]')).toHaveLength(1)
    expect(getEverinnUsage).not.toHaveBeenCalled()
  })

  it('keeps Link greyed out when the plan has no Everinn', async () => {
    const view = await mountTab([everinn({ inPlan: false })])

    expect(view.find('[data-test="link-everinn"]').attributes('disabled')).toBeDefined()
  })

  it('shows a linked organization with its id, last sync and usage of every feature', async () => {
    getEverinnUsage.mockResolvedValue({
      canLink: false,
      problems: [],
      features: [
        { applicationFeatureId: 'u', name: 'Users', used: 12, included: 10, max: 20, limit: 15, isUnlimited: false, inPlan: true, fits: true },
        { applicationFeatureId: 'p', name: 'Projects', used: 12, included: 20, max: 20, limit: 20, isUnlimited: false, inPlan: true, fits: true },
        { applicationFeatureId: 'b', name: 'Boards', used: 31, isUnlimited: true, inPlan: true, fits: true },
      ],
    })

    const view = await mountTab([everinn({ externalOrganizationId: 'everinn-1', syncedAt: '2027-01-20T10:42:00Z' })])

    expect(view.find('[data-test="external-id"]').text()).toBe('everinn-1')
    expect(view.find('[data-test="last-synced"]').text()).not.toBe('Never')
    const usage = view.find('[data-test="usage"]').text()
    expect(usage).toContain('12 of 15')
    expect(usage).toContain('Up to 20 with extras')
    expect(usage).toContain('12 of 20')
    expect(usage).toContain('31 of unlimited')
    expect(view.find('[data-test="link-everinn"]').exists()).toBe(false)
    expect(view.find('[data-test="sync-everinn"]').exists()).toBe(true)
  })

  it('says so when the last sync failed', async () => {
    getEverinnUsage.mockResolvedValue({ canLink: false, problems: [], features: [] })

    const view = await mountTab([everinn({ externalOrganizationId: 'everinn-1', syncedAt: '2027-01-19T10:00:00Z', syncFailedAt: '2027-01-20T10:42:00Z' })])

    expect(view.find('[data-test="sync-failed"]').exists()).toBe(true)
    expect(view.find('[data-test="last-synced"]').text()).toContain('Failed')
  })

  it('syncs again and reloads the page', async () => {
    getEverinnUsage.mockResolvedValue({ canLink: false, problems: [], features: [] })
    syncEverinn.mockResolvedValue({ synced: true })
    const view = await mountTab([everinn({ externalOrganizationId: 'everinn-1' })])

    await view.find('[data-test="sync-everinn"]').trigger('click')
    await flushPromises()

    expect(syncEverinn).toHaveBeenCalledWith('org-1')
    expect(view.emitted('changed')).toHaveLength(1)
  })

  it('hides the actions without permission', async () => {
    const view = await mountTab([everinn()], false)

    expect(view.find('[data-test="link-everinn"]').exists()).toBe(false)
  })
})

import type { PlanPrice, PlanPrices } from '@/services/plans'
import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import PriceAmountsDialog from './PriceAmountsDialog.vue'

const { changePlanPrice, addPlanPrice } = vi.hoisted(() => ({ changePlanPrice: vi.fn(), addPlanPrice: vi.fn() }))
vi.mock('@/services/plans', () => ({ changePlanPrice, addPlanPrice }))

const price: PlanPrice = {
  id: 'p1', regionId: 'us', regionName: 'Global', gatewayId: 'cash', gatewayName: 'Cash', currency: 'USD', amount: 60, isActive: true,
  createdAt: '2026-12-01T00:00:00Z', isReplaced: false, modules: [{ moduleId: 'core', name: 'Core', amount: 0 }, { moduleId: 'work', name: 'Work', amount: 60 }],
  extras: [{ applicationFeatureId: 'users', applicationName: 'Everinn', featureName: 'Users', amount: 10 }],
}
const info: PlanPrices = {
  planId: 'plan', status: 'Published', isActive: true, rowVersion: 3, prices: [price], regions: [],
  extraFeatures: [{ applicationFeatureId: 'users', applicationName: 'Everinn', featureName: 'Users', additionalQuantityStep: 1, maxAdditionalQuantity: 5 }],
}

async function render() {
  mount(PriceAmountsDialog, {
    props: { open: true, planId: 'plan', rowVersion: 3, info, interval: 'Monthly', seatModel: 'SeatBundle', modules: [{ id: 'core', label: 'Core' }, { id: 'work', label: 'Work' }], price },
    attachTo: document.body,
  })
  await flushPromises()
}
const field = (id: string) => document.querySelector<HTMLInputElement>(`#${id}`)!
async function type(id: string, value: string) {
  field(id).value = value
  field(id).dispatchEvent(new Event('input'))
  await flushPromises()
}
async function save() {
  document.querySelector('form')!.dispatchEvent(new Event('submit'))
  await flushPromises()
}

describe('PriceAmountsDialog', () => {
  beforeEach(() => {
    document.body.innerHTML = ''
    changePlanPrice.mockReset().mockResolvedValue(info)
  })

  it('starts from the saved module prices and sends every one of them', async () => {
    await render()
    expect(field('price-module-work').value).toBe('60')
    await type('price-module-core', '5')
    await save()

    expect(changePlanPrice).toHaveBeenCalledWith('plan', 'p1', {
      modules: [{ moduleId: 'core', amount: 5 }, { moduleId: 'work', amount: 60 }],
      extras: [{ applicationFeatureId: 'users', amount: 10 }],
      rowVersion: 3,
    })
  })

  it('does not save while a module has no price', async () => {
    await render()
    await type('price-module-work', '')
    await save()

    expect(changePlanPrice).not.toHaveBeenCalled()
    expect(document.body.textContent).toContain('Enter an amount, 0 or more.')
  })
})

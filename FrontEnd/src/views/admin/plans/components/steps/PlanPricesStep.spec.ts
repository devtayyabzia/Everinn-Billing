import type { CatalogApplication } from '@/services/plans'
import type { Region } from '@/services/regions'
import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { reactive } from 'vue'
import { emptyForm } from '../../planForm'
import PlanPricesStep from './PlanPricesStep.vue'

const module = (id: string, name: string) => ({ id, code: id, name, description: '', isMandatory: true, requiredModuleIds: [] })
const catalog: CatalogApplication[] = [{
  id: 'everinn', code: 'everinn', name: 'Everinn',
  modules: [module('core', 'Core'), module('employees', 'Employee Management')],
  features: [
    { id: 'users', moduleId: 'core', code: 'users', name: 'Users', description: '', kind: 'Quota', unitLabel: 'users', isMandatory: true, isUsers: true },
    { id: 'leaves', moduleId: 'employees', code: 'leaves', name: 'Leaves', description: '', kind: 'Boolean', unitLabel: '', isMandatory: true, isUsers: false },
  ],
}]
const regions = [{
  id: 'us', code: 'US', name: 'Global', currency: 'USD', isActive: true, isDefault: true, countries: [],
  gateways: [{ gatewayId: 'cash', name: 'Cash', isCash: true, isEnabled: true, gatewayIsActive: true }],
}] as unknown as Region[]

function render(seatBillingModel: 'PerSeat' | 'SeatBundle') {
  const form = reactive(emptyForm(catalog))
  form.apps[0]!.included = true
  form.seatBillingModel = seatBillingModel
  form.apps[0]!.features[0]!.quantity = '10'
  form.apps[0]!.features[0]!.maxExtra = '5'
  form.prices = [{ regionId: 'us', gatewayId: 'cash', isActive: true, modules: { core: '0', employees: '7' }, extras: { users: '10' }, earlier: [] }]
  return { form, view: mount(PlanPricesStep, { props: { form, errors: {}, regions, published: false, readonly: false, canSwitch: false } }) }
}

describe('PlanPricesStep', () => {
  it('takes a price for each module and one for an extra user, and shows the bundle total', async () => {
    const { form, view } = render('SeatBundle')
    expect(view.findAll('input')).toHaveLength(3)
    expect(view.find('[data-test="price-total-Global-Cash"]').text()).toContain('7.00')

    await view.find('#module-us-cash-core').setValue('3')

    expect(form.prices[0]!.modules.core).toBe('3')
    expect(view.find('[data-test="price-total-Global-Cash"]').text()).toContain('10.00')
  })

  it('charges the modules for every user in a per-seat plan', () => {
    const { view } = render('PerSeat')
    expect(view.findAll('input')).toHaveLength(2)
    expect(view.find('[data-test="price-total-Global-Cash"]').text()).toContain('70.00')
    expect(view.text()).toContain('each user, per month')
  })
})

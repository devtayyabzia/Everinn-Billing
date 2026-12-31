import type { CatalogApplication } from '@/services/plans'
import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { nextTick, reactive } from 'vue'
import { emptyForm } from '../../planForm'
import PlanApplicationsStep from './PlanApplicationsStep.vue'

const module = (id: string, name: string, isMandatory: boolean) => ({ id, code: id, name, description: '', isMandatory, requiredModuleIds: [] })
const catalog: CatalogApplication[] = [{
  id: 'everinn', code: 'everinn', name: 'Everinn',
  modules: [module('core', 'Core', true), module('work', 'Work Management', false)],
  features: [
    { id: 'users', moduleId: 'core', code: 'users', name: 'Users', description: '', kind: 'Quota', unitLabel: 'users', isMandatory: true, isUsers: true },
    { id: 'projects', moduleId: 'work', code: 'projects', name: 'Projects', description: '', kind: 'Quota', unitLabel: 'projects', isMandatory: true, isUsers: false },
    { id: 'boards', moduleId: 'work', code: 'boards', name: 'Boards', description: '', kind: 'Quota', unitLabel: 'boards', isMandatory: false, isUsers: false, parentFeatureId: 'projects' },
  ],
}]

function render(seatBillingModel: 'PerSeat' | 'SeatBundle' = 'SeatBundle') {
  const form = reactive(emptyForm(catalog))
  form.apps[0]!.included = true
  form.seatBillingModel = seatBillingModel
  return { form, view: mount(PlanApplicationsStep, { props: { form, errors: {}, locked: false, readonly: false } }) }
}

describe('PlanApplicationsStep', () => {
  it('shows a module\'s features once the module is included, with its must-have ones fixed on', async () => {
    const { form, view } = render()
    expect(view.find('[data-test="module-Core"]').attributes('disabled')).toBeDefined()
    expect(view.find('[data-test="feature-Projects"]').exists()).toBe(false)

    await view.find('[data-test="module-Work Management"]').trigger('click')
    await nextTick()

    expect(form.apps[0]!.features.map(feature => feature.isEnabled)).toEqual([true, true, false])
    expect(view.find('[data-test="feature-Projects"]').attributes('disabled')).toBeDefined()
    expect(view.find('[data-test="feature-Boards"]').attributes('disabled')).toBeUndefined()
  })

  it('lets projects be unlimited but not users', async () => {
    const { view } = render()
    await view.find('[data-test="module-Work Management"]').trigger('click')
    await nextTick()

    expect(view.find('[data-test="unlimited-Projects"]').exists()).toBe(true)
    expect(view.find('[data-test="unlimited-Users"]').exists()).toBe(false)
  })

  it('asks how many more users a bundle sells, and only for a cap per seat', () => {
    const bundle = render().view
    expect(bundle.find('[data-test="extra-Users"]').exists()).toBe(true)
    expect(bundle.find('[data-test="cap-Users"]').exists()).toBe(false)
    expect(bundle.find('[data-test="quantity-Users"]').attributes('disabled')).toBeUndefined()

    const perSeat = render('PerSeat').view
    expect(perSeat.find('[data-test="extra-Users"]').exists()).toBe(false)
    expect(perSeat.find('[data-test="cap-Users"]').exists()).toBe(true)
    expect(perSeat.find('[data-test="quantity-Users"]').attributes('disabled')).toBeDefined()
  })
})

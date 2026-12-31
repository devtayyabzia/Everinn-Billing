import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { reactive } from 'vue'
import { emptyForm } from '../../planForm'
import PlanBillingStep from './PlanBillingStep.vue'

describe('PlanBillingStep', () => {
  it('explains what each way of selling seats charges', () => {
    const view = mount(PlanBillingStep, { props: { form: emptyForm([]), errors: {}, intervalLocked: false, modelLocked: false, published: false, readonly: false } })

    expect(view.text()).toContain('costs the plan’s module prices')
    expect(view.text()).toContain('One price with a set number of seats')
    expect(view.text()).not.toContain('Both are billed the same way')
  })

  it('goes back to one seat when seats are sold one by one', async () => {
    const users = { id: 'users', moduleId: 'core', code: 'users', name: 'Employees', description: '', kind: 'Quota' as const, unitLabel: 'employees', isMandatory: true, isUsers: true }
    const form = reactive(emptyForm([{ id: 'everinn', code: 'everinn', name: 'Everinn', modules: [], features: [users] }]))
    form.apps[0]!.features[0]!.quantity = '10'
    const view = mount(PlanBillingStep, { props: { form, errors: {}, intervalLocked: false, modelLocked: false, published: false, readonly: false } })

    await view.find('[data-test="seat-PerSeat"]').setValue(true)

    expect(form.seatBillingModel).toBe('PerSeat')
    expect(form.apps[0]!.features[0]!.quantity).toBe('1')
  })
})

import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { emptyForm } from '../../planForm'
import PlanBillingStep from './PlanBillingStep.vue'

describe('PlanBillingStep', () => {
  it('explains what each way of selling users charges', () => {
    const view = mount(PlanBillingStep, { props: { form: emptyForm([]), errors: {}, intervalLocked: false, modelLocked: false, published: false, readonly: false } })

    expect(view.text()).toContain('Every user costs the plan’s module prices')
    expect(view.text()).toContain('One price with a set number of users')
    expect(view.text()).not.toContain('Both are billed the same way')
  })
})

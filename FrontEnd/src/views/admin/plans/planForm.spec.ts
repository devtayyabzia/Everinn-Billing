import type { CatalogApplication, PlanDetails } from '@/services/plans'
import type { Region } from '@/services/regions'
import { describe, expect, it } from 'vitest'
import { emptyForm, extraFeatures, formFromPlan, includedModules, priceChanged, priceTotal, setIncluded, setModuleIncluded, setSeatModel, toRequest, validateStep } from './planForm'

const catalog: CatalogApplication[] = [{
  id: 'app-1',
  code: 'TIMELINKS',
  name: 'TimeLinks',
  modules: [{ id: 'app', code: 'app', name: 'Default', description: '', isMandatory: true, requiredModuleIds: [] }],
  features: [
    { id: 'users', moduleId: 'app', code: 'USERS', name: 'Users', description: '', kind: 'Quota', unitLabel: 'users', isMandatory: true, isUsers: true },
    { id: 'export', moduleId: 'app', code: 'EXPORT', name: 'Export', description: '', kind: 'Boolean', unitLabel: '', isMandatory: false, isUsers: false },
  ],
}]

const regions = [{
  id: 'pk', code: 'PK', name: 'Pakistan', currency: 'PKR', isActive: true, isDefault: true,
  countries: [], gateways: [], hasOnlineGateway: false, hasActiveOnlineGateway: false,
}] as Region[]

function plan(overrides: Partial<PlanDetails['currentVersion']> = {}): PlanDetails {
  return {
    id: 'plan-1', code: 'BUSINESS', name: 'Business', description: '', interval: 'Monthly',
    isActive: true, isPublic: true, isUnrestricted: false, hasSubscriptions: false, currentSubscriptionCount: 0,
    createdAt: '2026-12-01T00:00:00Z', rowVersion: 7,
    currentVersion: {
      id: 'v1', versionNumber: 1, status: 'Published', trialDays: 14, seatBillingModel: 'SeatBundle',
      applications: [{
        applicationId: 'app-1',
        name: 'TimeLinks',
        features: [
          { applicationFeatureId: 'users', moduleId: 'app', moduleName: 'Default', code: 'USERS', name: 'Users', kind: 'Quota', isMandatory: true, isEnabled: true, isUnlimited: false, quantity: 5, maxAdditionalQuantity: 10, additionalQuantityStep: 5 },
          { applicationFeatureId: 'export', moduleId: 'app', moduleName: 'Default', code: 'EXPORT', name: 'Export', kind: 'Boolean', isMandatory: false, isEnabled: true, isUnlimited: false, quantity: null, maxAdditionalQuantity: 0, additionalQuantityStep: 1 },
        ],
      }],
      prices: [
        { id: 'old', regionId: 'pk', regionName: 'Pakistan', gatewayId: 'cash', gatewayName: 'Cash', currency: 'PKR', amount: 900, modules: [{ moduleId: 'app', name: 'Default', amount: 900 }], isActive: false, createdAt: '2026-12-01T00:00:00Z', deactivatedAt: '2026-12-05T00:00:00Z', isReplaced: true, extras: [{ applicationFeatureId: 'users', applicationName: 'TimeLinks', featureName: 'Users', amount: 90 }] },
        { id: 'new', regionId: 'pk', regionName: 'Pakistan', gatewayId: 'cash', gatewayName: 'Cash', currency: 'PKR', amount: 1000, modules: [{ moduleId: 'app', name: 'Default', amount: 1000 }], isActive: true, createdAt: '2026-12-05T00:00:00Z', replacedPriceId: 'old', isReplaced: false, extras: [{ applicationFeatureId: 'users', applicationName: 'TimeLinks', featureName: 'Users', amount: 100 }] },
      ],
      ...overrides,
    },
  }
}

describe('planForm', () => {
  it('leaves out a feature\'s children when the feature is left out', () => {
    const catalog = ['projects', 'boards', 'client'].map(id => ({
      id, moduleId: 'work', code: id, name: id, description: '', kind: 'Boolean' as const, unitLabel: '', isMandatory: false, isUsers: false,
      parentFeatureId: id === 'projects' ? null : 'projects',
    }))
    const app = emptyForm([{ id: 'everinn', code: 'everinn', name: 'Everinn', modules: [{ id: 'work', code: 'work', name: 'Work', description: '', isMandatory: false, requiredModuleIds: [] }], features: catalog }]).apps[0]!
    const [projects, boards, client] = app.features
    for (const feature of app.features) setIncluded(app, feature, true)

    setIncluded(app, client!, false)
    expect([projects!.isEnabled, boards!.isEnabled]).toEqual([true, true])

    setIncluded(app, projects!, false)
    expect([boards!.isEnabled, client!.isEnabled]).toEqual([false, false])
  })

  it('starts a new plan with the users feature on and nothing included', () => {
    const form = emptyForm(catalog)
    expect(form.apps[0]!.included).toBe(false)
    expect(form.apps[0]!.features[0]).toMatchObject({ isEnabled: true, quantity: '1' })
    expect(form.apps[0]!.features[1]).toMatchObject({ isEnabled: false, quantity: '' })
  })

  it('shows the newest price of each gateway and lists the rows it replaced', () => {
    const form = formFromPlan(plan(), catalog)
    expect(form.prices).toHaveLength(1)
    expect(form.prices[0]).toMatchObject({ priceId: 'new', modules: { app: '1000' }, extras: { users: '100' } })
    expect(form.prices[0]!.earlier.map(row => row.id)).toEqual(['old'])
  })

  it('asks for an extra price only for features that sell extras', () => {
    expect(extraFeatures(formFromPlan(plan(), catalog)).map(item => item.feature.applicationFeatureId)).toEqual(['users'])
  })

  it('checks each step', () => {
    const form = emptyForm(catalog)
    expect(validateStep('basics', form, regions)).toHaveProperty('plan-name')
    form.trialDays = '400'
    expect(validateStep('billing', form, regions)).toHaveProperty('plan-trial')

    form.apps[0]!.included = true
    form.apps[0]!.features[0]!.maxExtra = '7'
    form.apps[0]!.features[0]!.step = '5'
    expect(Object.values(validateStep('applications', form, regions))).toContain('Use a multiple of the pack size (5).')
  })

  it('refuses decimals in a currency that has none', () => {
    const form = formFromPlan(plan(), catalog)
    form.prices[0]!.modules.app = '1000.50'
    expect(Object.values(validateStep('prices', form, regions))).toContain('PKR amounts have no decimals.')
  })

  it('sends a draft whole, with off features carrying no quantity', () => {
    const form = emptyForm(catalog)
    form.name = ' Starter '
    form.apps[0]!.included = true
    const request = toRequest(form, { published: false })
    expect(request.name).toBe('Starter')
    expect(request.currentVersion!.applications).toEqual([{
      applicationId: 'app-1',
      features: [
        { applicationFeatureId: 'users', isEnabled: true, isUnlimited: false, quantity: 1, maxAdditionalQuantity: 0, additionalQuantityStep: 1 },
        { applicationFeatureId: 'export', isEnabled: false, isUnlimited: false, quantity: null, maxAdditionalQuantity: 0, additionalQuantityStep: 1 },
      ],
    }])
  })

  it('sends a published plan without applications and with only changed prices', () => {
    const form = formFromPlan(plan(), catalog)
    expect(toRequest(form, { published: true, rowVersion: 7 }).currentVersion).toMatchObject({ applications: undefined, prices: [] })

    form.prices[0]!.extras.users = '120'
    expect(priceChanged(form, form.prices[0]!)).toBe(true)
    const request = toRequest(form, { published: true, rowVersion: 7 })
    expect(request.rowVersion).toBe(7)
    expect(request.currentVersion!.prices).toEqual([{ regionId: 'pk', gatewayId: 'cash', modules: [{ moduleId: 'app', amount: 1000 }], extras: [{ applicationFeatureId: 'users', amount: 120 }] }])
  })

  describe('with several modules', () => {
    const feature = (id: string, moduleId: string, isMandatory: boolean, isUsers = false) => ({
      id, moduleId, code: id, name: id, description: '', kind: isUsers ? 'Quota' as const : 'Boolean' as const, unitLabel: isUsers ? 'users' : '', isMandatory, isUsers,
    })
    const module = (id: string, isMandatory: boolean, requiredModuleIds: string[] = []) => ({ id, code: id, name: id, description: '', isMandatory, requiredModuleIds })
    const everinn: CatalogApplication[] = [{
      id: 'everinn', code: 'everinn', name: 'Everinn',
      modules: [module('core', true), module('attendance', false), module('payroll', false, ['attendance'])],
      features: [feature('users', 'core', true, true), feature('attendance', 'attendance', true), feature('rota', 'attendance', false), feature('loans', 'payroll', true)],
    }]
    const start = () => {
      const form = emptyForm(everinn)
      form.apps[0]!.included = true
      return { form, app: form.apps[0]! }
    }
    const on = (app: ReturnType<typeof start>['app']) => app.features.filter(item => item.isEnabled).map(item => item.applicationFeatureId)

    it('includes a module with its must-have features and the modules it needs', () => {
      const { form, app } = start()
      expect(on(app)).toEqual(['users'])

      setModuleIncluded(app, app.modules[2]!, true)

      expect(on(app)).toEqual(['users', 'attendance', 'loans'])
      expect(includedModules(form).map(item => item.module.id)).toEqual(['core', 'attendance', 'payroll'])
    })

    it('leaves out the modules that need a module when it is left out', () => {
      const { app } = start()
      setModuleIncluded(app, app.modules[2]!, true)

      setModuleIncluded(app, app.modules[1]!, false)

      expect(on(app)).toEqual(['users'])
    })

    it('adds up module prices: once in a bundle, for every included user per seat', () => {
      const { form, app } = start()
      setModuleIncluded(app, app.modules[1]!, true)
      app.features[0]!.quantity = '3'
      const price = { regionId: 'pk', gatewayId: 'cash', isActive: true, modules: { core: '10', attendance: '5', payroll: '99' }, extras: {}, earlier: [] }

      form.seatBillingModel = 'SeatBundle'
      expect(priceTotal(form, price)).toBe(15)
      form.seatBillingModel = 'PerSeat'
      expect(priceTotal(form, price)).toBe(45)
    })

    it('asks for the price of every included module', () => {
      const { form, app } = start()
      setModuleIncluded(app, app.modules[1]!, true)
      form.prices = [{ regionId: 'pk', gatewayId: 'cash', isActive: true, modules: { core: '0' }, extras: {}, earlier: [] }]

      expect(Object.keys(validateStep('prices', form, regions))).toEqual(['module-pk-cash-attendance'])
    })
  })

  it('sells seats up to the cap, or without one, and takes no extra price for them', () => {
    const form = emptyForm(catalog)
    form.seatBillingModel = 'PerSeat'
    form.apps[0]!.included = true
    const users = form.apps[0]!.features[0]!
    const sent = () => toRequest(form, { published: false }).currentVersion!.applications![0]!.features[0]!

    expect(sent()).toMatchObject({ quantity: 1, maxAdditionalQuantity: 100_000, additionalQuantityStep: 1 })
    users.cap = '50'
    expect(sent()).toMatchObject({ quantity: 1, maxAdditionalQuantity: 49 })
    expect(extraFeatures(form)).toEqual([])

    users.quantity = '60'
    expect(Object.values(validateStep('applications', form, regions))).toEqual(['Enter 60 or more, or leave it empty for no limit.'])
  })

  it('includes one seat per seat, also in a draft saved with more', () => {
    const form = emptyForm(catalog)
    const users = form.apps[0]!.features[0]!
    users.quantity = '10'
    setSeatModel(form, 'SeatBundle')
    expect(users.quantity).toBe('10')
    setSeatModel(form, 'PerSeat')
    expect(form.seatBillingModel).toBe('PerSeat')
    expect(users.quantity).toBe('1')

    const saved = plan({ seatBillingModel: 'PerSeat', status: 'Draft' })
    saved.currentVersion.applications[0]!.features[0]!.quantity = 3
    expect(formFromPlan(saved, catalog).apps[0]!.features[0]!.quantity).toBe('1')
  })

  it('reads the cap back from a saved per-seat plan', () => {
    const saved = plan({ seatBillingModel: 'PerSeat' })
    const users = saved.currentVersion.applications[0]!.features[0]!
    users.additionalQuantityStep = 1
    users.maxAdditionalQuantity = 45
    expect(formFromPlan(saved, catalog).apps[0]!.features[0]!.cap).toBe('50')
    users.maxAdditionalQuantity = 100_000
    expect(formFromPlan(saved, catalog).apps[0]!.features[0]!.cap).toBe('')
  })
})

import { describe, expect, it } from 'vitest'
import { isUncapped, noSeatCap } from './seats'

describe('isUncapped', () => {
  it('knows a plan without a cap, also after some users were bought', () => {
    expect(isUncapped(noSeatCap)).toBe(true)
    expect(isUncapped(noSeatCap - 300)).toBe(true)
    expect(isUncapped(49)).toBe(false)
  })
})

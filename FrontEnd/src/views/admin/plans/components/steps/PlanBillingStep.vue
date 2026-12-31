<script setup lang="ts">
import type { FormErrors, PlanForm } from '../../planForm'
import { Lock } from '@lucide/vue'
import AffixInput from '@/components/form/AffixInput.vue'
import FormField from '@/components/form/FormField.vue'
import RadioCard from '@/components/form/RadioCard.vue'
import RadioCardGroup from '@/components/form/RadioCardGroup.vue'
import { setSeatModel } from '../../planForm'
import FormSection from '../FormSection.vue'

defineProps<{ errors: FormErrors, intervalLocked: boolean, modelLocked: boolean, published: boolean, readonly: boolean }>()
const form = defineModel<PlanForm>('form', { required: true })

const trialPresets = [0, 7, 10, 14, 30]
const isPreset = (days: number) => form.value.trialDays.trim() !== '' && Number(form.value.trialDays) === days
</script>

<template>
  <div class="flex flex-col gap-6">
    <FormSection title="Billing interval" description="How often organizations on this plan are billed. Every price you set is for one interval.">
      <RadioCardGroup id="plan-interval" label="Billing interval" hide-label :disabled="readonly">
        <RadioCard v-model="form.interval" value="Monthly" name="plan-interval" title="Monthly" :disabled="intervalLocked" data-test="interval-Monthly">
          Renews after the start month’s days: 31 or 30, February counted as 30.
        </RadioCard>
        <RadioCard v-model="form.interval" value="Yearly" name="plan-interval" title="Yearly" :disabled="intervalLocked" data-test="interval-Yearly">
          Renews after 365 days, or 366 when the year has 29 February.
        </RadioCard>
      </RadioCardGroup>
      <span v-if="intervalLocked" class="-mt-2 flex items-center gap-1.5 text-[13px] text-muted-foreground">
        <Lock class="size-3.5" aria-hidden="true" />Fixed because organizations subscribe to it. For another interval, create a new plan.
      </span>
    </FormSection>

    <FormSection
      title="Free trial"
      :description="`Days an organization can use the plan before its first invoice is due. An organization gets one trial ever.${published ? ' A change applies to new subscriptions only.' : ''}`"
    >
      <FormField id="plan-trial" label="Trial length" :error="errors['plan-trial']" hint="0 means no trial; at most 365 days." v-slot="field">
        <div class="flex flex-wrap items-center gap-2.5">
          <AffixInput
            v-bind="field"
            v-model="form.trialDays"
            suffix="days"
            inputmode="numeric"
            :disabled="readonly"
            class="w-32"
            data-test="plan-trial"
          />
          <div class="flex flex-wrap gap-1.5" role="group" aria-label="Common trial lengths">
            <button
              v-for="days in trialPresets"
              :key="days"
              type="button"
              :disabled="readonly"
              :aria-pressed="isPreset(days)"
              :class="[
                'h-7 rounded-md border px-2 text-[13px] disabled:cursor-not-allowed disabled:opacity-60',
                isPreset(days) ? 'border-foreground font-medium ring-1 ring-foreground ring-inset' : 'border-input hover:border-c2',
              ]"
              :data-test="`trial-${days}`"
              @click="form.trialDays = String(days)"
            >
              {{ days === 0 ? 'No trial' : `${days} days` }}
            </button>
          </div>
        </div>
      </FormField>
    </FormSection>

    <FormSection title="How seats are sold" description="This decides what the module prices in Prices mean.">
      <RadioCardGroup id="plan-seat-model" label="How seats are sold" hide-label :disabled="readonly">
        <RadioCard :model-value="form.seatBillingModel" value="PerSeat" @update:model-value="setSeatModel(form, 'PerSeat')" name="plan-seat-model" title="Per seat" :disabled="modelLocked" data-test="seat-PerSeat">
          Every seat, such as an employee, costs the plan’s module prices. You can set the most seats an organization may have.
        </RadioCard>
        <RadioCard :model-value="form.seatBillingModel" value="SeatBundle" @update:model-value="setSeatModel(form, 'SeatBundle')" name="plan-seat-model" title="Bundle" :disabled="modelLocked" data-test="seat-SeatBundle">
          One price with a set number of seats in it, for example 10 employees. You choose how many more can be bought, and what each costs.
        </RadioCard>
      </RadioCardGroup>
      <span v-if="modelLocked" class="-mt-2 flex items-center gap-1.5 text-[13px] text-muted-foreground">
        <Lock class="size-3.5" aria-hidden="true" />Fixed once published.
      </span>
    </FormSection>
  </div>
</template>

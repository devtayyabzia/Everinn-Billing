<script setup lang="ts">
import type { ApplicationModule } from '@/services/applications'
import type { AppForm, FeatureForm, FormErrors, PlanForm } from '../../planForm'
import { Lock } from '@lucide/vue'
import LabelCapsule from '@/components/display/LabelCapsule.vue'
import EmptyState from '@/components/feedback/EmptyState.vue'
import FieldError from '@/components/form/FieldError.vue'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { canBeUnlimited, fieldId, isModuleIncluded, parentOf, setIncluded, setModuleIncluded } from '../../planForm'

const props = defineProps<{ errors: FormErrors, locked: boolean, readonly: boolean }>()
const form = defineModel<PlanForm>('form', { required: true })

const id = (app: AppForm, feature: FeatureForm, field: string) => fieldId.feature(app.applicationId, feature.applicationFeatureId, field)
const error = (app: AppForm, feature: FeatureForm, field: string) => props.errors[id(app, feature, field)]
const fixedOn = (feature: FeatureForm) => feature.isMandatory || feature.isUsers
const isQuota = (feature: FeatureForm) => feature.kind === 'Quota'
const showQuantity = (feature: FeatureForm) => isQuota(feature) && feature.isEnabled
const showExtras = (feature: FeatureForm) => showQuantity(feature) && feature.isUsers && !feature.isUnlimited
const showCap = (feature: FeatureForm) => showExtras(feature) && form.value.seatBillingModel === 'PerSeat'
/** A module's features, listed once the module is in the plan. */
const moduleFeatures = (app: AppForm, module: ApplicationModule) =>
  isModuleIncluded(app, module) ? app.features.filter(feature => feature.moduleId === module.id) : []
/** The optional modules this one brings with it. */
const needs = (app: AppForm, module: ApplicationModule) => {
  const names = app.modules.filter(other => !other.isMandatory && module.requiredModuleIds.includes(other.id)).map(other => other.name)
  return names.length ? `Needs ${names.join(' and ')}.` : ''
}
const disabled = () => props.locked || props.readonly
/** The parent still to be ticked before this feature can be. */
const waitingFor = (app: AppForm, feature: FeatureForm) => {
  const parent = parentOf(app, feature)
  return parent && !parent.isEnabled ? parent : null
}
const numberInput = 'h-8.5 w-21 px-2.5 text-right tabular-nums'
// The elbow line that ties a child feature to the parent above it.
const childConnector = 'before:absolute before:-left-5 before:-top-2.5 before:h-5 before:w-3 before:rounded-bl-md before:border-b before:border-l'
</script>

<template>
  <div class="flex flex-col gap-3.5">
    <span v-if="locked" class="flex items-center gap-1.5 text-[13px] text-muted-foreground">
      <Lock class="size-3.5" aria-hidden="true" />Applications and features are fixed once a plan is published. Changing them needs a new version of the plan.
    </span>
    <p v-else class="m-0 text-[13px] text-muted-foreground">
      Pick the applications and modules in this plan, and what each includes. Each module gets a price in the next step.
      {{ form.seatBillingModel === 'PerSeat' ? 'Seats are sold one by one, so their quantity is 1.' : 'Seats are sold as a bundle: the quantity comes with the plan.' }}
    </p>
    <FieldError v-if="errors['plan-apps']" id="plan-apps" role="alert">{{ errors['plan-apps'] }}</FieldError>

    <EmptyState v-if="!form.apps.length" title="No applications to include" description="Add applications and their features on the Applications page first." />

    <div v-for="app in form.apps" :key="app.applicationId" class="overflow-clip rounded-xl border" :data-test="`app-${app.name}`">
      <div class="flex flex-wrap items-center gap-3 px-4 py-3">
        <label :class="['flex min-h-8 flex-1 items-center gap-2.5 text-sm font-semibold', disabled() ? 'cursor-default' : 'cursor-pointer']">
          <Checkbox
            :model-value="app.included"
            :disabled="disabled()"
            :data-test="`include-${app.name}`"
            @update:model-value="value => app.included = value === true"
          />
          {{ app.name }}
        </label>
        <span class="text-[13px] text-muted-foreground">
          {{ app.included ? `${app.features.filter(feature => feature.isEnabled).length} of ${app.features.length} features` : 'Not in this plan' }}
        </span>
      </div>

      <div v-if="app.included" class="overflow-x-auto">
        <table class="w-full border-separate border-spacing-0 text-sm">
          <thead>
            <tr class="text-left text-xs text-muted-foreground">
              <th class="w-[34%] border-t px-4 py-2 font-medium whitespace-nowrap">Feature</th>
              <th class="w-[12%] border-t px-4 py-2 font-medium whitespace-nowrap">Included</th>
              <th class="w-[26%] border-t px-4 py-2 font-medium whitespace-nowrap">Quantity</th>
              <th class="w-[28%] border-t px-4 py-2 font-medium whitespace-nowrap">More seats</th>
            </tr>
          </thead>
          <tbody>
            <template v-for="module in app.modules" :key="module.id">
              <tr v-if="app.modules.length > 1">
                <th colspan="4" scope="rowgroup" class="border-t bg-muted px-4 py-2.5 text-left">
                  <label :class="['flex items-center gap-2.5 text-sm font-semibold', disabled() || module.isMandatory ? 'cursor-default' : 'cursor-pointer']">
                    <Checkbox
                      :model-value="isModuleIncluded(app, module)"
                      :disabled="disabled() || module.isMandatory"
                      :data-test="`module-${module.name}`"
                      @update:model-value="value => setModuleIncluded(app, module, value === true)"
                    />
                    {{ module.name }}
                    <LabelCapsule v-if="module.isMandatory">Always included</LabelCapsule>
                  </label>
                  <span v-if="module.description || needs(app, module)" class="ml-6.5 block text-xs font-normal text-muted-foreground">{{ [module.description, needs(app, module)].filter(Boolean).join(' ') }}</span>
                </th>
              </tr>
              <tr v-for="feature in moduleFeatures(app, module)" :key="feature.applicationFeatureId">
                <td :class="['border-t px-4 py-2.5 align-middle', feature.parentFeatureId && 'pl-11']">
                  <div :class="['relative flex min-w-45 flex-col gap-0.5', feature.parentFeatureId && childConnector]">
                    <span class="flex flex-wrap items-center gap-2 font-medium">
                      {{ feature.name }}
                      <LabelCapsule v-if="fixedOn(feature)">Always included</LabelCapsule>
                    </span>
                    <span v-if="waitingFor(app, feature)" class="text-xs text-muted-foreground" :data-test="`waiting-${feature.name}`">
                      {{ feature.isEnabled ? `Needs ${waitingFor(app, feature)!.name}. Include it too, or leave this out.` : `Include ${waitingFor(app, feature)!.name} first.` }}
                    </span>
                    <span v-else-if="feature.description" class="text-xs text-muted-foreground">{{ feature.description }}</span>
                  </div>
                </td>
                <td class="border-t px-4 py-2.5 align-middle">
                  <Checkbox
                    :model-value="feature.isEnabled"
                    :disabled="disabled() || fixedOn(feature) || (!!waitingFor(app, feature) && !feature.isEnabled)"
                    :aria-label="`Include ${feature.name}`"
                    :data-test="`feature-${feature.name}`"
                    @update:model-value="value => setIncluded(app, feature, value === true)"
                  />
                </td>
                <td class="border-t px-4 py-2.5 align-middle">
                  <template v-if="showQuantity(feature)">
                    <div class="flex flex-wrap items-center gap-3">
                      <span class="inline-flex items-center gap-2.5">
                        <Input
                          :id="id(app, feature, 'quantity')"
                          :model-value="feature.isUnlimited ? '' : feature.quantity"
                          inputmode="numeric"
                          :disabled="disabled() || feature.isUnlimited || (feature.isUsers && form.seatBillingModel === 'PerSeat')"
                          :data-test="`quantity-${feature.name}`"
                          :aria-invalid="error(app, feature, 'quantity') ? 'true' : undefined"
                          :aria-describedby="error(app, feature, 'quantity') ? `${id(app, feature, 'quantity')}-error` : undefined"
                          :aria-label="`${feature.name} included`"
                          :class="numberInput"
                          @update:model-value="value => feature.quantity = String(value)"
                        />
                        <span class="text-[13px] text-muted-foreground">{{ feature.unitLabel }}</span>
                      </span>
                      <label v-if="canBeUnlimited(feature)" :class="['flex min-h-8 items-center gap-2.5 text-[13px]', disabled() ? 'cursor-default' : 'cursor-pointer']">
                        <Checkbox
                          :model-value="feature.isUnlimited"
                          :disabled="disabled()"
                          :data-test="`unlimited-${feature.name}`"
                          @update:model-value="value => feature.isUnlimited = value === true"
                        />
                        Unlimited
                      </label>
                    </div>
                    <FieldError v-if="error(app, feature, 'quantity')" :id="`${id(app, feature, 'quantity')}-error`" class="mt-1 text-xs">{{ error(app, feature, 'quantity') }}</FieldError>
                  </template>
                  <span v-else class="text-muted-foreground">{{ !isQuota(feature) && feature.isEnabled ? 'Included' : '—' }}</span>
                </td>
                <td class="border-t px-4 py-2.5 align-middle">
                  <template v-if="showCap(feature)">
                    <div class="flex flex-wrap items-center gap-2 text-[13px] whitespace-nowrap text-muted-foreground">
                      Up to
                      <Input
                        :id="id(app, feature, 'cap')"
                        v-model="feature.cap"
                        inputmode="numeric"
                        placeholder="No limit"
                        :disabled="disabled()"
                        :aria-invalid="error(app, feature, 'cap') ? 'true' : undefined"
                        :aria-describedby="error(app, feature, 'cap') ? `${id(app, feature, 'cap')}-error` : undefined"
                        :aria-label="`Most ${feature.unitLabel} in total`"
                        :class="numberInput"
                        :data-test="`cap-${feature.name}`"
                      />
                      {{ feature.unitLabel }}
                    </div>
                    <FieldError v-if="error(app, feature, 'cap')" :id="`${id(app, feature, 'cap')}-error`" class="mt-1 text-xs">{{ error(app, feature, 'cap') }}</FieldError>
                    <span class="text-xs text-muted-foreground">Leave empty for no limit. Past it, the organization changes plan.</span>
                  </template>
                  <template v-else-if="showExtras(feature)">
                    <div class="flex flex-wrap items-center gap-2 text-[13px] whitespace-nowrap text-muted-foreground">
                      Up to
                      <Input
                        :id="id(app, feature, 'extra')"
                        v-model="feature.maxExtra"
                        inputmode="numeric"
                        :disabled="disabled()"
                        :aria-invalid="error(app, feature, 'extra') ? 'true' : undefined"
                        :aria-describedby="error(app, feature, 'extra') ? `${id(app, feature, 'extra')}-error` : undefined"
                        :aria-label="`Most extra ${feature.unitLabel || feature.name}`"
                        :class="numberInput"
                        :data-test="`extra-${feature.name}`"
                      />
                      more, packs of
                      <Input
                        :id="id(app, feature, 'step')"
                        v-model="feature.step"
                        inputmode="numeric"
                        :disabled="disabled()"
                        :aria-invalid="error(app, feature, 'step') ? 'true' : undefined"
                        :aria-describedby="error(app, feature, 'step') ? `${id(app, feature, 'step')}-error` : undefined"
                        :aria-label="`${feature.name} pack size`"
                        :class="[numberInput, 'w-16']"
                      />
                    </div>
                    <FieldError v-if="error(app, feature, 'extra')" :id="`${id(app, feature, 'extra')}-error`" class="mt-1 text-xs">{{ error(app, feature, 'extra') }}</FieldError>
                    <FieldError v-if="error(app, feature, 'step')" :id="`${id(app, feature, 'step')}-error`" class="mt-1 text-xs">{{ error(app, feature, 'step') }}</FieldError>
                    <span class="text-xs text-muted-foreground">0 means no more can be bought.</span>
                  </template>
                  <span v-else class="text-muted-foreground">—</span>
                </td>
              </tr>
            </template>
          </tbody>
        </table>
      </div>
    </div>
  </div>
</template>

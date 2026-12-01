<script setup lang="ts">
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Select from 'primevue/select'
import { computed, reactive, ref } from 'vue'
import { createContact, updateContact } from '@/api/contacts'
import { ApiError } from '@/api/client'
import type { Contact, ContactInput, Country } from '@/api/types'
import { validateContact, type ContactErrors, type ContactField } from '@/validation/contact'

const props = defineProps<{
  contact: Contact | null
  countries: Country[]
  /** Valores iniciais de um contato que ainda nao existe (linha de relatorio de importacao). */
  prefill?: Partial<ContactInput>
  /** Como gravar. Sem isso: cria ou edita o contato. A importacao grava pela rota do relatorio. */
  save?: (input: ContactInput) => Promise<unknown>
  title?: string
  /** "Padrao esperado" de cada campo (name, email, countryCode, phoneNumber), mostrado sob o campo. */
  hints?: Record<string, string>
}>()
const emit = defineEmits<{ saved: [contact: Contact]; close: [] }>()

const BRAZIL = 'BR'

const countryOptions = computed(() =>
  props.countries.map((c) => ({ iso2: c.iso2, label: `${c.name} (+${c.countryCode})`, countryCode: c.countryCode })),
)
const knownCodes = computed(() => (props.countries.length ? new Set(props.countries.map((c) => c.countryCode)) : undefined))

/** O DDI nao e unico ("1" e de varios paises); na edicao escolhemos o primeiro pais com o DDI do contato. */
function initialIso(): string {
  const code = props.contact?.countryCode ?? props.prefill?.countryCode
  if (!code) return BRAZIL
  return props.countries.find((c) => c.countryCode === code)?.iso2 ?? BRAZIL
}

const form = reactive({
  name: props.contact?.name ?? props.prefill?.name ?? '',
  email: props.contact?.email ?? props.prefill?.email ?? '',
  iso: initialIso(),
  phoneNumber: props.contact?.nationalNumber ?? props.prefill?.phoneNumber ?? '',
})
const errors = ref<ContactErrors>({})
const formError = ref('')
const saving = ref(false)

const selectedCountryCode = computed(
  () => props.countries.find((c) => c.iso2 === form.iso)?.countryCode ?? props.contact?.countryCode ?? '55',
)

// O backend chama de "phone" o erro de telefone (e de DDI); na tela ele fica no campo do numero.
const FIELD_MAP: Record<string, ContactField> = {
  name: 'name',
  email: 'email',
  phone: 'phoneNumber',
  phoneNumber: 'phoneNumber',
  countryCode: 'countryCode',
}

async function submit() {
  formError.value = ''
  const result = validateContact(
    {
      name: form.name,
      email: form.email,
      countryCode: selectedCountryCode.value,
      phoneNumber: form.phoneNumber,
    },
    knownCodes.value,
  )
  errors.value = result.ok ? {} : result.errors
  if (!result.ok) return

  saving.value = true
  try {
    const saved = props.save
      ? await props.save(result.values)
      : props.contact
        ? await updateContact(props.contact.id, result.values)
        : await createContact(result.values)
    emit('saved', saved as Contact)
  } catch (e) {
    showServerError(e)
  } finally {
    saving.value = false
  }
}

function showServerError(e: unknown) {
  if (!(e instanceof ApiError)) {
    formError.value = 'Não foi possível salvar. Tente novamente.'
    return
  }
  const field = e.field ? FIELD_MAP[e.field] : undefined
  if (field) {
    errors.value = {
      [field]: e.status === 409 ? 'Este telefone já está cadastrado para outro contato.' : e.message,
    }
  } else {
    formError.value = e.message
  }
}
</script>

<template>
  <Dialog
    :visible="true"
    modal
    append-to="self"
    :header="title ?? (contact ? 'Editar contato' : 'Novo contato')"
    :style="{ width: '28rem', maxWidth: '95vw' }"
    :closable="!saving"
    @update:visible="emit('close')"
  >
    <form class="form" data-testid="contact-form" novalidate @submit.prevent="submit">
      <Message v-if="formError" data-testid="form-error" severity="error" :closable="false">{{ formError }}</Message>

      <div class="field">
        <label for="contact-name">Nome</label>
        <InputText id="contact-name" v-model="form.name" name="name" autocomplete="off" :invalid="!!errors.name" fluid />
        <small v-if="errors.name" class="error">{{ errors.name }}</small>
        <small v-else-if="hints?.name" class="hint">{{ hints.name }}</small>
      </div>

      <div class="field">
        <label for="contact-email">E-mail</label>
        <InputText id="contact-email" v-model="form.email" name="email" type="email" autocomplete="off" :invalid="!!errors.email" fluid />
        <small v-if="errors.email" class="error">{{ errors.email }}</small>
        <small v-else-if="hints?.email" class="hint">{{ hints.email }}</small>
      </div>

      <div class="field">
        <label for="contact-country">País (DDI)</label>
        <Select
          v-model="form.iso"
          input-id="contact-country"
          :options="countryOptions"
          option-label="label"
          option-value="iso2"
          filter
          filter-placeholder="Buscar país ou DDI"
          :invalid="!!errors.countryCode"
          fluid
        />
        <small v-if="errors.countryCode" class="error">{{ errors.countryCode }}</small>
        <small v-else-if="hints?.countryCode" class="hint">{{ hints.countryCode }}</small>
      </div>

      <div class="field">
        <label for="contact-phone">Telefone</label>
        <InputText
          id="contact-phone"
          v-model="form.phoneNumber"
          name="phoneNumber"
          type="tel"
          autocomplete="off"
          placeholder="(11) 98765-4321"
          :invalid="!!errors.phoneNumber"
          fluid
        />
        <small v-if="errors.phoneNumber" class="error">{{ errors.phoneNumber }}</small>
        <small v-else-if="hints?.phoneNumber" class="hint">{{ hints.phoneNumber }}</small>
        <small v-else class="hint">Brasil: DDD + número, sem o +55. Outros países: só o número local.</small>
      </div>

      <div class="actions">
        <Button type="button" label="Cancelar" severity="secondary" text data-testid="cancel-form" :disabled="saving" @click="emit('close')" />
        <Button type="submit" label="Salvar" :loading="saving" />
      </div>
    </form>
  </Dialog>
</template>

<style scoped>
.form { display: flex; flex-direction: column; gap: 1rem; }
.field { display: flex; flex-direction: column; gap: 0.375rem; }
.error { color: var(--p-red-500); }
.hint { color: var(--p-text-muted-color); }
.actions { display: flex; justify-content: flex-end; gap: 0.5rem; }
</style>

<script setup lang="ts">
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable from 'primevue/datatable'
import Message from 'primevue/message'
import { computed, onMounted, ref } from 'vue'
import { ApiError } from '@/api/client'
import { listTrash, restoreContact } from '@/api/contacts'
import { purgeSelected } from '@/api/purge'
import type { Contact } from '@/api/types'
import AppHeader from '@/components/AppHeader.vue'
import PurgeConfirmDialog from '@/components/PurgeConfirmDialog.vue'
import { formatPhone } from '@/format/phone'
import { useSessionStore } from '@/stores/session'

const RESTORE_DAYS = 30
const DAY_MS = 24 * 3600_000

const session = useSessionStore()

const contacts = ref<Contact[]>([])
const loading = ref(true)
const error = ref('')
const message = ref('')
const restoringId = ref<string | null>(null)

const selected = ref<string[]>([])
const purgeOpen = ref(false)
const purging = ref(false)
const purgeError = ref('')

const messageOf = (e: unknown, fallback: string) => (e instanceof ApiError ? e.message : fallback)

/** Ultimo instante em que ainda da para restaurar (30 dias depois de excluir). A API tem a palavra final. */
const restorableUntil = (c: Contact) => new Date(Date.parse(c.deletedAt!) + RESTORE_DAYS * DAY_MS)
const expired = (c: Contact) => restorableUntil(c).getTime() <= Date.now()
const dateOf = (d: Date) => d.toLocaleDateString('pt-BR')

const rows = computed(() => [...contacts.value].sort((a, b) => Date.parse(b.deletedAt!) - Date.parse(a.deletedAt!)))

async function load() {
  loading.value = true
  error.value = ''
  try {
    contacts.value = await listTrash()
  } catch (e) {
    error.value = messageOf(e, 'Não foi possível carregar a lixeira.')
  } finally {
    loading.value = false
  }
}

async function restore(contact: Contact) {
  restoringId.value = contact.id
  error.value = ''
  message.value = ''
  try {
    await restoreContact(contact.id)
    contacts.value = contacts.value.filter((c) => c.id !== contact.id)
    selected.value = selected.value.filter((id) => id !== contact.id)
    message.value = `Contato ${contact.name} restaurado.`
  } catch (e) {
    error.value =
      e instanceof ApiError && e.status === 409
        ? 'Telefone já cadastrado em outro contato ativo. Altere ou exclua o outro contato e tente restaurar de novo.'
        : messageOf(e, 'Não foi possível restaurar o contato.')
  } finally {
    restoringId.value = null
  }
}

function openPurge() {
  purgeError.value = ''
  purgeOpen.value = true
}

async function purge(password: string) {
  purging.value = true
  purgeError.value = ''
  try {
    const ids = [...selected.value]
    const result = await purgeSelected(ids, password)
    contacts.value = contacts.value.filter((c) => !ids.includes(c.id))
    selected.value = []
    purgeOpen.value = false
    message.value = `${result.contacts} ${result.contacts === 1 ? 'contato apagado' : 'contatos apagados'} definitivamente.`
  } catch (e) {
    // 401 aqui e senha errada (a sessao nao cai: ver WRONG_PASSWORD_TITLE no cliente HTTP).
    purgeError.value =
      e instanceof ApiError && e.status === 401 ? 'Senha incorreta.' : messageOf(e, 'Não foi possível apagar. Tente novamente.')
  } finally {
    purging.value = false
  }
}

onMounted(load)
</script>

<template>
  <main class="page">
    <AppHeader />
    <header class="top">
      <h1>Lixeira</h1>
      <Button
        v-if="session.isAdmin"
        :label="`Excluir definitivamente (${selected.length})`"
        icon="pi pi-trash"
        severity="danger"
        :disabled="selected.length === 0"
        data-testid="purge-open"
        @click="openPurge"
      />
    </header>

    <p class="help">
      Contatos excluídos ficam aqui por {{ RESTORE_DAYS }} dias e podem ser restaurados. Depois disso são apagados de vez.
    </p>

    <Message v-if="error" severity="error" data-testid="trash-error" @close="error = ''">{{ error }}</Message>
    <Message v-if="message" severity="success" data-testid="trash-message" @close="message = ''">{{ message }}</Message>

    <DataTable :value="rows" :loading="loading" data-key="id" striped-rows>
      <template #empty><p class="empty">A lixeira está vazia.</p></template>
      <Column v-if="session.isAdmin" header="" style="width: 3rem">
        <template #body="{ data }">
          <input v-model="selected" type="checkbox" :value="data.id" :aria-label="`Selecionar ${data.name}`" :data-testid="`select-${data.id}`" />
        </template>
      </Column>
      <Column field="name" header="Nome" />
      <Column field="email" header="E-mail" />
      <Column header="Telefone">
        <template #body="{ data }">{{ formatPhone(data.countryCode, data.nationalNumber) }}</template>
      </Column>
      <Column header="Prazo">
        <template #body="{ data }">
          <span v-if="expired(data)" class="expired">Prazo vencido</span>
          <span v-else>Restaurável até {{ dateOf(restorableUntil(data)) }}</span>
        </template>
      </Column>
      <Column header="Ações" style="width: 9rem">
        <template #body="{ data }">
          <Button
            v-if="!expired(data)"
            label="Restaurar"
            icon="pi pi-undo"
            size="small"
            severity="secondary"
            :loading="restoringId === data.id"
            :data-testid="`restore-${data.id}`"
            @click="restore(data)"
          />
        </template>
      </Column>
    </DataTable>

    <PurgeConfirmDialog
      v-if="purgeOpen"
      :count="selected.length"
      :loading="purging"
      :error="purgeError"
      @confirm="purge"
      @cancel="purgeOpen = false"
    />
  </main>
</template>

<style scoped>
.page { max-width: 64rem; margin: 0 auto; padding: 1.5rem 1rem; display: flex; flex-direction: column; gap: 1rem; }
.top { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 0.5rem; }
h1 { margin: 0; font-size: 1.5rem; }
.help { margin: 0; color: var(--p-text-muted-color); }
.empty { text-align: center; color: var(--p-text-muted-color); margin: 1rem 0; }
.expired { color: var(--p-red-500); }
</style>

<script setup lang="ts">
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable from 'primevue/datatable'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ApiError } from '@/api/client'
import { deleteContact, listContacts } from '@/api/contacts'
import { listCountries } from '@/api/countries'
import type { Contact, Country } from '@/api/types'
import ConfirmDeleteDialog from '@/components/ConfirmDeleteDialog.vue'
import ContactFormDialog from '@/components/ContactFormDialog.vue'
import { filterContacts } from '@/contacts/filter'
import { formatPhone } from '@/format/phone'
import { useSessionStore } from '@/stores/session'

const session = useSessionStore()
const router = useRouter()

const contacts = ref<Contact[]>([])
const countries = ref<Country[]>([])
const loading = ref(true)
const loadError = ref('')
const actionError = ref('')
const search = ref('')

const editing = ref<Contact | null>(null)
const formOpen = ref(false)
const toDelete = ref<Contact | null>(null)
const deleting = ref(false)

const visible = computed(() => filterContacts(contacts.value, search.value))

const byName = (a: Contact, b: Contact) => a.name.localeCompare(b.name, 'pt-BR')

const messageOf = (e: unknown, fallback: string) => (e instanceof ApiError ? e.message : fallback)

async function load() {
  loading.value = true
  loadError.value = ''
  try {
    ;[contacts.value, countries.value] = await Promise.all([listContacts(), listCountries()])
  } catch (e) {
    loadError.value = messageOf(e, 'Não foi possível carregar os contatos.')
  } finally {
    loading.value = false
  }
}

function openNew() {
  editing.value = null
  formOpen.value = true
}

function openEdit(contact: Contact) {
  editing.value = contact
  formOpen.value = true
}

function onSaved(saved: Contact) {
  contacts.value = [...contacts.value.filter((c) => c.id !== saved.id), saved].sort(byName)
  formOpen.value = false
}

async function confirmDelete() {
  if (!toDelete.value) return
  deleting.value = true
  actionError.value = ''
  try {
    await deleteContact(toDelete.value.id)
    contacts.value = contacts.value.filter((c) => c.id !== toDelete.value!.id)
  } catch (e) {
    actionError.value = messageOf(e, 'Não foi possível excluir o contato.')
  } finally {
    deleting.value = false
    toDelete.value = null
  }
}

function logout() {
  session.logout()
  router.replace({ name: 'login' })
}

onMounted(load)
</script>

<template>
  <main class="page">
    <header class="top">
      <h1>Contatos</h1>
      <div class="top-actions">
        <Button label="Novo contato" icon="pi pi-plus" data-testid="new-contact" @click="openNew" />
        <Button label="Sair" icon="pi pi-sign-out" severity="secondary" text data-testid="logout" @click="logout" />
      </div>
    </header>

    <Message v-if="loadError" severity="error" :closable="false">
      {{ loadError }}
      <Button label="Tentar de novo" size="small" text data-testid="retry" @click="load" />
    </Message>
    <Message v-if="actionError" severity="error" @close="actionError = ''">{{ actionError }}</Message>

    <InputText
      v-model="search"
      type="search"
      placeholder="Buscar por nome, e-mail ou telefone"
      aria-label="Buscar contatos"
      data-testid="search"
      fluid
    />

    <DataTable :value="visible" :loading="loading" data-key="id" paginator :rows="10" :rows-per-page-options="[10, 25, 50]" striped-rows>
      <template #empty>
        <p class="empty">
          {{ contacts.length === 0 ? 'Nenhum contato cadastrado. Use "Novo contato" para começar.' : 'Nenhum contato encontrado para a busca.' }}
        </p>
      </template>
      <Column field="name" header="Nome" sortable />
      <Column field="email" header="E-mail" sortable />
      <Column field="phoneNormalized" header="Telefone">
        <template #body="{ data }">{{ formatPhone(data.countryCode, data.nationalNumber) }}</template>
      </Column>
      <Column header="Ações" style="width: 8rem">
        <template #body="{ data }">
          <Button icon="pi pi-pencil" severity="secondary" text rounded :aria-label="`Editar ${data.name}`" :data-testid="`edit-${data.id}`" @click="openEdit(data)" />
          <Button icon="pi pi-trash" severity="danger" text rounded :aria-label="`Excluir ${data.name}`" :data-testid="`delete-${data.id}`" @click="toDelete = data" />
        </template>
      </Column>
    </DataTable>

    <ContactFormDialog v-if="formOpen" :contact="editing" :countries="countries" @saved="onSaved" @close="formOpen = false" />
    <ConfirmDeleteDialog v-if="toDelete" :contact="toDelete" :loading="deleting" @confirm="confirmDelete" @cancel="toDelete = null" />
  </main>
</template>

<style scoped>
.page { max-width: 64rem; margin: 0 auto; padding: 1.5rem 1rem; display: flex; flex-direction: column; gap: 1rem; }
.top { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 0.5rem; }
h1 { margin: 0; font-size: 1.5rem; }
.top-actions { display: flex; gap: 0.5rem; }
.empty { text-align: center; color: var(--p-text-muted-color); margin: 1rem 0; }
</style>

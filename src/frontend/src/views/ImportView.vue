<script setup lang="ts">
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable from 'primevue/datatable'
import Message from 'primevue/message'
import Tag from 'primevue/tag'
import { onMounted, ref } from 'vue'
import { ApiError } from '@/api/client'
import { listCountries } from '@/api/countries'
import { correctIssue, discardReport, getReport, importCsv, listReports } from '@/api/imports'
import type { ContactInput, Country, ImportIssue, ImportReport, ImportReportSummary } from '@/api/types'
import AppHeader from '@/components/AppHeader.vue'
import ContactFormDialog from '@/components/ContactFormDialog.vue'

/** Mesmo limite do backend (2 MB): evita enviar para ser recusado. O backend continua sendo quem decide. */
const MAX_BYTES = 2 * 1024 * 1024

const file = ref<File | null>(null)
const uploading = ref(false)
const error = ref('')
const countries = ref<Country[]>([])

/** Relatorio aberto na tela (o de uma importacao agora ou um escolhido na lista). */
const report = ref<ImportReport | null>(null)
/** Quando a importacao nao deixou nada a corrigir. */
const allOk = ref(false)
const openReports = ref<ImportReportSummary[]>([])

const fixing = ref<ImportIssue | null>(null)
const messageOf = (e: unknown, fallback: string) => (e instanceof ApiError ? e.message : fallback)

const STATUS_LABEL = { Invalid: 'Inválida', Conflict: 'Conflito', Ignored: 'Ignorada' } as const
const STATUS_SEVERITY = { Invalid: 'danger', Conflict: 'warn', Ignored: 'secondary' } as const

function onFileChange(event: Event) {
  error.value = ''
  const chosen = (event.target as HTMLInputElement).files?.[0] ?? null
  file.value = null
  if (!chosen) return
  if (!chosen.name.toLowerCase().endsWith('.csv')) {
    error.value = 'Escolha um arquivo .csv.'
    return
  }
  if (chosen.size > MAX_BYTES) {
    error.value = 'O arquivo passa de 2 MB.'
    return
  }
  file.value = chosen
}

async function upload() {
  if (!file.value) return
  uploading.value = true
  error.value = ''
  report.value = null
  allOk.value = false
  try {
    const result = await importCsv(file.value)
    if (result.reportId) {
      report.value = await getReport(result.reportId)
      // O relatorio completo traz tambem as linhas ignoradas; o resumo do upload e o que vale na hora.
      void refreshOpenReports()
    } else {
      allOk.value = true
    }
  } catch (e) {
    error.value = messageOf(e, 'Não foi possível importar o arquivo.')
  } finally {
    uploading.value = false
  }
}

async function openReport(id: string) {
  error.value = ''
  allOk.value = false
  try {
    report.value = await getReport(id)
  } catch (e) {
    error.value = messageOf(e, 'Não foi possível abrir o relatório.')
    await refreshOpenReports()
  }
}

async function refreshOpenReports() {
  try {
    openReports.value = await listReports()
  } catch {
    openReports.value = []
  }
}

const canFix = (issue: ImportIssue) => issue.status === 'Invalid' || issue.status === 'Conflict'

const prefillOf = (issue: ImportIssue): Partial<ContactInput> => ({
  name: issue.name ?? '',
  email: issue.email ?? '',
  countryCode: issue.countryCode ?? undefined,
  phoneNumber: issue.phoneNumber ?? '',
})

function saveCorrection(input: ContactInput) {
  return correctIssue(report.value!.id, fixing.value!.id, input)
}

function onFixed() {
  const r = report.value!
  const fixed = fixing.value!
  report.value = {
    ...r,
    imported: r.imported + 1,
    invalid: fixed.status === 'Invalid' ? r.invalid - 1 : r.invalid,
    conflicts: fixed.status === 'Conflict' ? r.conflicts - 1 : r.conflicts,
    issues: r.issues.filter((i) => i.id !== fixed.id),
  }
  fixing.value = null
  void refreshOpenReports()
}

async function discard() {
  if (!report.value) return
  try {
    await discardReport(report.value.id)
    report.value = null
    await refreshOpenReports()
  } catch (e) {
    error.value = messageOf(e, 'Não foi possível descartar o relatório.')
  }
}

const plural = (n: number, one: string, many: string) => `${n} ${n === 1 ? one : many}`
const when = (iso: string) => new Date(iso).toLocaleDateString('pt-BR')

onMounted(async () => {
  try {
    countries.value = await listCountries()
  } catch {
    countries.value = []
  }
  await refreshOpenReports()
})
</script>

<template>
  <main class="page">
    <AppHeader />
    <h1>Importar contatos</h1>

    <p class="help">
      Envie um CSV (até 2 MB) com as colunas <strong>nome, email, ddi, telefone</strong>. Uma linha com problema nunca
      derruba as outras: o que for válido entra e o resto aparece aqui para corrigir.
    </p>

    <div class="upload">
      <input type="file" accept=".csv,text/csv" aria-label="Arquivo CSV" data-testid="file-input" @change="onFileChange" />
      <Button label="Importar" icon="pi pi-upload" :loading="uploading" :disabled="!file" data-testid="upload" @click="upload" />
    </div>

    <Message v-if="error" severity="error" :closable="false" data-testid="import-error">{{ error }}</Message>
    <Message v-if="allOk" severity="success" :closable="false" data-testid="all-ok">Tudo foi importado, sem linhas para corrigir.</Message>

    <section v-if="report" class="report" data-testid="issues">
      <h2>Relatório{{ report.fileName ? ` de ${report.fileName}` : '' }}</h2>
      <p data-testid="summary">
        {{ plural(report.totalRows, 'linha', 'linhas') }} no arquivo:
        {{ plural(report.imported, 'importado', 'importados') }},
        {{ plural(report.invalid, 'inválida', 'inválidas') }},
        {{ plural(report.conflicts, 'em conflito', 'em conflito') }},
        {{ plural(report.ignored, 'ignorada', 'ignoradas') }}.
        Guardado até {{ when(report.expiresAt) }}.
      </p>

      <DataTable :value="report.issues" data-key="id" striped-rows>
        <template #empty><p class="empty">Nada mais para corrigir.</p></template>
        <Column header="Linha">
          <template #body="{ data }">Linha {{ data.line }}</template>
        </Column>
        <Column header="Situação">
          <template #body="{ data }">
            <Tag :value="STATUS_LABEL[data.status as keyof typeof STATUS_LABEL]" :severity="STATUS_SEVERITY[data.status as keyof typeof STATUS_SEVERITY]" />
          </template>
        </Column>
        <Column header="Valores">
          <template #body="{ data }">{{ [data.name, data.email, data.countryCode && `+${data.countryCode}`, data.phoneNumber].filter(Boolean).join(' · ') }}</template>
        </Column>
        <Column field="message" header="Problema" />
        <Column header="Ações" style="width: 8rem">
          <template #body="{ data }">
            <Button v-if="canFix(data)" label="Corrigir" size="small" :data-testid="`fix-${data.id}`" @click="fixing = data" />
          </template>
        </Column>
      </DataTable>

      <Button label="Descartar relatório" icon="pi pi-trash" severity="danger" text data-testid="discard-report" @click="discard" />
    </section>

    <section v-if="openReports.length" class="open-reports">
      <h2>Relatórios abertos</h2>
      <ul>
        <li v-for="item in openReports" :key="item.id">
          <span>{{ item.fileName ?? 'Sem nome' }} · {{ plural(item.openIssues, 'linha a corrigir', 'linhas a corrigir') }} · até {{ when(item.expiresAt) }}</span>
          <Button label="Abrir" size="small" text :data-testid="`open-report-${item.id}`" @click="openReport(item.id)" />
        </li>
      </ul>
    </section>

    <ContactFormDialog
      v-if="fixing && report"
      :contact="null"
      :countries="countries"
      :prefill="prefillOf(fixing)"
      :save="saveCorrection"
      :hints="report.hints"
      :title="`Corrigir linha ${fixing.line}`"
      @saved="onFixed"
      @close="fixing = null"
    />
  </main>
</template>

<style scoped>
.page { max-width: 64rem; margin: 0 auto; padding: 1.5rem 1rem; display: flex; flex-direction: column; gap: 1rem; }
h1 { margin: 0; font-size: 1.5rem; }
h2 { margin: 0 0 0.5rem; font-size: 1.125rem; }
.help { margin: 0; color: var(--p-text-muted-color); }
.upload { display: flex; gap: 0.75rem; align-items: center; flex-wrap: wrap; }
.empty { text-align: center; color: var(--p-text-muted-color); margin: 1rem 0; }
.open-reports ul { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 0.25rem; }
.open-reports li { display: flex; justify-content: space-between; align-items: center; gap: 0.5rem; }
</style>

import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import { ApiError } from '@/api/client'
import type { Country, ImportReport, ImportResult } from '@/api/types'
import { createAppRouter } from '@/router'
import ImportView from '@/views/ImportView.vue'

// Mocks "na mao" (sem vi.fn): o rastreio de chamadas do vitest trata promessa rejeitada como erro do teste.
const api = vi.hoisted(() => ({
  calls: [] as { op: string; args: unknown[] }[],
  importImpl: (async () => {
    throw new Error('nao configurado')
  }) as (file: File) => Promise<unknown>,
  correctImpl: (async () => ({})) as (reportId: string, issueId: string, body: unknown) => Promise<unknown>,
  reports: [] as unknown[],
  report: null as unknown,
}))

vi.mock('@/api/imports', () => ({
  importCsv: (file: File) => {
    api.calls.push({ op: 'import', args: [file] })
    return api.importImpl(file)
  },
  listReports: async () => api.reports,
  getReport: async (id: string) => {
    api.calls.push({ op: 'get', args: [id] })
    return api.report
  },
  correctIssue: (reportId: string, issueId: string, body: unknown) => {
    api.calls.push({ op: 'correct', args: [reportId, issueId, body] })
    return api.correctImpl(reportId, issueId, body)
  },
  discardReport: async (id: string) => {
    api.calls.push({ op: 'discard', args: [id] })
  },
}))

vi.mock('@/api/countries', () => ({
  listCountries: async (): Promise<Country[]> => [
    { iso2: 'BR', name: 'Brasil', countryCode: '55' },
    { iso2: 'PT', name: 'Portugal', countryCode: '351' },
  ],
}))

const HINTS = { name: 'Obrigatório.', email: 'Ex.: nome@empresa.com', countryCode: 'DDI sem +.', phoneNumber: 'Só o número, com DDD.' }

const resultWithIssues: ImportResult = {
  totalRows: 4,
  imported: 1,
  ignored: 0,
  conflicts: 1,
  invalid: 1,
  reportId: 'r1',
  issues: [
    { line: 2, status: 'Invalid', field: 'email', message: 'E-mail inválido.' },
    { line: 4, status: 'Conflict', field: 'phone', message: 'Telefone já cadastrado.' },
  ],
}

const report: ImportReport = {
  id: 'r1',
  fileName: 'contatos.csv',
  createdAt: '2026-12-01T12:00:00Z',
  expiresAt: '2026-12-31T12:00:00Z',
  totalRows: 4,
  imported: 1,
  ignored: 1,
  conflicts: 1,
  invalid: 1,
  hints: HINTS,
  issues: [
    { id: 'i1', line: 2, status: 'Invalid', field: 'email', message: 'E-mail inválido.', name: 'Ana', email: 'ana-sem-arroba', countryCode: '55', phoneNumber: '11987654321' },
    { id: 'i2', line: 4, status: 'Conflict', field: 'phone', message: 'Telefone já cadastrado.', name: 'Beto', email: 'beto@email.com', countryCode: '55', phoneNumber: '21999990000' },
    { id: 'i3', line: 5, status: 'Ignored', field: null, message: 'Contato idêntico já existe.', name: 'Caio', email: 'caio@email.com', countryCode: '55', phoneNumber: '31988887777' },
  ],
}

async function mountView() {
  sessionStorage.clear()
  const a = api
  a.calls = []
  a.reports = []
  a.report = report
  a.correctImpl = async () => ({ id: 'novo' })
  const pinia = createPinia()
  setActivePinia(pinia)
  const router = createAppRouter(createMemoryHistory())
  const wrapper = mount(ImportView, { attachTo: document.body, global: { plugins: [pinia, router, [PrimeVue, {}]] } })
  await flushPromises()
  return { wrapper, a }
}

const tid = (wrapper: VueWrapper, id: string) => wrapper.find(`[data-testid="${id}"]`)

async function chooseFile(wrapper: VueWrapper, file: File) {
  const input = tid(wrapper, 'file-input')
  Object.defineProperty(input.element, 'files', { value: [file], configurable: true })
  await input.trigger('change')
}

const csv = () => new File(['nome,email,ddi,telefone\n'], 'contatos.csv', { type: 'text/csv' })

describe('tela de importacao', () => {
  beforeEach(() => document.body.replaceChildren())

  it('o botao Importar fica desabilitado enquanto nenhum arquivo foi escolhido', async () => {
    const { wrapper } = await mountView()

    expect(tid(wrapper, 'upload').attributes('disabled')).toBeDefined()
  })

  it('recusa arquivo que nao e .csv, sem chamar a API', async () => {
    const { wrapper, a } = await mountView()

    await chooseFile(wrapper, new File(['x'], 'foto.png', { type: 'image/png' }))

    expect(tid(wrapper, 'import-error').text()).toContain('.csv')
    expect(a.calls.filter((c) => c.op === 'import')).toHaveLength(0)
  })

  it('recusa arquivo acima de 2 MB antes de enviar', async () => {
    const { wrapper, a } = await mountView()
    const big = new File([new Uint8Array(2 * 1024 * 1024 + 1)], 'grande.csv', { type: 'text/csv' })

    await chooseFile(wrapper, big)

    expect(tid(wrapper, 'import-error').text()).toContain('2 MB')
    expect(a.calls.filter((c) => c.op === 'import')).toHaveLength(0)
  })

  it('envia o arquivo e mostra o resumo e so as linhas com problema', async () => {
    const { wrapper, a } = await mountView()
    a.importImpl = async () => resultWithIssues
    const file = csv()

    await chooseFile(wrapper, file)
    await tid(wrapper, 'upload').trigger('click')
    await flushPromises()

    expect(a.calls.find((c) => c.op === 'import')!.args[0]).toBe(file)
    const summary = tid(wrapper, 'summary').text()
    expect(summary).toContain('4')
    expect(summary).toContain('1 importado')
    expect(wrapper.text()).toContain('E-mail inválido.')
    expect(wrapper.text()).toContain('Telefone já cadastrado.')
    expect(wrapper.text()).toContain('Linha 2')
  })

  it('sem problemas: avisa que tudo foi importado e nao mostra tabela', async () => {
    const { wrapper, a } = await mountView()
    a.importImpl = async () => ({ totalRows: 3, imported: 3, ignored: 0, conflicts: 0, invalid: 0, reportId: null, issues: [] })

    await chooseFile(wrapper, csv())
    await tid(wrapper, 'upload').trigger('click')
    await flushPromises()

    expect(tid(wrapper, 'all-ok').exists()).toBe(true)
    expect(tid(wrapper, 'issues').exists()).toBe(false)
  })

  it('erro da API (CSV invalido) aparece na tela', async () => {
    const { wrapper, a } = await mountView()
    a.importImpl = async () => {
      throw new ApiError(400, 'Arquivo CSV inválido', 'Faltam as colunas: ddi.')
    }

    await chooseFile(wrapper, csv())
    await tid(wrapper, 'upload').trigger('click')
    await flushPromises()

    expect(tid(wrapper, 'import-error').text()).toContain('Faltam as colunas: ddi.')
  })

  // ---------- Correcao ----------

  async function withReport() {
    const ctx = await mountView()
    ctx.a.importImpl = async () => resultWithIssues
    await chooseFile(ctx.wrapper, csv())
    await tid(ctx.wrapper, 'upload').trigger('click')
    await flushPromises()
    return ctx
  }

  it('busca o relatorio completo e oferece Corrigir so para linhas Invalid e Conflict', async () => {
    const { wrapper, a } = await withReport()

    expect(a.calls.some((c) => c.op === 'get' && c.args[0] === 'r1')).toBe(true)
    expect(tid(wrapper, 'fix-i1').exists()).toBe(true)
    expect(tid(wrapper, 'fix-i2').exists()).toBe(true)
    expect(tid(wrapper, 'fix-i3').exists()).toBe(false)
  })

  it('Corrigir abre o formulario ja preenchido com a linha e com as dicas do campo', async () => {
    const { wrapper } = await withReport()

    await tid(wrapper, 'fix-i1').trigger('click')
    await flushPromises()

    expect((wrapper.find('input[name="name"]').element as HTMLInputElement).value).toBe('Ana')
    expect((wrapper.find('input[name="email"]').element as HTMLInputElement).value).toBe('ana-sem-arroba')
    expect((wrapper.find('input[name="phoneNumber"]').element as HTMLInputElement).value).toBe('11987654321')
    expect(wrapper.text()).toContain('Ex.: nome@empresa.com')
  })

  it('salvar a correcao chama a API do relatorio, tira a linha da lista e conta mais um importado', async () => {
    const { wrapper, a } = await withReport()
    await tid(wrapper, 'fix-i1').trigger('click')
    await flushPromises()
    await wrapper.find('input[name="email"]').setValue('ana@email.com')

    await tid(wrapper, 'contact-form').trigger('submit')
    await flushPromises()

    const call = a.calls.find((c) => c.op === 'correct')!
    expect(call.args).toEqual([
      'r1',
      'i1',
      { name: 'Ana', email: 'ana@email.com', countryCode: '55', phoneNumber: '11987654321' },
    ])
    expect(tid(wrapper, 'fix-i1').exists()).toBe(false)
    expect(tid(wrapper, 'fix-i2').exists()).toBe(true)
    expect(tid(wrapper, 'summary').text()).toContain('2 importados')
    expect(tid(wrapper, 'contact-form').exists()).toBe(false)
  })

  it('erro de validacao na correcao nem chega a API', async () => {
    const { wrapper, a } = await withReport()
    await tid(wrapper, 'fix-i1').trigger('click')
    await flushPromises()

    await tid(wrapper, 'contact-form').trigger('submit')
    await flushPromises()

    expect(a.calls.filter((c) => c.op === 'correct')).toHaveLength(0)
    expect(wrapper.text()).toContain('E-mail')
  })

  it('telefone ja cadastrado (409) na correcao fica no formulario e a linha continua', async () => {
    const { wrapper, a } = await withReport()
    a.correctImpl = async () => {
      throw new ApiError(409, 'Telefone já cadastrado', 'Número de telefone já cadastrado.', 'phone')
    }
    await tid(wrapper, 'fix-i2').trigger('click')
    await flushPromises()

    await tid(wrapper, 'contact-form').trigger('submit')
    await flushPromises()

    expect(wrapper.text()).toContain('já está cadastrado')
    expect(tid(wrapper, 'fix-i2').exists()).toBe(true)
  })

  it('descartar o relatorio chama a API e limpa a tela', async () => {
    const { wrapper, a } = await withReport()

    await tid(wrapper, 'discard-report').trigger('click')
    await flushPromises()

    expect(a.calls.some((c) => c.op === 'discard' && c.args[0] === 'r1')).toBe(true)
    expect(tid(wrapper, 'issues').exists()).toBe(false)
  })

  // ---------- Relatorios abertos ----------

  it('lista os relatorios ainda abertos e Abrir carrega o relatorio escolhido', async () => {
    sessionStorage.clear()
    const a = api
    a.reports = [{ id: 'r1', fileName: 'contatos.csv', createdAt: '2026-12-01T12:00:00Z', expiresAt: '2026-12-31T12:00:00Z', totalRows: 4, imported: 1, openIssues: 2 }]
    a.report = report
    a.calls = []
    const pinia = createPinia()
    setActivePinia(pinia)
    const wrapper = mount(ImportView, { attachTo: document.body, global: { plugins: [pinia, createAppRouter(createMemoryHistory()), [PrimeVue, {}]] } })
    await flushPromises()

    expect(wrapper.text()).toContain('contatos.csv')
    await tid(wrapper, 'open-report-r1').trigger('click')
    await flushPromises()

    expect(tid(wrapper, 'fix-i1').exists()).toBe(true)
  })
})

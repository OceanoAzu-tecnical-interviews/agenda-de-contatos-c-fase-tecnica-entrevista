import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import { ApiError } from '@/api/client'
import type { Contact } from '@/api/types'
import { createAppRouter } from '@/router'
import TrashView from '@/views/TrashView.vue'

// Mocks "na mao" (sem vi.fn): o rastreio de chamadas do vitest trata promessa rejeitada como erro do teste.
const api = vi.hoisted(() => ({
  trash: [] as unknown[],
  calls: [] as { op: string; args: unknown[] }[],
  restoreImpl: (async () => ({})) as (id: string) => Promise<unknown>,
  purgeImpl: (async () => ({ contacts: 0, importReports: 0 })) as (ids: string[], password: string) => Promise<unknown>,
}))

vi.mock('@/api/contacts', () => ({
  listTrash: async () => [...api.trash],
  restoreContact: (id: string) => {
    api.calls.push({ op: 'restore', args: [id] })
    return api.restoreImpl(id)
  },
}))
vi.mock('@/api/purge', () => ({
  purgeSelected: (ids: string[], password: string) => {
    api.calls.push({ op: 'purge', args: [ids, password] })
    return api.purgeImpl(ids, password)
  },
}))

const DAY = 24 * 3600_000
const daysAgo = (n: number) => new Date(Date.now() - n * DAY).toISOString()

const make = (id: string, name: string, deletedDaysAgo: number): Contact => ({
  id,
  name,
  email: `${name.toLowerCase()}@email.com`,
  countryCode: '55',
  nationalNumber: '11987654321',
  phoneNormalized: '5511987654321',
  deletedAt: daysAgo(deletedDaysAgo),
})
const ana = make('a1', 'Ana', 2)
const beto = make('b2', 'Beto', 10)
const velho = make('v3', 'Velho', 40)

async function mountView(role: 'Admin' | 'Client', trash: Contact[] = [ana, beto]) {
  sessionStorage.clear()
  sessionStorage.setItem(
    'agenda.session',
    JSON.stringify({ token: 'jwt', expiresAt: new Date(Date.now() + 3600_000).toISOString(), name: 'Fulano', role }),
  )
  api.trash = trash
  api.calls = []
  api.restoreImpl = async () => ({})
  api.purgeImpl = async (ids) => ({ contacts: ids.length, importReports: 0 })
  const pinia = createPinia()
  setActivePinia(pinia)
  const router = createAppRouter(createMemoryHistory())
  const wrapper = mount(TrashView, { attachTo: document.body, global: { plugins: [pinia, router, [PrimeVue, {}]] } })
  await flushPromises()
  return wrapper
}

const tid = (wrapper: VueWrapper, id: string) => wrapper.find(`[data-testid="${id}"]`)

describe('lixeira', () => {
  beforeEach(() => document.body.replaceChildren())

  it('lista os contatos excluidos com o prazo para restaurar', async () => {
    const wrapper = await mountView('Client')

    expect(wrapper.text()).toContain('Ana')
    expect(wrapper.text()).toContain('beto@email.com')
    expect(wrapper.text()).toContain('Restaurável até')
  })

  it('lixeira vazia mostra a mensagem', async () => {
    const wrapper = await mountView('Client', [])

    expect(wrapper.text()).toContain('A lixeira está vazia')
  })

  it('passados 30 dias nao oferece restaurar e avisa que o prazo venceu', async () => {
    const wrapper = await mountView('Client', [ana, velho])

    expect(tid(wrapper, 'restore-a1').exists()).toBe(true)
    expect(tid(wrapper, 'restore-v3').exists()).toBe(false)
    expect(wrapper.text()).toContain('Prazo vencido')
  })

  it('restaurar chama a API e o contato sai da lixeira', async () => {
    const wrapper = await mountView('Client')

    await tid(wrapper, 'restore-a1').trigger('click')
    await flushPromises()

    expect(api.calls).toEqual([{ op: 'restore', args: ['a1'] }])
    expect(tid(wrapper, 'restore-a1').exists()).toBe(false)
    expect(tid(wrapper, 'restore-b2').exists()).toBe(true)
    expect(tid(wrapper, 'trash-message').text()).toContain('Ana')
  })

  it('telefone ja usado por outro contato (409): mostra o motivo e o contato continua na lixeira', async () => {
    const wrapper = await mountView('Client')
    api.restoreImpl = async () => {
      throw new ApiError(409, 'Telefone já cadastrado', 'Número de telefone já cadastrado. Corrija e tente novamente.', 'phone')
    }

    await tid(wrapper, 'restore-a1').trigger('click')
    await flushPromises()

    expect(tid(wrapper, 'trash-error').text()).toContain('Telefone já cadastrado')
    expect(tid(wrapper, 'restore-a1').exists()).toBe(true)
  })

  // ---------- Exclusao antecipada: so Admin ----------

  it('o Cliente nao ve selecao nem o botao de exclusao definitiva', async () => {
    const wrapper = await mountView('Client')

    expect(tid(wrapper, 'purge-open').exists()).toBe(false)
    expect(wrapper.find('input[type="checkbox"]').exists()).toBe(false)
  })

  it('o Admin ve a selecao, e o botao so habilita com algo selecionado', async () => {
    const wrapper = await mountView('Admin')

    expect(tid(wrapper, 'purge-open').attributes('disabled')).toBeDefined()
    await tid(wrapper, 'select-a1').setValue(true)
    expect(tid(wrapper, 'purge-open').attributes('disabled')).toBeUndefined()
  })

  async function selectBoth(wrapper: VueWrapper) {
    await tid(wrapper, 'select-a1').setValue(true)
    await tid(wrapper, 'select-b2').setValue(true)
    await tid(wrapper, 'purge-open').trigger('click')
    await flushPromises()
  }

  it('o dialogo avisa que nao tem volta e exige a senha', async () => {
    const wrapper = await mountView('Admin')
    await selectBoth(wrapper)

    expect(wrapper.text()).toContain('não pode ser desfeita')
    expect(wrapper.text()).toContain('2')
    expect(tid(wrapper, 'purge-confirm').attributes('disabled')).toBeDefined()
    expect(api.calls).toHaveLength(0)
  })

  it('com a senha, apaga os selecionados e some da lista', async () => {
    const wrapper = await mountView('Admin')
    await selectBoth(wrapper)

    await wrapper.find('input[type="password"]').setValue('Dev_Only_Admin_Passw0rd!')
    await tid(wrapper, 'purge-confirm').trigger('click')
    await flushPromises()

    expect(api.calls).toEqual([{ op: 'purge', args: [['a1', 'b2'], 'Dev_Only_Admin_Passw0rd!'] }])
    expect(tid(wrapper, 'restore-a1').exists()).toBe(false)
    expect(tid(wrapper, 'purge-password').exists()).toBe(false)
    expect(tid(wrapper, 'trash-message').text()).toContain('2')
  })

  it('senha errada: o dialogo continua aberto com o aviso, nada some e a sessao segue valida', async () => {
    const wrapper = await mountView('Admin')
    api.purgeImpl = async () => {
      throw new ApiError(401, 'Credenciais inválidas', 'Login ou senha inválidos.')
    }
    await selectBoth(wrapper)

    await wrapper.find('input[type="password"]').setValue('errada-123')
    await tid(wrapper, 'purge-confirm').trigger('click')
    await flushPromises()

    expect(tid(wrapper, 'purge-error').text()).toContain('Senha incorreta')
    expect(tid(wrapper, 'restore-a1').exists()).toBe(true)
    expect(sessionStorage.getItem('agenda.session')).not.toBeNull()
  })

  it('cancelar fecha o dialogo sem chamar a API', async () => {
    const wrapper = await mountView('Admin')
    await selectBoth(wrapper)

    await tid(wrapper, 'purge-cancel').trigger('click')
    await flushPromises()

    expect(tid(wrapper, 'purge-password').exists()).toBe(false)
    expect(api.calls).toHaveLength(0)
  })
})

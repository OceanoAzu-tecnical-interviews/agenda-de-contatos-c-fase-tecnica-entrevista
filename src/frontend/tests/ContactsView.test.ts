import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import { ApiError } from '@/api/client'
import type { Contact, Country } from '@/api/types'
import { createAppRouter } from '@/router'
import ContactsView from '@/views/ContactsView.vue'

// Mocks "na mao" (sem vi.fn): o rastreio de chamadas do vitest trata promessa rejeitada como erro do teste.
const api = vi.hoisted(() => ({
  contacts: [] as unknown[],
  listError: null as Error | null,
  calls: [] as { op: string; args: unknown[] }[],
  createImpl: null as null | ((body: unknown) => Promise<unknown>),
  updateImpl: null as null | ((id: string, body: unknown) => Promise<unknown>),
}))

vi.mock('@/api/contacts', () => ({
  listContacts: async () => {
    if (api.listError) throw api.listError
    return [...api.contacts]
  },
  createContact: (body: unknown) => {
    api.calls.push({ op: 'create', args: [body] })
    return api.createImpl!(body)
  },
  updateContact: (id: string, body: unknown) => {
    api.calls.push({ op: 'update', args: [id, body] })
    return api.updateImpl!(id, body)
  },
  deleteContact: async (id: string) => {
    api.calls.push({ op: 'delete', args: [id] })
  },
}))

vi.mock('@/api/countries', () => ({
  listCountries: async (): Promise<Country[]> => [
    { iso2: 'BR', name: 'Brasil', countryCode: '55' },
    { iso2: 'PT', name: 'Portugal', countryCode: '351' },
  ],
}))

const maria: Contact = {
  id: '11111111-1111-1111-1111-111111111111',
  name: 'Maria Silva',
  email: 'maria@email.com',
  countryCode: '55',
  nationalNumber: '11987654321',
  phoneNormalized: '5511987654321',
  deletedAt: null,
}
const joao: Contact = {
  id: '22222222-2222-2222-2222-222222222222',
  name: 'João Souza',
  email: 'joao@email.com',
  countryCode: '55',
  nationalNumber: '2123456789',
  phoneNormalized: '552123456789',
  deletedAt: null,
}

async function mountView(contacts: Contact[] = [maria, joao]) {
  sessionStorage.clear()
  api.contacts = contacts
  api.listError = null
  api.calls = []
  const pinia = createPinia()
  setActivePinia(pinia)
  const router = createAppRouter(createMemoryHistory())
  const wrapper = mount(ContactsView, {
    attachTo: document.body,
    global: { plugins: [pinia, router, [PrimeVue, {}]] },
  })
  await flushPromises()
  return wrapper
}

const tid = (wrapper: VueWrapper, id: string) => wrapper.find(`[data-testid="${id}"]`)

async function fillForm(wrapper: VueWrapper, values: { name?: string; email?: string; phone?: string }) {
  if (values.name !== undefined) await wrapper.find('input[name="name"]').setValue(values.name)
  if (values.email !== undefined) await wrapper.find('input[name="email"]').setValue(values.email)
  if (values.phone !== undefined) await wrapper.find('input[name="phoneNumber"]').setValue(values.phone)
}

async function submitForm(wrapper: VueWrapper) {
  await tid(wrapper, 'contact-form').trigger('submit')
  await flushPromises()
}

beforeEach(() => {
  document.body.innerHTML = ''
  api.createImpl = async (body) => ({ ...maria, id: 'novo', ...(body as object) })
  api.updateImpl = async (id, body) => ({ ...maria, id, ...(body as object) })
})

describe('tela de contatos', () => {
  describe('lista', () => {
    it('mostra nome, e-mail e telefone formatado de cada contato', async () => {
      const wrapper = await mountView()

      expect(wrapper.text()).toContain('Maria Silva')
      expect(wrapper.text()).toContain('maria@email.com')
      expect(wrapper.text()).toContain('+55 (11) 98765-4321')
      expect(wrapper.text()).toContain('+55 (21) 2345-6789')
    })

    it('sem contatos mostra o estado vazio', async () => {
      const wrapper = await mountView([])

      expect(wrapper.text()).toContain('Nenhum contato cadastrado')
    })

    it('falha ao carregar mostra a mensagem e permite tentar de novo', async () => {
      sessionStorage.clear()
      api.listError = new ApiError(0, 'Sem conexão', 'Não foi possível falar com o servidor.')
      const pinia = createPinia()
      setActivePinia(pinia)
      const router = createAppRouter(createMemoryHistory())
      const wrapper = mount(ContactsView, { attachTo: document.body, global: { plugins: [pinia, router, [PrimeVue, {}]] } })
      await flushPromises()

      expect(wrapper.text()).toContain('Não foi possível falar com o servidor.')

      api.listError = null
      api.contacts = [maria]
      await tid(wrapper, 'retry').trigger('click')
      await flushPromises()

      expect(wrapper.text()).toContain('Maria Silva')
    })

    it('a busca filtra a lista e avisa quando nada casa', async () => {
      const wrapper = await mountView()

      await tid(wrapper, 'search').setValue('joao')
      expect(wrapper.text()).toContain('João Souza')
      expect(wrapper.text()).not.toContain('Maria Silva')

      await tid(wrapper, 'search').setValue('zzz')
      expect(wrapper.text()).toContain('Nenhum contato encontrado')
    })
  })

  describe('cadastro', () => {
    it('formulario invalido mostra os erros e nao chama a API', async () => {
      const wrapper = await mountView([])
      await tid(wrapper, 'new-contact').trigger('click')

      await fillForm(wrapper, { name: '', email: 'sem-arroba', phone: '123' })
      await submitForm(wrapper)

      expect(api.calls).toHaveLength(0)
      expect(wrapper.text()).toContain('O nome é obrigatório.')
      expect(wrapper.text()).toContain('O e-mail deve ter o formato nome@dominio.com.')
      expect(wrapper.text()).toContain('Telefone brasileiro')
    })

    it('formulario valido envia os dados normalizados, fecha e mostra o novo contato', async () => {
      const wrapper = await mountView([])
      await tid(wrapper, 'new-contact').trigger('click')

      await fillForm(wrapper, { name: '  Ana   Lima ', email: 'ANA@Email.com', phone: '(31) 98888-7777' })
      await submitForm(wrapper)

      expect(api.calls).toEqual([
        {
          op: 'create',
          args: [{ name: 'Ana Lima', email: 'ana@email.com', countryCode: '55', phoneNumber: '(31) 98888-7777' }],
        },
      ])
      expect(tid(wrapper, 'contact-form').exists()).toBe(false)
      expect(wrapper.text()).toContain('Ana Lima')
    })

    it('telefone ja cadastrado (409) aparece no campo e o formulario continua aberto', async () => {
      api.createImpl = async () => {
        throw new ApiError(409, 'Telefone já cadastrado', 'O telefone 5511987654321 já está cadastrado.', 'phone')
      }
      const wrapper = await mountView([maria])
      await tid(wrapper, 'new-contact').trigger('click')

      await fillForm(wrapper, { name: 'Outra', email: 'outra@email.com', phone: '11987654321' })
      await submitForm(wrapper)

      expect(tid(wrapper, 'contact-form').exists()).toBe(true)
      expect(wrapper.text()).toContain('já está cadastrado')
    })

    it('erro de campo vindo do servidor (400) aparece no campo certo', async () => {
      api.createImpl = async () => {
        throw new ApiError(400, 'Dados inválidos', 'O e-mail é inválido segundo o servidor.', 'email')
      }
      const wrapper = await mountView([])
      await tid(wrapper, 'new-contact').trigger('click')

      await fillForm(wrapper, { name: 'Ana', email: 'ana@email.com', phone: '(31) 98888-7777' })
      await submitForm(wrapper)

      expect(wrapper.text()).toContain('O e-mail é inválido segundo o servidor.')
    })

    it('erro sem campo (rede) aparece como mensagem geral do formulario', async () => {
      api.createImpl = async () => {
        throw new ApiError(0, 'Sem conexão', 'Não foi possível falar com o servidor.')
      }
      const wrapper = await mountView([])
      await tid(wrapper, 'new-contact').trigger('click')

      await fillForm(wrapper, { name: 'Ana', email: 'ana@email.com', phone: '(31) 98888-7777' })
      await submitForm(wrapper)

      expect(tid(wrapper, 'form-error').text()).toContain('Não foi possível falar com o servidor.')
    })

    it('o formulario reabre limpo depois de cancelar', async () => {
      const wrapper = await mountView([])
      await tid(wrapper, 'new-contact').trigger('click')
      await fillForm(wrapper, { name: 'Rascunho' })
      await tid(wrapper, 'cancel-form').trigger('click')
      await flushPromises()

      await tid(wrapper, 'new-contact').trigger('click')

      expect((wrapper.find('input[name="name"]').element as HTMLInputElement).value).toBe('')
    })
  })

  describe('edicao', () => {
    it('abre com os dados do contato, envia o PUT e atualiza a linha', async () => {
      const wrapper = await mountView()
      await tid(wrapper, `edit-${maria.id}`).trigger('click')

      expect((wrapper.find('input[name="name"]').element as HTMLInputElement).value).toBe('Maria Silva')
      expect((wrapper.find('input[name="phoneNumber"]').element as HTMLInputElement).value).toBe('11987654321')

      await fillForm(wrapper, { name: 'Maria Souza' })
      await submitForm(wrapper)

      expect(api.calls).toEqual([
        {
          op: 'update',
          args: [maria.id, { name: 'Maria Souza', email: 'maria@email.com', countryCode: '55', phoneNumber: '11987654321' }],
        },
      ])
      expect(wrapper.text()).toContain('Maria Souza')
      expect(wrapper.text()).not.toContain('Maria Silva')
    })

    it('contato excluido por outra pessoa (422) mostra o erro e continua aberto', async () => {
      api.updateImpl = async () => {
        throw new ApiError(422, 'Operação não permitida', 'Contato excluído não pode ser editado; restaure-o primeiro.')
      }
      const wrapper = await mountView()
      await tid(wrapper, `edit-${maria.id}`).trigger('click')

      await submitForm(wrapper)

      expect(tid(wrapper, 'form-error').text()).toContain('Contato excluído não pode ser editado')
    })
  })

  describe('exclusao', () => {
    it('pede confirmacao; cancelar nao exclui', async () => {
      const wrapper = await mountView()

      await tid(wrapper, `delete-${maria.id}`).trigger('click')
      expect(wrapper.text()).toContain('Excluir contato')
      await tid(wrapper, 'cancel-delete').trigger('click')
      await flushPromises()

      expect(api.calls).toHaveLength(0)
      expect(wrapper.text()).toContain('Maria Silva')
    })

    it('confirmar exclui e tira a linha da lista', async () => {
      const wrapper = await mountView()

      await tid(wrapper, `delete-${maria.id}`).trigger('click')
      await tid(wrapper, 'confirm-delete').trigger('click')
      await flushPromises()

      expect(api.calls).toEqual([{ op: 'delete', args: [maria.id] }])
      expect(wrapper.text()).not.toContain('Maria Silva')
      expect(wrapper.text()).toContain('João Souza')
    })

    it('a confirmacao explica que da para restaurar por 30 dias', async () => {
      const wrapper = await mountView()

      await tid(wrapper, `delete-${maria.id}`).trigger('click')

      expect(wrapper.text()).toContain('30 dias')
    })
  })

  it('Sair encerra a sessao e volta ao login', async () => {
    const wrapper = await mountView()

    await tid(wrapper, 'logout').trigger('click')
    await flushPromises()

    expect(sessionStorage.getItem('agenda.session')).toBeNull()
  })
})

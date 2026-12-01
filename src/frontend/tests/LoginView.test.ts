import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import { ApiError } from '@/api/client'
import { createAppRouter } from '@/router'
import LoginView from '@/views/LoginView.vue'

// Fabrica propria (sem vi.fn): o rastreio de chamadas do vitest nao entra no caminho do erro.
const loginMock = vi.hoisted(() => ({ impl: (() => Promise.resolve()) as (...a: unknown[]) => Promise<unknown>, calls: [] as unknown[][] }))
vi.mock('@/api/auth', () => ({
  login: (...args: unknown[]) => {
    loginMock.calls.push(args)
    return loginMock.impl(...args)
  },
  me: async () => ({ login: 'admin', name: 'Administrador', role: 'Admin' }),
}))

async function mountLogin() {
  sessionStorage.clear()
  const pinia = createPinia()
  setActivePinia(pinia)
  const router = createAppRouter(createMemoryHistory())
  await router.push('/login')
  const wrapper = mount(LoginView, { global: { plugins: [pinia, router, [PrimeVue, {}]] } })
  return { wrapper, router }
}

async function fill(wrapper: Awaited<ReturnType<typeof mountLogin>>['wrapper'], login: string, password: string) {
  await wrapper.find('input[name="login"]').setValue(login)
  await wrapper.find('input[name="password"]').setValue(password)
  await wrapper.find('form').trigger('submit')
  await flushPromises()
}

describe('tela de login', () => {
  beforeEach(() => {
    loginMock.calls = []
  })

  it('campos vazios mostram erro e nao chamam a API', async () => {
    const { wrapper } = await mountLogin()

    await fill(wrapper, '', '')

    expect(loginMock.calls).toHaveLength(0)
    expect(wrapper.text()).toContain('Informe o login')
    expect(wrapper.text()).toContain('Informe a senha')
  })

  it('credenciais certas entram e levam para a pagina inicial', async () => {
    loginMock.impl = async () => ({ token: 'jwt', expiresAt: new Date(Date.now() + 3600_000).toISOString() })
    const { wrapper, router } = await mountLogin()

    await fill(wrapper, 'admin', 'Senha_Forte_1')

    expect(loginMock.calls).toEqual([['admin', 'Senha_Forte_1']])
    expect(router.currentRoute.value.name).toBe('home')
  })

  it('credenciais erradas mostram a mensagem do servidor e continuam na tela', async () => {
    loginMock.impl = async () => {
      throw new ApiError(401, 'Credenciais inválidas', 'Login ou senha inválidos.')
    }
    const { wrapper, router } = await mountLogin()

    await fill(wrapper, 'admin', 'errada')

    expect(wrapper.text()).toContain('Login ou senha inválidos.')
    expect(router.currentRoute.value.name).toBe('login')
  })

  it('API fora do ar mostra mensagem amigavel', async () => {
    loginMock.impl = async () => {
      throw new ApiError(0, 'Sem conexão', 'Não foi possível falar com o servidor.')
    }
    const { wrapper } = await mountLogin()

    await fill(wrapper, 'admin', 'Senha_Forte_1')

    expect(wrapper.text()).toContain('Não foi possível falar com o servidor.')
  })
})

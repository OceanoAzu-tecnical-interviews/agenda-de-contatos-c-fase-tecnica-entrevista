import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/api/client'
import * as authApi from '@/api/auth'
import { useSessionStore } from '@/stores/session'

vi.mock('@/api/auth')

const NOW = new Date('2026-12-01T12:00:00Z')
const inOneHour = '2026-12-01T13:00:00Z'

describe('sessao', () => {
  beforeEach(() => {
    sessionStorage.clear()
    setActivePinia(createPinia())
    vi.useFakeTimers()
    vi.setSystemTime(NOW)
    vi.mocked(authApi.login).mockReset()
  })
  afterEach(() => vi.useRealTimers())

  it('comeca deslogada', () => {
    const session = useSessionStore()
    expect(session.isAuthenticated).toBe(false)
    expect(session.token).toBeNull()
  })

  it('login guarda o token e o fim da validade (no sessionStorage, nao no localStorage)', async () => {
    vi.mocked(authApi.login).mockResolvedValue({ token: 'jwt', expiresAt: inOneHour })
    const session = useSessionStore()

    await session.login('admin', 'senha')

    expect(session.isAuthenticated).toBe(true)
    expect(session.token).toBe('jwt')
    expect(sessionStorage.getItem('agenda.session')).toContain('jwt')
    expect(localStorage.length).toBe(0)
  })

  it('login com erro mantem deslogada e repassa o erro', async () => {
    vi.mocked(authApi.login).mockImplementation(async () => {
      throw new ApiError(401, 'Credenciais inválidas', 'Login ou senha inválidos.')
    })
    const session = useSessionStore()

    await expect(session.login('admin', 'errada')).rejects.toMatchObject({ status: 401 })

    expect(session.isAuthenticated).toBe(false)
    expect(sessionStorage.getItem('agenda.session')).toBeNull()
  })

  it('recupera a sessao ao recarregar a pagina (F5) enquanto o token vale', () => {
    sessionStorage.setItem('agenda.session', JSON.stringify({ token: 'jwt', expiresAt: inOneHour }))

    setActivePinia(createPinia())
    const session = useSessionStore()

    expect(session.isAuthenticated).toBe(true)
    expect(session.token).toBe('jwt')
  })

  it('token vencido nao conta como logado e e descartado', () => {
    sessionStorage.setItem('agenda.session', JSON.stringify({ token: 'jwt', expiresAt: '2026-12-01T11:59:59Z' }))

    setActivePinia(createPinia())
    const session = useSessionStore()

    expect(session.isAuthenticated).toBe(false)
    expect(sessionStorage.getItem('agenda.session')).toBeNull()
  })

  it('vence com o passar do tempo, sem precisar chamar a API', async () => {
    vi.mocked(authApi.login).mockResolvedValue({ token: 'jwt', expiresAt: inOneHour })
    const session = useSessionStore()
    await session.login('admin', 'senha')

    vi.setSystemTime(new Date('2026-12-01T13:00:01Z'))

    expect(session.isAuthenticated).toBe(false)
  })

  it('conteudo corrompido no sessionStorage e ignorado', () => {
    sessionStorage.setItem('agenda.session', '{nao-e-json')

    setActivePinia(createPinia())

    expect(useSessionStore().isAuthenticated).toBe(false)
  })

  it('logout limpa tudo', async () => {
    vi.mocked(authApi.login).mockResolvedValue({ token: 'jwt', expiresAt: inOneHour })
    const session = useSessionStore()
    await session.login('admin', 'senha')

    session.logout()

    expect(session.isAuthenticated).toBe(false)
    expect(session.token).toBeNull()
    expect(sessionStorage.getItem('agenda.session')).toBeNull()
  })
})

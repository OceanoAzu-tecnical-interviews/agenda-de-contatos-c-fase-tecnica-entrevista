import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import { createAppRouter } from '@/router'
import { useSessionStore } from '@/stores/session'

function setup(authenticated: boolean) {
  sessionStorage.clear()
  if (authenticated) {
    const expiresAt = new Date(Date.now() + 3600_000).toISOString()
    sessionStorage.setItem('agenda.session', JSON.stringify({ token: 'jwt', expiresAt }))
  }
  setActivePinia(createPinia())
  useSessionStore()
  return createAppRouter(createMemoryHistory())
}

describe('guarda de rotas', () => {
  beforeEach(() => sessionStorage.clear())

  it('sem sessao, a pagina inicial manda para o login guardando para onde voltar', async () => {
    const router = setup(false)

    await router.push('/')

    expect(router.currentRoute.value.name).toBe('login')
    expect(router.currentRoute.value.query.redirect).toBe('/')
  })

  it('com sessao, entra na pagina inicial', async () => {
    const router = setup(true)

    await router.push('/')

    expect(router.currentRoute.value.name).toBe('home')
  })

  it('com sessao, o login redireciona para a pagina inicial', async () => {
    const router = setup(true)

    await router.push('/login')

    expect(router.currentRoute.value.name).toBe('home')
  })

  it('o redirect so aceita caminho interno (nada de open redirect)', async () => {
    const router = setup(false)

    await router.push({ name: 'login', query: { redirect: 'https://malicioso.example' } })

    expect(router.currentRoute.value.query.redirect).toBeUndefined()
  })

  it('rota desconhecida cai na pagina inicial', async () => {
    const router = setup(true)

    await router.push('/nao-existe')

    expect(router.currentRoute.value.name).toBe('home')
  })
})

describe('rota da lixeira', () => {
  it('/lixeira exige login e, logado, abre a lixeira', async () => {
    const anon = setup(false)
    await anon.push('/lixeira')
    expect(anon.currentRoute.value.name).toBe('login')
    expect(anon.currentRoute.value.query.redirect).toBe('/lixeira')

    const router = setup(true)
    await router.push('/lixeira')
    expect(router.currentRoute.value.name).toBe('trash')
  })
})

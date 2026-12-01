import { mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import { describe, expect, it } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import AppHeader from '@/components/AppHeader.vue'
import { createAppRouter } from '@/router'

function mountHeader(profile: { name: string; role: string }) {
  sessionStorage.clear()
  sessionStorage.setItem(
    'agenda.session',
    JSON.stringify({ token: 'jwt', expiresAt: new Date(Date.now() + 3600_000).toISOString(), ...profile }),
  )
  const pinia = createPinia()
  setActivePinia(pinia)
  const router = createAppRouter(createMemoryHistory())
  return mount(AppHeader, { global: { plugins: [pinia, router, [PrimeVue, {}]] } })
}

describe('cabecalho', () => {
  it('mostra o nome e o papel do admin', () => {
    const wrapper = mountHeader({ name: 'Administrador', role: 'Admin' })

    expect(wrapper.find('[data-testid="user-name"]').text()).toBe('Administrador')
    expect(wrapper.find('[data-testid="user-role"]').text()).toBe('Administrador')
  })

  it('mostra o papel do cliente como "Cliente"', () => {
    const wrapper = mountHeader({ name: 'Cliente Demo', role: 'Client' })

    expect(wrapper.find('[data-testid="user-name"]').text()).toBe('Cliente Demo')
    expect(wrapper.find('[data-testid="user-role"]').text()).toBe('Cliente')
  })

  it('tem os links de Contatos, Lixeira e Importacao e o botao Sair', () => {
    const wrapper = mountHeader({ name: 'Cliente Demo', role: 'Client' })

    expect(wrapper.find('a[href="/"]').text()).toContain('Contatos')
    expect(wrapper.find('a[href="/lixeira"]').text()).toContain('Lixeira')
    expect(wrapper.find('a[href="/importacao"]').text()).toContain('Importação')
    expect(wrapper.find('[data-testid="logout"]').exists()).toBe(true)
  })

  it('sessao antiga sem perfil nao quebra: sem nome e sem papel', () => {
    sessionStorage.clear()
    sessionStorage.setItem('agenda.session', JSON.stringify({ token: 'jwt', expiresAt: new Date(Date.now() + 3600_000).toISOString() }))
    const pinia = createPinia()
    setActivePinia(pinia)
    const wrapper = mount(AppHeader, { global: { plugins: [pinia, createAppRouter(createMemoryHistory()), [PrimeVue, {}]] } })

    expect(wrapper.find('[data-testid="user-role"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="logout"]').exists()).toBe(true)
  })
})

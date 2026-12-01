import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import * as authApi from '@/api/auth'

const STORAGE_KEY = 'agenda.session'

interface Stored {
  token: string
  expiresAt: string
}

/** sessionStorage: some ao fechar a aba. Limitacao declarada: um XSS poderia ler o token. */
function load(): Stored | null {
  try {
    const raw = sessionStorage.getItem(STORAGE_KEY)
    if (!raw) return null
    const parsed = JSON.parse(raw) as Stored
    if (typeof parsed.token !== 'string' || Number.isNaN(Date.parse(parsed.expiresAt))) return null
    if (Date.parse(parsed.expiresAt) <= Date.now()) {
      sessionStorage.removeItem(STORAGE_KEY)
      return null
    }
    return parsed
  } catch {
    return null
  }
}

export const useSessionStore = defineStore('session', () => {
  const stored = ref<Stored | null>(load())

  const token = computed(() => stored.value?.token ?? null)

  // Vence sozinha: a conferencia usa o relogio e o timer abaixo derruba a sessao no instante do vencimento
  // (computed nao enxerga o passar do tempo, entao sem o timer a tela continuaria "logada").
  const isAuthenticated = computed(
    () => stored.value !== null && Date.parse(stored.value.expiresAt) > Date.now(),
  )

  let expiryTimer: ReturnType<typeof setTimeout> | undefined
  function scheduleExpiry() {
    clearTimeout(expiryTimer)
    if (!stored.value) return
    // setTimeout aceita no maximo ~24,8 dias; o token vale 1 h, mas o limite protege de valores absurdos.
    const ms = Math.min(Date.parse(stored.value.expiresAt) - Date.now(), 2 ** 31 - 1)
    expiryTimer = setTimeout(logout, Math.max(ms, 0))
  }
  scheduleExpiry()

  async function login(login: string, password: string) {
    const result = await authApi.login(login, password)
    stored.value = { token: result.token, expiresAt: result.expiresAt }
    scheduleExpiry()
    try {
      sessionStorage.setItem(STORAGE_KEY, JSON.stringify(stored.value))
    } catch {
      // Sem storage (modo restrito): a sessao vale so ate recarregar a pagina.
    }
  }

  function logout() {
    clearTimeout(expiryTimer)
    stored.value = null
    try {
      sessionStorage.removeItem(STORAGE_KEY)
    } catch {
      // ignora
    }
  }

  return { token, isAuthenticated, login, logout }
})

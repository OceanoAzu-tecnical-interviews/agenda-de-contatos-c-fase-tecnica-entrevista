import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import * as authApi from '@/api/auth'
import type { Role } from '@/api/types'

const STORAGE_KEY = 'agenda.session'

interface Stored {
  token: string
  expiresAt: string
  /** Ausentes em sessoes guardadas antes do perfil existir: nesse caso nao ha papel (nao e admin). */
  name?: string
  role?: Role
}

const isRole = (value: unknown): value is Role => value === 'Admin' || value === 'Client'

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
    // O papel guardado so vale se for um dos dois conhecidos.
    if (!isRole(parsed.role)) delete parsed.role
    if (typeof parsed.name !== 'string') delete parsed.name
    return parsed
  } catch {
    return null
  }
}

export const useSessionStore = defineStore('session', () => {
  const stored = ref<Stored | null>(load())

  const token = computed(() => stored.value?.token ?? null)
  const name = computed(() => stored.value?.name ?? null)
  const role = computed<Role | null>(() => stored.value?.role ?? null)
  /** So para a tela esconder o que o backend ja nega (403); a protecao de verdade esta na API. */
  const isAdmin = computed(() => role.value === 'Admin')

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
      // Nome e papel vem da API (nunca de decodificar o token na tela).
      const profile = await authApi.me()
      stored.value = { ...stored.value, name: profile.name, role: profile.role }
    } catch (e) {
      logout()
      throw e
    }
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

  return { token, name, role, isAdmin, isAuthenticated, login, logout }
})

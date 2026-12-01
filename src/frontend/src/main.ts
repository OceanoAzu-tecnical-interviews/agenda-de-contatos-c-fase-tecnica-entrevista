import Aura from '@primeuix/themes/aura'
import 'primeicons/primeicons.css'
import './style.css'
import { createPinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import { createApp } from 'vue'
import { configureApi } from '@/api/client'
import { createAppRouter } from '@/router'
import { useSessionStore } from '@/stores/session'
import App from './App.vue'
import { ptBR } from './locale-ptbr'

const app = createApp(App)
const pinia = createPinia()
app.use(pinia)

const router = createAppRouter()
const session = useSessionStore()

// Token vencido/invalido em qualquer chamada: limpa a sessao e volta ao login (guardando onde estava).
configureApi({
  getToken: () => session.token,
  onUnauthorized: () => {
    session.logout()
    router.replace({ name: 'login', query: { redirect: router.currentRoute.value.fullPath } })
  },
})

app.use(router)
app.use(PrimeVue, { locale: ptBR, theme: { preset: Aura, options: { darkModeSelector: 'system' } } })
app.use(ToastService)
app.mount('#app')

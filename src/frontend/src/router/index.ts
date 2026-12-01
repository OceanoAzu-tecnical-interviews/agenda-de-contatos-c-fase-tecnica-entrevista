import { createRouter, createWebHistory, type RouterHistory } from 'vue-router'
import { useSessionStore } from '@/stores/session'
import ContactsView from '@/views/ContactsView.vue'
import ImportView from '@/views/ImportView.vue'
import TrashView from '@/views/TrashView.vue'
import LoginView from '@/views/LoginView.vue'

/** So aceita caminho interno ("/algo"); "//host" e "https://..." viram nada (evita open redirect). */
export function safeRedirect(value: unknown): string | undefined {
  return typeof value === 'string' && /^\/(?!\/)/.test(value) ? value : undefined
}

export function createAppRouter(history: RouterHistory = createWebHistory()) {
  const router = createRouter({
    history,
    routes: [
      { path: '/login', name: 'login', component: LoginView, meta: { public: true } },
      { path: '/', name: 'home', component: ContactsView },
      { path: '/lixeira', name: 'trash', component: TrashView },
      { path: '/importacao', name: 'import', component: ImportView },
      { path: '/:pathMatch(.*)*', redirect: { name: 'home' } },
    ],
  })

  router.beforeEach((to) => {
    const session = useSessionStore()

    if (to.name === 'login') {
      if (session.isAuthenticated) return { name: 'home' }
      // Normaliza o redirect do login: se nao for caminho interno, descarta.
      const redirect = safeRedirect(to.query.redirect)
      if (to.query.redirect !== undefined && redirect === undefined) return { name: 'login' }
      return true
    }

    if (!to.meta.public && !session.isAuthenticated) {
      return { name: 'login', query: { redirect: to.fullPath } }
    }
    return true
  })

  return router
}

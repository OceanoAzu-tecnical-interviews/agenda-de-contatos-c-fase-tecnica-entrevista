<script setup lang="ts">
import Button from 'primevue/button'
import Tag from 'primevue/tag'
import { computed } from 'vue'
import { useRouter } from 'vue-router'
import { useSessionStore } from '@/stores/session'

const session = useSessionStore()
const router = useRouter()

const ROLE_LABEL = { Admin: 'Administrador', Client: 'Cliente' } as const
const roleLabel = computed(() => (session.role ? ROLE_LABEL[session.role] : null))

function logout() {
  session.logout()
  router.replace({ name: 'login' })
}
</script>

<template>
  <header class="bar">
    <nav class="links" aria-label="Principal">
      <RouterLink to="/">Contatos</RouterLink>
      <RouterLink to="/lixeira">Lixeira</RouterLink>
      <RouterLink to="/importacao">Importação</RouterLink>
    </nav>
    <div class="who">
      <span v-if="session.name" data-testid="user-name">{{ session.name }}</span>
      <Tag v-if="roleLabel" :value="roleLabel" :severity="session.isAdmin ? 'warn' : 'info'" data-testid="user-role" />
      <Button label="Sair" icon="pi pi-sign-out" severity="secondary" text data-testid="logout" @click="logout" />
    </div>
  </header>
</template>

<style scoped>
.bar { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 0.5rem; padding-bottom: 0.75rem; border-bottom: 1px solid var(--p-content-border-color); }
.links { display: flex; gap: 1rem; }
.links a { text-decoration: none; color: var(--p-text-muted-color); font-weight: 600; }
.links a.router-link-exact-active { color: var(--p-primary-color); }
.who { display: flex; align-items: center; gap: 0.5rem; }
</style>

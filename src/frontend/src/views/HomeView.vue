<script setup lang="ts">
import Button from 'primevue/button'
import { useRouter } from 'vue-router'
import { useSessionStore } from '@/stores/session'

const session = useSessionStore()
const router = useRouter()

function logout() {
  session.logout()
  router.replace({ name: 'login' })
}
</script>

<template>
  <main class="home">
    <header>
      <h1>Agenda de Contatos</h1>
      <Button label="Sair" icon="pi pi-sign-out" severity="secondary" text @click="logout" />
    </header>
    <p>Você está autenticado. As telas de contatos chegam nas próximas etapas.</p>
  </main>
</template>

<style scoped>
.home { max-width: 60rem; margin: 0 auto; padding: 1.5rem 1rem; }
header { display: flex; justify-content: space-between; align-items: center; }
h1 { margin: 0; font-size: 1.5rem; }
</style>

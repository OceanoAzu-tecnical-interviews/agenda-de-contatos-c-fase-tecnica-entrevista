<script setup lang="ts">
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Password from 'primevue/password'
import { reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ApiError } from '@/api/client'
import { safeRedirect } from '@/router'
import { useSessionStore } from '@/stores/session'
import { validateLogin, type LoginValues } from '@/validation/login'

const session = useSessionStore()
const router = useRouter()
const route = useRoute()

const form = reactive({ login: '', password: '' })
const errors = ref<Partial<Record<keyof LoginValues, string>>>({})
const serverError = ref('')
const loading = ref(false)

async function submit() {
  serverError.value = ''
  const result = validateLogin(form)
  errors.value = result.ok ? {} : result.errors
  if (!result.ok) return

  loading.value = true
  try {
    await session.login(result.values.login, result.values.password)
    await router.replace(safeRedirect(route.query.redirect) ?? { name: 'home' })
  } catch (e) {
    serverError.value = e instanceof ApiError ? e.message : 'Não foi possível entrar. Tente novamente.'
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <main class="login">
    <form class="card" novalidate @submit.prevent="submit">
      <h1>Agenda de Contatos</h1>
      <p class="hint">Entre para editar contatos e gerenciar a lixeira.</p>

      <Message v-if="serverError" severity="error" :closable="false">{{ serverError }}</Message>

      <div class="field">
        <label for="login">Login</label>
        <InputText id="login" v-model="form.login" name="login" autocomplete="username" :invalid="!!errors.login" fluid />
        <small v-if="errors.login" class="error">{{ errors.login }}</small>
      </div>

      <div class="field">
        <label for="password">Senha</label>
        <Password
          v-model="form.password"
          input-id="password"
          :input-props="{ name: 'password', autocomplete: 'current-password' }"
          :feedback="false"
          toggle-mask
          :invalid="!!errors.password"
          fluid
        />
        <small v-if="errors.password" class="error">{{ errors.password }}</small>
      </div>

      <Button type="submit" label="Entrar" :loading="loading" fluid />
    </form>
  </main>
</template>

<style scoped>
.login { min-height: 100vh; display: grid; place-items: center; padding: 1rem; }
.card { width: 100%; max-width: 24rem; display: flex; flex-direction: column; gap: 1rem; padding: 2rem; border: 1px solid var(--p-content-border-color); border-radius: 12px; background: var(--p-content-background); }
h1 { margin: 0; font-size: 1.5rem; }
.hint { margin: 0; color: var(--p-text-muted-color); }
.field { display: flex; flex-direction: column; gap: 0.375rem; }
.error { color: var(--p-red-500); }
</style>

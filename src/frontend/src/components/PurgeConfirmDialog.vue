<script setup lang="ts">
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import { ref } from 'vue'

defineProps<{ count: number; loading: boolean; error: string }>()
const emit = defineEmits<{ confirm: [password: string]; cancel: [] }>()

// A senha vive so neste dialogo: some quando ele fecha e nunca vai para store, storage ou log.
const password = ref('')
</script>

<template>
  <Dialog
    :visible="true"
    modal
    append-to="self"
    header="Excluir definitivamente"
    :style="{ width: '28rem', maxWidth: '95vw' }"
    :closable="!loading"
    @update:visible="emit('cancel')"
  >
    <form class="form" @submit.prevent="password && emit('confirm', password)">
      <p>
        Apagar de vez <strong>{{ count }}</strong> {{ count === 1 ? 'contato' : 'contatos' }}? Esta ação
        <strong>não pode ser desfeita</strong>: o contato não poderá mais ser restaurado.
      </p>
      <Message v-if="error" severity="error" :closable="false" data-testid="purge-error">{{ error }}</Message>
      <div class="field">
        <label for="purge-password">Confirme com a sua senha</label>
        <InputText id="purge-password" v-model="password" type="password" autocomplete="current-password" data-testid="purge-password" fluid />
      </div>
      <div class="actions">
        <Button type="button" label="Cancelar" severity="secondary" text data-testid="purge-cancel" :disabled="loading" @click="emit('cancel')" />
        <Button type="submit" label="Excluir definitivamente" severity="danger" data-testid="purge-confirm" :loading="loading" :disabled="!password" />
      </div>
    </form>
  </Dialog>
</template>

<style scoped>
.form { display: flex; flex-direction: column; gap: 1rem; }
.form p { margin: 0; }
.field { display: flex; flex-direction: column; gap: 0.375rem; }
.actions { display: flex; justify-content: flex-end; gap: 0.5rem; }
</style>

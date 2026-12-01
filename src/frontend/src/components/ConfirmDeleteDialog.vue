<script setup lang="ts">
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import type { Contact } from '@/api/types'

defineProps<{ contact: Contact; loading: boolean }>()
const emit = defineEmits<{ confirm: []; cancel: [] }>()
</script>

<template>
  <Dialog
    :visible="true"
    modal
    append-to="self"
    header="Excluir contato"
    :style="{ width: '26rem', maxWidth: '95vw' }"
    :closable="!loading"
    @update:visible="emit('cancel')"
  >
    <p>
      Excluir <strong>{{ contact.name }}</strong>? Ele sai da lista, mas fica na lixeira e pode ser restaurado em até
      30 dias. Depois disso é apagado de vez.
    </p>
    <template #footer>
      <Button label="Cancelar" severity="secondary" text data-testid="cancel-delete" :disabled="loading" @click="emit('cancel')" />
      <Button label="Excluir" severity="danger" data-testid="confirm-delete" :loading="loading" @click="emit('confirm')" />
    </template>
  </Dialog>
</template>

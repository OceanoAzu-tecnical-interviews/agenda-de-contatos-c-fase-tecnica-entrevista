import { api } from './client'
import type { PurgeResult } from './types'

/** Exclusao antecipada (so Admin): a senha e reconfirmada pela API, o token sozinho nao basta. */
export const purgeSelected = (contactIds: string[], password: string) =>
  api.post<PurgeResult>('/api/purge/selected', { contactIds, reportIds: [], password })

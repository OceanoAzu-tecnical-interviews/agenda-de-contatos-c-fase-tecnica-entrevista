import { api } from './client'
import type { Contact, ContactInput, ImportReport, ImportReportSummary, ImportResult } from './types'

/** Multipart no campo "file". O Content-Type fica por conta do navegador (ele inclui o boundary). */
export const importCsv = (file: File) => {
  const form = new FormData()
  form.append('file', file)
  return api.upload<ImportResult>('/api/contacts/import', form)
}

export const listReports = () => api.get<ImportReportSummary[]>('/api/imports')
export const getReport = (id: string) => api.get<ImportReport>(`/api/imports/${id}`)
export const correctIssue = (reportId: string, issueId: string, input: ContactInput) =>
  api.put<Contact>(`/api/imports/${reportId}/issues/${issueId}`, input)
export const discardReport = (id: string) => api.del<void>(`/api/imports/${id}`)

import { api } from './client'
import type { Contact, ContactInput } from './types'

export const listContacts = () => api.get<Contact[]>('/api/contacts')
export const createContact = (input: ContactInput) => api.post<Contact>('/api/contacts', input)
export const updateContact = (id: string, input: ContactInput) => api.put<Contact>(`/api/contacts/${id}`, input)
export const deleteContact = (id: string) => api.del<void>(`/api/contacts/${id}`)
export const listTrash = () => api.get<Contact[]>('/api/contacts/trash')
export const restoreContact = (id: string) => api.post<Contact>(`/api/contacts/${id}/restore`)

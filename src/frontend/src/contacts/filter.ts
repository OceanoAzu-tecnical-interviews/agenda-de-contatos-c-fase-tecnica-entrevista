import type { Contact } from '@/api/types'

/** Minusculas e sem acento: "José" casa com "jose". */
function fold(text: string): string {
  return text.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase()
}

/**
 * Busca local. Cada palavra digitada precisa casar com o nome, o e-mail ou o telefone
 * (do telefone so contam os digitos, entao "(11) 98765" acha 5511987654321).
 */
export function filterContacts(contacts: Contact[], query: string): Contact[] {
  const terms = fold(query).split(/\s+/).filter(Boolean)
  if (terms.length === 0) return contacts

  return contacts.filter((contact) => {
    const text = fold(`${contact.name} ${contact.email}`)
    return terms.every((term) => {
      if (text.includes(term)) return true
      const digits = term.replace(/\D/g, '')
      return digits.length > 0 && contact.phoneNormalized.includes(digits)
    })
  })
}

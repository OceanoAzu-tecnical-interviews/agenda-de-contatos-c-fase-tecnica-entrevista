import { describe, expect, it } from 'vitest'
import type { Contact } from '@/api/types'
import { filterContacts } from '@/contacts/filter'

const contact = (over: Partial<Contact>): Contact => ({
  id: crypto.randomUUID(),
  name: 'Maria Silva',
  email: 'maria@email.com',
  countryCode: '55',
  nationalNumber: '11987654321',
  phoneNormalized: '5511987654321',
  deletedAt: null,
  ...over,
})

const maria = contact({})
const jose = contact({ name: 'José Ação', email: 'jose@empresa.com.br', nationalNumber: '2123456789', phoneNormalized: '552123456789' })
const rui = contact({ name: 'Rui', email: 'rui@email.pt', countryCode: '351', nationalNumber: '912345678', phoneNormalized: '351912345678' })
const all = [maria, jose, rui]

describe('filtro da lista', () => {
  it('busca vazia ou so espacos devolve tudo', () => {
    expect(filterContacts(all, '')).toEqual(all)
    expect(filterContacts(all, '   ')).toEqual(all)
  })

  it('busca por nome sem diferenciar maiusculas nem acentos', () => {
    expect(filterContacts(all, 'jose')).toEqual([jose])
    expect(filterContacts(all, 'ACAO')).toEqual([jose])
  })

  it('busca por e-mail', () => {
    expect(filterContacts(all, 'empresa.com')).toEqual([jose])
  })

  it('busca por telefone ignorando a formatacao digitada', () => {
    expect(filterContacts(all, '(11) 98765')).toEqual([maria])
    expect(filterContacts(all, '+351 912')).toEqual([rui])
  })

  it('todas as palavras precisam casar (E)', () => {
    expect(filterContacts(all, 'maria silva')).toEqual([maria])
    expect(filterContacts(all, 'maria rui')).toEqual([])
  })

  it('nao altera a lista original', () => {
    const copy = [...all]
    filterContacts(all, 'rui')
    expect(all).toEqual(copy)
  })
})

import { describe, expect, it } from 'vitest'
import { formatPhone } from '@/format/phone'

describe('formatacao do telefone para exibir', () => {
  it('celular brasileiro (11 digitos)', () => {
    expect(formatPhone('55', '11987654321')).toBe('+55 (11) 98765-4321')
  })

  it('fixo brasileiro (10 digitos)', () => {
    expect(formatPhone('55', '1123456789')).toBe('+55 (11) 2345-6789')
  })

  it('outros paises: DDI e numero em blocos de 3', () => {
    expect(formatPhone('351', '912345678')).toBe('+351 912 345 678')
    expect(formatPhone('1', '2025550123')).toBe('+1 202 555 012 3')
  })

  it('brasileiro fora do padrao nao quebra: mostra o numero como veio', () => {
    expect(formatPhone('55', '123')).toBe('+55 123')
  })
})

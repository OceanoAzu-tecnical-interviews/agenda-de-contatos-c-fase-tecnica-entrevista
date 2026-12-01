import { describe, expect, it } from 'vitest'
import { validateContact } from '@/validation/contact'

const COUNTRIES = new Set(['55', '351', '1'])
const base = { name: 'Maria Silva', email: 'maria@email.com', countryCode: '55', phoneNumber: '(11) 98765-4321' }

function check(overrides: Partial<typeof base> = {}) {
  return validateContact({ ...base, ...overrides }, COUNTRIES)
}

function errorsOf(overrides: Partial<typeof base>) {
  const result = check(overrides)
  expect(result.ok).toBe(false)
  return result.ok ? {} : result.errors
}

describe('validacao do contato (espelha as regras do backend)', () => {
  it('aceita dados validos e devolve os valores normalizados', () => {
    const result = check({ name: '  Maria   Silva ', email: '  MARIA@Email.COM ' })

    expect(result).toEqual({
      ok: true,
      values: { name: 'Maria Silva', email: 'maria@email.com', countryCode: '55', phoneNumber: '(11) 98765-4321' },
    })
  })

  describe('nome', () => {
    it.each(['', '   ', '\t\n'])('"%s" e obrigatorio', (name) => {
      expect(errorsOf({ name }).name).toBeTruthy()
    })

    it('aceita ate 200 caracteres (depois de colapsar espacos) e recusa 201', () => {
      expect(check({ name: 'a'.repeat(200) }).ok).toBe(true)
      expect(errorsOf({ name: 'a'.repeat(201) }).name).toBeTruthy()
    })

    it('mantem as letras como digitadas (acentos e maiusculas)', () => {
      const result = check({ name: 'José  da   Silva' })
      expect(result.ok && result.values.name).toBe('José da Silva')
    })
  })

  describe('e-mail', () => {
    it.each([
      '',
      'sem-arroba',
      'maria@',
      '@email.com',
      'maria@email',
      'ma ria@email.com',
      'a@@email.com',
      '.maria@email.com',
      'maria.@email.com',
      'ma..ria@email.com',
      'maria@-email.com',
      'maria@email-.com',
      'maria@email..com',
      'maria@email.c',
      'maria@email.c0m',
      'maria@ema_il.com',
      'ação@email.com',
    ])('recusa "%s"', (email) => {
      expect(errorsOf({ email }).email).toBeTruthy()
    })

    it.each(['maria@email.com', 'maria.silva+agenda@sub.email.com.br', 'm_a-r@e-mail.co', 'MARIA@EMAIL.COM'])(
      'aceita "%s"',
      (email) => {
        expect(check({ email }).ok).toBe(true)
      },
    )

    it('respeita os limites de tamanho (local 64, total 254)', () => {
      expect(check({ email: `${'a'.repeat(64)}@email.com` }).ok).toBe(true)
      expect(errorsOf({ email: `${'a'.repeat(65)}@email.com` }).email).toBeTruthy()
      expect(errorsOf({ email: `a@${'b'.repeat(250)}.com` }).email).toBeTruthy()
    })

    it('rotulo do dominio tem no maximo 63 caracteres', () => {
      expect(errorsOf({ email: `a@${'b'.repeat(64)}.com` }).email).toBeTruthy()
    })
  })

  describe('telefone brasileiro (DDI 55)', () => {
    it.each(['(11) 98765-4321', '11987654321', '11 9 8765 4321', '(21) 2345-6789', '2123456789', '(54) 3456-7890'])(
      'aceita "%s"',
      (phoneNumber) => {
        expect(check({ phoneNumber }).ok).toBe(true)
      },
    )

    it.each([
      ['', 'vazio'],
      ['abc', 'sem digitos'],
      ['11 88765-4321', 'celular sem o 9'],
      ['(10) 98765-4321', 'DDD inexistente'],
      ['(20) 2345-6789', 'DDD inexistente'],
      ['(21) 6345-6789', 'fixo comecando com 6'],
      ['(21) 1345-6789', 'fixo comecando com 1'],
      ['9876-4321', 'sem DDD (8 digitos)'],
      ['5511987654321', 'repetindo o DDI (13 digitos)'],
      ['119876543210', '12 digitos'],
      ['119876543', '9 digitos'],
    ])('recusa "%s" (%s)', (phoneNumber) => {
      expect(errorsOf({ phoneNumber }).phoneNumber).toBeTruthy()
    })
  })

  describe('telefone de outros paises', () => {
    it('aceita de 8 a 15 digitos no total (DDI + numero)', () => {
      expect(check({ countryCode: '351', phoneNumber: '912 345 678' }).ok).toBe(true) // 12
      expect(check({ countryCode: '351', phoneNumber: '12345' }).ok).toBe(true) // 8
      expect(check({ countryCode: '351', phoneNumber: '123456789012' }).ok).toBe(true) // 15
    })

    it('recusa menos de 8 ou mais de 15 digitos no total', () => {
      expect(errorsOf({ countryCode: '351', phoneNumber: '1234' }).phoneNumber).toBeTruthy() // 7
      expect(errorsOf({ countryCode: '351', phoneNumber: '1234567890123' }).phoneNumber).toBeTruthy() // 16
    })

    it('recusa numero sem digitos', () => {
      expect(errorsOf({ countryCode: '351', phoneNumber: '---' }).phoneNumber).toBeTruthy()
    })
  })

  describe('DDI', () => {
    it.each(['', '0', '055', '1234', 'abc'])('recusa formato invalido "%s"', (countryCode) => {
      expect(errorsOf({ countryCode }).countryCode).toBeTruthy()
    })

    it('recusa DDI bem formado mas inexistente na lista de paises', () => {
      expect(errorsOf({ countryCode: '999', phoneNumber: '123456789' }).countryCode).toBeTruthy()
    })

    it('sem lista de paises carregada, so confere o formato', () => {
      expect(validateContact({ ...base, countryCode: '999', phoneNumber: '123456789' }).ok).toBe(true)
    })
  })

  it('reporta todos os campos com erro de uma vez', () => {
    const errors = errorsOf({ name: '', email: 'x', phoneNumber: '1' })

    expect(Object.keys(errors).sort()).toEqual(['email', 'name', 'phoneNumber'])
  })
})

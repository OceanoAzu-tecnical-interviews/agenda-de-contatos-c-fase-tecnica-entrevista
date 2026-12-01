import { z } from 'zod'
import type { ContactInput } from '@/api/types'

/**
 * Espelha as regras do backend (NameNormalizer, EmailNormalizer, Phone). E so para dar resposta rapida
 * na tela: a autoridade e a API, que valida de novo (o frontend nunca e confiavel).
 */
export type ContactField = keyof ContactInput
export type ContactErrors = Partial<Record<ContactField, string>>
export type ContactValidation = { ok: true; values: ContactInput } | { ok: false; errors: ContactErrors }

const NAME_MAX = 200
const EMAIL_MAX = 254
const EMAIL_LOCAL_MAX = 64
const LABEL_MAX = 63
const PHONE_MIN_TOTAL = 8
const PHONE_MAX_TOTAL = 15

// DDDs existentes no Brasil (mesma lista do backend).
const BR_AREA_CODES = new Set(
  (
    '11 12 13 14 15 16 17 18 19 21 22 24 27 28 31 32 33 34 35 37 38 41 42 43 44 45 46 47 48 49 ' +
    '51 53 54 55 61 62 63 64 65 66 67 68 69 71 73 74 75 77 79 81 82 83 84 85 86 87 88 89 ' +
    '91 92 93 94 95 96 97 98 99'
  ).split(' '),
)

const digitsOf = (value: string) => value.replace(/\D/g, '')
const isLower = (c: string) => c >= 'a' && c <= 'z'
const isDigit = (c: string) => c >= '0' && c <= '9'

function normalizeName(raw: string): { value: string } | { error: string } {
  const value = raw.split(/\s+/).filter(Boolean).join(' ')
  if (value.length === 0) return { error: 'O nome é obrigatório.' }
  if (value.length > NAME_MAX) return { error: `O nome deve ter no máximo ${NAME_MAX} caracteres.` }
  return { value }
}

function normalizeEmail(raw: string): { value: string } | { error: string } {
  const email = raw.trim().toLowerCase()
  if (email.length === 0) return { error: 'O e-mail é obrigatório.' }
  if (email.length > EMAIL_MAX) return { error: `O e-mail deve ter no máximo ${EMAIL_MAX} caracteres.` }

  const at = email.indexOf('@')
  if (at <= 0 || at !== email.lastIndexOf('@') || at === email.length - 1) {
    return { error: 'O e-mail deve ter o formato nome@dominio.com.' }
  }

  const local = email.slice(0, at)
  if (local.length > EMAIL_LOCAL_MAX) return { error: `A parte antes do @ deve ter no máximo ${EMAIL_LOCAL_MAX} caracteres.` }
  if (local.startsWith('.') || local.endsWith('.') || local.includes('..')) {
    return { error: 'A parte antes do @ não pode começar ou terminar com ponto, nem ter pontos seguidos.' }
  }
  if (![...local].every((c) => isLower(c) || isDigit(c) || '._-+'.includes(c))) {
    return { error: 'A parte antes do @ aceita apenas letras, números e os símbolos . _ - +' }
  }

  const labels = email.slice(at + 1).split('.')
  if (labels.length < 2) return { error: 'O domínio do e-mail deve ter um ponto, como em email.com.' }
  for (const label of labels) {
    if (label.length === 0 || label.length > LABEL_MAX) return { error: 'O domínio do e-mail é inválido.' }
    if (label.startsWith('-') || label.endsWith('-')) {
      return { error: 'Partes do domínio não podem começar nem terminar com hífen.' }
    }
    if (![...label].every((c) => isLower(c) || isDigit(c) || c === '-')) {
      return { error: 'O domínio aceita apenas letras, números e hífen.' }
    }
  }
  const extension = labels[labels.length - 1]
  if (extension.length < 2 || ![...extension].every(isLower)) {
    return { error: 'A extensão do domínio (como .com) deve ter ao menos 2 letras.' }
  }

  return { value: email }
}

function validateBrazilian(national: string): string | null {
  if (national.length !== 10 && national.length !== 11) {
    return 'Telefone brasileiro deve ter DDD + 8 ou 9 dígitos (sem o código do país).'
  }
  const area = national.slice(0, 2)
  if (!BR_AREA_CODES.has(area)) return `DDD '${area}' não existe.`

  const third = national[2]
  if (national.length === 11 && third !== '9') return 'Celular deve começar com 9 após o DDD.'
  if (national.length === 10 && (third < '2' || third > '5')) return 'Telefone fixo deve começar com 2 a 5 após o DDD.'
  return null
}

/**
 * Schema Zod do contato. Nome e e-mail sao normalizados (transform) e telefone/DDI sao conferidos juntos
 * (superRefine), porque a regra do telefone depende do DDI.
 * @param knownCountryCodes DDIs que a API conhece (de /api/countries). Se ainda nao carregou, so o formato e conferido.
 */
function contactSchema(knownCountryCodes?: ReadonlySet<string>) {
  const fromNormalizer = (normalize: (raw: string) => { value: string } | { error: string }) =>
    z.string().transform((raw, ctx) => {
      const result = normalize(raw)
      if ('error' in result) {
        ctx.addIssue({ code: z.ZodIssueCode.custom, message: result.error })
        return z.NEVER
      }
      return result.value
    })

  return z
    .object({
      name: fromNormalizer(normalizeName),
      email: fromNormalizer(normalizeEmail),
      countryCode: z.string(),
      phoneNumber: z.string(),
    })
    .superRefine((value, ctx) => {
      const country = digitsOf(value.countryCode)
      const countryFormatOk = country.length >= 1 && country.length <= 3 && country[0] !== '0'
      const issue = (path: ContactField, message: string) =>
        ctx.addIssue({ code: z.ZodIssueCode.custom, path: [path], message })

      if (!countryFormatOk) {
        issue('countryCode', 'Código de país inválido: use de 1 a 3 dígitos, sem zero à esquerda.')
        return // sem DDI de formato valido nao ha como julgar o telefone
      }
      if (knownCountryCodes && !knownCountryCodes.has(country)) {
        issue('countryCode', `Código de país '${country}' não existe.`)
      }

      const national = digitsOf(value.phoneNumber)
      if (national.length === 0) return issue('phoneNumber', 'O número de telefone deve conter dígitos.')

      if (country === '55') {
        const problem = validateBrazilian(national)
        if (problem) issue('phoneNumber', problem)
      } else {
        const total = country.length + national.length
        if (total < PHONE_MIN_TOTAL || total > PHONE_MAX_TOTAL) {
          issue('phoneNumber', `Telefone deve ter entre ${PHONE_MIN_TOTAL} e ${PHONE_MAX_TOTAL} dígitos no total.`)
        }
      }
    })
}

export function validateContact(input: ContactInput, knownCountryCodes?: ReadonlySet<string>): ContactValidation {
  const parsed = contactSchema(knownCountryCodes).safeParse(input)

  if (!parsed.success) {
    const errors: ContactErrors = {}
    for (const issue of parsed.error.issues) {
      const key = issue.path[0] as ContactField
      errors[key] ??= issue.message
    }
    return { ok: false, errors }
  }

  return {
    ok: true,
    values: {
      name: parsed.data.name,
      email: parsed.data.email,
      countryCode: digitsOf(parsed.data.countryCode),
      phoneNumber: input.phoneNumber.trim(),
    },
  }
}

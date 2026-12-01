import { describe, expect, it } from 'vitest'
import { validateLogin } from '@/validation/login'

describe('validacao do login', () => {
  it('aceita login e senha preenchidos e tira os espacos das pontas do login', () => {
    const result = validateLogin({ login: '  admin ', password: 'Senha_Forte_1' })
    expect(result).toEqual({ ok: true, values: { login: 'admin', password: 'Senha_Forte_1' } })
  })

  it('exige login e senha', () => {
    const result = validateLogin({ login: '   ', password: '' })
    expect(result.ok).toBe(false)
    if (!result.ok) {
      expect(result.errors.login).toBeTruthy()
      expect(result.errors.password).toBeTruthy()
    }
  })

  it('respeita os limites do backend (login ate 50, senha ate 128)', () => {
    const result = validateLogin({ login: 'a'.repeat(51), password: 'x'.repeat(129) })
    expect(result.ok).toBe(false)
    if (!result.ok) {
      expect(result.errors.login).toBeTruthy()
      expect(result.errors.password).toBeTruthy()
    }
  })

  it('a senha nao e alterada (espacos contam)', () => {
    const result = validateLogin({ login: 'admin', password: '  com espacos  ' })
    expect(result.ok && result.values.password).toBe('  com espacos  ')
  })
})

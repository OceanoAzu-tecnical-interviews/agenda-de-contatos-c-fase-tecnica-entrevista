import { z } from 'zod'

// Limites iguais aos do backend (User.LoginMaxLength = 50, PasswordPolicy.MaxLength = 128).
const schema = z.object({
  login: z.string().trim().min(1, 'Informe o login.').max(50, 'O login tem no máximo 50 caracteres.'),
  password: z.string().min(1, 'Informe a senha.').max(128, 'A senha tem no máximo 128 caracteres.'),
})

export type LoginValues = z.infer<typeof schema>
export type LoginResult =
  | { ok: true; values: LoginValues }
  | { ok: false; errors: Partial<Record<keyof LoginValues, string>> }

export function validateLogin(input: { login: string; password: string }): LoginResult {
  const parsed = schema.safeParse(input)
  if (parsed.success) return { ok: true, values: parsed.data }

  const errors: Partial<Record<keyof LoginValues, string>> = {}
  for (const issue of parsed.error.issues) {
    const key = issue.path[0] as keyof LoginValues
    errors[key] ??= issue.message
  }
  return { ok: false, errors }
}

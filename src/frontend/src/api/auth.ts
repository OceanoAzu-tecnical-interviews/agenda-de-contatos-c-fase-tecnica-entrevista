import { api } from './client'

export interface LoginResult {
  token: string
  expiresAt: string
}

export const login = (login: string, password: string) =>
  api.post<LoginResult>('/api/auth/login', { login, password })

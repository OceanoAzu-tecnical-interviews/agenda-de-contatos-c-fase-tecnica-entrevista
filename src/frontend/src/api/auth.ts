import { api } from './client'
import type { Profile } from './types'

export interface LoginResult {
  token: string
  expiresAt: string
}

export const login = (login: string, password: string) =>
  api.post<LoginResult>('/api/auth/login', { login, password })

export const me = () => api.get<Profile>('/api/auth/me')

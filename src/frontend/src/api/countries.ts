import { api } from './client'
import type { Country } from './types'

export const listCountries = () => api.get<Country[]>('/api/countries')

/** Contato como a API devolve (ContactDto). */
export interface Contact {
  id: string
  name: string
  email: string
  countryCode: string
  nationalNumber: string
  phoneNormalized: string
  deletedAt: string | null
}

/** Pais da tabela de DDIs (CountryDto). O DDI nao e unico: varios paises dividem o "1". */
export interface Country {
  iso2: string
  name: string
  countryCode: string
}

/** Corpo de cadastro e de edicao (CreateContactRequest). */
export interface ContactInput {
  name: string
  email: string
  countryCode: string
  phoneNumber: string
}

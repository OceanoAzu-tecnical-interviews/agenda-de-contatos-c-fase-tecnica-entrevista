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

export type Role = 'Admin' | 'Client'

/** Quem esta logado (GET /api/auth/me). */
export interface Profile {
  login: string
  name: string
  role: Role
}

export type IssueStatus = 'Invalid' | 'Conflict' | 'Ignored'

/** Linha com problema no resumo devolvido logo apos importar (sem os valores da linha). */
export interface ImportIssueSummary {
  line: number
  status: IssueStatus
  field: string | null
  message: string
}

/** Resposta de POST /api/contacts/import. `reportId` so existe se sobrou algo a corrigir. */
export interface ImportResult {
  totalRows: number
  imported: number
  ignored: number
  conflicts: number
  invalid: number
  issues: ImportIssueSummary[]
  reportId: string | null
}

/** Linha do relatorio, com os valores originais para corrigir. */
export interface ImportIssue {
  id: string
  line: number
  status: IssueStatus
  field: string | null
  message: string
  name: string | null
  email: string | null
  countryCode: string | null
  phoneNumber: string | null
}

export interface ImportReport {
  id: string
  fileName: string | null
  createdAt: string
  expiresAt: string
  totalRows: number
  imported: number
  ignored: number
  conflicts: number
  invalid: number
  issues: ImportIssue[]
  /** "Padrao esperado" de cada campo (name, email, countryCode, phoneNumber). */
  hints: Record<string, string>
}

/** Item da lista de relatorios ainda abertos. */
export interface ImportReportSummary {
  id: string
  fileName: string | null
  createdAt: string
  expiresAt: string
  totalRows: number
  imported: number
  openIssues: number
}

/** Resposta de POST /api/purge/selected: quantos itens foram apagados de vez. */
export interface PurgeResult {
  contacts: number
  importReports: number
}

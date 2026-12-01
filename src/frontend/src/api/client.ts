/** Erro vindo da API (ProblemDetails) ou de rede (status 0). A mensagem ja e a que se mostra ao usuario. */
export class ApiError extends Error {
  constructor(
    public readonly status: number,
    public readonly title: string,
    public readonly detail?: string,
    public readonly field?: string,
  ) {
    super(detail || title)
    this.name = 'ApiError'
  }
}

interface ClientOptions {
  fetch?: typeof fetch
  getToken: () => string | null
  /** Chamado quando a API responde 401 a uma chamada que ENVIOU token (sessao vencida ou invalida). */
  onUnauthorized: () => void
}

/** Titulo que a API usa para login ou senha errados (InvalidCredentialsException). */
export const WRONG_PASSWORD_TITLE = 'Credenciais inválidas'

export function createApiClient(options: ClientOptions) {
  const doFetch = options.fetch ?? ((...args: Parameters<typeof fetch>) => fetch(...args))

  async function request<T>(method: string, path: string, body?: unknown, form?: FormData): Promise<T> {
    const headers = new Headers()
    const token = options.getToken()
    if (token) headers.set('Authorization', `Bearer ${token}`)
    if (body !== undefined) headers.set('Content-Type', 'application/json')

    let response: Response
    try {
      response = await doFetch(path, {
        method,
        headers,
        body: form ?? (body === undefined ? undefined : JSON.stringify(body)),
      })
    } catch {
      throw new ApiError(0, 'Sem conexão', 'Não foi possível falar com o servidor. Tente novamente.')
    }

    if (response.ok) {
      return (response.status === 204 ? undefined : await response.json()) as T
    }

    const error = await toApiError(response)

    // 401 com token = sessao vencida ou invalida. Excecao: "Credenciais invalidas" e a senha errada numa
    // reconfirmacao (exclusao antecipada); o token continua bom, entao nao se derruba a sessao por isso.
    if (response.status === 401 && token && error.title !== WRONG_PASSWORD_TITLE) options.onUnauthorized()

    throw error
  }

  return {
    get: <T>(path: string) => request<T>('GET', path),
    post: <T>(path: string, body?: unknown) => request<T>('POST', path, body),
    put: <T>(path: string, body?: unknown) => request<T>('PUT', path, body),
    del: <T>(path: string) => request<T>('DELETE', path),
    upload: <T>(path: string, form: FormData) => request<T>('POST', path, undefined, form),
  }
}

async function toApiError(response: Response): Promise<ApiError> {
  try {
    const problem = await response.json()
    return new ApiError(response.status, problem.title ?? 'Erro', problem.detail, problem.field)
  } catch {
    // Corpo que nao e JSON (ex.: pagina de erro do proxy): nunca exibir o HTML cru.
    return new ApiError(response.status, 'Erro', `O servidor respondeu com erro (${response.status}).`)
  }
}

// Instancia usada pelo app. A sessao liga os handlers no main.ts (evita import circular).
const handlers = { getToken: (): string | null => null, onUnauthorized: () => {} }

export function configureApi(next: Partial<typeof handlers>) {
  Object.assign(handlers, next)
}

export const api = createApiClient({
  getToken: () => handlers.getToken(),
  onUnauthorized: () => handlers.onUnauthorized(),
})

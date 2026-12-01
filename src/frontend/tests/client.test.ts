import { describe, expect, it, vi } from 'vitest'
import { ApiError, createApiClient } from '@/api/client'

function jsonResponse(status: number, body?: unknown) {
  return new Response(body === undefined ? null : JSON.stringify(body), {
    status,
    headers: body === undefined ? {} : { 'Content-Type': 'application/json' },
  })
}

/** Espera a promessa falhar e devolve o erro (falha o teste se ela der certo). */
function failure(promise: Promise<unknown>) {
  return promise.then(
    () => {
      throw new Error('esperava uma falha')
    },
    (e: ApiError) => e,
  )
}

function setup(response: Response | Error, token: string | null = null) {
  const fetchImpl = vi.fn(async () => {
    if (response instanceof Error) throw response
    return response
  })
  const onUnauthorized = vi.fn()
  const client = createApiClient({ fetch: fetchImpl, getToken: () => token, onUnauthorized })
  return { fetchImpl, onUnauthorized, client }
}

describe('api client', () => {
  it('manda o token como Bearer quando existe, e nada quando nao existe', async () => {
    const withToken = setup(jsonResponse(200, []), 'abc')
    await withToken.client.get('/api/contacts')
    expect(new Headers((withToken.fetchImpl.mock.calls[0] as unknown as [string, RequestInit])[1].headers).get('Authorization')).toBe('Bearer abc')

    const anonymous = setup(jsonResponse(200, []))
    await anonymous.client.get('/api/contacts')
    expect(new Headers((anonymous.fetchImpl.mock.calls[0] as unknown as [string, RequestInit])[1].headers).has('Authorization')).toBe(false)
  })

  it('envia JSON no corpo com Content-Type certo', async () => {
    const { client, fetchImpl } = setup(jsonResponse(200, { ok: true }))
    await client.post('/api/auth/login', { login: 'admin', password: 'x' })

    const [url, init] = fetchImpl.mock.calls[0] as unknown as [string, RequestInit & { body: string }]
    expect(url).toBe('/api/auth/login')
    expect(init.method).toBe('POST')
    expect(new Headers(init.headers).get('Content-Type')).toBe('application/json')
    expect(JSON.parse(init.body)).toEqual({ login: 'admin', password: 'x' })
  })

  it('devolve undefined em 204 (sem corpo)', async () => {
    const { client } = setup(jsonResponse(204))
    expect(await client.del('/api/contacts/1')).toBeUndefined()
  })

  it('transforma ProblemDetails em ApiError com status, titulo, detalhe e campo', async () => {
    const { client } = setup(
      jsonResponse(400, { status: 400, title: 'Dados inválidos', detail: 'E-mail inválido.', field: 'email' }),
    )

    const error = await failure(client.post('/api/contacts', {}))

    expect(error).toBeInstanceOf(ApiError)
    expect(error).toMatchObject({ status: 400, title: 'Dados inválidos', detail: 'E-mail inválido.', field: 'email' })
    expect(error.message).toBe('E-mail inválido.')
  })

  it('erro sem corpo JSON vira mensagem generica, sem quebrar', async () => {
    const { client } = setup(new Response('<html>502</html>', { status: 502 }))

    const error = await failure(client.get('/api/contacts'))

    expect(error).toBeInstanceOf(ApiError)
    expect(error.status).toBe(502)
    expect(error.message).not.toContain('<html>')
  })

  it('falha de rede vira ApiError com status 0', async () => {
    const { client } = setup(new TypeError('Failed to fetch'))

    const error = await failure(client.get('/api/contacts'))

    expect(error).toBeInstanceOf(ApiError)
    expect(error.status).toBe(0)
  })

  it('401 COM token avisa a sessao (token vencido ou invalido)', async () => {
    const { client, onUnauthorized } = setup(jsonResponse(401, { title: 'x', detail: 'y' }), 'abc')
    await client.get('/api/contacts/trash').catch(() => {})
    expect(onUnauthorized).toHaveBeenCalledOnce()
  })

  it('401 SEM token (login errado) nao dispara o aviso de sessao', async () => {
    const { client, onUnauthorized } = setup(jsonResponse(401, { title: 'x', detail: 'Login ou senha inválidos.' }))
    const error = await failure(client.post('/api/auth/login', {}))
    expect(onUnauthorized).not.toHaveBeenCalled()
    expect(error.status).toBe(401)
  })

  it('401 COM token por SENHA errada (reconfirmacao) nao derruba a sessao', async () => {
    // O expurgo antecipado pede a senha de novo e responde 401 "Credenciais invalidas" se ela estiver errada;
    // o token continua bom, entao deslogar o usuario por isso seria um erro.
    const { client, onUnauthorized } = setup(
      jsonResponse(401, { title: 'Credenciais inválidas', detail: 'Login ou senha inválidos.' }),
      'abc',
    )
    const error = await failure(client.post('/api/purge/selected', {}))
    expect(onUnauthorized).not.toHaveBeenCalled()
    expect(error.status).toBe(401)
    expect(error.title).toBe('Credenciais inválidas')
  })

  it('401 COM token e sem corpo (token vencido, resposta do JWT Bearer) derruba a sessao', async () => {
    const { client, onUnauthorized } = setup(jsonResponse(401), 'abc')
    await client.get('/api/contacts/trash').catch(() => {})
    expect(onUnauthorized).toHaveBeenCalledOnce()
  })
})

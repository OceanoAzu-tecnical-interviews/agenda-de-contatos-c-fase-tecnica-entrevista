import { afterEach, describe, expect, it, vi } from 'vitest'
import { configureApi } from '@/api/client'
import { correctIssue, discardReport, getReport, importCsv, listReports } from '@/api/imports'

interface Call {
  url: string
  init: RequestInit
}

function stubFetch(body: unknown, status = 200) {
  const calls: Call[] = []
  vi.stubGlobal('fetch', async (url: string, init: RequestInit) => {
    calls.push({ url, init })
    return new Response(status === 204 ? null : JSON.stringify(body), { status })
  })
  configureApi({ getToken: () => 'jwt', onUnauthorized: () => {} })
  return calls
}

afterEach(() => vi.unstubAllGlobals())

describe('api de importacao', () => {
  it('importCsv envia o arquivo em multipart, no campo "file", sem fixar o Content-Type', async () => {
    const calls = stubFetch({ totalRows: 1 })
    const file = new File(['nome,email,ddi,telefone'], 'contatos.csv', { type: 'text/csv' })

    await importCsv(file)

    expect(calls[0].url).toBe('/api/contacts/import')
    expect(calls[0].init.method).toBe('POST')
    const form = calls[0].init.body as FormData
    expect((form.get('file') as File).name).toBe('contatos.csv')
    // O navegador monta o Content-Type com o boundary; fixar na mao quebraria o multipart.
    expect(new Headers(calls[0].init.headers).has('Content-Type')).toBe(false)
  })

  it('listReports, getReport e discardReport usam as rotas de /api/imports', async () => {
    const calls = stubFetch([])
    await listReports()
    await getReport('r1')
    stubFetch(null, 204)
    const del = stubFetch(null, 204)
    await discardReport('r1')

    expect(calls.map((c) => `${c.init.method} ${c.url}`)).toEqual(['GET /api/imports', 'GET /api/imports/r1'])
    expect(`${del[0].init.method} ${del[0].url}`).toBe('DELETE /api/imports/r1')
  })

  it('correctIssue faz PUT da linha inteira em /api/imports/{id}/issues/{issueId}', async () => {
    const calls = stubFetch({ id: 'c1' })

    await correctIssue('r1', 'i1', { name: 'Maria', email: 'maria@email.com', countryCode: '55', phoneNumber: '11987654321' })

    expect(`${calls[0].init.method} ${calls[0].url}`).toBe('PUT /api/imports/r1/issues/i1')
    expect(JSON.parse(calls[0].init.body as string)).toEqual({
      name: 'Maria',
      email: 'maria@email.com',
      countryCode: '55',
      phoneNumber: '11987654321',
    })
  })
})

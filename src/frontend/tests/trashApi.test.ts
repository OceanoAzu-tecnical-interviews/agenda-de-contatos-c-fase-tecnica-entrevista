import { afterEach, describe, expect, it, vi } from 'vitest'
import { configureApi } from '@/api/client'
import { listTrash, restoreContact } from '@/api/contacts'
import { purgeSelected } from '@/api/purge'

function stubFetch(body: unknown) {
  const calls: { url: string; init: RequestInit }[] = []
  vi.stubGlobal('fetch', async (url: string, init: RequestInit) => {
    calls.push({ url, init })
    return new Response(JSON.stringify(body), { status: 200 })
  })
  configureApi({ getToken: () => 'jwt', onUnauthorized: () => {} })
  return calls
}

afterEach(() => vi.unstubAllGlobals())

describe('api da lixeira', () => {
  it('listTrash le /api/contacts/trash', async () => {
    const calls = stubFetch([])
    await listTrash()
    expect(`${calls[0].init.method} ${calls[0].url}`).toBe('GET /api/contacts/trash')
  })

  it('restoreContact faz POST em /api/contacts/{id}/restore', async () => {
    const calls = stubFetch({ id: 'c1' })
    await restoreContact('c1')
    expect(`${calls[0].init.method} ${calls[0].url}`).toBe('POST /api/contacts/c1/restore')
  })

  it('purgeSelected manda os ids de contato, nenhum relatorio e a senha', async () => {
    const calls = stubFetch({ contacts: 2, importReports: 0 })

    const result = await purgeSelected(['a', 'b'], 'Minha_Senha_1')

    expect(`${calls[0].init.method} ${calls[0].url}`).toBe('POST /api/purge/selected')
    expect(JSON.parse(calls[0].init.body as string)).toEqual({ contactIds: ['a', 'b'], reportIds: [], password: 'Minha_Senha_1' })
    expect(result.contacts).toBe(2)
  })
})

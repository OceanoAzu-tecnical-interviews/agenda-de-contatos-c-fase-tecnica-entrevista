/** Telefone para exibir: "+55 (11) 98765-4321". Fora do padrao nao quebra: mostra o numero como veio. */
export function formatPhone(countryCode: string, nationalNumber: string): string {
  if (countryCode === '55' && nationalNumber.length === 11) {
    return `+55 (${nationalNumber.slice(0, 2)}) ${nationalNumber.slice(2, 7)}-${nationalNumber.slice(7)}`
  }
  if (countryCode === '55' && nationalNumber.length === 10) {
    return `+55 (${nationalNumber.slice(0, 2)}) ${nationalNumber.slice(2, 6)}-${nationalNumber.slice(6)}`
  }
  if (countryCode === '55') return `+55 ${nationalNumber}`

  const blocks = nationalNumber.match(/.{1,3}/g) ?? []
  return `+${countryCode} ${blocks.join(' ')}`.trim()
}

#!/bin/sh
# Teste de fumaca da API ja em execucao. Roda dentro do Docker Compose (perfil "smoke"),
# entao so precisa do Docker. Sai com codigo diferente de zero se qualquer verificacao falhar.
set -u

API="${API_URL:-http://api:8080}"
FAILS=0

ok()   { echo "  [OK]   $1"; }
fail() { echo "  [FALHA] $1 (esperado: $2, obtido: $3)"; FAILS=$((FAILS + 1)); }

# check "descricao" "esperado" "obtido"
check() { [ "$2" = "$3" ] && ok "$1" || fail "$1" "$2" "$3"; }

# Telefone celular brasileiro unico por execucao (DDD 11 + 9 + 8 digitos), para rodar varias vezes.
SUFFIX=$(date +%s | tail -c 5)
PHONE="119999${SUFFIX}9"
PHONE=$(echo "$PHONE" | cut -c1-11)

echo "Aguardando a API em $API ..."
i=0
until curl -s -o /dev/null "$API/api/countries"; do
  i=$((i + 1))
  [ "$i" -ge 60 ] && { echo "A API nao respondeu a tempo."; exit 1; }
  sleep 2
done
echo "API no ar. Executando verificacoes:"

code() { curl -s -o /dev/null -w "%{http_code}" "$@"; }
JSON="Content-Type: application/json"
BODY() { echo "{\"name\":\"$1\",\"email\":\"$2\",\"countryCode\":\"55\",\"phoneNumber\":\"$3\"}"; }

check "lista de paises (GET /api/countries)" "200" "$(code "$API/api/countries")"

R=$(curl -s -w "\n%{http_code}" -X POST "$API/api/contacts" -H "$JSON" -d "$(BODY Maria maria@email.com "$PHONE")")
check "cria contato (201)" "201" "$(echo "$R" | tail -n1)"
ID=$(echo "$R" | head -n1 | sed -n 's/.*"id":"\([^"]*\)".*/\1/p')

R=$(curl -s -w "\n%{http_code}" -X POST "$API/api/contacts" -H "$JSON" -d "$(BODY Joao joao@email.com "$PHONE")")
check "mesmo telefone e recusado (409)" "409" "$(echo "$R" | tail -n1)"
echo "$R" | head -n1 | grep -q '"field":"phone"' && ok "erro indica o campo phone" || fail "erro indica o campo phone" "field=phone" "ausente"

check "celular sem o 9 e recusado (400)" "400" \
  "$(code -X POST "$API/api/contacts" -H "$JSON" -d "$(BODY Ana ana@email.com "11 88765-4321")")"

check "exclusao logica (204)" "204" "$(code -X DELETE "$API/api/contacts/$ID")"

check "telefone liberado apos exclusao (201)" "201" \
  "$(code -X POST "$API/api/contacts" -H "$JSON" -d "$(BODY Carlos carlos@email.com "$PHONE")")"

check "restaurar com telefone ocupado e recusado (409)" "409" "$(code -X POST "$API/api/contacts/$ID/restore")"

echo
if [ "$FAILS" -eq 0 ]; then echo "SMOKE TEST: TUDO OK"; exit 0; fi
echo "SMOKE TEST: $FAILS verificacao(oes) falharam"; exit 1

#!/bin/sh
# Teste de fumaca da API ja em execucao. Roda dentro do Docker Compose (perfil "smoke"),
# entao so precisa do Docker. Sai com codigo diferente de zero se qualquer verificacao falhar.
set -u

API="${API_URL:-http://api:8080}"
WEB="${WEB_URL:-http://web}"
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

# Importacao CSV: uma linha boa, uma com e-mail invalido e a repeticao do arquivo inteiro.
S2=$(date +%s | tail -c 5)
CSV="nome,email,ddi,telefone
Marta,marta@email.com,55,1198${S2}111
Paulo,paulo-sem-arroba,55,1197${S2}222"
import() { printf '%s' "$CSV" > /tmp/smoke.csv; curl -s -w "\n%{http_code}" -F "file=@/tmp/smoke.csv" "$API/api/contacts/import"; }

R=$(import)
check "importa CSV (200)" "200" "$(echo "$R" | tail -n1)"
echo "$R" | head -n1 | grep -q '"imported":1' && ok "1 linha importada" || fail "1 linha importada" "imported=1" "$(echo "$R" | head -n1)"
echo "$R" | head -n1 | grep -q '"invalid":1' && ok "1 linha invalida reportada" || fail "1 linha invalida reportada" "invalid=1" "ausente"
REPORT=$(echo "$R" | head -n1 | sed -n 's/.*"reportId":"\([^"]*\)".*/\1/p')
check "relatorio consultavel (200)" "200" "$(code "$API/api/imports/$REPORT")"

R=$(import)
echo "$R" | head -n1 | grep -q '"ignored":1' && ok "reimportar ignora o que ja existe" || fail "reimportar ignora o que ja existe" "ignored=1" "$(echo "$R" | head -n1)"
check "descarta o relatorio (204)" "204" "$(code -X DELETE "$API/api/imports/$REPORT")"

# Autenticacao: login, token e rota protegida.
LOGIN_BODY() { echo "{\"login\":\"${AUTH_ADMIN_LOGIN:-admin}\",\"password\":\"$1\"}"; }
check "login com senha errada e recusado (401)" "401" \
  "$(code -X POST "$API/api/auth/login" -H "$JSON" -d "$(LOGIN_BODY senha-errada-123)")"

R=$(curl -s -w "\n%{http_code}" -X POST "$API/api/auth/login" -H "$JSON" -d "$(LOGIN_BODY "${AUTH_ADMIN_PASSWORD:-Dev_Only_Admin_Passw0rd!}")")
check "login do admin (200)" "200" "$(echo "$R" | tail -n1)"
TOKEN=$(echo "$R" | head -n1 | sed -n 's/.*"token":"\([^"]*\)".*/\1/p')

check "rota protegida sem token (401)" "401" "$(code "$API/api/auth/me")"
check "rota protegida com token (200)" "200" "$(code -H "Authorization: Bearer $TOKEN" "$API/api/auth/me")"
check "token adulterado e recusado (401)" "401" "$(code -H "Authorization: Bearer ${TOKEN}x" "$API/api/auth/me")"

AUTHH="Authorization: Bearer $TOKEN"
check "editar sem token (401)" "401" "$(code -X PUT "$API/api/contacts/$ID" -H "$JSON" -d "$(BODY Maria maria@email.com "$PHONE")")"
check "lixeira sem token (401)" "401" "$(code "$API/api/contacts/trash")"
check "relatorios sem token (401)" "401" "$(code "$API/api/imports")"
# Contato novo e ativo: o $ID dos passos anteriores ja foi excluido (editar excluido da 422).
EDIT_PHONE="119$(date +%s | tail -c 9)"
R=$(curl -s -w "\n%{http_code}" -X POST "$API/api/contacts" -H "$JSON" -d "$(BODY Ana ana@email.com "$EDIT_PHONE")")
EDIT_ID=$(echo "$R" | head -n1 | sed -n 's/.*"id":"\([^"]*\)".*/\1/p')
check "editar com token (200)" "200" "$(code -X PUT "$API/api/contacts/$EDIT_ID" -H "$AUTHH" -H "$JSON" -d "$(BODY "Ana Souza" ana@email.com "$EDIT_PHONE")")"
check "lixeira com token (200)" "200" "$(code -H "$AUTHH" "$API/api/contacts/trash")"
check "relatorios com token (200)" "200" "$(code -H "$AUTHH" "$API/api/imports")"

# Expurgo antecipado: exclui o contato de edicao, tenta apagar com senha errada (nada some) e depois com a certa.
code -X DELETE "$API/api/contacts/$EDIT_ID" >/dev/null
PURGE_OK="{\"contactIds\":[\"$EDIT_ID\"],\"reportIds\":[],\"password\":\"${AUTH_ADMIN_PASSWORD:-Dev_Only_Admin_Passw0rd!}\"}"
PURGE_BAD="{\"contactIds\":[\"$EDIT_ID\"],\"reportIds\":[],\"password\":\"senha-errada-123\"}"
check "expurgo selecionado sem token (401)" "401" "$(code -X POST "$API/api/purge/selected" -H "$JSON" -d "$PURGE_OK")"
check "expurgo com senha errada (401)" "401" "$(code -X POST "$API/api/purge/selected" -H "$AUTHH" -H "$JSON" -d "$PURGE_BAD")"
check "contato continua na lixeira apos senha errada" "1" "$(curl -s -H "$AUTHH" "$API/api/contacts/trash" | grep -c "$EDIT_ID")"
check "expurgo com a senha certa (200)" "200" "$(code -X POST "$API/api/purge/selected" -H "$AUTHH" -H "$JSON" -d "$PURGE_OK")"
check "contato sumiu de vez (restaurar da 404)" "404" "$(code -X POST "$API/api/contacts/$EDIT_ID/restore")"

# Cadastro aberto e papeis: conta nova nasce pendente; o cliente de demonstracao entra mas nao apaga antes do prazo.
REG_LOGIN="novo$(date +%s)"
REG_BODY="{\"name\":\"Novo Usuario\",\"email\":\"$REG_LOGIN@email.com\",\"login\":\"$REG_LOGIN\",\"password\":\"Senha_Forte_123\"}"
check "cadastro aberto cria conta (201)" "201" "$(code -X POST "$API/api/auth/register" -H "$JSON" -d "$REG_BODY")"
check "mesmo login e e-mail de novo (409)" "409" "$(code -X POST "$API/api/auth/register" -H "$JSON" -d "$REG_BODY")"
check "conta pendente nao entra (403)" "403" "$(code -X POST "$API/api/auth/login" -H "$JSON" -d "{\"login\":\"$REG_LOGIN\",\"password\":\"Senha_Forte_123\"}")"

CLIENT_LOGIN="${AUTH_CLIENT_LOGIN:-cliente}"
CLIENT_PASS="${AUTH_CLIENT_PASSWORD:-Dev_Only_Client_Passw0rd!}"
R=$(curl -s -w "\n%{http_code}" -X POST "$API/api/auth/login" -H "$JSON" -d "{\"login\":\"$CLIENT_LOGIN\",\"password\":\"$CLIENT_PASS\"}")
check "login do cliente (200)" "200" "$(echo "$R" | tail -n1)"
CTOKEN=$(echo "$R" | head -n1 | sed -n 's/.*"token":"\([^"]*\)".*/\1/p')
CAUTH="Authorization: Bearer $CTOKEN"
check "cliente acessa a lixeira (200)" "200" "$(code -H "$CAUTH" "$API/api/contacts/trash")"
check "cliente NAO faz exclusao antecipada (403)" "403" "$(code -X POST "$API/api/purge/selected" -H "$CAUTH" -H "$JSON" -d "{\"contactIds\":[\"$ID\"],\"reportIds\":[],\"password\":\"$CLIENT_PASS\"}")"

# Frontend (nginx): serve a SPA, devolve index.html em rota do front e repassa /api para a API.
check "frontend no ar (200)" "200" "$(code "$WEB/")"
check "rota do front cai no index.html (200)" "200" "$(code "$WEB/login")"
check "proxy /api funciona pelo frontend (200)" "200" "$(code "$WEB/api/countries")"
check "proxy preserva o 401 sem token" "401" "$(code "$WEB/api/contacts/trash")"

echo
if [ "$FAILS" -eq 0 ]; then echo "SMOKE TEST: TUDO OK"; exit 0; fi
echo "SMOKE TEST: $FAILS verificacao(oes) falharam"; exit 1

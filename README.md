# Agenda de Contatos

Agenda de contatos feita como desafio técnico: backend em **C# com .NET 8** e **SQL Server**, frontend em **Vue 3 com PrimeVue**, tudo subindo com um comando no **Docker Compose**.

Neste README conto o que construí, como rodar e, principalmente, **por que** tomei cada decisão. Se você só tem alguns minutos, comece pela seção [Para avaliar em 5 minutos](#para-avaliar-em-5-minutos).

## Sumário

- [Para avaliar em 5 minutos](#para-avaliar-em-5-minutos)
- [O enunciado](#o-enunciado)
- [Como pensei a solução](#como-pensei-a-solução)
- [O que tem no frontend](#o-que-tem-no-frontend)
- [Arquitetura e organização do código](#arquitetura-e-organização-do-código)
- [API](#api)
- [Como executar](#como-executar)
- [Como validei](#como-validei)
- [Tecnologias e bibliotecas](#tecnologias-e-bibliotecas)
- [Como trabalhei](#como-trabalhei)
- [Rastreabilidade do enunciado](#rastreabilidade-do-enunciado)
- [Suposições e interpretações](#suposições-e-interpretações)
- [O que ficou de fora, de propósito](#o-que-ficou-de-fora-de-propósito)
- [Uso de IA](#uso-de-ia)

## Para avaliar em 5 minutos

Só precisa do **Docker** com Compose. Não é preciso instalar .NET, Node nem SQL Server.

```bash
docker compose up --build
```

Na primeira vez leva alguns minutos (o SQL Server demora para subir, ainda mais em Mac com chip Apple, onde a imagem roda emulada). O banco, as migrations, os 245 países e os dois usuários são criados sozinhos.

| O quê | Onde |
| --- | --- |
| Aplicação | <http://localhost:5173> |
| Swagger da API | <http://localhost:8080/swagger> |

Há dois usuários, um para cada papel:

| Papel | Login | Senha |
| --- | --- | --- |
| Administrador | `admin` | `Dev_Only_Admin_Passw0rd!` |
| Cliente | `cliente` | `Dev_Only_Client_Passw0rd!` |

As senhas são **só de demonstração** e podem ser trocadas pelo `.env` (veja [Configuração](#configuração)).

**Um roteiro curto para ver as regras funcionando:**

1. Entre como `admin`. O cabeçalho mostra o nome e o papel.
2. Em **Contatos**, cadastre alguém com um celular brasileiro, por exemplo `(11) 91111-2222`. Tente cadastrar outra pessoa com o **mesmo número** escrito de outro jeito (`11911112222`): o sistema recusa, porque os dois viram o mesmo telefone normalizado.
3. Em **Importação**, envie o arquivo [`docs/exemplo-importacao.csv`](docs/exemplo-importacao.csv). Ele tem 8 linhas de propósito misturadas: 3 entram, 1 é ignorada (contato idêntico), 1 entra em conflito (telefone já usado) e 3 são inválidas (e-mail sem `@`, DDD que não existe e número com o `+55` repetido). Clique em **Corrigir** numa linha, ajuste e salve: ela vira contato.
4. Volte a **Contatos** e exclua alguém. Em **Lixeira** ele aparece com o prazo de 30 dias. **Restaure** e ele volta para a lista.
5. Exclua de novo e, ainda como admin, marque o contato na lixeira e use **Excluir definitivamente**. O sistema pede a senha outra vez. Teste uma senha errada: aparece o aviso e você continua logado.
6. Saia e entre como `cliente`. Ele usa contatos, importação e lixeira, mas **não vê** a exclusão definitiva. Se tentar pela API, recebe 403.

Para conferir tudo de forma automática, há um teste de fumaça que sobe o sistema do zero e verifica 35 comportamentos:

```bash
docker compose --profile smoke up --build --abort-on-container-exit --exit-code-from smoke
```

Ele termina com `SMOKE TEST: TUDO OK` e código `0` quando tudo passa. É o mesmo comando que roda no CI.

## O enunciado

Desenvolver uma agenda de contatos usando **C# com .NET 8** no backend e **Vue 3 com PrimeVue** no frontend.

A aplicação deverá permitir o cadastro e a administração de contatos, contendo nome, e-mail e telefone, e atender aos seguintes requisitos:

- Normalizar os telefones antes de persistir os dados;
- Garantir que não existam dois contatos ativos com o mesmo telefone normalizado;
- Importar contatos por arquivo CSV de forma resiliente, informando linhas inválidas sem interromper todo o lote;
- Realizar exclusão lógica (*soft delete*);
- Permitir a restauração de um contato excluído durante uma janela de até 30 dias;
- Remover definitivamente, por expurgo, os contatos cuja janela de restauração tenha expirado, considerando os princípios aplicáveis da LGPD.

## Como pensei a solução

Lendo o enunciado, percebi que o coração do problema não é a tela nem o CRUD: são **as regras sobre o telefone e sobre o ciclo de vida do contato** (ativo, excluído, restaurado, apagado de vez). Por isso separei bem o que é regra do que é infraestrutura, e foquei em deixar cada regra fácil de testar e de explicar.

### Telefone: normalizar na entrada e ter uma identidade clara

O telefone virou um *value object* (`Phone`). Ele só existe válido: a limpeza da máscara e a validação acontecem na criação, então nenhum telefone "sujo" chega ao banco. `(11) 98765-4321`, `11 98765-4321` e `11987654321` viram a mesma coisa.

A identidade do telefone é **DDI + número nacional, só dígitos** (o formato E.164 sem o `+`). Escolhi assim porque o mesmo número nacional pode existir em países diferentes. Se eu guardasse só o número, um contato de Portugal poderia "bloquear" um do Brasil.

Para o Brasil apliquei as regras que todo mundo conhece: DDD tem que existir, celular tem 9 dígitos começando com 9, fixo tem 8. Para os outros países mantive o simples: só dígitos, entre 8 e 15 no total (o limite do E.164). Regra por país seria muito escopo para pouco ganho aqui.

### Telefone único: conferir antes e garantir no banco

Fiz a unicidade em **duas camadas**, cada uma com um papel:

- O serviço confere antes de gravar e devolve uma mensagem amigável ("Telefone já cadastrado") no campo certo do formulário.
- O banco tem um **índice único filtrado** (`WHERE DeletedAt IS NULL`). É ele que segura a corrida: se duas requisições chegarem juntas, as duas passam na conferência, mas só uma consegue gravar. Testei isso com cinco criações simultâneas contra um SQL Server real.

Como o índice só vale para contatos ativos, **excluir um contato libera o número** para outro, que é o comportamento esperado.

### Exclusão lógica e a janela de 30 dias

Excluir só preenche `DeletedAt`. O contato sai da lista, vai para a lixeira e pode ser restaurado em até 30 dias.

Um cuidado que tomei: **o domínio nunca lê o relógio**. Ele recebe "agora" por parâmetro. Parece detalhe, mas é o que me deixou testar a fronteira com precisão. Defini a janela como inclusiva: com exatamente 30 dias ainda dá para restaurar, e o expurgo só vale depois disso.

Se, enquanto o contato estava na lixeira, outro contato ativo passou a usar o mesmo telefone, a restauração é recusada com 409 e uma explicação. Restaurar ali quebraria a regra de unicidade.

### Importação de CSV que não quebra por causa de uma linha ruim

Cada linha é validada sozinha, pelas **mesmas regras do cadastro**. Uma linha ruim nunca derruba as outras. No fim, cada linha cai em um destes estados:

| Estado | Quando |
| --- | --- |
| Importada | Linha válida e telefone livre |
| Ignorada | Já existe um contato idêntico. Reimportar o mesmo arquivo não vira erro |
| Em conflito | O telefone já está em uso por outro contato |
| Inválida | Alguma regra foi violada (e-mail, DDD, tamanho do número etc.) |

O retorno mostra **só as linhas com problema**, com o número da linha, o campo e o motivo. Escrevi o parser de CSV na mão (aceita `,` ou `;`, aspas, BOM do Excel e qualquer ordem de colunas) porque as regras são poucas e assim consigo explicar cada linha dele.

Quando sobra algo para corrigir, guardo um **relatório de importação**. Na tela, a pessoa corrige a linha inteira e ela vira contato, passando de novo por todas as regras. Contato e correção são gravados na mesma transação.

Aqui entrou uma preocupação de LGPD: esse relatório guarda dados de pessoas que **não** viraram contato. Por isso ele também vale só 30 dias, cada linha corrigida perde os dados pessoais na hora e o relatório inteiro pode ser descartado a qualquer momento.

### Expurgo e LGPD

Sem apagar de verdade, "excluir" seria só esconder o dado pessoal para sempre, e a LGPD pede eliminar o dado quando a finalidade acaba. Então criei um job em segundo plano que:

- apaga fisicamente os contatos excluídos há **mais de** 30 dias e os relatórios de importação vencidos;
- roda **todo dia às 00:00 no horário de Brasília** e também **ao subir a aplicação**, para cobrir o caso de o sistema estar fora do ar no horário;
- é idempotente, ou seja, rodar duas vezes não causa problema;
- registra no log **só contagens**, nunca nome, e-mail ou telefone.

O expurgo nunca concorre com a restauração: ele só age onde restaurar já é impossível.

### Exclusão antecipada

Também dá para apagar de vez **antes** dos 30 dias, por exemplo quando a própria pessoa pede a remoção dos dados. Como é irreversível, cerquei bem:

- só o **administrador** pode;
- é preciso digitar a **senha de novo**, porque um token roubado sozinho não deve bastar para apagar dados;
- só aceita contatos que já estão na lixeira;
- é tudo-ou-nada, com no máximo 100 itens por vez.

### Autenticação e os dois papéis

O enunciado não pede login. Mesmo assim, deixar edição e exclusão definitiva abertas para qualquer um me pareceu um risco grande demais. Fiz o mínimo coerente:

- Usuários ficam na tabela `Users` (nome, e-mail, login e papel). A senha é guardada só como hash **PBKDF2-HMAC-SHA256** com 600 mil iterações e sal aleatório.
- O login devolve um **JWT de 1 hora** que leva o papel do usuário.
- Login inexistente e senha errada dão **a mesma resposta e gastam o mesmo tempo**, para não revelar quais logins existem.
- Existem **dois papéis fixos**, criados na subida do sistema:

| Papel | O que pode |
| --- | --- |
| **Admin** | Tudo, inclusive a exclusão antecipada |
| **Cliente** | Contatos, importação e lixeira (inclusive restaurar), mas **não** a exclusão antecipada |

**Não existe cadastro aberto.** Os dois papéis servem para mostrar permissões diferentes. Uma tela pública de "criar conta" traria outros problemas (revelar logins existentes, criação em massa) que não fazem parte do desafio.

No backend, protegi o que foge da regra normal: editar contato, ver a lixeira, listar relatórios e a exclusão antecipada (esta só para Admin). As operações que o enunciado descreve (cadastrar, listar, importar, excluir e restaurar) continuam abertas na API. No frontend, **o app inteiro exige login**.

## O que tem no frontend

| Tela | O que faz |
| --- | --- |
| **Login** | Entra com login e senha. A sessão cai sozinha quando o token vence |
| **Contatos** | Lista com busca (ignora acento, maiúsculas e a máscara do telefone), ordenação e paginação. Cadastro e edição no mesmo diálogo, exclusão com confirmação |
| **Importação** | Envio do CSV, resumo, tabela só com as linhas com problema e **Corrigir** linha a linha, com as dicas de cada campo vindas do backend |
| **Lixeira** | Contatos excluídos com o prazo para restaurar, botão **Restaurar** e, para o Admin, **Excluir definitivamente** com senha |

Algumas escolhas que valem comentar:

- **O frontend nunca é a autoridade.** O formulário valida com **Zod** para dar resposta imediata, espelhando as regras do backend. A API valida tudo de novo, e quando ela recusa (por exemplo, telefone já cadastrado), o erro aparece no campo certo.
- **O telefone é escolhido como uma pessoa faz:** o país vem de uma lista pesquisável (alimentada pela API) e o número é digitado com DDD. Mostro sempre no formato `+55 (11) 98765-4321`.
- **O papel só esconde o que a API já nega.** O Cliente não vê o botão de exclusão definitiva, mas a proteção de verdade está no backend (403).
- **Senha errada na exclusão antecipada não derruba a sessão.** Ela volta como 401, e o cliente HTTP distingue "senha errada" de "token vencido" para não deslogar a pessoa por engano.
- **Mesma origem, sem CORS.** O nginx do container serve o frontend e repassa `/api` para a API, além de enviar cabeçalhos de segurança (CSP restritiva).

## Arquitetura e organização do código

O backend tem quatro camadas, e a dependência sempre aponta para dentro:

```text
Api  ─────────►  Application  ─────────►  Domain
 │                    ▲
 └──► Infrastructure ─┘
```

| Camada | Responsabilidade | Exemplos |
| --- | --- | --- |
| `Domain` | Regras de negócio puras, sem banco, HTTP ou framework | `Contact`, `Phone`, `User`, `ImportReport`, normalização de nome e e-mail |
| `Application` | Casos de uso e contratos | `ContactService`, importação e parser CSV, expurgo, login |
| `Infrastructure` | Persistência | EF Core, SQL Server, índice único filtrado, migrations, países, hash de senha |
| `Api` | Entrada HTTP | Minimal APIs, JWT, papéis, tradução de erros para `ProblemDetails` |

Escolhi assim porque me deixa testar a regra do telefone ou da janela de 30 dias sem subir banco nem servidor. Não usei CQRS nem mediador: com poucos casos de uso, seriam camadas a mais sem ganho.

**Pastas:**

```text
src/
  backend/    API em .NET (Domain, Application, Infrastructure, Api e a .sln)
  frontend/   SPA em Vue 3 + TypeScript, com seus testes e package.json
tests/
  backend/    testes xUnit de cada camada
docs/         CSV de exemplo para a importação
docker-compose.yml, scripts/, .github/, global.json
```

São duas aplicações com ferramentas diferentes (.NET e Node), então cada uma tem a sua pasta e roda sozinha. O que une as duas (Compose, CI, teste de fumaça, versão do SDK) fica na raiz.

## API

Todas as rotas aparecem no Swagger (<http://localhost:8080/swagger>). As marcadas com 🔒 exigem token, que vai no cabeçalho `Authorization: Bearer <token>` (no Swagger, use o botão *Authorize*).

| Rota | O que faz | Respostas |
| --- | --- | --- |
| `POST /api/auth/login` | Troca login e senha por um token JWT de 1 hora | 200, 401 |
| `GET /api/auth/me` | Quem sou eu: login, nome e papel. 🔒 | 200, 401 |
| `GET /api/countries` | Países e DDIs válidos (alimenta o seletor do frontend) | 200 |
| `GET /api/contacts` | Lista os contatos ativos | 200 |
| `POST /api/contacts` | Cria contato | 201, 400, 409 |
| `PUT /api/contacts/{id}` | Edita um contato ativo, com as mesmas regras do cadastro. 🔒 | 200, 400, 401, 404, 409, 422 |
| `DELETE /api/contacts/{id}` | Exclusão lógica | 204, 404 |
| `GET /api/contacts/trash` | Lixeira, o mais recente primeiro. 🔒 | 200, 401 |
| `POST /api/contacts/{id}/restore` | Restaura (aceita um telefone novo no corpo, opcional) | 200, 404, 409, 422 |
| `POST /api/contacts/import` | Importa CSV (multipart, campo `file`, até 2 MB e 5.000 linhas) | 200, 400, 413 |
| `GET /api/imports` | Relatórios ainda válidos, só com contagens. 🔒 | 200, 401 |
| `GET /api/imports/{id}` | Relatório com as linhas a corrigir e as dicas de cada campo | 200, 404 |
| `PUT /api/imports/{id}/issues/{issueId}` | Corrige a linha inteira e a transforma em contato | 200, 400, 404, 409, 422 |
| `DELETE /api/imports/{id}` | Descarta o relatório | 204, 404 |
| `POST /api/purge/selected` | Exclusão antecipada de contatos da lixeira e relatórios. Corpo `{ contactIds, reportIds, password }`. 🔒 só **Admin** | 200, 400, 401, 403, 422 |

Os erros seguem o padrão **ProblemDetails** (RFC 7807). Acrescentei o campo `field`, que diz ao formulário onde mostrar a mensagem:

```json
{ "status": 409, "title": "Telefone já cadastrado", "detail": "Número de telefone já cadastrado. Corrija e tente novamente.", "field": "phone" }
```

| Situação | HTTP |
| --- | --- |
| Nome, e-mail ou telefone inválido, ou DDI inexistente | 400 + `field` |
| Telefone já cadastrado (criação, edição ou restauração) | 409 + `field: phone` |
| Contato ou relatório não encontrado | 404 |
| Restaurar fora da janela de 30 dias, ou corrigir linha já resolvida | 422 |
| CSV sem as colunas obrigatórias, vazio ou com aspas abertas | 400 (+ `line`) |
| Arquivo acima de 2 MB | 413 |
| Sem token, token vencido ou senha errada | 401 |
| Cliente tentando a exclusão antecipada | 403 |

## Como executar

### Com Docker (o caminho recomendado)

```bash
docker compose up --build      # sobe banco, API e frontend
docker compose down            # para tudo, mantendo os dados
docker compose down -v         # para tudo e apaga o banco
```

### Configuração

Sem nenhum arquivo extra, os padrões de demonstração do Compose já funcionam. Para mudar algo, copie o exemplo e ajuste:

```bash
cp .env-local-examples .env
```

O `.env` não vai para o Git; o exemplo, só com valores de demonstração, vai.

| Variável | Para quê |
| --- | --- |
| `AUTH_ADMIN_LOGIN`, `AUTH_ADMIN_PASSWORD`, `AUTH_ADMIN_EMAIL` | Administrador criado na subida |
| `AUTH_CLIENT_LOGIN`, `AUTH_CLIENT_PASSWORD`, `AUTH_CLIENT_EMAIL` | Cliente de demonstração criado na subida |
| `AUTH_JWT_KEY` | Chave que assina os tokens (mínimo 32 caracteres; sem ela a API não sobe) |
| `MSSQL_SA_PASSWORD` | Senha do SQL Server (sem `;`) |
| `WEB_PORT`, `API_PORT` | Portas do frontend (padrão 5173) e da API (padrão 8080) |

Dois cuidados:

- As senhas dos usuários precisam ter **de 8 a 128 caracteres**. Com menos, a API não sobe e avisa o motivo no log.
- Os usuários só são criados se o login ainda não existir. Trocar a senha no `.env` depois **não** muda a senha de quem já existe. Para recomeçar do zero, use `docker compose down -v`.

O banco não é exposto no host, e a API roda num container sem privilégios de root.

### Frontend em modo de desenvolvimento

Com a API no ar em `localhost:8080`:

```bash
cd src/frontend
npm ci
npm run dev         # http://localhost:5173, repassando /api para a API
npm test            # Vitest
npm run typecheck
npm run build
```

### API sem Compose

Precisa do .NET SDK 8 (a versão está fixada no `global.json`) e de um SQL Server. O jeito mais simples é subir só o banco com Docker:

```bash
docker run -d --name agenda-sql -e ACCEPT_EULA=Y -e 'MSSQL_SA_PASSWORD=Dev_Only_Passw0rd!' \
  -p 1433:1433 mcr.microsoft.com/mssql/server:2022-CU14-ubuntu-22.04

dotnet run --project src/backend/AgendaContatos.Api
```

Em `Development` a API aplica as migrations sozinha. O Swagger fica na porta definida em `launchSettings.json`.

## Como validei

```bash
dotnet test src/backend/AgendaContatos.sln     # backend (precisa do Docker)
cd src/frontend && npm test                    # frontend
```

São **515 testes automatizados**:

| Projeto | Testes | O que prova |
| --- | --- | --- |
| `Domain.Tests` | 130 | Normalização de telefone, nome e e-mail; DDD e 9º dígito; ciclo de vida do contato e a fronteira dos 30 dias; usuário; relatório de importação |
| `Application.Tests` | 130 | Unicidade, restauração com conflito, parser CSV, importação com o estado de cada linha, correção de relatório, expurgo, exclusão antecipada e login (com repositórios falsos e relógio controlado) |
| `Infrastructure.Tests` | 43 | Índice único filtrado e corrida de criações simultâneas, importações paralelas do mesmo arquivo e migrations, tudo contra um **SQL Server real** |
| `Api.Tests` | 57 | A API inteira de ponta a ponta: códigos HTTP, `field` no erro, token, papéis e o 403 do Cliente |
| Frontend (Vitest) | 155 | Cliente HTTP, sessão, rotas, validação com Zod, formatação de telefone, busca e as telas de login, contatos, importação e lixeira |

**Por que um SQL Server real nos testes.** O índice único filtrado é a garantia final da regra mais importante do desafio, e ele se comporta diferente em SQLite ou em banco em memória. Então os testes de integração sobem um SQL Server de verdade em container (Testcontainers). Fica mais lento, mas é o que prova a regra.

Além dos testes:

- **Teste de fumaça no Compose** (`scripts/smoke.sh`): sobe tudo do zero e confere 35 comportamentos pelo caminho de quem só tem Docker, incluindo o frontend e o proxy.
- **CI no GitHub Actions** em todo pull request, com três jobs: `frontend` (tipos, testes e build), `build-test` (formatação, build e todos os testes do backend) e `compose-smoke`.
- **Navegador:** cada tela foi conferida com o sistema real rodando no Docker antes do merge.

## Tecnologias e bibliotecas

- **Backend:** C# e .NET 8, Minimal APIs, EF Core 8, SQL Server 2022
- **Frontend:** Vue 3, TypeScript, Vite, PrimeVue, Pinia, vue-router e Zod, servidos por nginx
- **Testes:** xUnit, Testcontainers, Vitest e Vue Test Utils
- **Execução:** Docker e Docker Compose; CI no GitHub Actions

| Biblioteca | Por que entrou |
| --- | --- |
| EF Core + `dotnet-ef` | Mapeamento, migrations e o índice filtrado. A versão do CLI está fixada no repositório |
| Swashbuckle | Swagger para explorar a API |
| `Microsoft.AspNetCore.Mvc.Testing` | Sobe a API inteira nos testes de ponta a ponta |
| Testcontainers.MsSql | SQL Server real nos testes, sem script manual |
| Zod | Validação dos formulários, espelhando as regras do backend |
| Pinia e vue-router | Sessão num lugar só e rotas protegidas por login |

**O que deixei sem biblioteca, de propósito:** telefone, CSV, mediador/CQRS e validação de DTO no backend. São regras pequenas, e prefiro código que eu consiga explicar linha a linha a uma dependência que faz mais do que preciso. As invariantes ficam no domínio, e não espalhadas em validadores.

## Como trabalhei

Fui por **etapas pequenas, uma por pull request**, sempre a partir da `main` atualizada. Em cada etapa:

1. Defini o desenho e as decisões antes de escrever código.
2. Escrevi **os testes primeiro**. O commit `test:` falha de propósito, e o commit `feat:` vem em seguida para fazê-lo passar. Mergeando com *merge commit*, esse histórico fica visível.
3. Rodei testes, formatação, teste de fumaça e, quando havia tela, conferi no navegador.
4. Abri o pull request explicando o que mudou e por quê.

Fiz assim para ter um histórico que se lê passo a passo e para conseguir defender cada decisão. Os pull requests do repositório contam essa evolução.

**Uma regra que aprendi no caminho.** O repositório está numa organização no plano gratuito do GitHub, onde as regras de proteção de branch não são aplicadas. Os PRs #22 e #23 passaram no CI separados, mas juntos quebraram a `main` por uma colisão de nomes (corrigida no #24). Desde então sigo, por disciplina, o que a regra faria sozinha:

1. Atualizar a branch com a `main` (*Update branch*) antes do merge.
2. Esperar `frontend`, `build-test` e `compose-smoke` ficarem verdes.
3. Mergear com *merge commit*, **um PR por vez**.
4. Conferir que a `main` continuou verde. Se não, a correção vem antes de qualquer coisa nova.

## Rastreabilidade do enunciado

| Requisito | Onde é atendido | Status |
| --- | --- | --- |
| Contato com nome, e-mail e telefone | `Contact` (Domain), tela de Contatos | Feito |
| Normalizar o telefone antes de persistir | `Phone` (Domain) e Zod no formulário | Feito |
| Sem dois contatos ativos com o mesmo telefone | Conferência no `ContactService` e índice único filtrado no SQL Server | Feito |
| Importar CSV de forma resiliente, informando linhas inválidas | Parser próprio, estado por linha, relatório com correção e tela de Importação | Feito |
| Exclusão lógica | `Contact.Delete` (`DeletedAt`) e `DELETE /api/contacts/{id}` | Feito |
| Restaurar em até 30 dias | `Contact.Restore`, `POST /api/contacts/{id}/restore` e tela de Lixeira | Feito |
| Expurgo após a janela, considerando a LGPD | `PurgeService` e job diário; relatórios também expiram; exclusão antecipada com senha | Feito |
| Backend em C# .NET 8 | Domain, Application, Infrastructure e Api | Feito |
| Frontend em Vue 3 com PrimeVue | Login, Contatos, Importação e Lixeira | Feito |
| Rodar com um comando | Docker Compose com banco, API, frontend e teste de fumaça | Feito |

## Suposições e interpretações

O enunciado deixa alguns pontos em aberto. Prefiro deixar minhas escolhas explícitas, para que possam ser discutidas:

| Ponto em aberto | O que escolhi | Por quê |
| --- | --- | --- |
| Identidade do telefone | DDI + número nacional, só dígitos | O mesmo número nacional existe em países diferentes |
| Como informar o telefone | País numa lista pesquisável e número com DDD | Não assumir o país em silêncio |
| Lista de DDIs | Tabela de 245 países no banco, exposta pela API | Uma única fonte de verdade para frontend e backend |
| Número com o DDI repetido (`+55 11...` com o país Brasil) | Recusado, não corrigido | Adivinhar a intenção esconde erro de digitação |
| E-mail | Sem espaços nas pontas, minúsculo e validado por um subconjunto seguro da RFC 5322 | `Maria@X.com` e `maria@x.com` são a mesma pessoa na prática |
| Nome | Espaços repetidos viram um só, **mantendo as letras como foram digitadas**; até 200 caracteres | Passar para minúsculas estragaria nomes como `McDonald` |
| Janela de 30 dias | Inclusiva no 30º dia; expurgo só depois | Fronteira definida e testada |
| Restaurar com telefone em uso | Recusado com 409 | Mantém a regra de unicidade entre ativos |
| Banco | Só SQL Server | O índice filtrado resolve a unicidade; um banco só mantém o projeto simples |
| Relatório de importação | Guardado só se houver erro, por 30 dias, apagando dados de cada linha corrigida | Minimização de dados pessoais (LGPD) |
| Login e papéis | Não pedidos, mas adicionados de forma mínima, com dois usuários fixos e sem cadastro aberto | Edição e exclusão definitiva abertas a qualquer um seriam um risco |

## O que ficou de fora, de propósito

Prefiro declarar estas lacunas a escondê-las. Todas foram escolhas de escopo, não esquecimentos:

- **Autenticação básica:** sem limite de tentativas de login, sem bloqueio de conta e sem troca de senha. O papel vale até o token vencer: rebaixar alguém não derruba um token já emitido. Em produção eu usaria um provedor de identidade.
- **Token no `sessionStorage`:** some ao fechar a aba, mas um ataque de XSS poderia lê-lo. Um cookie `HttpOnly` com sessão no servidor seria mais robusto. O nginx envia uma CSP restritiva para reduzir esse risco.
- **Backups:** o expurgo apaga do banco da aplicação, mas não dos backups do SQL Server. A retenção dos backups precisa seguir a mesma política, e isso fica fora do código.
- **Volume:** o expurgo faz um `DELETE` por tabela. Para milhões de linhas valeria apagar em lotes.
- **Restaurar trocando o telefone:** a API aceita, mas a tela ainda não oferece. Hoje a tela explica o conflito.
- **Consulta de telefone:** a verificação de telefone em uso compara DDI e número concatenados e não aproveita o índice. Na escala do desafio não pesa; o ideal é comparar as duas colunas.
- **Ruído de log:** no .NET 8, erros de negócio tratados (como um 409) aparecem no log como "unhandled exception", embora a resposta HTTP esteja correta.
- **E-mails com acento** (como `ação@x.com`) são recusados, porque a regra é um subconjunto seguro da RFC 5322.

## Uso de IA

Usei um assistente de IA (Claude Code) como copiloto durante o projeto. Ele ajudou a escrever código, testes, o CI e textos, sempre a partir de decisões que eu tomei antes: identidade do telefone, unicidade em duas camadas, janela inclusiva, banco único, papéis sem cadastro aberto, o que proteger e o que deixar de fora. Revisei cada etapa antes do commit e consigo explicar qualquer parte do código.

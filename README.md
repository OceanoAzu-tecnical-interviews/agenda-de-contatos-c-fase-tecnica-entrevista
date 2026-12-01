# Agenda de Contatos — Desafio Técnico

Aplicação de agenda de contatos em **C# com .NET 8** (backend) e **Vue 3 com PrimeVue** (frontend), desenvolvida como desafio técnico.

> **Status:** backend de contatos concluído e testado (cadastro, unicidade de telefone, exclusão lógica e restauração). A importação CSV (com relatório de erros) e o expurgo também estão prontos; falta o frontend. O sistema já sobe com um comando via Docker Compose. A seção [Rastreabilidade](#rastreabilidade-do-enunciado) mostra o estado de cada requisito.

## Enunciado do exercício

Desenvolver uma agenda de contatos usando **C# com .NET 8** no backend e **Vue 3 com PrimeVue** no frontend.

A aplicação deverá permitir o cadastro e a administração de contatos, contendo nome, e-mail e telefone, e atender aos seguintes requisitos:

- Normalizar os telefones antes de persistir os dados;
- Garantir que não existam dois contatos ativos com o mesmo telefone normalizado;
- Importar contatos por arquivo CSV de forma resiliente, informando linhas inválidas sem interromper todo o lote;
- Realizar exclusão lógica (*soft delete*);
- Permitir a restauração de um contato excluído durante uma janela de até 30 dias;
- Remover definitivamente, por expurgo, os contatos cuja janela de restauração tenha expirado, considerando os princípios aplicáveis da LGPD.

## Como a solução foi pensada

O núcleo do problema são **regras de negócio sobre o telefone e sobre o ciclo de vida do contato**. Por isso o projeto separa o que é regra do que é infraestrutura:

- **Telefone** é um *value object* imutável. Ele só existe válido: a normalização (remover máscara, validar DDI, DDD e 9º dígito) acontece na criação. Dois telefones com máscaras diferentes mas o mesmo número são iguais.
- **Identidade do telefone = DDI + número nacional** (E.164 sem `+`). O mesmo número nacional pode existir em países diferentes, então o DDI faz parte da identidade.
- **Unicidade em duas camadas.** O serviço verifica antes e devolve uma mensagem amigável. O **índice único filtrado** do SQL Server (`WHERE DeletedAt IS NULL`) é a garantia final: sob concorrência, duas requisições podem passar na verificação, e só o banco barra a segunda. Um contato excluído libera o número.
- **Exclusão lógica com janela de 30 dias.** `DeletedAt` nulo significa ativo. O domínio nunca lê o relógio: recebe `now` por parâmetro, o que torna as regras de 30 dias determinísticas e testáveis. A janela é inclusiva no 30º dia; o expurgo só vale depois dela.
- **Restauração com conflito.** Se, enquanto o contato estava excluído, outro contato ativo ocupou o número, a restauração exige informar um telefone novo (HTTP 409 com mensagem para o formulário).
- **O front nunca é a autoridade.** O formulário valida a forma (Zod) para dar resposta imediata; a API valida de novo e devolve o campo que falhou.

## Estrutura do repositório

```text
src/
  backend/    API em .NET: Domain, Application, Infrastructure, Api e a AgendaContatos.sln
  frontend/   SPA Vue 3 + TypeScript (código e testes do Vitest juntos, com o próprio package.json)
tests/
  backend/    testes xUnit de cada camada do backend
docker-compose.yml, scripts/, .github/, global.json   (raiz: o que é do projeto todo)
```

**Por que assim.** O repositório tem duas aplicações com ferramentas diferentes (.NET e Node). Separá-las por pasta deixa claro de quem é cada arquivo, e cada lado roda sozinho: `dotnet test src/backend/AgendaContatos.sln` não enxerga o Node, e `npm` não enxerga o .NET. O que é compartilhado (Compose, CI, smoke test, SDK fixado em `global.json`) fica na raiz porque une as duas partes. Antes, o backend ocupava `src/` e `tests/` na raiz e o frontend estava ao lado; a reorganização (backend na #35, frontend nesta) só moveu arquivos (o Git guarda como renomeação e o histórico continua), sem mudar comportamento.

## Arquitetura

```text
Api  ─────────►  Application  ─────────►  Domain
 │                    ▲
 └──► Infrastructure ─┘
```

| Camada | Responsabilidade | Contém |
|---|---|---|
| `Domain` | Regras de negócio puras, sem dependência de framework | `Contact`, `Phone`, exceções de domínio |
| `Application` | Casos de uso e contratos | `ContactService`, `IContactRepository`, `ICountryRepository`, DTOs |
| `Infrastructure` | Persistência | EF Core, SQL Server, índice único filtrado, migrations, seed de países |
| `Api` | Entrada HTTP | Minimal APIs, tradução de erros para `ProblemDetails` |

A dependência sempre aponta para dentro: o `Domain` não conhece banco, HTTP nem framework, o que permite testar a regra do telefone sem subir nada.

## API

| Rota | O que faz | Respostas |
|---|---|---|
| `GET /api/countries` | Países e DDIs válidos (alimenta o seletor do front) | 200 |
| `GET /api/contacts` | Lista contatos ativos | 200 |
| `POST /api/contacts` | Cria contato | 201, 400, 409 |
| `DELETE /api/contacts/{id}` | Exclusão lógica | 204, 404 |
| `POST /api/contacts/{id}/restore` | Restaura (corpo opcional com telefone novo) | 200, 404, 409, 422 |
| `POST /api/contacts/import` | Importa CSV (multipart, campo `file`, até 2 MB e 5.000 linhas) | 200, 400, 413 |
| `GET /api/imports/{id}` | Relatório de erros da importação, com dicas por campo | 200, 404 |
| `PUT /api/imports/{id}/issues/{issueId}` | Corrige a linha inteira e a transforma em contato | 200, 400, 404, 409, 422 |
| `DELETE /api/imports/{id}` | Descarta o relatório | 204, 404 |
| `PUT /api/contacts/{id}` | Edita nome, e-mail e telefone de contato **ativo** (mesmas regras do cadastro). 🔒 token | 200, 400, 401, 404, 409, 422 |
| `GET /api/contacts/trash` | Lixeira: contatos excluídos, o mais recente primeiro. 🔒 token | 200, 401 |
| `GET /api/imports` | Relatórios de importação ainda válidos (só contagens, sem dados pessoais). 🔒 token | 200, 401 |
| `POST /api/purge/selected` | Exclusão antecipada: apaga de vez contatos **excluídos** e relatórios escolhidos (até 100 itens), sem esperar os 30 dias. Corpo `{ contactIds, reportIds, password }`; a senha é conferida de novo. Tudo-ou-nada. 🔒 token de **Admin** | 200, 400, 401, 403, 422 |
| `POST /api/auth/login` | Troca login e senha por um token JWT (1 h). | 200, 401 |
| `GET /api/auth/me` | Quem sou eu: login, nome e papel (exige token) | 200, 401 |

Erros seguem ProblemDetails (RFC 7807), com a extensão `field` indicando o campo do formulário:

```json
{ "status": 409, "title": "Telefone já cadastrado", "detail": "Número de telefone já cadastrado. Corrija e tente novamente.", "field": "phone" }
```

| Situação | HTTP |
|---|---|
| Nome, e-mail ou telefone inválido; DDI inexistente | 400 + `field` |
| Telefone já cadastrado (criação ou restauração) | 409 + `field: phone` |
| Contato não encontrado | 404 |
| Restaurar fora da janela de 30 dias | 422 |
| CSV sem as colunas obrigatórias, vazio ou com aspas abertas | 400 (+ `line`) |
| Arquivo acima de 2 MB | 413 |
| Relatório ou linha inexistente, ou relatório com mais de 30 dias | 404 |
| Corrigir uma linha que já foi resolvida | 422 |

### Autenticação

Os usuários ficam na tabela `Users` do mesmo SQL Server, com **nome, e-mail, login e papel** (a senha só existe como hash). Há dois papéis:

| Papel | Pode |
|---|---|
| **Admin** | Tudo: contatos, lixeira e a **exclusão antecipada** (`/api/purge/selected`). |
| **Client** | Área de contatos: lista, cadastro, edição, exclusão, lixeira e importação. **Não** faz a exclusão antecipada (403) |

**Usuários da subida.** O Compose cria dois, já ativos, a partir do `.env` (veja `.env-local-examples`): o admin (`AUTH_ADMIN_*`, padrão `admin` / `Dev_Only_Admin_Passw0rd!`) e um cliente de demonstração (`AUTH_CLIENT_*`, padrão `cliente` / `Dev_Only_Client_Passw0rd!`). Os valores padrão são **só de demonstração**.

**Sem cadastro aberto.** Não há tela nem endpoint para criar conta: os dois papéis servem para demonstrar permissões diferentes, e só existem os dois usuários criados na subida. Isso evita também um cadastro que revelaria logins existentes e sem limite de tentativas.

- A senha vira hash **PBKDF2-HMAC-SHA256** (600.000 iterações, sal aleatório, custo gravado no próprio hash). Nunca é guardada nem logada. Tamanho: 8 a 128 caracteres.
- `POST /api/auth/login` devolve `{ token, expiresAt }`. O token é um JWT assinado com `AUTH_JWT_KEY` (mínimo 32 caracteres; sem ela a API **não sobe**), vale 1 hora e leva o papel (`role`). Mande-o em `Authorization: Bearer <token>`. No Swagger, use o botão *Authorize*.
- Login inexistente e senha errada dão o **mesmo 401 com a mesma mensagem**, e o servidor gasta o mesmo trabalho nos dois casos, para a resposta não revelar quais logins existem.
- Os usuários da subida só são criados se o login ainda não existir: trocar `AUTH_*_PASSWORD` depois **não** muda a senha de quem já existe.
- Nome e e-mail seguem as mesmas regras dos contatos; o e-mail é único (índice no banco). A migration preenche nome, e-mail e papel de quem já existia antes (o admin antigo).

### Importação CSV

Colunas obrigatórias: `nome, email, ddi, telefone` (qualquer ordem, `,` ou `;`, UTF-8 com ou sem BOM). Cada linha é validada pelas mesmas regras do cadastro, e **uma linha ruim nunca derruba as outras**.

A resposta traz as contagens e **só as linhas com problema**, cada uma com um status: `Invalid` (regra violada), `Conflict` (telefone já cadastrado com outros dados) ou `Ignored` (contato idêntico já existe; reimportar o mesmo arquivo não gera erro). Se sobrou algo para corrigir (`Invalid` ou `Conflict`), vem um `reportId`.

O relatório guarda os valores originais de cada linha, para a tela de correção. Como são dados pessoais de quem **não** virou contato, ele vale **30 dias** (depois disso é como se não existisse), cada linha corrigida perde os dados pessoais e o relatório pode ser descartado a qualquer momento. Corrigir cria o contato e resolve a linha na mesma transação.

## Como executar

### Subir tudo com Docker (recomendado)

Só precisa do **Docker** (com Compose). Não é preciso instalar .NET nem SQL Server.

```bash
docker compose up --build
```

Quando os logs mostrarem a API ouvindo, abra **http://localhost:5173** (aplicação; entre com o admin do `.env`, veja [Autenticação](#autenticação)) ou **http://localhost:8080/swagger** para testar os endpoints. O banco é criado, as migrations são aplicadas e os 245 países são carregados sozinhos.

Para **subir e testar numa linha só**, usando o teste de fumaça do próprio projeto (cria contato, recusa duplicado, recusa celular sem o 9, exclui, libera o número e recusa a restauração com telefone ocupado):

```bash
docker compose --profile smoke up --build --abort-on-container-exit --exit-code-from smoke
```

O comando termina com código `0` se tudo passou e diferente de `0` se algo falhou (a saída aponta qual verificação quebrou). O mesmo comando roda no CI.

Para parar e apagar tudo, inclusive o banco:

```bash
docker compose down -v
```

| Detalhe | Valor |
|---|---|
| Aplicação (front) | `http://localhost:5173` (mude com `WEB_PORT`). O nginx do container serve a SPA e repassa `/api` para a API: mesma origem, **sem CORS** |
| API | `http://localhost:8080` (mude com `API_PORT=9090 docker compose up --build`) |
| Banco | SQL Server 2022 em volume Docker; não é exposto no host por padrão |
| Senha do banco | `Dev_Only_Passw0rd!`, **só para demonstração**; troque com `MSSQL_SA_PASSWORD` (sem `;`) |
| Configuração local | Copie o exemplo e ajuste: `cp .env-local-examples .env`. O `.env` não vai para o Git; o exemplo (só valores de demonstração) vai. Sem `.env`, os padrões do Compose valem |
| Mac com chip Apple | A imagem do SQL Server é `amd64` e roda emulada: o primeiro start é mais lento |
| Container da API | Imagem multi-stage, roda como usuário sem privilégios |

### Frontend (desenvolvimento)

Em `src/frontend/` (Vue 3 + TypeScript + Vite + PrimeVue + Pinia + Zod). Com a API no ar em `localhost:8080`:

```bash
cd src/frontend
npm ci
npm run dev        # http://localhost:5173, /api repassado para a API (VITE_API_PROXY muda o destino)
npm test           # Vitest
npm run typecheck
npm run build
```

Telas até aqui: login (JWT), guarda de rotas e **contatos** (lista com busca local, ordenação e paginação; cadastro e edição em diálogo; exclusão com confirmação). O cliente HTTP traduz o `ProblemDetails` da API para mensagem por campo. Importação e lixeira entram nas próximas PRs.

**Validação no formulário (Zod/TypeScript):** espelha as regras do backend (nome, e-mail, DDD brasileiro, 9º dígito, 8 a 15 dígitos fora do Brasil, DDI existente em `/api/countries`) só para resposta rápida; a API valida de novo e é a autoridade. Se o servidor recusar (ex.: telefone já cadastrado, 409), o erro aparece no campo certo. A busca ignora acento, caixa e formatação do telefone. O token fica no `sessionStorage` (some ao fechar a aba) e a sessão cai sozinha quando ele vence.

### Rodar a API sem Compose (desenvolvimento)

#### Pré-requisitos

- .NET SDK 8 (a versão é fixada em `global.json`)
- Docker em execução (SQL Server e testes de integração)

#### Passos

1. Suba um SQL Server local (a senha abaixo é **somente para desenvolvimento** e é a mesma de `appsettings.Development.json`):

```bash
docker run -d --name agenda-sql -e ACCEPT_EULA=Y -e 'MSSQL_SA_PASSWORD=Dev_Only_Passw0rd!' \
  -p 1433:1433 mcr.microsoft.com/mssql/server:2022-CU14-ubuntu-22.04
```

2. Inicie a API. Em `Development` ela aplica as migrations sozinha:

```bash
dotnet run --project src/backend/AgendaContatos.Api
```

3. Abra o Swagger (porta em `launchSettings.json`, por padrão `http://localhost:5037/swagger`).

### Rodar os testes

```bash
dotnet test src/backend/AgendaContatos.sln
```

Os testes de integração e de API sobem um **SQL Server real em container** (Testcontainers), por isso precisam do Docker. O índice único filtrado se comporta diferente em SQLite ou em banco em memória, então testar contra o banco real é o que prova a regra.

| Projeto de teste | Quantidade | O que prova |
|---|---|---|
| `Domain.Tests` | 90 | Normalização de telefone, e-mail e nome; DDD, 9º dígito, soft delete, janela de 30 dias |
| `Application.Tests` | 59 | Unicidade, restauração com conflito, relógio injetado, parser CSV e importação com status por linha (repositórios falsos) |
| `Infrastructure.Tests` | 14 | Índice único filtrado, restauração bloqueada pelo banco, corrida de 5 criações simultâneas, importação com SQL Server real (incluindo 4 importações paralelas do mesmo arquivo) |
| `Api.Tests` | 10 | Ponta a ponta: códigos HTTP, `field` no erro, prazo expirado |

### Integração contínua

O GitHub Actions (`.github/workflows/ci.yml`) roda em todo pull request e em push para `main`, em três jobs: `frontend` (tipos, testes e build do Vue), `build-test` (restore, verificação de formatação com `dotnet format`, build em Release e todos os testes, inclusive os de integração) e `compose-smoke` (sobe banco e API com o Docker Compose e roda o teste de fumaça, validando o caminho de quem só tem Docker).

## Tecnologias

- Backend: C# e .NET 8, Minimal APIs, EF Core 8
- Persistência: SQL Server (banco único)
- Frontend: Vue 3, TypeScript, Vite, PrimeVue, Pinia e Zod (validação de formulário); nginx para servir e fazer proxy da API
- Testes: xUnit e Testcontainers; teste de fumaça com `curl` dentro do Compose
- Execução: Docker e Docker Compose

### Bibliotecas e por que foram usadas

| Lib | Onde | Por quê |
|---|---|---|
| `Microsoft.EntityFrameworkCore.SqlServer` | Infrastructure | Provider do SQL Server |
| `Microsoft.EntityFrameworkCore.Design` e `dotnet-ef` | Infrastructure | Geração de migrations (versão do CLI fixada em `.config/dotnet-tools.json`) |
| `Swashbuckle.AspNetCore` | Api | Swagger para explorar os endpoints em desenvolvimento |
| `xunit` | Testes | Testes unitários e de integração |
| `Microsoft.AspNetCore.Mvc.Testing` | Api.Tests | Sobe a API inteira nos testes de ponta a ponta |
| `Testcontainers.MsSql` | Infrastructure.Tests, Api.Tests | SQL Server real nos testes, sem script manual |
| `Zod` | Frontend | Validação dos formulários no navegador: login (limites do backend) e contato (nome e e-mail normalizados com `transform`; DDI e telefone conferidos juntos com `superRefine`, pois a regra do telefone depende do DDI) |
| `vue-router`, `pinia` | Frontend | Rotas com guarda de login; sessão (token) num store só |
| `vitest`, `@vue/test-utils` | Frontend | Testes do cliente HTTP, da sessão (com nome e papel), do roteador, do cabeçalho e das telas de login, contatos, importação e lixeira |

**Deliberadamente sem biblioteca:** telefone (a regra é pequena e dá para explicar e testar linha a linha), CSV (parser próprio em `Application/Import/CsvParser.cs`), mediador/CQRS (poucos casos de uso) e validação de DTO no backend (as invariantes ficam no domínio).

## Organização do trabalho

- `main`: branch principal. Só recebe código por pull request, e o CI (`build-test` e `compose-smoke`) precisa estar verde antes do merge;
- branches de tarefa: abertas a partir de `main`, uma por assunto, com base em `main` (não empilhar PRs sobre a branch de outro PR);
- cada regra nova nasce com o teste primeiro: um commit `test:` (falhando) seguido de um commit `feat:` (passando). Os PRs são mergeados com *merge commit* para preservar esse histórico;
- modelos de issue (bug e tarefa) e de pull request em `.github/`.

> A branch `developer` existiu como integração no início do projeto e ficou obsoleta: o fluxo passou a usar apenas `main`, para manter o desafio simples.

### Antes de mergear um PR

O repositório é privado em uma organização no plano gratuito do GitHub, onde **regras de proteção de branch (rulesets) não são aplicadas**: nada impede tecnicamente um merge com o CI vermelho ou com a base defasada. O combinado abaixo faz, por disciplina, o que a regra faria sozinha. Ele existe por um motivo real: os PRs #22 e #23 passaram verdes isoladamente, mas juntos quebraram a `main` por uma colisão de nomes (corrigida no #24).

1. Abra o PR e confira se aparece **"This branch is out-of-date with the base branch"**. Se aparecer, clique em **Update branch**.
2. Espere o CI rodar de novo, com `build-test` **e** `compose-smoke` verdes.
3. Mergeie com **Create a merge commit**.
4. Mergeie **um PR por vez**: depois de cada merge, atualize o próximo antes de seguir.
5. Depois do merge, confirme que o CI da `main` ficou verde. Se ficar vermelho, a correção tem prioridade sobre qualquer trabalho novo.

> Para aplicar isso automaticamente, o repositório precisaria do plano GitHub Team (ou ser público). Nesse caso a regra seria: exigir pull request, exigir os checks `build-test` e `compose-smoke` e exigir que a branch esteja atualizada antes do merge.

## Rastreabilidade do enunciado

Cada requisito do enunciado aponta para onde ele é atendido. O status é atualizado a cada PR.

| Requisito do enunciado | Onde é atendido | Status |
|---|---|---|
| Contato com nome, e-mail e telefone | `Contact` (Domain) | Feito |
| Normalizar o telefone antes de persistir | `Phone` (Domain) + Zod no formulário | Domain feito; Zod pendente |
| Sem dois contatos ativos com o mesmo telefone normalizado | `ContactService` (verificação) + índice único filtrado no SQL Server (garantia) | Feito |
| Importar CSV de forma resiliente, informando linhas inválidas | Parser próprio + relatório por linha (Application) | Pendente |
| Exclusão lógica (soft delete) | `Contact.Delete` (`DeletedAt`) + `DELETE /api/contacts/{id}` | Feito |
| Restaurar em até 30 dias | `Contact.Restore` / `IsRestorable` + `POST /api/contacts/{id}/restore` | Feito |
| Expurgo após a janela, considerando a LGPD | `Contact.IsPurgeable` + `PurgeService` + job periódico (hard delete) | Feito |
| Backend em C# .NET 8 | Camadas Domain, Application, Infrastructure, Api | Feito |
| Frontend em Vue 3 com PrimeVue | Lista, formulário, importação, lixeira | Feito: login, contatos, importação (envio do CSV, relatório e correção linha a linha), lixeira com restauração e exclusão antecipada (só Admin, com a senha de novo) |
| Execução com Docker Compose | API e SQL Server com um comando, mais smoke test | Feito; frontend entra quando existir |

## Suposições e interpretações

O enunciado deixa pontos em aberto. Estas foram as escolhas feitas, para ficarem explícitas e discutíveis:

| Ponto em aberto | Escolha | Motivo |
|---|---|---|
| Identidade do telefone | DDI + número nacional, só dígitos (E.164 sem `+`) | O mesmo número nacional pode existir em países diferentes |
| Como o usuário informa o telefone | Escolhe o DDI em uma lista de países válidos e digita DDD + número com máscara | Evita assumir o país e esconder erro |
| Lista de DDIs | Tabela de países/DDIs no banco (245 entradas), exposta pela API | Uma única fonte de verdade para front e back |
| Regras do Brasil (+55) | DDD existente; celular com 9 dígitos após o DDD; fixo com 8 | Telefones brasileiros têm formato conhecido |
| Outros países | Apenas dígitos e total entre 8 e 15 (limite E.164) | Sem regra por país para manter o escopo pequeno |
| DDI repetido no número | Rejeitado, não corrigido | Adivinhar a intenção do usuário esconde erro |
| Validação | Zod no front (UX) e validação no back (autoridade); índice único no banco (concorrência) | O frontend nunca é confiável |
| Restauração com telefone em uso | Exige informar novo telefone (conflito 409) | Mantém a regra de unicidade entre ativos |
| Normalização do e-mail | Remove espaços nas pontas e passa para minúsculas; valida uma só `@`, parte local (`a-z 0-9 . _ - +`, sem ponto no início/fim nem pontos seguidos, até 64) e domínio (rótulos de até 63, sem hífen nas pontas, extensão com 2+ letras), até 254 no total | Na prática todo provedor trata e-mail sem diferenciar maiúsculas; evita `Maria@X.com` e `maria@x.com` como contatos diferentes. É um subconjunto seguro da RFC 5322 |
| Normalização do nome | Trim e espaços repetidos colapsados, **mantendo as letras como digitadas**; até 200 caracteres | Minúsculas seriam uma perda permanente (`McDonald`, `da`); o limite coincide com a coluna do banco e evita erro 500 |
| Onde fica a regra | `EmailNormalizer` e `NameNormalizer` no Domain, usados por `Contact.Create` | Formulário, API e CSV passam todos por ali: uma regra só. O Zod do frontend a espelha para resposta imediata; a autoridade é o back |
| Janela de 30 dias | Inclusiva no 30º dia; expurgo só depois | Fronteira definida e testada |
| Persistência | SQL Server, banco único | Índice único filtrado implementa a regra de unicidade; um banco só mantém o projeto simples |
| Relatório de importação com erros | Guardado só quando há linha com erro, por **30 dias**; cada linha resolvida tem os dados pessoais apagados na hora; descartar apaga o relatório inteiro | O relatório guarda dados de quem **não** virou contato; reter sem finalidade contraria a minimização da LGPD. 30 dias acompanha a janela de restauração |
| Correção na tela de relatório | Linha inteira editável (nome, e-mail, DDI, telefone) para linhas inválidas e em conflito; passa pelas mesmas regras do cadastro e grava contato e resolução na mesma transação | Uma linha corrigida não pode escapar das regras de um contato comum |
| Expurgo | Job em segundo plano (`PurgeHostedService`): roda ao subir (cobre o caso de a aplicação estar fora do ar no horário) e **todo dia às 00:00 de Brasília** (`Purge:RunAtLocalTime`, `Purge:TimeZone`; `Purge:Enabled=false` desliga). Apaga fisicamente contatos excluídos há **mais de** 30 dias e relatórios de importação vencidos | Sem esse apagamento, "excluir" seria só esconder o dado pessoal para sempre (LGPD: eliminar quando a finalidade acaba). É idempotente e não bloqueia a restauração: o expurgo só vale onde a restauração já é impossível. O log traz só contagens, nunca dados pessoais |
| Autenticação | Usuários na tabela `Users` (nome, e-mail, papel Admin/Client), admin e cliente criados na subida, sem cadastro aberto, login que devolve JWT de 1 h. Protegidas (🔒): edição de contato, lixeira, lista de relatórios e a exclusão antecipada (só Admin). Cadastro, lista, importação, excluir e restaurar de contatos seguem abertos | O enunciado não pede, mas expurgo e edição abertos a qualquer um seriam um risco. Sem cadastro aberto: "só usuários cadastrados", e dois papéis fixos para demonstrar permissões |
| Exclusão antecipada | `POST /api/purge/selected`: usuário logado escolhe contatos da lixeira e relatórios e os apaga de vez antes dos 30 dias. Exige **token e senha de novo**, só aceita contato já excluído (ativo na lista = 422 e nada é apagado), máximo 100 itens, tudo-ou-nada. Ids que já não existem são ignorados | Apagar é irreversível; o token sozinho não basta (token roubado não esvazia a lixeira). O log registra só o login e as contagens |
| Auditoria anônima do expurgo | Fora do escopo inicial; só se sobrar tempo | O enunciado pede apenas o expurgo |
| Bibliotecas | Sem libs de telefone ou CSV; Zod no front; xUnit nos testes | Regras pequenas que dá para explicar linha a linha |

## Limitações conhecidas

- `ExistsActiveWithPhoneAsync` compara `DDI + número` concatenados, o que não aproveita o índice. É aceitável na escala do desafio; o ideal é receber o `Phone` e comparar as duas colunas.
- No .NET 8, erros de negócio tratados pelo `IExceptionHandler` (ex.: 409) aparecem nos logs como `fail: unhandled exception`, embora a resposta HTTP esteja correta. É ruído de log, não de comportamento; uma melhoria é filtrar essa categoria ou tratar esses casos antes do middleware.
- E-mails com caracteres não-ASCII (internacionalizados, como `ação@x.com`) são rejeitados: a regra é um subconjunto deliberadamente seguro da RFC 5322.
- O expurgo apaga do banco da aplicação, mas **não** de backups do SQL Server: a retenção dos backups precisa ser compatível com a política de dados (fora do escopo deste teste).
- O expurgo é um `DELETE` único por tabela, suficiente para este volume; com milhões de linhas valeria apagar em lotes.
- Autenticação básica de propósito: **sem limite de tentativas de login, sem bloqueio de conta e sem troca de senha**. Só há dois papéis fixos, e o papel de um token vale até ele vencer (rebaixar um usuário não derruba o token já emitido). Em produção valeria um provedor de identidade. Também sem filas assíncronas: ficaram fora do escopo para priorizar a clareza das regras centrais.
- Frontend: o token JWT fica no `sessionStorage`; um XSS poderia lê-lo (cookie `HttpOnly` com sessão no servidor seria mais robusto, mas foge do escopo). O nginx envia CSP restritiva e demais cabeçalhos básicos.
- O DDI `1` é compartilhado por vários países; a tabela de países usa o ISO como chave e só o DDI é persistido no contato.

## Uso de IA

A IA atuou como copiloto: gerou esqueletos (CI, modelos de issue e PR), código e casos de teste, sempre sobre decisões já tomadas. As decisões de arquitetura e de regra de negócio (identidade do telefone, unicidade em duas camadas, janela inclusiva, restauração com telefone novo, banco único, rejeição de bibliotecas pesadas) foram definidas por quem desenvolveu o projeto, e cada passo foi revisado antes do commit.

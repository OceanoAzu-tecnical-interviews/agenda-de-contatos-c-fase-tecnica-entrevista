# Agenda de Contatos — Desafio Técnico

Este repositório contém o desenvolvimento de uma aplicação full-stack para gerenciamento de contatos.

## Enunciado do exercício

Desenvolver uma agenda de contatos usando **C# com .NET 8** no backend e **Vue 3 com PrimeVue** no frontend.

A aplicação deverá permitir o cadastro e a administração de contatos, contendo nome, e-mail e telefone, e atender aos seguintes requisitos:

- Normalizar os telefones antes de persistir os dados;
- Garantir que não existam dois contatos ativos com o mesmo telefone normalizado;
- Importar contatos por arquivo CSV de forma resiliente, informando linhas inválidas sem interromper todo o lote;
- Realizar exclusão lógica (*soft delete*);
- Permitir a restauração de um contato excluído durante uma janela de até 30 dias;
- Remover definitivamente, por expurgo, os contatos cuja janela de restauração tenha expirado, considerando os princípios aplicáveis da LGPD.

## Tecnologias previstas

- Backend: C# e .NET 8;
- Frontend: Vue 3 e PrimeVue;
- Persistência: SQL Server (decisão registrada na seção de suposições).

## Organização do trabalho

- `developer`: branch de integração, desenvolvimento e testes;
- `main`: branch destinada apenas a versões testadas e validadas;
- branches de tarefa: serão abertas a partir de `developer` e integradas por pull request.

## Rastreabilidade do enunciado

Cada requisito do enunciado aponta para onde ele é atendido. O status é atualizado a cada PR.

| Requisito do enunciado | Onde é atendido | Status |
|---|---|---|
| Contato com nome, e-mail e telefone | `Contact` (Domain) | Em PR #5 |
| Normalizar o telefone antes de persistir | `Phone` (Domain) + Zod no formulário | Domain em PR #4; Zod pendente |
| Sem dois contatos ativos com o mesmo telefone normalizado | `ContactService` (verificação) + índice único filtrado no SQL Server (garantia) | Pendente |
| Importar CSV de forma resiliente, informando linhas inválidas | Parser próprio + relatório por linha (Application) | Pendente |
| Exclusão lógica (soft delete) | `Contact.Delete` (`DeletedAt`) | Em PR #5 |
| Restaurar em até 30 dias | `Contact.Restore` / `IsRestorable` | Em PR #5 |
| Expurgo após a janela, considerando a LGPD | `Contact.IsPurgeable` + job de expurgo (hard delete) | Domain em PR #5; job pendente |
| Backend em C# .NET 8 | Camadas Domain, Application, Infrastructure, Api | Estrutura em PR #3 |
| Frontend em Vue 3 com PrimeVue | Lista, formulário, importação, lixeira | Pendente |

## Suposições e interpretações

O enunciado deixa pontos em aberto. Estas foram as escolhas feitas, para ficarem explícitas e discutíveis:

| Ponto em aberto | Escolha | Motivo |
|---|---|---|
| Identidade do telefone | DDI + número nacional, só dígitos (E.164 sem `+`) | O mesmo número nacional pode existir em países diferentes |
| Como o usuário informa o telefone | Escolhe o DDI em uma lista de países válidos e digita DDD + número com máscara | Evita assumir o país e esconder erro |
| Lista de DDIs | Tabela de países/DDIs no banco, exposta pela API | Uma única fonte de verdade para front e back |
| Regras do Brasil (+55) | DDD existente; celular com 9 dígitos após o DDD; fixo com 8 | Telefones brasileiros têm formato conhecido |
| Outros países | Apenas dígitos e total entre 8 e 15 (limite E.164) | Sem regra por país para manter o escopo pequeno |
| DDI repetido no número | Rejeitado, não corrigido | Adivinhar a intenção do usuário esconde erro |
| Validação | Zod no front (UX) e validação no back (autoridade); índice único no banco (concorrência) | O frontend nunca é confiável |
| Restauração com telefone em uso | Exige informar novo telefone (conflito 409) | Mantém a regra de unicidade entre ativos |
| Janela de 30 dias | Inclusiva no 30º dia; expurgo só depois | Fronteira definida e testada |
| Persistência | SQL Server, banco único | Índice único filtrado implementa a regra de unicidade; um banco só mantém o projeto simples |
| Auditoria anônima do expurgo | Fora do escopo inicial; só se sobrar tempo | O enunciado pede apenas o expurgo |
| Bibliotecas | Sem libs de telefone ou CSV; Zod no front; xUnit nos testes | Regras pequenas que dá para explicar linha a linha |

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
- Persistência: a definir durante a implementação.

## Organização do trabalho

- `developer`: branch de integração, desenvolvimento e testes;
- `main`: branch destinada apenas a versões testadas e validadas;
- branches de tarefa: serão abertas a partir de `developer` e integradas por pull request.

> Este README registra exclusivamente o enunciado e o planejamento inicial. Nenhuma funcionalidade está implementada nesta etapa.

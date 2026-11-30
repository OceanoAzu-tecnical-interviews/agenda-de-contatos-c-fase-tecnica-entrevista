---
name: Bug / correção
about: Algo não funciona como o esperado ou viola um requisito do enunciado
title: "fix: "
labels: bug
---

## Resumo
<!-- Uma frase: o que está errado e onde. -->


## Requisito do enunciado afetado
<!-- Ex.: "Sem dois contatos ativos com o mesmo telefone normalizado". Se for técnico (performance, erro 500), escreva "Nenhum". -->


## Como reproduzir
1.
2.
3.

## Comportamento esperado


## Comportamento atual
<!-- Cole a mensagem de erro, a resposta da API (status e corpo) ou a saída do teste. Não inclua dados pessoais reais. -->
```
```

## Ambiente
- Branch / commit:
- SO e versão do .NET (`dotnet --version`):
- Docker em uso? (SQL Server de teste)

## Causa provável
<!-- Opcional: onde você acha que está o problema (arquivo/método). -->


## Proposta de correção
<!-- Como corrigir e como provar que corrigiu (qual teste cobre). -->


## Critérios de aceite
- [ ] Existe um teste que falha antes da correção e passa depois
- [ ] `dotnet test` e o CI passam
- [ ] Nenhuma regra do enunciado foi enfraquecida pela correção

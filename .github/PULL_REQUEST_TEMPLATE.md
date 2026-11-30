<!-- Título no padrão: tipo(escopo): descrição curta. Ex.: feat(domain): value object Phone -->

## O que muda
<!-- Lista objetiva do que este PR entrega. -->
-

## Por que
<!-- Problema ou requisito do enunciado que motiva a mudança. Link para a issue: Closes #__ -->


## Decisões
<!-- Escolhas feitas e o motivo. Se interpretou algo que o enunciado não diz, registre aqui e na tabela de suposições do README. -->
-

## Bibliotecas
<!-- Cada dependência nova com versão e justificativa. Se não há, escreva "Nenhuma nova". -->
| Lib | Onde | Por quê |
|---|---|---|
| | | |

## Fora do escopo
<!-- O que este PR deliberadamente não faz. -->
-

## Como validar
<!-- Comandos e passos para conferir. Ex.: dotnet test (Docker em execução para os testes de integração). -->
1.

## Checklist
- [ ] Testes escritos para a regra nova (preferencialmente antes: commit `test:` e depois `feat:`)
- [ ] `dotnet test` passa localmente
- [ ] CI verde (`build-test` e `compose-smoke`) **depois de atualizar a branch com a `main`** (botão *Update branch*)
- [ ] README atualizado quando muda requisito, suposição ou status (rastreabilidade)
- [ ] Nenhum segredo, senha real ou dado pessoal no código ou nos testes
- [ ] Base do PR é `main` (e não a branch de outro PR)

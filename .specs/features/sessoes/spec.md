# Especificação de sessões com saída de estoque

## Problem Statement

A API registra entradas de estoque líquido mas não o consumo. É preciso
registrar uma sessão que debita litros de um ou mais estoques, calcula a
quantidade consumida a partir do uso e da sobra, e devolve a sobra ao estoque
como um novo lançamento.

## Goals

- [ ] Registrar sessão autenticada em `POST /api/v1/sessoes` com dados da
  sessão, array `vegetal` de débito por estoque, uso, saldo e copos.
- [ ] Debitar em mililitares de um ou mais estoques na mesma operação.
- [ ] Calcular `quantidadeConsumida = quantidadeUsada − saldo` e rejeitar uso
  divergente da soma do array.
- [ ] Gerar novo estoque de saldo `Saldo {sessao} M {dirigente}` quando
  `saldo > 0`.
- [ ] Consultar a sessão por id em `GET /api/v1/sessoes/{id}`.
- [ ] Garantir atomicidade: débitos, sessão e estoque de saldo na mesma
  transação.

## Out of Scope

| Funcionalidade | Motivo |
| -------------- | ------ |
| Listagem paginada de sessões ou estoques | Não solicitado. |
| Edição ou estorno de sessão | Requer movimento de reversão próprio. |
| Consulta de saldo disponível por estoque | Feature futura registrada no contexto. |
| Débito por recipientes | Escolha do usuário: débito sempre em litros. |
| Rate limit próprio | Endpoints autenticados. |

## Assumptions & Open Questions

| Decisão | Padrão escolhido | Motivo | Confirmado? |
| ------- | ---------------- | ------ | ----------- |
| Débito por item | `{ estoqueId, volumeLitros }`; debita `volume_ml`; recipientes do estoque não mudam | Escolha do usuário | Sim |
| Quem informa quê | Cliente informa `quantidadeUsadaLitros` e `saldoLitros`; sistema calcula consumida | Escolha do usuário | Sim |
| Fechamento do uso | `quantidadeUsadaLitros` deve igualar a soma dos itens do array | Evita fonte dupla de verdade divergente | Padrão |
| Estoque de saldo | `observacoes` = `Saldo {sessao} M {dirigente}`; mestre = dirigente; local = sessão; 1 recipiente `pet` | Escolha do usuário (campo obs) + padrões | Sim |
| Estoque zerado | Permanece com `volume_ml = 0` | Escolha do usuário | Sim |
| Itens duplicados | Rejeitados com `400` apontando `vegetal` | Ambiguidade de saldo disponível | Padrão |
| Regra de negócio violada | `422 Unprocessable Content` com Problem Details apontando o item | AGENTS.md | Padrão |
| Unidades | Entrada e saída HTTP em litros; persistência em ml | Padrão da feature estoque-liquido | Padrão |
| Precisão | Até 3 casas decimais em litros | ml inteiro | Padrão |
| Limites de texto | sessão/tipo 100; dirigente/mestre/auxiliar 200; explanação/leitura 1000 | Guarda de sanidade | Padrão |
| `copos` | Inteiro 0–100000 obrigatório | Contagem de copos servidos | Padrão |
| `data` | Date-only (`yyyy-MM-dd`) obrigatória | Data da sessão | Padrão |
| Auth | Bearer JWT obrigatório nos dois endpoints | Toda a API é autenticada | Padrão |
| Concorrência | Transação com bloqueio de linha nos estoques debitados | Evita débito além do disponível | Padrão |

**Open questions:** none. Os itens não confirmados têm padrões explícitos.

## User Stories

### P1: Registrar sessão com saída de estoque

**História:** Como usuário autenticado, quero registrar uma sessão informando
seus dados e quantos litros filtrei de cada estoque, para debitar o estoque e
calcular o consumo.

**Por que P1:** É o comportamento central solicitado.

**Critérios de aceitação:**

1. WHEN um usuário autenticado enviar `POST /api/v1/sessoes` com dados válidos
   (sessão, data, tipo de sessão, dirigente, mestre assistente, auxiliar, copos,
   array `vegetal` com `{estoqueId, volumeLitros}`, `quantidadeUsadaLitros` e
   `saldoLitros`) THEN o sistema SHALL retornar `201 Created` com `Location`
   para `/api/v1/sessoes/{id}` e corpo com todos os campos da sessão,
   `quantidadeFiltradaLitros` igual à soma dos itens,
   `quantidadeConsumidaLitros` igual a `quantidadeUsadaLitros − saldoLitros` e o
   array `vegetal` ecoado em litros.
2. WHEN uma sessão for criada THEN o sistema SHALL debitar de cada estoque
   referenciado exatamente o volume em ml informado no item
   (10 L → 10000 ml), SHALL manter a quantidade de recipientes do estoque e
   SHALL executar débitos, sessão e estoque de saldo na mesma transação.
3. IF algum `estoqueId` não existir THEN o sistema SHALL retornar `422` com
   Problem Details apontando o item e SHALL não alterar nenhum estoque.
4. IF o volume de um item exceder o `volume_ml` disponível do estoque THEN o
   sistema SHALL retornar `422` apontando o item e SHALL não alterar nenhum
   estoque.
5. IF `quantidadeUsadaLitros` divergir da soma dos `volumeLitros` dos itens THEN
   o sistema SHALL retornar `400` apontando `quantidadeUsadaLitros`.
6. IF `saldoLitros` for negativo ou maior que `quantidadeUsadaLitros` THEN o
   sistema SHALL retornar `400` apontando `saldoLitros`.
7. WHEN `saldoLitros` for maior que zero THEN o sistema SHALL criar um novo
   registro em `estoques_liquidos` com `observacoes` igual a
   `Saldo {sessao} M {dirigente}`, `volume_ml` igual ao saldo em ml,
   `mestre_preparo` igual ao dirigente, `local_preparo` igual à sessão,
   1 recipiente tipo `pet` e o id do estoque SHALL ser retornado no corpo como
   `estoqueSaldoId`.
8. WHEN `saldoLitros` for zero THEN o sistema SHALL não criar estoque de saldo
   e SHALL retornar `estoqueSaldoId` null.
9. WHEN um estoque for totalmente debitado THEN o sistema SHALL mantê-lo com
   `volume_ml` igual a 0.
10. IF sessão, data, tipo de sessão, dirigente, mestre assistente ou auxiliar
    estiverem ausentes ou acima do limite de caracteres THEN o sistema SHALL
    retornar `400` apontando o campo correspondente.
11. IF `copos` estiver ausente, for negativo ou maior que 100000 THEN o sistema
    SHALL retornar `400` apontando `copos`.
12. IF o array `vegetal` estiver ausente ou vazio, tiver mais de 50 itens, ou um
    item tiver `volumeLitros` ausente, ≤ 0, > 100000 ou mais de 3 casas
    decimais THEN o sistema SHALL retornar `400` apontando `vegetal`.
13. IF o array `vegetal` repetir o mesmo `estoqueId` THEN o sistema SHALL
    retornar `400` apontando `vegetal`.
14. IF `explanacao` ou `leituraDocumento` tiver mais de 1000 caracteres THEN o
    sistema SHALL retornar `400`; WHEN ausentes THEN o sistema SHALL aceitar e
    armazenar null.
15. IF a requisição não apresentar bearer token válido THEN o sistema SHALL
    retornar `401 Unauthorized`.
16. WHEN uma sessão for criada THEN o sistema SHALL gravar `registrado_por` com
    o identificador do usuário autenticado e `criado_em` em UTC com precisão de
    microssegundos.

**Teste independente:** Semear dois estoques de 20 L, lançar sessão filtrando
10 L de cada com saldo 5 L, conferir `201`, consumida 15 L, estoques com
10000 ml restantes cada e novo estoque `Saldo ... M ...` com 5000 ml.

### P1: Consultar sessão por id

**História:** Como usuário autenticado, quero consultar uma sessão por id para
conferir o registro e seus débitos.

**Por que P1:** Confere a sessão criada sem expor listagem.

**Critérios de aceitação:**

1. WHEN um usuário autenticado enviar `GET /api/v1/sessoes/{id}` com id
   existente THEN o sistema SHALL retornar `200 OK` com a mesma representação
   do POST, incluindo o array `vegetal` em litros.
2. IF o id da rota não for um GUID válido THEN o sistema SHALL retornar `400`
   com Validation Problem Details.
3. IF o id não corresponder a uma sessão existente THEN o sistema SHALL
   retornar `404 Not Found` com Problem Details.
4. IF a requisição não apresentar bearer token válido THEN o sistema SHALL
   retornar `401 Unauthorized`.

**Teste independente:** Criar uma sessão, buscar pelo id retornado e conferir o
corpo; repetir com id aleatório e conferir `404`.

## Edge Cases

- IF dois itens debitarem estoques diferentes e um deles falhar na validação
  THEN o sistema SHALL abortar a transação inteira sem debitar o outro.
- IF duas sessões concorrentes debitarem o mesmo estoque além do disponível
  THEN o sistema SHALL aceitar a primeira e retornar `422` para a segunda.
- IF `volumeLitros` de um item tiver mais de 3 casas decimais THEN o sistema
  SHALL retornar `400` sem arredondar.
- IF o volume disponível do estoque for 0 THEN qualquer débito SHALL retornar
  `422`.
- WHEN campos de texto chegarem com espaços nas bordas THEN o sistema SHALL
  remover os espaços antes de validar e persistir.

## Dimensões de requisitos implícitos

| Dimensão | Resolução |
| -------- | --------- |
| Validação | Limites por campo no limite HTTP; fechamento usada = soma dos itens. |
| Falhas | Problem Details para 400, 401, 404 e 422; nada persistido em falha. |
| Repetição | Sem idempotência: cada POST é uma sessão distinta. |
| Auth e limites | Bearer JWT obrigatório. |
| Concorrência | Transação com bloqueio de linha nos estoques debitados. |
| Ciclo de vida | Sessão imutável; estoque zerado permanece com 0. |
| Observabilidade | Erros apontam item/estoque rejeitado sem dados sensíveis. |
| Dependência externa | Falha de banco aborta a transação com 500 tratado pelo handler global. |
| Transições | Estoque só decrementa `volume_ml`; sessão não é editável. |

## Requirement Traceability

| Requisito | História | Fase | Status |
| --------- | -------- | ---- | ------ |
| SES-01 | Criação com contrato 201 | Tasks | Verified |
| SES-02 | Débito em ml transacional | Tasks | Verified |
| SES-03 | Estoque inexistente 422 | Tasks | Verified |
| SES-04 | Débito acima do disponível 422 | Tasks | Verified |
| SES-05 | Fechamento usada = soma | Tasks | Verified |
| SES-06 | Regras de saldo 400 | Tasks | Verified |
| SES-07 | Estoque de saldo gerado | Tasks | Verified |
| SES-08 | Saldo zero sem estoque | Tasks | Verified |
| SES-09 | Estoque zerado mantido | Tasks | Verified |
| SES-10 | Validação de campos da sessão | Tasks | Verified |
| SES-11 | Validação de copos | Tasks | Verified |
| SES-12 | Validação do array vegetal | Tasks | Verified |
| SES-13 | Itens duplicados 400 | Tasks | Verified |
| SES-14 | Explanação e leitura opcionais | Tasks | Verified |
| SES-15 | Autenticação obrigatória no POST | Tasks | Verified |
| SES-16 | Auditoria de criação | Tasks | Verified |
| SES-17 | Consulta por id | Tasks | Verified |
| SES-18 | Id inválido e inexistente no GET | Tasks | Verified |
| SES-19 | Autenticação obrigatória no GET | Tasks | Verified |

**Cobertura:** 19 requisitos, 19 mapeados para tarefas, 17 verificados, 2 com
lacuna de cobertura de teste (SES-11: copos ausente sem asserção; SES-12:
array ausente, >50 itens, volumeLitros ausente e >100000 sem asserção). Ver
`validation.md`.

## Success Criteria

- [ ] Sessão com dois estoques debita 10000 ml de cada, registra consumida 15 L
  e gera estoque de saldo com 5000 ml em uma única transação.
- [ ] Nenhuma falha persiste estado parcial.
- [ ] Entradas e saídas HTTP em litros; persistência em ml.
- [ ] Sem token, os dois endpoints respondem `401`.

# Especificação de lançamento de estoque de líquido

## Problem Statement

A API autentica usuários mas não registra estoque. É preciso lançar estoque de
líquido informando o volume em litros, a quantidade de recipientes (garrafa PET
ou vidro), o mestre e o local do preparo, com persistência do volume em
mililitros.

## Goals

- [ ] Lançar estoque de líquido autenticado em `POST /api/v1/estoques-liquidos`.
- [ ] Aceitar o volume em litros e persistir em mililitros (20 L → 20000 ml).
- [ ] Registrar um tipo de recipiente por lançamento (pet ou vidro) com
  quantidade de recipientes.
- [ ] Registrar mestre do preparo, local do preparo e observações opcionais.
- [ ] Consultar o lançamento por id em `GET /api/v1/estoques-liquidos/{id}`.
- [ ] Cobrir o contrato HTTP com testes de integração.

## Out of Scope

| Funcionalidade | Motivo |
| -------------- | ------ |
| Listagem paginada | Escolha do usuário: apenas criação e consulta por id. |
| Edição ou remoção | Não solicitado. |
| Baixa ou consumo de estoque | Requer movimento de saída e saldo. |
| Estoque não líquido | A entrega é específica de líquidos. |
| Rate limit próprio | Endpoints autenticados; o limite global pode ser adicionado depois. |

## Assumptions & Open Questions

| Decisão | Padrão escolhido | Motivo | Confirmado? |
| ------- | ---------------- | ------ | ----------- |
| Recipientes por lançamento | Um tipo por lançamento: `tipoRecipiente` `pet` ou `vidro` + `quantidadeRecipientes` | Escolha do usuário | Sim |
| Escopo de endpoints | `POST` + `GET` por id | Escolha do usuário | Sim |
| Unidades | Entrada `volumeLitros` (decimal); persistência `volume_ml` (inteiro) | Requisito do usuário | Sim |
| Precisão de litros | Até 3 casas decimais (ml inteiro) | Evita perda silenciosa de precisão | Padrão |
| Limites | `quantidadeRecipientes` 1–10000; `volumeLitros` > 0 e ≤ 100000; textos 200; `observacoes` 1000 | Guarda de sanidade no limite da API | Padrão |
| Rota | `/api/v1/estoques-liquidos` | Substantivo plural, minúsculo, versionado | Padrão |
| Autenticação | Bearer JWT obrigatório nos dois endpoints | Toda a API é autenticada | Padrão |
| Auditoria | `registrado_por` = `sub` do token; `criado_em` em UTC | Rastreabilidade de quem lançou | Padrão |
| `observacoes` em branco | Armazenar como null | Evita ambiguidade entre vazio e ausente | Padrão |
| Tamanho do corpo | Limite de 16 KiB igual ao login | Consistência com o endpoint existente | Padrão |

**Open questions:** none. Os itens não confirmados têm padrões explícitos e
podem ser substituídos antes da implementação.

## User Stories

### P1: Lançar estoque de líquido

**História:** Como usuário autenticado, quero lançar estoque de líquido
informando recipientes, volume em litros, mestre e local do preparo, para
registrar a produção preparada.

**Por que P1:** É o comportamento central solicitado.

**Critérios de aceitação:**

1. WHEN um usuário autenticado enviar `POST /api/v1/estoques-liquidos` com
   `tipoRecipiente` igual a `pet`, `quantidadeRecipientes` igual a 10,
   `volumeLitros` igual a 20, `mestrePreparo` e `localPreparo` preenchidos THEN
   o sistema SHALL retornar `201 Created` com cabeçalho `Location` apontando
   para `/api/v1/estoques-liquidos/{id}` e corpo com `id`, `tipoRecipiente`,
   `quantidadeRecipientes`, `volumeLitros` igual a 20, `mestrePreparo`,
   `localPreparo`, `observacoes` e `criadoEm`.
2. WHEN um lançamento for criado THEN o sistema SHALL persistir o volume como
   inteiro em mililitros na coluna `volume_ml` (20 litros → 20000) e SHALL
   nunca persistir litros.
3. IF `volumeLitros` estiver ausente, for menor ou igual a zero, maior que
   100000 ou tiver mais de três casas decimais THEN o sistema SHALL retornar
   `400 Bad Request` com Validation Problem Details apontando o campo
   `volumeLitros`.
4. IF `tipoRecipiente` estiver ausente ou não for `pet` nem `vidro` (sem
   distinção de maiúsculas) THEN o sistema SHALL retornar `400 Bad Request`
   apontando o campo `tipoRecipiente`.
5. IF `quantidadeRecipientes` estiver ausente, for menor que 1 ou maior que
   10000 THEN o sistema SHALL retornar `400 Bad Request` apontando o campo
   `quantidadeRecipientes`.
6. IF `mestrePreparo` ou `localPreparo` estiver ausente, vazio após remoção de
   espaços das bordas ou com mais de 200 caracteres THEN o sistema SHALL
   retornar `400 Bad Request` apontando o campo correspondente.
7. IF `observacoes` tiver mais de 1000 caracteres THEN o sistema SHALL retornar
   `400 Bad Request` apontando o campo `observacoes`.
8. WHEN `observacoes` estiver ausente ou em branco THEN o sistema SHALL aceitar
   o lançamento e SHALL armazenar null nesse campo.
9. IF a requisição não apresentar bearer token válido THEN o sistema SHALL
   retornar `401 Unauthorized`.
10. WHEN um lançamento for criado THEN o sistema SHALL gravar `registrado_por`
    com o identificador do usuário autenticado e `criado_em` com o momento de
    criação em UTC.
11. IF o corpo exceder 16 KiB THEN o sistema SHALL retornar
    `413 Payload Too Large`.

**Teste independente:** Autenticar, lançar 10 garrafas PET com 20 litros,
conferir `201`, `Location` e corpo, e verificar no banco a linha com
`volume_ml` igual a 20000.

### P1: Consultar lançamento por id

**História:** Como usuário autenticado, quero consultar um lançamento por id
para conferir o registro persistido.

**Por que P1:** Confere o lançamento criado sem expor listagem.

**Critérios de aceitação:**

1. WHEN um usuário autenticado enviar `GET /api/v1/estoques-liquidos/{id}` com
   id existente THEN o sistema SHALL retornar `200 OK` com a mesma
   representação do POST, incluindo `volumeLitros` derivado de `volume_ml`
   (20000 ml → 20).
2. IF o id da rota não for um GUID válido THEN o sistema SHALL retornar
   `400 Bad Request` com Validation Problem Details.
3. IF o id não corresponder a um lançamento existente THEN o sistema SHALL
   retornar `404 Not Found` com Problem Details.
4. IF a requisição não apresentar bearer token válido THEN o sistema SHALL
   retornar `401 Unauthorized`.

**Teste independente:** Criar um lançamento, buscar pelo id retornado e
conferir o corpo; repetir com id aleatório e conferir `404`.

## Edge Cases

- IF `volumeLitros` for 20.0005 (quatro casas decimais) THEN o sistema SHALL
  retornar `400 Bad Request` sem arredondar silenciosamente.
- WHEN `tipoRecipiente` for `PET` ou `Vidro` THEN o sistema SHALL aceitar e
  SHALL normalizar para minúsculas antes de persistir.
- WHEN campos de texto chegarem com espaços nas bordas THEN o sistema SHALL
  remover os espaços antes de validar e persistir.
- WHEN a migração da tabela for aplicada em banco já existente THEN o sistema
  SHALL criar `estoques_liquidos` sem afetar `users`.

## Dimensões de requisitos implícitos

| Dimensão | Resolução |
| -------- | --------- |
| Validação | Limites por campo no limite HTTP; sem arredondamento de precisão. |
| Falhas | Problem Details para 400, 401, 404 e 413. |
| Repetição | Sem idempotência: lançamentos repetidos são registros distintos. |
| Auth e limites | Bearer JWT obrigatório; limite de corpo de 16 KiB. |
| Concorrência | Sem conflito de unicidade; ids gerados pelo cliente do servidor. |
| Ciclo de vida | `criado_em` imutável em UTC; sem edição nesta entrega. |
| Observabilidade | Erros de validação retornam campos rejeitados sem dados sensíveis. |
| Dependência externa | Banco indisponível falha a criação com erro 500 tratado pelo handler global. |
| Transições | Sem transição de estado nesta entrega. |

## Requirement Traceability

| Requisito | História | Fase | Status |
| --------- | -------- | ---- | ------ |
| EST-01 | Criação com contrato 201 | Tasks | Verified |
| EST-02 | Persistência em mililitros | Tasks | Implementing |
| EST-03 | Validação de volume em litros | Tasks | Verified |
| EST-04 | Validação de tipo de recipiente | Tasks | Verified |
| EST-05 | Validação de quantidade de recipientes | Tasks | Verified |
| EST-06 | Validação de mestre e local | Tasks | Verified |
| EST-07 | Limite de observações | Tasks | Verified |
| EST-08 | Observações ausentes como null | Tasks | Verified |
| EST-09 | Autenticação obrigatória no POST | Tasks | Verified |
| EST-10 | Auditoria de criação | Tasks | Verified |
| EST-11 | Limite de corpo no POST | Tasks | Verified |
| EST-12 | Consulta por id com litros | Tasks | Verified |
| EST-13 | Id inválido e inexistente no GET | Tasks | Verified |
| EST-14 | Autenticação obrigatória no GET | Tasks | Verified |

**Cobertura:** 14 requisitos, 14 mapeados para tarefas, 0 pendentes.

## Success Criteria

- [ ] Um lançamento de 10 garrafas PET com 20 litros é criado via API e
  persistido com `volume_ml` igual a 20000.
- [ ] O volume entra em litros em toda a superfície HTTP e sai em litros nas
  respostas.
- [ ] Entradas inválidas recebem `400` com Problem Details por campo.
- [ ] Sem token, os dois endpoints respondem `401`.

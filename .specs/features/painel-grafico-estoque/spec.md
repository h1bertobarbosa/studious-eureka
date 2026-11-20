# Resumo de Estoque para o Painel Specification

## Problem Statement

O painel inicial não mostra o estado atual do inventário. Para saber volumes, o operador
precisa consultar a listagem paginada e somar manualmente. Não existe agregado que
separe preparações de estoques vindos de saldo de sessão.

## Goals

- [ ] Expor agregado autenticado e isolado por tenant com volumes atuais em litros
  separados entre preparações e saldos de sessão.
- [ ] Refletir o inventário líquido (volumes já debitados por sessões).
- [ ] Manter contratos existentes de estoques e sessões intactos.

## Out of Scope

| Feature | Reason |
| --- | --- |
| Série temporal / evolução mensal | Sem requisito; dado não versionado no schema atual. |
| Quebra por tipo de recipiente (PET/Vidro) | Não solicitado nesta entrega. |
| Filtros, paginação ou agrupamento por mestre/local | O agregado é um recurso único do tenant. |
| Mudança de schema (coluna `origem` em estoques) | A classificação por `sessoes.estoque_saldo_id` (EXISTS) atende sem migração. |
| Endpoint público | Dado sensível de organização; exige autenticação. |

---

## Assumptions & Open Questions

| Assumption / decision | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Definição de saldo | Estoque cujo `id` aparece em `sessoes.estoque_saldo_id` | Regra existente de geração de saldo (`SessaoService`); sem marker no próprio estoque, o EXISTS é a fonte da verdade. | n |
| Volume atual | `volume_ml` corrente por registro (já debitado in-place pelas sessões) | A tabela reflete o inventário líquido; consumos reduzem a própria linha. | n |
| Unidade e precisão | Litros (`decimal`), divisão por 1000, até 3 casas | Mesmo tratamento de `SaldoLitros` nas respostas de sessão. | n |
| Registros auxiliares | Contagem de registros de preparações e de saldos no corpo da resposta | O painel exibe volume como métrica principal e registros como texto auxiliar (decisão do responsável). | y |
| Rota | `GET /api/v1/estoques-liquidos/resumo` | Recurso único agregado; não conflita com `/{id:guid}` pois `resumo` não é GUID. Sem paginação por não ser coleção. | n |
| Tenant derivado do JWT | Sem parâmetro de tenant | Diretriz multitenant: nunca confiar em identificador do cliente. | n |

**Open questions:** none - todas resolvidas ou registradas acima.

---

## User Stories

### P1: Agregado de estoque do painel ⭐ MVP

**User Story**: Como operador autenticado, quero ver os volumes atuais do meu inventário
separados em preparações e saldos, para acompanhar o estado sem abrir listagens.

**Why P1**: É a entrega que alimenta o gráfico do painel solicitado.

**Acceptance Criteria** (each line is one EARS pattern):

1. WHEN um usuário autenticado chama `GET /api/v1/estoques-liquidos/resumo` THEN the API SHALL retornar `200` com corpo único contendo `totalLitros`, `preparacoesLitros`, `saldoLitros`, `totalRegistros`, `preparacoesRegistros` e `saldoRegistros`, calculados exclusivamente sobre os estoques do tenant autenticado. (RES-01)
2. WHEN o tenant possui preparações (ex.: 20 L) e estoques de saldo (ex.: 5 L) THEN the API SHALL classificar como saldo exatamente os estoques apontados por `sessoes.estoque_saldo_id` e retornar `preparacoesLitros = 20`, `saldoLitros = 5`, `totalLitros = 25` com as contagens correspondentes. (RES-02)
3. WHEN uma sessão debita volume de um estoque (ex.: 10 L de uma preparação de 20 L) THEN the API SHALL refletir o inventário líquido retornando o volume remanescente (ex.: `preparacoesLitros = 10`). (RES-03)
4. IF o tenant não possui estoques THEN the API SHALL retornar `200` com todos os volumes e contagens zerados. (RES-04)
5. IF a requisição não apresenta JWT válido THEN the API SHALL retornar `401` sem calcular o agregado. (RES-05)
6. WHEN dois tenants possuem estoques distintos THEN the API SHALL contar cada tenant apenas os seus próprios registros. (RES-06)
7. The API SHALL manter inalterados os contratos existentes de `/api/v1/estoques-liquidos` e `/api/v1/sessoes` após a adição do agregado. (RES-07)
8. WHEN volumes têm mililitros não inteiros em litros THEN the API SHALL retornar litros com até 3 casas decimais, sem arredondamento silencioso além disso. (RES-08)
9. WHEN o projeto roda em ambiente de desenvolvimento THEN the OpenAPI SHALL documentar a operação nomeada `GetEstoqueResumo` e o arquivo `estoqueVegetal.http` SHALL conter exemplo da requisição. (RES-09)

**Independent Test**: Semear tenant com preparação 20 L, sessão que consome 10 L e gera
saldo 5 L; chamar o agregado e conferir `preparacoes 10 / saldo 5 / total 15`; repetir em
tenant vazio (zeros) e sem token (401).

---

## Edge Cases

- IF um estoque de saldo é consumido por sessão posterior THEN o agregado SHALL reportar o volume remanescente dele como saldo. (RES-03)
- WHEN um estoque chega a volume zero THEN o agregado SHALL mantê-lo nas contagens de registros e somar zero ao volume. (RES-04/RES-02)
- IF `estoque_saldo_id` de uma sessão aponta para estoque de outro tenant THEN o filtro global de tenant SHALL excluí-lo da classificação. (RES-06)

## Requirement Traceability

| Requirement ID | Story | Phase | Status |
| -------------- | ----- | ----- | ------ |
| RES-01 | P1: Agregado | Implement | Verified |
| RES-02 | P1: Agregado | Implement | Verified |
| RES-03 | P1: Agregado | Implement | Verified |
| RES-04 | P1: Agregado | Implement | Verified |
| RES-05 | P1: Agregado | Implement | Verified |
| RES-06 | P1: Agregado | Implement | Verified |
| RES-07 | P1: Agregado | Implement | Verified |
| RES-08 | P1: Agregado | Implement | Verified |
| RES-09 | P1: Agregado | Implement | Verified |

**Coverage:** 9 total, 9 mapped to tasks, 0 unmapped

---

## Success Criteria

- [ ] Painel exibe o agregado coerente com o inventário consultado manualmente.
- [ ] `dotnet build`, `dotnet test` e `dotnet format --verify-no-changes` passam.
- [ ] Suítes existentes verdes (RES-07).

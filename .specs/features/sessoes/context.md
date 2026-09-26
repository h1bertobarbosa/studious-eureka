# Sessões (saída de estoque) Context

**Gathered:** 2026-09-26
**Spec**: `.specs/features/sessoes/spec.md`
**Status**: Ready for design

---

## Feature Boundary

Endpoint autenticado que registra uma sessão com saída de estoque líquido: debita
litros de um ou mais estoques existentes (array `vegetal`), calcula a quantidade
consumida a partir do uso e da sobra, e gera um novo estoque com a sobra.

---

## Implementation Decisions

### Débito por item do array vegetal

- Débito **por litros**: item = `{ estoqueId, volumeLitros }`; debita `volume_ml`
  do estoque alvo; `quantidade_recipientes` do estoque não muda.
- Estoque totalmente debitado permanece com `volume_ml = 0` (auditoria; GET por
  id continua funcionando).

### Quantidades

- Cliente informa `quantidadeUsadaLitros` (total tirado dos estoques) e
  `saldoLitros` (quanto sobrou).
- Sistema valida `quantidadeUsadaLitros` = soma dos itens do array e calcula
  `quantidadeConsumida = usada − saldo`.
- `saldoLitros > 0` gera novo estoque de saldo; `saldo = 0` não gera.

### Estoque de saldo

- Identificação via campo `observacoes` (sem coluna nova): valor
  `Saldo {sessao} M {dirigente}`.
- Demais campos: `mestre_preparo` = dirigente, `local_preparo` = sessão,
  1 recipiente tipo `pet`, volume em ml da sobra, auditado pelo usuário do token.

### Agent's Discretion

- Rota `/api/v1/sessoes` com `POST` + `GET` por id (padrão da API).
- Campos de texto com limites (100–1000), `copos` inteiro ≥ 0, `data` date-only.
- Regra de negócio violada (estoque inexistente, litros acima do disponível)
  responde `422` com Problem Details apontando o item, conforme AGENTS.md.

### Declined / Undiscussed Gray Areas → Assumptions

- Itens duplicados no array (mesmo `estoqueId` duas vezes): rejeitados com `400`
  para evitar ambiguidade de saldo disponível.
- Concorrência (duas sessões debitando o mesmo estoque): resolvida por
  transação com bloqueio de linha no Postgres (decisão de design).

---

## Specific References

- Exemplo do usuário: dois estoques (10 pets 20L cada); filtrar 10L de cada
  (20L no total); usados 15L, sobra 5L; consumida = 15L; sobra 5L vira estoque
  `Saldo <sessao> M <dirigente>`.

## Deferred Ideas

- Listagem paginada de sessões e de estoques (feature futura).
- Consulta de saldo disponível por estoque (feature futura).

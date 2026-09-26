# Sessões (saída de estoque) Design

**Spec**: `.specs/features/sessoes/spec.md`
**Contexto**: `.specs/features/sessoes/context.md`

## Visão

`POST /api/v1/sessoes` valida no limite HTTP, delega ao `SessaoService` uma
operação transacional que bloqueia as linhas de estoque envolvidas, debita
ml, grava a sessão com seus itens e, se houver saldo, cria o estoque de saldo.
Tudo em um único `SaveChangesAsync` + transação explícita.

## Modelo de dados

Nova tabela `sessoes`:

| Coluna | Tipo | Regra |
| ------ | ---- | ----- |
| id | uuid PK | gerado pela aplicação |
| sessao | varchar(100) | obrigatório, trimmed |
| data | date | obrigatório (DateOnly) |
| tipo_sessao | varchar(100) | obrigatório |
| dirigente | varchar(200) | obrigatório |
| mestre_assistente | varchar(200) | obrigatório |
| auxiliar | varchar(200) | obrigatório |
| explanacao | varchar(1000) null | opcional |
| leitura_documento | varchar(1000) null | opcional |
| quantidade_filtrada_ml | integer | soma dos itens |
| saldo_ml | integer | informado × 1000 |
| quantidade_consumida_ml | integer | usada − saldo |
| copos | integer | 0–100000 |
| registrado_por | uuid | sub do JWT |
| criado_em | timestamptz | UTC, µs |

Nova tabela `sessao_vegetais`:

| Coluna | Tipo | Regra |
| ------ | ---- | ----- |
| id | uuid PK | gerado pela aplicação |
| sessao_id | uuid FK → sessoes | cascade delete |
| estoque_id | uuid | estoque debitado (sem FK para não travar leitura de histórico se estoque for removido no futuro) |
| volume_ml | integer | débito em ml |

Entidades: `Features/Sessoes/Sessao.cs`, `SessaoVegetal.cs`. Sem navegadores
bidirecionais; itens carregados por consulta explícita.

## Concorrência e transação

`SessaoService.RegistrarAsync` executa:

1. `BeginTransactionAsync` (repeatable read padrão do Postgres).
2. `SELECT ... FROM estoques_liquidos WHERE id = ANY(@ids) FOR UPDATE` via
   `FromSqlRaw` — bloqueia as linhas debitadas até o commit.
3. Validar existência e disponibilidade dos itens (regra 422 aqui, dentro do
   lock).
4. Montar todas as mudanças em memória: updates de `volume_ml`, insert da
   sessão, inserts dos itens, insert do estoque de saldo (se `saldo > 0`).
5. `SaveChangesAsync` único + `CommitAsync`. Falha em qualquer ponto → rollback
   automático (await using dispõe a transação).

`FOR UPDATE` serializa débitos concorrentes do mesmo estoque: a segunda
transação aguarda o commit da primeira e revalida o volume disponível,
retornando 422 quando exceder.

## Fluxo HTTP

- Validação de forma no endpoint (ESP: limites, formatos, fechamento
  usada = soma, duplicidade de estoqueId) → `400` ValidationProblem.
- Regra de negócio (existência e disponibilidade) fica no serviço, dentro da
  transação → `422` ProblemDetails com `estoqueId` no `detail` e extensions.
- `CriadoEm` truncado para µs antes de persistir (lição L-001: alinhar
  timestamp à precisão do armazenamento).
- Resposta em litros: `volumeLitros` por item, `quantidadeFiltradaLitros`,
  `saldoLitros`, `quantidadeConsumidaLitros`.

## Estoque de saldo

Insert em `estoques_liquidos`:

- `observacoes = "Saldo {sessao} M {dirigente}"`
- `volume_ml = saldo × 1000`, `quantidade_recipientes = 1`,
  `tipo_recipiente = 'pet'` (conversor lowercase existente)
- `mestre_preparo = dirigente`, `local_preparo = sessao`
- `registrado_por` = usuário do token, `criado_em` µs UTC.

`estoqueSaldoId` no corpo da resposta; null quando saldo = 0.

## Componentes e arquivos

| Componente | Arquivo |
| ---------- | ------- |
| Entidades | `Features/Sessoes/Sessao.cs`, `Features/Sessoes/SessaoVegetal.cs` |
| Mapeamento + migration | `Data/AppDbContext.cs`, `Data/Migrations/*_AddSessoes.cs` |
| Serviço transacional | `Features/Sessoes/SessaoService.cs` |
| Endpoints + DTOs | `Features/Sessoes/SessaoEndpoints.cs` |
| Testes | `tests/EstoqueVegetal.Api.Tests/Sessoes/*` |

## Decisões de teste

- `SessaoService` exige Postgres real (`FOR UPDATE` não existe no InMemory):
  testes de serviço rodam como integração na coleção postgres.
- Endpoints: testes de contrato HTTP na coleção postgres (happy path, cada 400,
  422, 401, 404, atomicidade e concorrência sequencial).

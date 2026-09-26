# STATE

## Decisions

### AD-001

- **Decision**: Usar PostgreSQL com EF Core e o provider Npgsql para persistência.
- **Reason**: O produto exige PostgreSQL 18 e migrations; o provider oferece a
  integração oficial do ecossistema .NET com EF Core.
- **Trade-off**: O projeto assume dependência do EF Core e do provider Npgsql.
- **Scope**: Persistência de dados de toda a API.
- **Date**: 2026-09-26
- **Status**: active

### AD-002

- **Decision**: Emitir e validar JWT bearer localmente com chave simétrica
  fornecida por configuração externa.
- **Reason**: A entrega requer autenticação JWT sem provedor de identidade ou
  federação.
- **Trade-off**: A aplicação passa a ser responsável por proteger e rotacionar
  a chave de assinatura.
- **Scope**: Autenticação e endpoints protegidos da API.
- **Date**: 2026-09-26
- **Status**: active

## Handoff

- **Feature**: estoque-liquido / `.specs/features/estoque-liquido`
- **Phase / Task**: Execute concluída (T1-T4 + FIX-1/FIX-2); Verifier reprovou na 1ª passagem (flap de µs no EST-12 e casing da coluna `tipo_recipiente`), fixes aplicados e PASS na re-verificação (iteração 2)
- **Completed**: POST `/api/v1/estoques-liquidos` e GET `/{id}` com bearer JWT; entrada em litros e persistência em ml (`volume_ml`); migration `AddEstoqueLiquido`; 41 testes novos (73 no total); 7 commits (506402f..ea30f46)
- **In-progress**: none
- **Next step**: possível listagem paginada de lançamentos (fora de escopo desta entrega)
- **Blockers**: none
- **Uncommitted files**: relatório `validation.md`, rastreio da spec e lições L-001/L-002 a commitar
- **Branch**: main

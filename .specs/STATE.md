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

- **Feature**: sessoes / `.specs/features/sessoes`
- **Phase / Task**: Execute concluída (T1-T4 + FIX-1/FIX-2); Verifier reprovou na 1ª passagem (condições de validação sem asserção e mutante sobrevivente do FOR UPDATE), fixes aplicados e PASS na re-verificação (iteração 2)
- **Completed**: POST `/api/v1/sessoes` e GET `/{id}` com bearer JWT; débito transacional por litros em múltiplos estoques (FOR UPDATE); consumida = usada − saldo; estoque de saldo `Saldo {sessao} M {dirigente}` em `observacoes`; migrations `AddSessoes` e `AddSessaoEstoqueSaldoId`; 48 testes novos (121 no total); 7 commits (fd4dff9..6ee3303)
- **In-progress**: none
- **Next step**: possíveis listagens paginadas de sessões/estoques e consulta de saldo disponível (fora de escopo, registradas em context.md)
- **Blockers**: none
- **Uncommitted files**: relatório `validation.md`, status da spec e lições L-003/L-004 a commitar
- **Branch**: main

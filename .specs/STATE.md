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

- **Feature**: busca e listagem de sessões / `.specs/features/busca-sessoes`
- **Phase / Task**: Complete, Verifier iteration 2 PASS
- **Completed**: `GET /api/v1/sessoes` paginado com filtros data/dataInicial/dataFinal/sessao/tipoSessao/dirigente/mestreAssistente, resumo de 11 campos por item, intervalo inclusivo validado, exemplo `.http`; 177 testes backend (144 base + 33 novos); 26/26 ACs verificados; sensor 4/4 mutantes mortos após Fix T6; commits `1744087..e909163`
- **In-progress**: none
- **Next step**: UAT manual opcional da interface conforme AD-001 do frontend
- **Blockers**: none
- **Uncommitted files**: none
- **Branch**: master

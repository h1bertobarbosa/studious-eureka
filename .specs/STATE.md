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

- **Feature**: busca e listagem de estoques / `../estoque-veg-app/.specs/features/busca-estoques`
- **Phase / Task**: Complete, Verifier iteration 2 PASS
- **Completed**: consulta paginada autenticada com filtros por mestre, local e observações; ordenação determinística e validações; 144 testes backend + 120 frontend; 22/22 ACs verificados; 3/3 mutantes mortos; commits `9ab0e39..231cd38`
- **In-progress**: none
- **Next step**: UAT manual opcional da interface conforme AD-001 do frontend
- **Blockers**: none
- **Uncommitted files**: none no backend; artefatos da spec permanecem no frontend sem repositório Git
- **Branch**: master

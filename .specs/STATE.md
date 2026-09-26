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

- **Feature**: jwt-login / `.specs/features/jwt-login`
- **Phase / Task**: Phase 1 / T1 - preparar solução, testes e Git
- **Completed**: none
- **In-progress**: especificação, contexto, design e tarefas aprovados; nenhuma
  implementação de T1 foi aplicada
- **Next step**: liberar um SDK .NET 10 executável, acesso ao daemon Docker e
  escrita em `.git`, então retomar T1 pelo scaffold de testes
- **Blockers**: `/snap/bin/dotnet` falha por capability ausente; acesso a
  `/var/run/docker.sock` é negado; `.git/config` está somente leitura no sandbox
- **Uncommitted files**: `AGENTS.md`, `.specs/`, arquivos iniciais do projeto e
  `.gitignore` já aparecem como não rastreados
- **Branch**: main, repositório sem commit inicial

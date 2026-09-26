# Contexto do login JWT

**Coletado:** 2026-09-26
**Spec:** `.specs/features/jwt-login/spec.md`
**Status:** Pronto para design

## Feature Boundary

Esta entrega adiciona PostgreSQL 18 Alpine no Docker, persistência de usuários,
bootstrap administrativo, login por e-mail e senha, emissão e validação JWT,
rate limit do login e o endpoint autenticado `/api/v1/auth/me`.

## Implementation Decisions

### Bootstrap do primeiro usuário

- Criar o usuário a partir de `BOOTSTRAP_ADMIN_EMAIL` e
  `BOOTSTRAP_ADMIN_PASSWORD`.
- Executar o seed de forma idempotente.
- Não alterar a senha de um usuário existente durante novas inicializações.
- Não criar usuário quando uma das variáveis estiver ausente.

### Sessão JWT

- Emitir access token válido por 60 minutos.
- Não implementar refresh token nesta entrega.
- Incluir as claims `sub`, `email`, `jti`, `iat`, `nbf` e `exp`.
- Retornar `expiresIn` igual a `3600` segundos.

### Proteção do login

- Permitir cinco tentativas por minuto por endereço IP.
- Retornar `429 Too Many Requests` e `Retry-After` após exceder o limite.
- Não distinguir e-mail inexistente, usuário inativo ou senha incorreta.

### Verificação do token

- Implementar `GET /api/v1/auth/me` protegido por bearer token.
- Retornar somente o identificador e o e-mail do usuário autenticado.

### Agent's Discretion

- Definir a organização interna dos endpoints e serviços.
- Escolher a API padrão do ASP.NET Core para hash de senha.
- Definir nomes de tabelas, índices e migrations sem alterar o contrato público.

### Declined / Undiscussed Gray Areas → Assumptions

- O JWT usa uma chave simétrica configurada por ambiente, com no mínimo 32
  bytes, porque não há requisito de federação ou rotação assimétrica.
- O rate limit em memória atende a uma única instância nesta entrega. Uma
  implantação horizontal exigirá armazenamento distribuído ou limite no gateway.

## Specific References

Não há referência externa além dos padrões REST já registrados em `AGENTS.md`.

## Deferred Ideas

- Cadastro público.
- Refresh token, logout e revogação.
- Recuperação de senha.
- Papéis e políticas de autorização.

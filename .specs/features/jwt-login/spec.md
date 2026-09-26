# Especificação de login JWT

## Problem Statement

A API não possui persistência nem autenticação. Ela precisa validar usuários
armazenados no PostgreSQL e emitir tokens JWT para acesso autenticado.

## Goals

- [ ] Executar PostgreSQL 18 Alpine por Docker Compose.
- [ ] Autenticar um usuário por e-mail e senha em `POST /api/v1/auth/login`.
- [ ] Armazenar senhas somente como hash seguro.
- [ ] Emitir um JWT assinado com tempo de expiração definido.
- [ ] Cobrir o contrato HTTP e a autenticação com testes de integração.

## Out of Scope

| Funcionalidade | Motivo |
| -------------- | ------ |
| Cadastro público | O pedido inclui somente login. |
| Refresh token | Requer ciclo de vida e revogação próprios. |
| Recuperação de senha | Requer canal externo de entrega. |
| Autorização por papéis | Não foi solicitado. |
| Logout ou lista de revogação | JWT de curta duração será autocontido. |

## Assumptions & Open Questions

| Decisão | Padrão escolhido | Motivo | Confirmado? |
| ------- | ---------------- | ------ | ----------- |
| Criação do primeiro usuário | Seed configurado por variáveis de ambiente | Mantém cadastro fora do escopo e torna o login utilizável | Sim |
| Duração do access token | 60 minutos | Escolha do usuário para reduzir a frequência de novos logins | Sim |
| Claims do token | `sub`, `email`, `jti`, `iat`, `nbf` e `exp` | Identidade mínima e interoperável | Sim |
| Credencial inválida | Resposta genérica sem distinguir e-mail de senha | Evita enumeração de usuários | Sim |
| Proteção de tentativas | 5 tentativas por minuto por IP | Escolha do usuário para reduzir força bruta | Sim |
| Persistência | EF Core com Npgsql e migrations | Integração padrão do ecossistema .NET/PostgreSQL | Sim |
| Verificação do token | `GET /api/v1/auth/me` | Confirma a autenticação e expõe apenas ID e e-mail | Sim |

**Open questions:** none. Os itens não confirmados têm padrões explícitos e
podem ser substituídos antes da implementação.

## User Stories

### P1: Entrar com e-mail e senha

**História:** Como usuário existente, quero autenticar com e-mail e senha para
receber uma credencial de acesso à API.

**Por que P1:** É o comportamento central solicitado.

**Critérios de aceitação:**

1. WHEN um usuário ativo enviar e-mail e senha válidos para
   `POST /api/v1/auth/login` THEN o sistema SHALL retornar `200 OK` com
   `accessToken`, `tokenType` igual a `Bearer` e `expiresIn` igual a `3600`.
2. IF o e-mail não existir, a senha estiver incorreta ou o usuário estiver
   inativo THEN o sistema SHALL retornar `401 Unauthorized` com Problem Details
   genérico e sem indicar qual credencial falhou.
3. IF o e-mail estiver vazio ou inválido, ou a senha estiver vazia THEN o
   sistema SHALL retornar `400 Bad Request` com Validation Problem Details.
4. WHEN o login for bem-sucedido THEN o sistema SHALL emitir um JWT assinado
   contendo `sub`, `email`, `jti`, `iat`, `nbf` e `exp`, válido por 60 minutos.
5. The sistema SHALL comparar senhas por meio de hash e SHALL nunca armazenar
   ou registrar senhas em texto puro.

**Teste independente:** Criar um usuário de teste no banco, autenticar com sua
senha e validar o status, o corpo e as claims do token retornado.

### P1: Persistir usuários no PostgreSQL

**História:** Como operador da API, quero usuários persistidos no PostgreSQL
para que a autenticação sobreviva a reinicializações da aplicação.

**Por que P1:** O login depende de uma fonte persistente de identidade.

**Critérios de aceitação:**

1. WHEN o ambiente Docker for iniciado THEN o sistema SHALL disponibilizar
   PostgreSQL pela imagem `postgres:18-alpine` com health check.
2. WHEN a aplicação iniciar com um banco disponível THEN o sistema SHALL aplicar
   migrations pendentes antes de aceitar requisições.
3. The sistema SHALL impor unicidade sem distinção de maiúsculas no e-mail
   normalizado.
4. WHEN as credenciais de bootstrap estiverem configuradas e não houver usuário
   com o e-mail informado THEN o sistema SHALL criar um usuário ativo com senha
   armazenada somente como hash.
5. IF as credenciais de bootstrap estiverem ausentes THEN o sistema SHALL iniciar
   sem criar usuário e SHALL registrar apenas um aviso sem dados sensíveis.

**Teste independente:** Subir o banco, aplicar a migration, executar o seed duas
vezes e comprovar que existe um único usuário com senha não reversível.

### P1: Usar o JWT para acessar recurso protegido

**História:** Como cliente autenticado, quero apresentar o JWT para acessar um
recurso protegido e confirmar que a credencial emitida é válida.

**Por que P1:** Um token sem validação no pipeline não entrega autenticação.

**Critérios de aceitação:**

1. WHEN um JWT válido for enviado como bearer token a
   `GET /api/v1/auth/me` THEN o sistema SHALL retornar `200 OK` com o identificador
   e o e-mail do usuário autenticado.
2. IF o token estiver ausente, inválido ou expirado THEN o sistema SHALL retornar
   `401 Unauthorized` sem expor detalhes criptográficos.
3. The sistema SHALL validar assinatura, emissor, audiência e expiração do JWT.

**Teste independente:** Usar o token retornado pelo login em `/api/v1/auth/me`
e validar a identidade; repetir sem token e validar `401`.

### P2: Limitar tentativas de login

**História:** Como operador, quero limitar tentativas repetidas para reduzir
ataques automatizados de força bruta.

**Por que P2:** Protege o endpoint público sem ampliar o modelo de dados.

**Critérios de aceitação:**

1. WHILE um cliente exceder 5 tentativas de login em 1 minuto, o sistema SHALL
   retornar `429 Too Many Requests` nas tentativas seguintes dessa janela.
2. WHEN o limite for excedido THEN o sistema SHALL incluir `Retry-After` na
   resposta.

**Teste independente:** Fazer seis requisições na mesma partição em um minuto e
validar que a sexta retorna `429` com `Retry-After`.

## Edge Cases

- IF dois processos tentarem criar o mesmo usuário de bootstrap THEN o sistema
  SHALL preservar a unicidade do e-mail e concluir com um único usuário.
- IF o PostgreSQL estiver indisponível durante a inicialização THEN o sistema
  SHALL falhar a inicialização sem aceitar tráfego em estado degradado.
- IF o segredo JWT não estiver configurado ou tiver menos de 32 bytes THEN o
  sistema SHALL falhar a inicialização sem revelar o segredo.
- IF o corpo exceder o limite configurado ou usar media type não suportado THEN
  o sistema SHALL retornar `413 Payload Too Large` ou
  `415 Unsupported Media Type`, respectivamente.

## Dimensões de requisitos implícitos

| Dimensão | Resolução |
| -------- | --------- |
| Validação | E-mail válido, senha obrigatória e limite de corpo. |
| Falhas | Problem Details; banco e configuração falham na inicialização. |
| Repetição | Seed idempotente; login não altera estado persistente. |
| Auth e limites | Login público, `/me` autenticado e rate limit por IP. |
| Concorrência | Índice único protege o seed concorrente. |
| Ciclo de vida | JWT expira em 60 minutos; sem refresh nesta entrega. |
| Observabilidade | Falhas são registradas sem e-mail, senha ou token. |
| Dependência externa | Indisponibilidade do banco impede readiness. |
| Transições | Usuário inativo não pode autenticar. |

## Requirement Traceability

| Requisito | História | Fase | Status |
| --------- | -------- | ---- | ------ |
| AUTH-01 | Login válido | Tasks | Implementando |
| AUTH-02 | Credencial inválida | Tasks | Implementando |
| AUTH-03 | Validação da entrada | Design | Pendente |
| AUTH-04 | Emissão segura do JWT | Tasks | Verificado |
| AUTH-05 | Senha protegida | Tasks | Verificado |
| AUTH-06 | PostgreSQL no Docker | Tasks | Implementando |
| AUTH-07 | Migrations na inicialização | Tasks | Verificado |
| AUTH-08 | E-mail único | Tasks | Verificado |
| AUTH-09 | Seed idempotente | Tasks | Verificado |
| AUTH-10 | Seed opcional | Tasks | Verificado |
| AUTH-11 | Recurso autenticado | Design | Pendente |
| AUTH-12 | Rejeição de token inválido | Design | Pendente |
| AUTH-13 | Validação completa do JWT | Tasks | Implementando |
| AUTH-14 | Rate limit | Design | Pendente |
| AUTH-15 | Retry-After | Design | Pendente |
| AUTH-16 | Inicialização segura | Tasks | Implementando |

**Cobertura:** 16 requisitos, 0 mapeados para tarefas, 16 pendentes.

## Success Criteria

- [ ] Um usuário persistido autentica e acessa `/api/v1/auth/me` com o JWT.
- [ ] Credenciais e tokens não aparecem em código, configuração versionada ou
  logs.
- [ ] Todos os critérios P1 possuem testes automatizados aprovados.
- [ ] O ambiente local inicia com `docker compose up --build`.

# Diretrizes para agentes

## Escopo e contexto

Estas regras valem para todo o repositório. O projeto usa ASP.NET Core Minimal
APIs em .NET 10, com nullable reference types e implicit usings habilitados.

Antes de alterar código, leia `Program.cs`, `estoqueVegetal.csproj` e os
arquivos relacionados à funcionalidade. Preserve mudanças existentes que não
façam parte da tarefa. Prefira alterações pequenas e coesas, compatíveis com
os padrões já adotados pelo projeto.

## Comandos de trabalho

Execute os comandos a partir da raiz do repositório:

```sh
dotnet restore
dotnet build
dotnet test
dotnet format --verify-no-changes
dotnet run
```

Se não houver projetos de teste, informe isso; não apresente `dotnet test`
como evidência de cobertura. Antes de concluir uma mudança, execute no mínimo
`dotnet build`. Execute testes e formatação quando forem aplicáveis.

## Design dos recursos e das rotas

- Modele a API em torno de recursos e mantenha cada requisição sem estado.
- Use substantivos plurais em minúsculas, como `/api/v1/plantas`, e nunca
  verbos como `/api/v1/obterPlantas`.
- Use parâmetros de rota para identificar recursos, como `/plantas/{id}`.
- Use query strings para filtros, busca, ordenação e paginação.
- Expresse relações com rotas aninhadas somente quando a relação fizer parte
  da identidade do recurso. Evite mais de três níveis e achate a rota quando o
  recurso filho puder existir de forma independente.
- Não modele a API como espelho de tabelas ou da estrutura interna do banco.
  Modele entidades e operações do domínio e use uma camada de mapeamento.
- Evite recursos pequenos que obriguem o cliente a fazer várias chamadas.
  Agregue dados relacionados quando isso reduzir tráfego sem criar respostas
  excessivamente grandes.
- Versione endpoints públicos desde a primeira versão. Prefira o segmento de
  caminho `/api/v1` e agrupe endpoints relacionados com `MapGroup`.
- Não quebre contratos existentes silenciosamente. Para uma mudança
  incompatível, crie uma nova versão e planeje a descontinuação da anterior.
- Use HTTPS e não dependa de sessão no servidor para manter o contexto do
  cliente.

## Semântica HTTP

- `GET` apenas lê e deve ser seguro, idempotente e livre de efeitos colaterais.
- `POST` cria um recurso ou inicia uma operação não idempotente. Ao criar,
  retorne `201 Created`, o recurso criado e um cabeçalho `Location` válido.
- `PUT` substitui a representação completa e deve ser idempotente. Não trate
  campos ausentes como uma atualização parcial. Permita criação por `PUT`
  somente quando o contrato declarar upsert e o cliente puder definir uma URI
  estável; nesse caso, retorne `201 Created` quando criar.
- `PATCH` modifica somente os campos fornecidos. Valide o documento ou DTO e o
  media type antes de alterar o estado. Use `application/json-patch+json` para
  JSON Patch ou `application/merge-patch+json` para JSON Merge Patch e documente
  a semântica de `null`.
- `DELETE` deve ser idempotente e, após remoção bem-sucedida, retornar
  `204 No Content`.
- Considere o método `QUERY` apenas para consultas complexas cujo corpo não
  cabe de modo prático em um `GET`. Antes de adotá-lo, verifique suporte no
  proxy, WAF, cache, cliente e gerador OpenAPI; mantenha `GET` para consultas
  simples.
- Para operações `POST` sensíveis à repetição, como cobrança ou criação
  pedidos, aceite uma chave de idempotência. Armazene o primeiro resultado de
  forma atômica e reproduza a mesma resposta em tentativas equivalentes.
- Para uma operação demorada, retorne `202 Accepted` com `Location` apontando
  para um recurso de status. Ao concluir uma criação, o recurso de status pode
  retornar `303 See Other` com a URI do recurso criado. Ofereça cancelamento
  quando o domínio permitir.

## Códigos de status e erros

- Retorne códigos HTTP que descrevam o resultado real. Nunca use `200 OK` para
  transportar um erro no corpo.
- Use `200 OK` para leitura com conteúdo, `201 Created` para criação e
  `204 No Content` para sucesso sem corpo.
- Use `400 Bad Request` para entrada malformada ou validação sintática,
  `401 Unauthorized` para ausência ou falha de autenticação, `403 Forbidden`
  para falta de permissão, `404 Not Found` para recurso inexistente,
  `409 Conflict` para conflito de estado, `422 Unprocessable Content` para regra
  de negócio inválida e `429 Too Many Requests` para limite excedido.
- Use `405 Method Not Allowed` para um método não aceito pela rota,
  `406 Not Acceptable` quando nenhum formato solicitado em `Accept` puder ser
  produzido e `415 Unsupported Media Type` para um corpo em formato não aceito.
- Padronize erros com Problem Details (`application/problem+json`, RFC 9457).
  Registre `AddProblemDetails()` e mantenha `type`, `title`, `status`, `detail`,
  `instance` e um `traceId` úteis e consistentes.
- Converta exceções não tratadas em Problem Details por um handler global.
  Registre detalhes técnicos no servidor, mas nunca exponha stack traces,
  segredos, SQL ou dados internos em produção.
- Não use exceções para representar entradas inválidas ou fluxos esperados.

## Entrada, saída e coleções

- Não exponha entidades de persistência diretamente. Defina DTOs ou records
  específicos para criação, atualização, filtros e respostas.
- Valide todos os dados no limite da API, incluindo campos, intervalos,
  formatos, identificadores, paginação, filtros e valores de ordenação.
- Pagine todo endpoint de coleção. Defina valores padrão, imponha um limite
  máximo de página e retorne metadados suficientes para navegar pelos
  resultados.
- Use paginação por cursor para conjuntos grandes ou alterados com frequência.
  Use paginação por deslocamento quando a simplicidade e a navegação por
  páginas forem mais importantes.
- Permita ordenar apenas por campos conhecidos. Nunca componha consultas a banco
  diretamente com nomes ou trechos recebidos do cliente.
- Se aceitar projeção com `fields`, use uma lista permitida, preserve campos
  obrigatórios e impeça a exposição de dados internos ou proibidos.
- Negocie representações pelos cabeçalhos `Content-Type` e `Accept`. Use JSON
  como padrão e só ofereça formatos adicionais quando houver requisito.
- Mantenha o JSON e os nomes públicos consistentes entre endpoints e versões.

## Recursos grandes e hipermídia

- Para arquivos ou binários grandes, considere `HEAD`, `Accept-Ranges` e
  requisições `Range`. Retorne `206 Partial Content`, `Content-Range` e
  `Content-Length` corretos em respostas parciais.
- Adote HATEOAS somente quando os clientes precisarem descobrir relações ou
  ações em tempo de execução. Se adotado, padronize o formato dos links,
  inclua ao menos `self` e gere URIs pela infraestrutura de roteamento.
- Não use formato proprietário de hipermídia sem registrar a decisão e
  testar se o benefício compensa a complexidade para clientes e versionamento.

## Cache e concorrência

- Defina explicitamente se respostas de leitura podem ser armazenadas em cache.
  Use output caching e cabeçalhos HTTP somente quando os dados e a segurança
  permitirem.
- Use `ETag` e `If-None-Match` para evitar transferir uma representação que
  não mudou e retorne `304 Not Modified` quando apropriado.
- Proteja atualizações concorrentes com controle otimista. Exija `If-Match` em
  recursos versionados e retorne `412 Precondition Failed` quando o `ETag` não
  corresponder, evitando sobrescrever alterações de outro cliente.
- Nunca compartilhe em cache respostas privadas entre usuários. Inclua no
  particionamento do cache tudo que altera a representação autorizada.
- Considere filtros, ordenação, paginação, projeção, versão e
  cabeçalhos negociados ao construir chaves de cache.

## Segurança e operação

- Autentique com mecanismos padronizados, como JWT bearer, e aplique
  autorização por política. Não confie apenas nas validações do
  cliente.
- Aplique rate limiting, limites de tamanho e cancelamento em operações que
  possam consumir recursos significativos.
- Aceite `CancellationToken` em handlers e operações assíncronas e propague-o
  para banco de dados, HTTP e outros serviços.
- Não registre tokens, credenciais, chaves, dados pessoais ou corpos
  sensíveis.
- Armazene segredos fora do código e dos arquivos versionados. Valide
  configurações essenciais durante a inicialização.
- Use logs estruturados e inclua identificadores de correlação ou trace sem
  revelar informações sensíveis.
- Em cenários multitenant, derive o tenant de fonte autenticada e valide seu
  acesso em toda operação. Particione dados, cache e idempotência por tenant;
  nunca confie isoladamente em um identificador de tenant enviado pelo cliente.

## Organização do código

- Mantenha handlers finos: faça binding, validação e delegação no
  limite HTTP; coloque regras de negócio em serviços testáveis.
- Organize endpoints por recurso ou funcionalidade quando `Program.cs` começar
  a concentrar responsabilidades demais.
- Use injeção de dependência, código assíncrono e tipos anuláveis de modo
  consistente. Evite `.Result`, `.Wait()` e bloqueios sobre operações
  assíncronas.
- Dê nomes claros a endpoints com `WithName` e descreva respostas, parâmetros,
  autenticação e erros no documento OpenAPI.
- Para contratos públicos ou compartilhados, prefira definir
  e revisar o OpenAPI antes da implementação. Verifique compatibilidade do
  contrato gerado e considere clientes gerados como consumidores reais.
- Não adicione dependências sem necessidade comprovada. Prefira recursos
  nativos do ASP.NET Core quando eles atenderem ao requisito.

## Testes e critérios de conclusão

- Cubra cada novo endpoint com testes de integração do contrato HTTP: rota,
  método, autenticação, corpo, cabeçalhos e códigos de sucesso e erro.
- Teste validação, recurso ausente, conflitos, autorização e limites de
  paginação, além do caminho feliz.
- Para idempotência, cache e concorrência, teste repetições e requisições
  concorrentes; não valide apenas chamadas isoladas.
- Mantenha o OpenAPI e o arquivo `.http` atualizados quando o contrato mudar.
- Considere a tarefa concluída somente quando o projeto compilar, os testes
  aplicáveis passarem e qualquer limitação restante estiver documentada.

## Referência

Estas diretrizes adaptam as recomendações de [RESTful API Best Practices for
.NET Developers](https://codewithmukesh.com/blog/restful-api-best-practices-for-dotnet-developers/)
e [Best practices for RESTful web API design, da Microsoft
Learn](https://learn.microsoft.com/en-us/azure/architecture/best-practices/api-design),
consultados em 26 de setembro de 2026, ao estado atual deste repositório. Em
caso de divergência, requisitos explícitos do projeto e padrões oficiais
vigentes do .NET têm precedência.

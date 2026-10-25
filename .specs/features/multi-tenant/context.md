# Multi-tenant Context

**Gathered:** 2026-10-24
**Status:** Ready for implementation

## Feature Boundary
Isolamento dos recursos existentes por organização, com um tenant por usuário.

## Implementation Decisions
O responsável dispensou expressamente preservação e migração de dados existentes:
o sistema está em desenvolvimento e não possui usuários. Validar instalação nova.
Não apagar bancos locais automaticamente.

## Declined / Undiscussed Gray Areas → Assumptions
Demais decisões usam as premissas explícitas da especificação: organização/núcleo,
um tenant por usuário, e-mail globalmente único, contratos existentes preservados,
provisionamento administrativo pelo bootstrap. A resposta corrigiu o escopo de
dados legados; não solicitou outros fluxos de produto.

## Deferred Ideas
Cadastro público, convites, superadministrador e usuário em vários tenants.

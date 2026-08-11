# CaseCellShop — Desafio Técnico

## 1. Visão geral

Fluxo fullstack de checkout para um e-commerce fictício de capinhas de celular, reduzindo a dependência direta do ERP nas jornadas críticas:

- vitrine lê produtos de um repositório local (não do ERP);
- o checkout valida dados, reserva estoque de forma **atômica** e **idempotente**;
- a comunicação com o ERP é isolada atrás de uma porta (`ErpGateway`) com uma implementação fake que simula sucesso, lentidão e falha temporária.

Como a solução ataca os 3 problemas do case:

1. **Performance da vitrine** — a listagem de produtos não consulta o ERP; vem de um repositório local rápido (hoje em memória, evoluindo para cache/banco — seção 7).
2. **Consistência de estoque** — a reserva é atômica: verificação e decremento acontecem em seção síncrona indivisível, impossibilitando vender o mesmo item duas vezes (há teste de concorrência provando isso).
3. **Resiliência do checkout** — o ERP fica atrás da porta `ErpGateway`; falhas temporárias retornam 503 sem perder a reserva de estoque (ela é devolvida) e permitem retry seguro com a mesma `idempotencyKey`, sem pedido duplicado.

## 1.1 Escolha da stack

| Camada | Escolha | Justificativa |
| ------ | ------- | ------------- |
| Backend | **.NET 8 + ASP.NET Core (Web API com Controllers) + C#** | Linguagem e runtime maduros para APIs REST, com type-safety ponta a ponta e excelente tooling de teste. API no padrão corporativo: controllers com `[ApiController]`, `[Route]`/`[HttpGet]`/`[HttpPost]` e injeção de dependência no construtor. Como o ASP.NET Core é **multi-threaded** (diferente do Node), a consistência de estoque é garantida com `lock` por produto e semáforo por `idempotencyKey` — sem depender de infraestrutura externa. |
| Frontend | **React + TypeScript + Vite** | React para uma UI reativa simples (vitrine + checkout); Vite para dev server rápido com proxy pronto para o backend. O frontend não mudou: o contrato HTTP da API .NET é idêntico ao esperado por ele. |
| Testes | **NUnit + Moq + WebApplicationFactory** | NUnit + Moq é o padrão dos projetos .NET do time; `WebApplicationFactory` sobe a API em memória (TestServer) para testes de integração HTTP reais, sem abrir porta. |
| Dados | **Em memória** | Permitido pelo enunciado; mantém o foco nas regras de negócio. A evolução para banco está documentada na seção 7. |

Nenhuma dependência além dessas foi introduzida.

## 1.2 Rastreabilidade dos requisitos

| Requisito do enunciado | Onde está |
| ---------------------- | --------- |
| API para listar produtos | `GET /products` (`WebApi/Controllers/ProductsController.cs`) |
| API para criar tentativa de compra | `POST /checkout` (`WebApi/Controllers/CheckoutController.cs`) |
| Validação de entradas inválidas | `CheckoutAppService.Validate()` → 400 `VALIDATION_ERROR` |
| Diferencia sucesso / validação / estoque / falha técnica | Tabela de erros na seção 3 (201 / 400 / 409 / 503) |
| Não vender acima do estoque | `Product.Reserve()` com `lock` por produto + teste de concorrência |
| Estratégia contra pedido duplicado | `idempotencyKey` obrigatória (replay 200 / conflito 409) + semáforo por chave |
| Simulação de ERP lento/instável | `FakeErpGateway` + header `x-erp-simulation` + seletor na UI |
| Tela para listar produtos e comprar | `frontend/src/App.tsx` |
| Loading + bloqueio de múltiplos cliques | estado `processing` desabilita botões, inputs e o seletor |
| Mensagens claras por tipo de erro | mapa `USER_MESSAGES` no `App.tsx` |
| Estado coerente após erro ou retry | retry reutiliza a mesma `idempotencyKey`; vitrine é recarregada após cada tentativa |
| Testes automatizados | 24 testes (unitários, integração HTTP, concorrência) — seção 5 |
| **Bônus:** diagrama | seção 2 (ASCII) |
| **Bônus:** logs estruturados | porta `IAppLogger` + `ConsoleJsonLogger` (JSON) — seção 3 |
| **Bônus:** teste de concorrência | `CheckoutAppServiceTests` — compras paralelas com estoque = 1 |
| **Bônus:** endpoint de status do pedido | **não implementado** — listado como próximo passo na seção 7 |

## 2. Arquitetura

Clean Architecture proporcional ao tamanho do projeto:

```
Frontend (React/Vite)
   |
   v
HTTP API (ASP.NET Core)       <- Presentation/
   |
   v
Checkout Use Case             <- Application/
   |
   +----> IProductRepository (porta)
   +----> IOrderRepository  (porta)
   +----> IErpGateway       (porta)
   |          |
   |          v
   |      Fake ERP               <- Infrastructure/
   v
Domain (Product, Order, erros)  <- Domain/ (sem dependências externas)
```

Direção das dependências: `Presentation → Application → Domain` e `Infrastructure → Application/Domain`. O domínio não conhece ASP.NET, HTTP nem repositórios.

```
backend/src/
├── CaseCellShop.Core/           # Domain/ (Entities, Enum, Errors, Models, Service, Utils)
│                                # Infrastructure/ (interfaces de Repository e Services)
├── CaseCellShop.Application/    # Service/ (AppServices) + ApplicationDependencyWebApi
├── CaseCellShop.Infrastructure/ # Persistence/Repository + Services (FakeErp, Logger)
│                                # + InfrastructureDependencyWebApi
└── CaseCellShop.WebApi/         # Controllers/, Middleware/, Program.cs
backend/tests/CaseCellShop.Tests/   # NUnit + Moq (unitários + integração HTTP)
```

Padrão de código adotado (mesmo do projeto de referência BudgetTracker): namespaces com bloco, controllers com primary constructor e campos `private readonly`, AppServices com interface no Core, DI por extension method (`ConfigureApplicationServicesWebApi` / `AddInfrastructureWebApi`) e middleware class-based (`GlobalExceptionMiddleware`).

## 3. Decisões técnicas

### Estoque e concorrência

A reserva é feita por `Product.Reserve(quantity)`: verificação e decremento acontecem dentro de um **`lock` por produto**. Como o ASP.NET Core atende requisições em múltiplas threads (diferente do Node.js), o lock garante que nenhuma requisição se intercale entre o check e o decremento — a operação é atômica sem Redis ou lock distribuído. O teste de concorrência dispara duas compras em paralelo (`Task.WhenAll`) contra estoque = 1 e verifica: 1 sucesso, 1 `INSUFFICIENT_STOCK`, estoque final = 0. Sem `sleep` arbitrário.

Adicionalmente, um **`SemaphoreSlim` por `idempotencyKey`** serializa requisições concorrentes com a mesma chave (check-then-act da idempotência), sem bloquear chaves diferentes entre si.

Se o ERP falha temporariamente, a reserva é **devolvida** (`Release`) e o pedido é removido, permitindo retry seguro com a mesma `idempotencyKey`.

### Idempotência

- `idempotencyKey` obrigatória. Pedidos concluídos ficam indexados pela chave.
- Mesma chave + mesmo payload → retorna o pedido original com **HTTP 200** (replay, sem consumir estoque novamente).
- Mesma chave + payload diferente → **HTTP 409 `IDEMPOTENCY_CONFLICT`** (rejeitado).
- Falha temporária do ERP → o pedido não fica registrado na chave; o retry com a mesma chave processa normalmente. Decisão: 503 indica erro temporário e seguro para retry, e manter a chave livre evita prender o cliente a uma falha transitória.

### Simulação do ERP

Isolada em `FakeErpGateway` (infrastructure). O cenário é escolhido pelo header `x-erp-simulation: success | slow | fail` — o frontend expõe um seletor. Nenhum `Task.Delay` fora da implementação fake. Para trocar por um ERP real, basta implementar `IErpGateway` e trocar a factory no `Program.cs` (Open/Closed).

### Erros

Formato consistente: sucesso `{ data: ... }`, erro `{ error: { code, message } }`.

| Situação                       | HTTP | Code                    |
| ------------------------------ | ---- | ----------------------- |
| Sucesso (nova compra)          | 201  | —                       |
| Replay idempotente             | 200  | —                       |
| Validação / produto inexistente| 400  | `VALIDATION_ERROR` / `PRODUCT_NOT_FOUND` |
| Estoque insuficiente           | 409  | `INSUFFICIENT_STOCK`    |
| Chave reutilizada c/ payload diferente | 409 | `IDEMPOTENCY_CONFLICT` |
| Falha temporária do ERP        | 503  | `ERP_TEMPORARY_FAILURE` |

### Observabilidade

Logger estruturado (JSON) atrás da porta `IAppLogger`, com eventos: `checkout_started`, `checkout_completed`, `stock_unavailable`, `erp_failure`. Sem dados sensíveis. `GET /health` retorna `{ "status": "ok" }`.

## 4. Como executar

Pré-requisitos: **.NET 8 SDK** e **Node.js 18+**.

```bash
# Backend (http://localhost:3000)
cd backend/src/CaseCellShop.WebApi
dotnet run

# Frontend (http://localhost:5173, com proxy para o backend)
cd frontend
npm install
npm run dev
```

## 5. Como testar

```bash
cd backend
dotnet test        # 24 testes: unitários, integração HTTP (WebApplicationFactory) e concorrência
dotnet build       # compilação sem warnings/erros
```

### Pela interface (http://localhost:5173)

1. **Sucesso**: escolha uma quantidade e clique em *Comprar* — a tela mostra "Processando…", bloqueia novos cliques e exibe a confirmação com o total.
2. **Estoque insuficiente**: peça mais unidades do que o estoque exibido → mensagem de estoque insuficiente (o botão fica desabilitado quando o estoque zera).
3. **ERP lento**: selecione "Lento" no seletor *Simulação do ERP* → a compra leva ~2s, com loading visível.
4. **Falha temporária**: selecione "Falha temporária" → mensagem de indisponibilidade com botão *Tentar novamente*, que repete a tentativa com a **mesma** `idempotencyKey` (sem risco de pedido duplicado).
5. **Duplicata**: o frontend gera uma `idempotencyKey` nova por tentativa de compra; para testar o replay manualmente, use curl (abaixo).

### Pela API (curl)

```bash
# Listar produtos
curl http://localhost:3000/products

# Compra nova -> 201
curl -X POST http://localhost:3000/checkout \
  -H "Content-Type: application/json" \
  -d '{"productId":"product-1","quantity":1,"idempotencyKey":"minha-chave"}'

# Replay: mesma chave + mesmo payload -> 200 com o MESMO pedido (sem nova baixa de estoque)
# Conflito: mesma chave + payload diferente -> 409 IDEMPOTENCY_CONFLICT
# Falha do ERP: adicione -H "x-erp-simulation: fail"  -> 503 ERP_TEMPORARY_FAILURE
# ERP lento:    adicione -H "x-erp-simulation: slow"  -> 201 após ~2s
```

## 6. Limitações

- Tudo em memória: reiniciar o backend zera produtos, estoque e pedidos.
- A atomicidade da reserva depende de locks **in-process** — **não funciona com múltiplas instâncias** do backend (a evolução para banco/Redis está na seção 7).
- Produto inexistente é tratado como erro de validação (400), conforme o enunciado.

## 7. Evolução para produção

```
In-memory
   ↓
Banco de dados com baixa de estoque atômica
   (UPDATE ... WHERE stock >= :qty / SELECT ... FOR UPDATE)
   ↓
Múltiplas instâncias: Redis (lock distribuído) ou operações atômicas no banco
   ↓
Message broker (fila de pedidos) para desacoplar o ERP do checkout
   (o pedido é confirmado de forma assíncrona, resolvendo o timeout do problema 03)
   ↓
Integração real com o ERP atrás da mesma porta ErpGateway
```

Outros próximos passos naturais (fora do escopo desta entrega):

- **Endpoint de status do pedido** (`GET /orders/:id`) — útil quando o ERP passar a processar de forma assíncrona via fila;
- observabilidade por pedido (trace id correlacionando logs da vitrine ao faturamento), atacando a pouca rastreabilidade citada no case;
- cache de catálogo para a vitrine, reduzindo ainda mais a leitura do ERP (problema 01).

Nenhuma dessas evoluções está implementada — apenas documentadas.

# PaymentSystem – Sistema de Pagamentos Orientado a Eventos

Sistema distribuído de processamento de pagamentos utilizando .NET 10, Clean Architecture, CQRS com MediatR, PostgreSQL, MongoDB, RabbitMQ e Outbox Pattern.

## Arquitetura

```
┌─────────────────────────┐     ┌────────────┐     ┌─────────────────────────┐
│  Payment API            │     │            │     │  Payment Worker         │
│  (POST /api/payments)   │     │  RabbitMQ  │     │  (Processa pagamentos)  │
│  PostgreSQL + Outbox    │     │            │     │  MongoDB                │
└────────────┬────────────┘     │            │     └─────────────────────────┘
             │                  │            │              │
             │  OutboxProcessor │            │              │
             └─────────────────▶│            │──────────────┘
               (BackgroundService)│          │     payment.completed
                                │            │
                                │            │     ┌─────────────────────────┐
                                │            │────▶│  Dead Letter Queue      │
                                └────────────┘     │  (payment.dead-letter)  │
                                                   └─────────────────────────┘

┌──────────────────────────────────────────────────────────────────────────┐
│  MongoDB (Logs)                                                          │
│  • application_logs (Serilog)     • exception_logs (Middleware)          │
└──────────────────────────────────────────────────────────────────────────┘
```

### Serviços

| Serviço | Descrição |
|---|---|
| **Payment API** | API REST (.NET 10 Minimal API) com MediatR, FluentValidation, PostgreSQL, Outbox Pattern e RabbitMQ |
| **Payment Worker** | Consumer RabbitMQ que processa eventos `PaymentCompleted`, persiste no MongoDB com idempotência e retry via Polly |

## Stack Tecnológico

| Tecnologia | Uso |
|---|---|
| **.NET 10** | Runtime e framework |
| **MediatR** | CQRS — Commands, Queries e Pipeline Behaviors |
| **FluentValidation** | Validação de requests via pipeline |
| **Entity Framework Core** | ORM (PostgreSQL) com migrations automáticas no startup |
| **RabbitMQ** | Mensageria assíncrona entre API e Worker |
| **PostgreSQL** | Dados da aplicação (payments, outbox_messages) |
| **MongoDB** | Logs estruturados (Serilog sink) e dados do Worker |
| **Polly v8** | Retry com backoff exponencial |
| **Serilog** | Logs estruturados (Console + MongoDB) |
| **xUnit + FluentAssertions** | Framework de testes |
| **Bogus** | Geração de dados fake para testes |
| **Moq** | Mocking em testes unitários |

## Pré-requisitos

- .NET 10 SDK
- Docker & Docker Compose

## Como executar

### 1. Infraestrutura (PostgreSQL, MongoDB, RabbitMQ)

```bash
docker-compose up -d
```

| Serviço | Porta | Acesso |
|---|---|---|
| **PostgreSQL** | 5433 | `payment_user` / `payment_pass` |
| **MongoDB** | 27018 | — |
| **RabbitMQ** | 5673 | guest / guest |
| **RabbitMQ Management** | 15673 | http://localhost:15673 |

### 2. Payment API

```bash
dotnet run --project src/PaymentSystem.PaymentApi
```

A API estará disponível em `http://localhost:5090`.
- **Swagger UI**: `http://localhost:5090/swagger`
- **Health Check**: `http://localhost:5090/health`

> As migrations do EF Core são aplicadas automaticamente no startup da API.

### 3. Payment Worker

```bash
dotnet run --project src/PaymentSystem.PaymentWorker
```

## Endpoints da API

| Método | Endpoint | Descrição |
|---|---|---|
| `POST` | `/api/payments` | Criar pagamento |
| `GET` | `/api/payments` | Listar todos os pagamentos |
| `GET` | `/api/payments/{id}` | Buscar pagamento por ID |
| `GET` | `/api/payments/customer/{customerId}` | Listar pagamentos de um cliente |
| `GET` | `/health` | Health check (PostgreSQL, RabbitMQ, MongoDB) |

### Criar Pagamento

```json
POST /api/payments
{
  "orderId": "uuid-do-pedido",
  "customerId": "uuid-do-cliente",
  "amount": 1500.00,
  "method": 2
}
```

- `method`: `0` = CreditCard, `1` = DebitCard, `2` = Pix, `3` = BankTransfer

## Modelagem

### PostgreSQL (Dados da Aplicação)

- **payments**: Id, OrderId, CustomerId, Amount, Method, Status, CreatedAt, UpdatedAt, CorrelationId
- **outbox_messages**: Id, EventType, Payload, CorrelationId, CreatedAt, ProcessedAt, Error, RetryCount

### MongoDB (Logs)

- **application_logs**: Timestamp, Level, MessageTemplate, RenderedMessage, Exception, Properties
- **exception_logs**: CorrelationId, ExceptionType, Message, StackTrace, RequestMethod, RequestPath, StatusCode, OccurredAt

### MongoDB (Worker)

- **payments**: PaymentId, OrderId, CustomerId, Amount, Method, Status, CompletedAt, ProcessedAt, CorrelationId
- **processed_events**: EventId, PaymentId, EventType, ProcessedAt (controle de idempotência)

## Requisitos Técnicos Implementados

- ✅ **Clean Architecture** – Separação em camadas Domain, Application, Infra.Data, Infra.External e Infra.IoC
- ✅ **CQRS com MediatR** – Commands (escrita) e Queries (leitura) separados em Features
- ✅ **Pipeline Behaviors** – `ValidationBehavior` (FluentValidation) e `LoggingBehavior` (tempo de execução)
- ✅ **FluentValidation** – Validadores por Command, executados automaticamente no pipeline
- ✅ **Outbox Pattern** – Payment e OutboxMessage persistidos atomicamente no PostgreSQL; `OutboxProcessor` publica no RabbitMQ
- ✅ **Idempotência** – Worker verifica `processed_events` por EventId e `payments` por PaymentId antes de processar
- ✅ **Retry com Polly** – `ResiliencePipeline` com backoff exponencial (3 tentativas: 500ms, 1s, 2s)
- ✅ **Dead Letter Queue** – RabbitMQ DLQ nativa via `x-dead-letter-exchange`; mensagens NACKed são roteadas automaticamente
- ✅ **Logs no MongoDB** – Custom Serilog sink com background thread e fail-fast (Console + MongoDB)
- ✅ **CorrelationId** – Propagado via middleware HTTP e headers RabbitMQ
- ✅ **Health Checks** – PostgreSQL, RabbitMQ e MongoDB
- ✅ **Migrations automáticas** – `DatabaseMigrator` aplica migrations pendentes no startup da API
- ✅ **OpenAPI/Swagger** – Documentação da API

## Testes

```bash
# Todos os testes (54 testes)
dotnet test

# Apenas unitários (39 testes)
dotnet test tests/PaymentSystem.UnitTests

# Apenas integração (15 testes)
dotnet test tests/PaymentSystem.IntegrationTests
```

### Testes Unitários (39)

| Categoria | Testes | Descrição |
|---|---|---|
| **Handlers** | 10 | CreatePayment (status, repositório, outbox, timestamps, métodos), GetPayment, GetPaymentsByCustomer |
| **Validators** | 6 | CreatePaymentCommandValidator (orderId, customerId, amount, method) |
| **Behaviors** | 7 | ValidationBehavior (no validators, valid, invalid, aggregate), LoggingBehavior (call next, log, propagate exception) |
| **Endpoints** | 4 | PaymentEndpoints via ISender mock |
| **OutboxProcessor** | 4 | Publish + mark processed, publish failure + mark failed, no pending, multiple messages |
| **PaymentConsumer** | 8 | Novo pagamento, idempotência por EventId, idempotência por PaymentId, payload inválido, null event, correlationId, mapeamento de campos |

- **Padrão AAA** (Arrange, Act, Assert) em todos os testes
- **Bogus** para geração de dados fake
- **Moq** para mocking de repositórios, `ISender`, `ILogger`, `IServiceScopeFactory`
- **FluentAssertions** para asserções expressivas

### Testes de Integração (15)

| Categoria | Testes | Descrição |
|---|---|---|
| **Payment API** | 11 | API end-to-end com `WebApplicationFactory`, EF Core InMemory, RabbitMQ mockado |
| **PaymentConsumer** | 4 | Processamento completo, idempotência, mapeamento, payload inválido |

## Estrutura do Projeto

```
├── docker-compose.yml
├── PaymentSystem.sln
├── src/
│   ├── PaymentSystem.Common/                        # Enums, Events, Constants, Logging
│   │   ├── Constants/
│   │   │   ├── RabbitMqQueues.cs
│   │   │   └── MessageHeaders.cs
│   │   ├── Enums/
│   │   │   ├── PaymentMethod.cs
│   │   │   └── PaymentStatus.cs
│   │   ├── Events/
│   │   │   └── PaymentCompletedEvent.cs
│   │   └── Logging/
│   │       ├── MongoDbSink.cs
│   │       └── MongoDbSinkExtensions.cs
│   ├── PaymentSystem.PaymentApi/                    # Minimal API, Endpoints, Middleware
│   │   ├── Configurations/
│   │   ├── Middleware/
│   │   ├── Presentation/Endpoints/
│   │   └── Program.cs
│   ├── PaymentSystem.PaymentApi.Application/        # MediatR Handlers, Validators, Behaviors
│   │   ├── Abstractions/                            #   IPaymentRepository, IOutboxRepository, IEventPublisher
│   │   ├── Behaviors/                               #   ValidationBehavior, LoggingBehavior
│   │   ├── Exceptions/                              #   ValidationException, NotFoundException
│   │   ├── Features/Payments/                       #   CreatePayment, GetPayment, GetAllPayments, GetPaymentsByCustomer
│   │   ├── Mappings/
│   │   └── Services/
│   │       └── OutboxProcessor.cs
│   ├── PaymentSystem.PaymentApi.Domain/             # Entities (Payment, OutboxMessage) com domain logic
│   ├── PaymentSystem.PaymentApi.Infra.Data/         # EF Core DbContext, Migrations, Repositories, DatabaseMigrator
│   │   ├── Context/
│   │   │   └── AppDbContext.cs
│   │   ├── Migrations/
│   │   ├── Repositories/
│   │   └── DatabaseMigrator.cs
│   ├── PaymentSystem.PaymentApi.Infra.External/     # RabbitMQ Publisher, EventPublisher, ExceptionLog model
│   │   ├── Messaging/
│   │   │   ├── IRabbitMqPublisher.cs
│   │   │   └── RabbitMqPublisher.cs
│   │   ├── Models/
│   │   └── EventPublisher.cs
│   ├── PaymentSystem.PaymentApi.Infra.IoC/          # Dependency Injection
│   └── PaymentSystem.PaymentWorker/                 # RabbitMQ consumer → MongoDB
│       ├── Models/
│       ├── Services/
│       │   └── PaymentConsumer.cs
│       └── Program.cs
└── tests/
    ├── PaymentSystem.UnitTests/
    │   ├── Behaviors/
    │   ├── Endpoints/
    │   ├── Handlers/
    │   ├── Services/
    │   ├── Validators/
    │   └── Workers/
    └── PaymentSystem.IntegrationTests/
        ├── PaymentApiIntegrationTests.cs
        ├── PaymentConsumerIntegrationTests.cs
        └── TestWebApplicationFactory.cs
```

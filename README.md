# BuyMyHouse — Mortgage Services Platform

A cloud-native proof of concept built on Microsoft Azure that extends a house listing platform into the mortgage market. The system provides REST APIs for managing house listings, customer financial profiles, and an end-to-end mortgage application workflow with automated batch processing and email notifications.

## Tech Stack

| Layer | Technology |
|---|---|
| Backend API | ASP.NET Core 6 Web API |
| Database | Azure SQL Database (Entity Framework Core 7) |
| File Storage | Azure Blob Storage |
| Message Queue | Azure Storage Queues |
| Background Jobs | Azure Functions v4 (isolated worker, .NET 6) |
| Documentation | Swagger / OpenAPI |

## Architecture

```
Client / Swagger
        │
        ▼
  ASP.NET Core Web API
   ┌────┼──────────┐
   ▼    ▼          ▼
Azure  Azure     Azure Storage
 SQL   Blob       Queue
  DB   Storage      │
   ▲                ▼
   └──── Azure Functions ────┐
         • Batch Processing  │
         • Queue Consumer    │
         • Email Sender      │
         └───────────────────┘
```

## Projects

| Project | Description |
|---|---|
| `Domain` | Shared entity models (House, Customer, MortgageApplication, MortgageOffer) |
| `DAL` | Data access layer — EF Core DbContext, migrations, relationship configuration |
| `BuyMyHouse` | ASP.NET Core Web API — REST endpoints, Blob Storage service |
| `BuyMyHouseMortgageFunctions` | Azure Functions — batch mortgage processing, queue consumer, email notifications |

## Getting Started

### Prerequisites

- [.NET 6 SDK](https://dotnet.microsoft.com/download/dotnet/6.0)
- [SQL Server](https://www.microsoft.com/sql-server) (local instance or Azure SQL)
- [Azurite](https://learn.microsoft.com/azure/storage/common/storage-use-azurite) or Azure Storage Emulator (for Blob Storage and Queues)
- [Azure Functions Core Tools v4](https://learn.microsoft.com/azure/azure-functions/functions-run-local) (for running functions locally)

### Setup

1. **Clone the repository**
   ```bash
   git clone <repository-url>
   cd BuyMyHouse-master
   ```

2. **Configure the database connection**

   Update the connection string in `BuyMyHouse/appsettings.json`:
   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Data Source=.;Initial Catalog=BuyMyHouse;Integrated Security=True;TrustServerCertificate=True"
     }
   }
   ```

   And in `BuyMyHouseMortgageFunctions/local.settings.json`:
   ```json
   {
     "Values": {
       "SqlConnectionString": "Data Source=.;Initial Catalog=BuyMyHouse;Integrated Security=True;TrustServerCertificate=True"
     }
   }
   ```

3. **Apply database migrations**
   ```bash
   dotnet ef database update --project DAL --startup-project BuyMyHouse
   ```

4. **Start Azurite** (for local Blob Storage and Queue emulation)
   ```bash
   azurite --silent
   ```

5. **Run the Web API**
   ```bash
   dotnet run --project BuyMyHouse
   ```
   The API will be available at `https://localhost:7xxx` with Swagger UI at `/swagger`.

6. **Run the Azure Functions** (in a separate terminal)
   ```bash
   cd BuyMyHouseMortgageFunctions
   func start
   ```

## API Endpoints

### Houses — `/api/houses`

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/houses` | List available houses |
| `GET` | `/api/houses/all` | List all houses |
| `GET` | `/api/houses/{id}` | Get house by ID |
| `POST` | `/api/houses` | Create a house listing |
| `PUT` | `/api/houses/{id}` | Update a house listing |
| `DELETE` | `/api/houses/{id}` | Delete a house and its image |
| `POST` | `/api/houses/{id}/image` | Upload a house image (multipart/form-data) |

### Customers — `/api/customers`

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/customers` | List all customers |
| `GET` | `/api/customers/{id}` | Get customer by ID |
| `GET` | `/api/customers/{id}/applications` | Get customer's mortgage applications |
| `POST` | `/api/customers` | Register a customer |
| `PUT` | `/api/customers/{id}` | Update customer details |
| `DELETE` | `/api/customers/{id}` | Delete a customer |

### Mortgage Applications — `/api/mortgage-applications`

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/mortgage-applications` | List all applications |
| `GET` | `/api/mortgage-applications/{id}` | Get application by ID |
| `POST` | `/api/mortgage-applications` | Submit a mortgage application |
| `PUT` | `/api/mortgage-applications/{id}/status` | Update application status |
| `GET` | `/api/mortgage-applications/{id}/offer` | View mortgage offer (if not expired) |
| `DELETE` | `/api/mortgage-applications/{id}` | Delete an application |

## Mortgage Workflow

```
Submit Application ──► Queue: UnderReview ──► Nightly Batch (11:59 PM)
                                                     │
                                              ┌──────┴──────┐
                                              ▼             ▼
                                          Approved      Rejected
                                              │             │
                                       Generate Offer  Add Notes
                                              │             │
                                              └──────┬──────┘
                                                     ▼
                                           Morning Email (8:00 AM)
                                                     │
                                              Offer valid 7 days
```

**Eligibility rules applied during batch processing:**
- Annual income must be at least 3x the annual mortgage payment
- Loan amount must not exceed 5x the customer's annual income
- Down payment must be at least 10% of the house price
- Monthly payment must not exceed 35% of monthly income

## Azure Functions

| Function | Trigger | Schedule | Purpose |
|---|---|---|---|
| `ProcessMortgageBatch` | Timer | Daily 11:59 PM | Batch-evaluate pending applications, generate offers |
| `ProcessMortgageQueue` | Queue | On message | Set new applications to `UnderReview` |
| `EmailSender` | Timer | Daily 8:00 AM | Send approval/rejection emails, expiry reminders |

## Database Schema

Four tables with the following relationships:

- **Customer** `1:N` **MortgageApplication** (restrict delete)
- **House** `1:N` **MortgageApplication** (restrict delete)
- **MortgageApplication** `1:1` **MortgageOffer** (cascade delete)

See [DOCUMENTATION.md](DOCUMENTATION.md) for the full entity relationship diagram and field-level details.

## Configuration

### Web API — `appsettings.json`

| Key | Purpose |
|---|---|
| `ConnectionStrings:DefaultConnection` | Azure SQL Database connection |
| `AzureBlobStorage:ConnectionString` | Azure Storage account for images |
| `AzureBlobStorage:ContainerName` | Blob container name (default: `house-images`) |
| `AzureQueues:ConnectionString` | Azure Storage account for queues |

### Azure Functions — `local.settings.json`

| Key | Purpose |
|---|---|
| `AzureWebJobsStorage` | Azure Storage for function runtime and queue triggers |
| `SqlConnectionString` | Azure SQL Database connection |
| `FUNCTIONS_WORKER_RUNTIME` | Must be `dotnet-isolated` |

## Deployment

1. **Azure SQL Database** — Create an instance and run EF Core migrations
2. **Azure Storage Account** — Blob container and queue are created automatically on first use
3. **Azure App Service** — Deploy the Web API (`BuyMyHouse` project)
4. **Azure Functions App** — Deploy the functions project (Consumption or Premium plan)
5. Configure all connection strings in Azure Application Settings / Key Vault

## Security

- Customer financial data encrypted at rest via Azure SQL TDE
- Unique email constraint prevents duplicate accounts
- Restrict-delete foreign keys protect referential integrity
- Offer expiry enforcement at the API level
- All secrets externalized to configuration (no hardcoded credentials)

**Production recommendations:** Azure AD authentication, Key Vault for secrets, managed identities, VNET integration, HTTPS-only enforcement, GDPR compliance endpoints.

## Further Documentation

See [DOCUMENTATION.md](DOCUMENTATION.md) for the complete technical documentation including detailed architecture diagrams, all domain model fields, calculation formulas, function logic, and deployment instructions.

## License

This project is a proof of concept for educational purposes.

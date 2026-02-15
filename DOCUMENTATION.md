# BuyMyHouse - Mortgage Services Platform

## Table of Contents

1. [Overview](#overview)
2. [Architecture](#architecture)
3. [Project Structure](#project-structure)
4. [Domain Models](#domain-models)
5. [Database Design](#database-design)
6. [Web API Endpoints](#web-api-endpoints)
7. [Azure Functions](#azure-functions)
8. [Mortgage Application Workflow](#mortgage-application-workflow)
9. [Azure Services Integration](#azure-services-integration)
10. [Configuration](#configuration)
11. [Security Considerations](#security-considerations)
12. [Deployment](#deployment)

---

## Overview

BuyMyHouse is a proof-of-concept cloud application that extends a house listing platform into the financial services domain, specifically the mortgage market. The system allows customers to browse houses for sale, submit mortgage applications with their financial information, and receive automated mortgage offers via a batch processing pipeline.

The application is built on Microsoft Azure and uses:
- **Azure SQL Database** for relational data storage
- **Azure Blob Storage** for house images
- **Azure Storage Queues** for asynchronous message processing
- **Azure Functions** for batch operations and scheduled email notifications
- **ASP.NET Core Web API** as the backend REST service

There is no frontend — the API is designed to be consumed by any client (web, mobile, or third-party integrations) via standard HTTP/JSON.

---

## Architecture

```
                          ┌──────────────────────┐
                          │   Client / Swagger    │
                          └──────────┬───────────┘
                                     │ HTTP
                          ┌──────────▼───────────┐
                          │   ASP.NET Core Web   │
                          │        API           │
                          │  (BuyMyHouse)        │
                          └──┬──────┬────────┬───┘
                             │      │        │
              ┌──────────────┘      │        └──────────────┐
              │                     │                       │
    ┌─────────▼──────────┐ ┌───────▼────────┐  ┌──────────▼──────────┐
    │  Azure SQL Database│ │  Azure Blob    │  │  Azure Storage      │
    │                    │ │  Storage       │  │  Queue              │
    │  - Houses          │ │  (house-images)│  │  (mortgage-         │
    │  - Customers       │ │                │  │   processing)       │
    │  - MortgageApps    │ └────────────────┘  └──────────┬──────────┘
    │  - MortgageOffers  │                                │
    └────────▲───────────┘                                │
             │                                            │
             │         ┌──────────────────────────────────┘
             │         │
    ┌────────┴─────────▼──────────┐
    │   Azure Functions           │
    │                             │
    │  - ProcessMortgageBatch     │ ← Timer: daily 11:59 PM
    │  - ProcessMortgageQueue     │ ← Queue trigger
    │  - EmailSender              │ ← Timer: daily 8:00 AM
    └─────────────────────────────┘
```

**Data flow:**

1. A customer is created via the API and provides their financial information.
2. A house listing is created via the API. An image can be uploaded to Blob Storage.
3. The customer submits a mortgage application through the API. The API calculates preliminary mortgage figures, stores the application with status `Pending`, and drops a message onto the `mortgage-processing` Azure Storage Queue.
4. The queue-triggered Azure Function picks up the message and sets the application status to `UnderReview`.
5. At the end of each day (11:59 PM), the batch timer function processes all pending/under-review applications, evaluates eligibility, and generates mortgage offers for approved applicants.
6. The next morning at 8:00 AM, the email sender function retrieves all applications processed the previous day and sends notification emails with the outcome (approval + offer details, or rejection).

---

## Project Structure

The solution consists of four projects:

```
BuyMyHouse-master/
├── Domain/                              # Domain entities (shared model library)
│   ├── Customer.cs
│   ├── House.cs
│   ├── MortgageApplication.cs
│   ├── MortgageOffer.cs
│   └── Domain.csproj
│
├── DAL/                                 # Data Access Layer (Entity Framework Core)
│   ├── ApplicationDbContext.cs
│   ├── Migrations/
│   │   ├── 20231024095453_initial.cs
│   │   ├── 20231024223408_UndoInitialMigration.cs
│   │   └── CustomerContextModelSnapshot.cs
│   └── DAL.csproj
│
├── BuyMyHouse/                          # ASP.NET Core Web API
│   ├── Controllers/
│   │   ├── HouseController.cs
│   │   ├── CustomerController.cs
│   │   └── MortgageApplicationController.cs
│   ├── Services/
│   │   └── BlobStorageService.cs
│   ├── Program.cs
│   ├── appsettings.json
│   └── BuyMyHouse.csproj
│
├── BuyMyHouseMortgageFunctions/         # Azure Functions (isolated worker)
│   ├── ProccessMortgage.cs              # Batch + queue processing
│   ├── EmailSender.cs                   # Morning email notifications
│   ├── Program.cs
│   ├── host.json
│   ├── local.settings.json
│   └── BuyMyHouseMortgageFunctions.csproj
│
└── 646052_M-AbouDaher_BuyMyHouse.sln   # Solution file
```

### Project Dependencies

```
BuyMyHouse (Web API)
  └── references → DAL, Domain

BuyMyHouseMortgageFunctions (Azure Functions)
  └── references → DAL, Domain

DAL (Data Access Layer)
  └── references → Domain

Domain (Entities)
  └── no dependencies
```

---

## Domain Models

### House

Represents a property listed for sale.

| Property | Type | Description |
|---|---|---|
| `HouseId` | `int` | Primary key, auto-increment |
| `Address` | `string` | Full address of the property (required, max 500 chars) |
| `Price` | `decimal(18,2)` | Listing price |
| `Description` | `string` | Property description (max 2000 chars) |
| `ImageUrl` | `string?` | URL to the house image stored in Azure Blob Storage |
| `Bedrooms` | `int` | Number of bedrooms |
| `Bathrooms` | `int` | Number of bathrooms |
| `SquareMeters` | `double` | Total area in square meters |
| `IsAvailable` | `bool` | Whether the house is still available (default: `true`) |
| `ListedDate` | `DateTime` | Date the property was listed (default: UTC now) |

**Navigation:** One house can have many `MortgageApplications`.

### Customer

Represents a prospective buyer and mortgage applicant.

| Property | Type | Description |
|---|---|---|
| `CustomerId` | `int` | Primary key, auto-increment |
| `FirstName` | `string` | First name (required, max 100 chars) |
| `LastName` | `string` | Last name (required, max 100 chars) |
| `Email` | `string` | Email address (required, max 256 chars, unique index) |
| `PhoneNumber` | `string?` | Contact phone number |
| `AnnualIncome` | `decimal(18,2)` | Customer's gross annual income |
| `MonthlyExpenses` | `decimal(18,2)` | Customer's total monthly expenses |
| `EmploymentStatus` | `string?` | Current employment status |
| `DateOfBirth` | `DateTime` | Date of birth |
| `CreatedDate` | `DateTime` | Account creation date (default: UTC now) |

**Navigation:** One customer can have many `MortgageApplications`.

### MortgageApplication

Represents a customer's application for a mortgage on a specific house.

| Property | Type | Description |
|---|---|---|
| `ApplicationId` | `int` | Primary key, auto-increment |
| `HouseId` | `int` | Foreign key to `House` |
| `CustomerId` | `int` | Foreign key to `Customer` |
| `LoanAmount` | `decimal(18,2)` | Calculated loan amount (house price minus down payment) |
| `InterestRate` | `decimal(5,2)` | Assigned annual interest rate (%) |
| `MonthlyPayment` | `decimal(18,2)` | Calculated monthly repayment amount |
| `LoanTermYears` | `int` | Loan duration in years (default: 30) |
| `DownPayment` | `decimal(18,2)` | Down payment amount |
| `Status` | `MortgageApplicationStatus` | Current status (see enum below) |
| `ApplicationDate` | `DateTime` | Date application was submitted |
| `ProcessedDate` | `DateTime?` | Date application was processed by batch |
| `OfferExpiryDate` | `DateTime?` | When the generated offer expires |
| `Notes` | `string?` | Processing notes (e.g., rejection reason) |

**Navigation:** References one `House`, one `Customer`, and optionally one `MortgageOffer`.

**Status Enum (`MortgageApplicationStatus`):**

| Value | Meaning |
|---|---|
| `Pending` | Submitted, awaiting processing |
| `UnderReview` | Picked up from queue, being reviewed |
| `Approved` | Passed eligibility checks |
| `Rejected` | Failed eligibility checks |
| `OfferSent` | Approval email with offer details sent to customer |
| `Accepted` | Customer accepted the mortgage offer |
| `Expired` | Offer expired without acceptance |

### MortgageOffer

Represents a generated mortgage offer tied to an approved application.

| Property | Type | Description |
|---|---|---|
| `OfferId` | `int` | Primary key, auto-increment |
| `ApplicationId` | `int` | Foreign key to `MortgageApplication` (one-to-one) |
| `OfferedLoanAmount` | `decimal(18,2)` | Offered loan amount |
| `OfferedInterestRate` | `decimal(5,2)` | Offered annual interest rate (%) |
| `OfferedMonthlyPayment` | `decimal(18,2)` | Offered monthly payment |
| `OfferedTermYears` | `int` | Offered loan term in years |
| `TotalRepaymentAmount` | `decimal(18,2)` | Total amount to be repaid over the loan term |
| `OfferDate` | `DateTime` | Date the offer was generated |
| `ExpiryDate` | `DateTime` | Date the offer expires (default: 7 days from generation) |
| `IsAccepted` | `bool` | Whether the customer accepted the offer (default: `false`) |
| `OfferDocumentUrl` | `string?` | URL to a stored offer document (future use) |

---

## Database Design

### Entity Relationship Diagram

```
┌──────────────┐       ┌─────────────────────┐       ┌──────────────┐
│   Customer   │       │ MortgageApplication │       │    House     │
├──────────────┤       ├─────────────────────┤       ├──────────────┤
│ CustomerId PK│──1:N──│ CustomerId FK       │──N:1──│ HouseId PK   │
│ FirstName    │       │ ApplicationId PK    │       │ Address      │
│ LastName     │       │ HouseId FK          │       │ Price        │
│ Email (UQ)   │       │ LoanAmount          │       │ Description  │
│ AnnualIncome │       │ InterestRate        │       │ ImageUrl     │
│ MonthlyExp.  │       │ MonthlyPayment      │       │ Bedrooms     │
│ ...          │       │ Status              │       │ Bathrooms    │
└──────────────┘       │ ...                 │       │ SquareMeters │
                       └─────────┬───────────┘       │ IsAvailable  │
                                 │                   └──────────────┘
                                 │ 1:1
                       ┌─────────▼───────────┐
                       │   MortgageOffer     │
                       ├─────────────────────┤
                       │ OfferId PK          │
                       │ ApplicationId FK(UQ)│
                       │ OfferedLoanAmount   │
                       │ OfferedInterestRate │
                       │ OfferedMonthlyPay.  │
                       │ TotalRepaymentAmt   │
                       │ ExpiryDate          │
                       │ IsAccepted          │
                       └─────────────────────┘
```

### Key Constraints

- **Customer → MortgageApplication**: One-to-many, `ON DELETE RESTRICT` (cannot delete a customer with existing applications)
- **House → MortgageApplication**: One-to-many, `ON DELETE RESTRICT` (cannot delete a house with existing applications)
- **MortgageApplication → MortgageOffer**: One-to-one, `ON DELETE CASCADE` (deleting an application removes its offer)
- **Customer.Email**: Unique index to prevent duplicate accounts
- All decimal financial fields use `decimal(18,2)` precision; interest rates use `decimal(5,2)`

---

## Web API Endpoints

Base URL: `https://<host>/api`

### Houses (`/api/houses`)

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/houses` | Get all available houses (`IsAvailable = true`) |
| `GET` | `/api/houses/all` | Get all houses including unavailable ones |
| `GET` | `/api/houses/{id}` | Get a specific house by ID |
| `POST` | `/api/houses` | Create a new house listing |
| `PUT` | `/api/houses/{id}` | Update an existing house listing |
| `DELETE` | `/api/houses/{id}` | Delete a house (also removes its Blob Storage image) |
| `POST` | `/api/houses/{id}/image` | Upload a house image to Azure Blob Storage (multipart form) |

**Image Upload** accepts `IFormFile` via multipart/form-data. The image is stored in the `house-images` Azure Blob Storage container, and the resulting URL is saved to the house's `ImageUrl` field. Uploading a new image automatically deletes the previous one.

### Customers (`/api/customers`)

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/customers` | Get all customers |
| `GET` | `/api/customers/{id}` | Get a specific customer by ID |
| `GET` | `/api/customers/{id}/applications` | Get all mortgage applications for a customer (includes house and offer data) |
| `POST` | `/api/customers` | Register a new customer with financial information |
| `PUT` | `/api/customers/{id}` | Update customer information |
| `DELETE` | `/api/customers/{id}` | Delete a customer |

### Mortgage Applications (`/api/mortgage-applications`)

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/mortgage-applications` | Get all applications (includes house, customer, and offer data) |
| `GET` | `/api/mortgage-applications/{id}` | Get a specific application with all related data |
| `POST` | `/api/mortgage-applications` | Submit a new mortgage application |
| `PUT` | `/api/mortgage-applications/{id}/status` | Update application status manually |
| `GET` | `/api/mortgage-applications/{id}/offer` | Get the mortgage offer for an application (returns 400 if expired) |
| `DELETE` | `/api/mortgage-applications/{id}` | Delete an application |

**POST /api/mortgage-applications** performs the following automatically:
1. Validates that the referenced house exists and is available
2. Validates that the referenced customer exists
3. Calculates the down payment (defaults to 20% of house price if not provided)
4. Calculates the loan amount (`house price - down payment`)
5. Determines the interest rate based on the customer's income-to-loan ratio
6. Computes the monthly payment using the standard amortization formula
7. Saves the application with `Pending` status
8. Sends a message to the `mortgage-processing` Azure Storage Queue for async pickup

**Interest Rate Calculation:**

| Income-to-Loan Ratio | Rate |
|---|---|
| Loan ≤ 3x income | 3.5% |
| Loan ≤ 4x income | 4.0% |
| Loan ≤ 5x income | 4.5% |
| Loan > 5x income | 5.0% |

**Monthly Payment Formula (standard amortization):**

```
M = P × [r(1+r)^n] / [(1+r)^n - 1]

Where:
  M = monthly payment
  P = loan amount
  r = monthly interest rate (annual rate / 12)
  n = total number of payments (years × 12)
```

---

## Azure Functions

The functions project runs as an **Azure Functions v4 isolated worker** on .NET 6. It connects to the same Azure SQL Database as the Web API through Entity Framework Core.

### ProcessMortgageBatch (Timer Trigger)

- **Schedule:** `0 59 23 * * *` — runs daily at 11:59 PM UTC
- **Purpose:** End-of-day batch processing of all pending mortgage applications
- **Logic:**
  1. Queries all `MortgageApplication` records with `Status = Pending` (includes related `Customer` and `House` data)
  2. For each application, runs four eligibility rules:
     - Annual income must be at least 3x the annual mortgage payment
     - Loan amount must not exceed 5x the customer's annual income
     - Down payment must be at least 10% of the house price
     - Monthly payment must not exceed 35% of monthly income
  3. **If approved:** Sets status to `Approved`, generates a `MortgageOffer` with a 7-day expiry window
  4. **If rejected:** Sets status to `Rejected`, adds a note explaining the failure
  5. Saves all changes in a single database transaction

### ProcessMortgageQueue (Queue Trigger)

- **Queue:** `mortgage-processing` (connection: `AzureWebJobsStorage`)
- **Purpose:** Handles individual application messages sent by the Web API immediately after submission
- **Logic:**
  1. Deserializes the queue message to extract the `ApplicationId`
  2. Loads the application from the database
  3. If the application is still `Pending`, updates the status to `UnderReview`
  4. This provides real-time status feedback to the customer before the nightly batch runs

### EmailSender (Timer Trigger)

- **Schedule:** `0 0 8 * * *` — runs daily at 8:00 AM UTC
- **Purpose:** Send morning email notifications to customers about their mortgage application outcomes
- **Logic:**
  1. Queries all applications where `ProcessedDate` falls within the previous day
  2. For each **approved** application with an offer:
     - Composes an email with full offer details (loan amount, rate, monthly payment, term, total repayment, expiry date)
     - Updates status from `Approved` to `OfferSent`
  3. For each **rejected** application:
     - Composes an email with the rejection reason
  4. Additionally queries for offers expiring tomorrow and sends reminder notifications
  5. In the current proof of concept, emails are logged rather than sent via an external service. In production, this would integrate with SendGrid, Azure Communication Services, or a similar email provider.

---

## Mortgage Application Workflow

The complete lifecycle of a mortgage application:

```
Customer submits application via POST /api/mortgage-applications
    │
    ├── API validates house exists and is available
    ├── API validates customer exists
    ├── API calculates loan amount, interest rate, monthly payment
    ├── API saves application with Status = Pending
    └── API sends message to Azure Storage Queue
                │
                ▼
    Queue-triggered function (ProcessMortgageQueue)
    sets Status = UnderReview
                │
                ▼
    End-of-day batch function (ProcessMortgageBatch) at 11:59 PM
    evaluates eligibility rules
                │
        ┌───────┴───────┐
        ▼               ▼
    APPROVED         REJECTED
    │                │
    ├─ Generate      ├─ Set Status = Rejected
    │  MortgageOffer │  Add rejection notes
    ├─ Set Status    │
    │  = Approved    │
    └───────┬────────┘
            │
            ▼
    Morning email function (EmailSender) at 8:00 AM
            │
        ┌───┴───┐
        ▼       ▼
    Approval  Rejection
    email     email
    with      sent
    offer
    details
    │
    ├─ Status = OfferSent
    │
    ▼
    Customer reviews offer (valid for 7 days)
            │
        ┌───┴───┐
        ▼       ▼
    Accepted  Expired
    (via API) (automatic)
```

---

## Azure Services Integration

### Azure SQL Database

- Used by both the Web API and Azure Functions through a shared `ApplicationDbContext` (Entity Framework Core)
- The Web API reads the connection string from `appsettings.json` → `ConnectionStrings:DefaultConnection`
- Azure Functions read the connection string from the `SqlConnectionString` environment variable (set in `local.settings.json` for local development, or Application Settings in Azure)
- Configured with `TrustServerCertificate=True` for development; in production, use managed identities or proper certificate validation

### Azure Blob Storage

- Container: `house-images` (created automatically on first use with public blob access)
- The `BlobStorageService` in the Web API handles upload and delete operations
- Each uploaded image gets a GUID-prefixed filename to prevent collisions
- Images are served directly via their public Blob URL stored in `House.ImageUrl`
- Connection string configured in `appsettings.json` → `AzureBlobStorage:ConnectionString`
- For local development, uses the Azure Storage Emulator (`UseDevelopmentStorage=true`)

### Azure Storage Queues

- Queue name: `mortgage-processing` (created automatically on first use)
- Messages are Base64-encoded JSON containing `ApplicationId` and `Timestamp`
- The Web API sends messages when a new application is submitted
- The Azure Functions project consumes messages via the `QueueTrigger` binding
- Connection string shared via `AzureWebJobsStorage` in function settings
- If the queue is unavailable, the API logs a warning and continues (non-blocking)

---

## Configuration

### Web API — `appsettings.json`

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "<Azure SQL connection string>"
  },
  "AzureBlobStorage": {
    "ConnectionString": "<Azure Storage connection string>",
    "ContainerName": "house-images"
  },
  "AzureQueues": {
    "ConnectionString": "<Azure Storage connection string>"
  }
}
```

### Azure Functions — `local.settings.json`

```json
{
  "IsEncrypted": false,
  "Values": {
    "AzureWebJobsStorage": "<Azure Storage connection string>",
    "FUNCTIONS_WORKER_RUNTIME": "dotnet-isolated",
    "SqlConnectionString": "<Azure SQL connection string>"
  }
}
```

For local development, both projects use `UseDevelopmentStorage=true` for storage (requires Azurite or Azure Storage Emulator) and a local SQL Server instance.

---

## Security Considerations

- **Data protection:** Customer financial data (income, expenses) is stored in Azure SQL Database with encryption at rest enabled by default in Azure
- **Unique email constraint:** Prevents duplicate customer accounts at the database level
- **Restrict delete behavior:** Foreign key relationships use `ON DELETE RESTRICT` to prevent accidental deletion of customers or houses that have associated mortgage applications
- **Offer expiry:** Mortgage offers have a configurable expiry window (7 days). The API rejects access to expired offers
- **Queue message encoding:** Messages are Base64-encoded before being sent to Azure Storage Queues
- **Non-blocking queue:** If the queue service is unavailable, the API still saves the application and logs a warning instead of failing the request
- **JSON serialization safety:** Cycle-safe reference handling is enabled to prevent infinite loops from navigation properties
- **No secrets in code:** All connection strings are externalized to configuration files or environment variables

**Production recommendations:**
- Enable Azure Active Directory authentication on the SQL Database
- Use Azure Key Vault for managing connection strings and secrets
- Add API authentication/authorization (e.g., Azure AD B2C, JWT bearer tokens)
- Enable HTTPS-only on all endpoints
- Configure Azure SQL firewall rules and virtual network service endpoints
- Use managed identities instead of connection string credentials where possible
- Enable Azure SQL Transparent Data Encryption (TDE) and audit logging
- Comply with GDPR by implementing data export and right-to-deletion endpoints for customer data

---

## Deployment

### Web API

Deploy to **Azure App Service**:
1. Create an Azure App Service (Windows or Linux, .NET 6 runtime)
2. Configure Application Settings with the production connection strings
3. Deploy via Visual Studio Publish, Azure CLI, or CI/CD pipeline (GitHub Actions / Azure DevOps)

### Azure Functions

Deploy to **Azure Functions**:
1. Create an Azure Functions App (Consumption or Premium plan, .NET 6 isolated runtime)
2. Configure Application Settings:
   - `AzureWebJobsStorage`: Azure Storage account connection string
   - `SqlConnectionString`: Azure SQL Database connection string
3. Deploy via Visual Studio Publish, Azure Functions Core Tools, or CI/CD pipeline

### Database

1. Create an Azure SQL Database instance
2. Run EF Core migrations to create the schema:
   ```bash
   dotnet ef database update --project DAL --startup-project BuyMyHouse
   ```
3. Configure firewall rules to allow access from the App Service and Functions App

### Storage

1. Create an Azure Storage Account
2. The `house-images` blob container and `mortgage-processing` queue are created automatically by the application on first use
3. Configure CORS on the storage account if images need to be accessed from a web frontend in the future

---

## Monitoring and Scaling

- **Application Insights** is configured in the Azure Functions `host.json` for telemetry, request tracing, and exception logging
- Enable Application Insights on the App Service for the Web API as well
- Azure SQL Database supports elastic scaling — start with a Basic/Standard tier and scale up based on DTU usage
- Azure Functions on the Consumption plan scale automatically based on queue depth and timer triggers
- Azure Blob Storage scales automatically with no configuration required
- Set up Azure Monitor alerts for failed requests, high latency, database DTU thresholds, and function execution failures

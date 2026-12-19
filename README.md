# Stocka ERP

### Multi-Organization & Multi-Branch ERP System

[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-MVC-512BD4?logo=dotnet)](https://learn.microsoft.com/aspnet/core)
[![SQL Server](https://img.shields.io/badge/Database-SQL%20Server-CC2927?logo=microsoftsqlserver)](https://www.microsoft.com/sql-server)
[![Status](https://img.shields.io/badge/Status-In%20Progress-orange)]()

Stocka is an ERP system that helps small and medium-sized retail businesses manage their daily operations from one place: products, stock, purchasing, sales, and accounting records.

> **Status:** Stocka is a rebuild of an earlier project, with a new architecture and a new user interface. It is under active development, and not every module is complete. See [Modules](#modules) for the current picture.

---

## Why Stocka?

Many small and medium businesses run their day-to-day work on Excel or Access sheets: sales, purchases, suppliers, stock levels, even daily journal entries. This works until it doesn't. Data gets duplicated, nothing is validated, reports are built by hand, and the numbers are hard to trust.

Stocka replaces those sheets for the retail side of the business: buying, storing, and selling goods. It puts everything in one stable system, with clear reports, and without requiring users to know Excel or Access to manage it.

Stocka is not meant to replace every spreadsheet. Some domains are large or flexible enough that they deserve their own dedicated application. Stocka focuses on the operations that most retail businesses share.

Main goals:

- Manage multiple organizations from one account.
- Manage several branches within each organization.
- Keep each organization's data fully separated from the others.
- Cover products, inventory, purchasing, sales, and accounting in one place.
- Stay simple to use and easy to grow as business needs change.

---

## Modules

| Module | Description | Status |
|---|---|---|
| Identity | User accounts and authentication | TBD |
| Organization | Organizations, branches, and memberships | TBD |
| Catalog | Products and product categories | TBD |
| Inventory | Stock, warehouses, batches, and stock movements | TBD |
| Purchasing | Purchase operations and received items | TBD |
| Sales | Sales operations and POS | TBD |
| Accounting | Financial records and transactions | TBD |
| Income & Expenses | Business income and expense tracking | TBD |

> Status values will be filled in as the rebuild progresses (Planned / In Progress / Done).

---

## Architecture & Design

Stocka is a **Modular Monolith**. The system is divided into modules by business responsibility, and everything runs as one deployable application.

Each module is a complete Clean Architecture on its own:

```text
Module/
├── Domain/           Entities, value objects, domain rules
├── Application/      Use cases (commands/queries), repository interfaces
├── Infrastructure/   EF Core, Dapper, database access
└── Contracts/        Public interfaces and DTOs for other modules
```

### Overview

```mermaid
flowchart TB
    User([User])
    MVC[ASP.NET Core MVC]

    subgraph Modules["Business Modules"]
        Identity[Identity]
        Organization[Organization]
        Catalog[Catalog]
        Inventory[Inventory]
        Purchasing[Purchasing]
        Sales[Sales]
        Accounting[Accounting]
    end

    Contracts[Module Contracts]
    Database[(SQL Server)]

    User --> MVC
    MVC --> Modules
    Modules --> Contracts
    Modules --> Database
```

*The diagram shows the architectural direction. Module implementation is still in progress.*

### Main Design Approaches

| Approach | Purpose |
|---|---|
| Modular Monolith | Separate the system into independent business modules |
| Clean Architecture | Keep business logic independent from infrastructure |
| Domain-Driven Design | Organize the domain around business concepts |
| CQRS | Separate write operations from read operations |
| MediatR | Dispatch application commands and queries |

### Communication Between Modules

Modules never access each other's internals. Each module exposes a **Contracts** layer that contains:

- **Interfaces** describing what the module offers to others. They are implemented in the module's own Application layer.
- **DTOs** returned by those interfaces.

When a module needs something from another module, it depends only on that module's Contracts, and the implementation is resolved through dependency injection. It cannot see the other module's Domain, Application, or Infrastructure code.

```mermaid
flowchart LR
    Sales[Sales module] -->|depends on| InvContracts[Inventory.Contracts]
    InvApp[Inventory.Application] -.->|implements| InvContracts
```

---

## Organization & Access Model

Stocka is multi-tenant. The **organization** is the boundary that separates one business's data from another's.

- **Organization:** a business using Stocka.
- **Branch:** a branch that belongs to an organization.
- **Organization Membership:** connects a user account to an organization and defines the user's role there. A user can belong to more than one organization, with a different role in each.
- **Party:** shared information about a person or business contact.
- **Party Organization:** connects a party to an organization for business purposes.

This model separates user permissions from business relationships. For example, a user may be an employee in one organization while being a customer in another.

### Tenant Isolation

Everything a business owns is tied to a specific organization: products, categories, people, warehouses, batches, stock movements, purchases, and sales. Data from one organization is never meant to be visible to another.

The active user, organization, branch, and roles are resolved per request through dependency injection, so use cases do not need to pass them around manually.

Read queries require the organization id as a mandatory parameter, and each query includes it in its SQL filter. Write operations load tracked entities and modify them through EF Core.

---

## Data Access (CQRS)

Reads and writes use separate repositories and separate tools:

| Side | Tool | Used for |
|---|---|---|
| Write | Entity Framework Core | Create, update, delete, and loading tracked entities to modify them |
| Read | Dapper | All queries, lists, lookups, and reports |

- **Write repositories** work with domain entities. Simple lookups there exist only to support modifying an entity.
- **Read repositories** are organized per table (or per report). Each has a shared base `SELECT`, and every query is defined in one place and reused wherever it is needed. Use cases do not contain SQL.

---

## Technology Stack

| Area | Technologies |
|---|---|
| Language | C# |
| Framework | .NET 10 |
| Web Application | ASP.NET Core MVC |
| Writes | Entity Framework Core |
| Reads | Dapper |
| Database | SQL Server |
| Object storage | RustFS (S3-compatible) |
| Application Flow | MediatR |
| Validation | FluentValidation |
| Authentication | ASP.NET Core Identity (cookies) for MVC; JWT planned for the future API |
| Authorization | Role-Based Access Control (RBAC) |

---

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (for running without Docker)
- [Node.js 22+](https://nodejs.org/) (for the Tailwind CSS build)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (for the containerized setup)

### Option A — Run everything with Docker (recommended)

The Compose stack is one group named **Stocka ERP** (`stocka-erp`) that starts
three services together and stops them together: **SQL Server**, **RustFS**
(S3-compatible object storage for product images), and the **Stocka MVC app**.

1. Copy the environment file and edit the secrets:

   ```bash
   cp .env.example .env
   # then edit .env: set MSSQL_SA_PASSWORD, RUSTFS_ACCESS_KEY, RUSTFS_SECRET_KEY, JWT_SECRET_KEY
   ```

2. Build and start the stack:

   ```bash
   docker compose up --build
   ```

3. Open the application:

   | Service | URL |
   |---|---|
   | Stocka MVC app | http://localhost:8080 |
   | RustFS console | http://localhost:9001 |
   | SQL Server | localhost:1433 |

   The app runs in `Production` and serves plain HTTP on port `8080`; terminate
   TLS at an upstream proxy before exposing it publicly. Database migrations run
   automatically on startup (`Database__AutoMigrate=true`).

To stop the stack (data is kept in named volumes):

```bash
docker compose down          # stops containers, keeps volumes
docker compose down -v       # stops containers and deletes all data
```

### Option B — Run locally

1. Start a SQL Server instance (LocalDB, a local install, or the Compose
   `sqlserver` service), then point the connection strings in
   `src/Hosts/Stocka.MVC/appsettings.Development.json` at it.

2. (Optional) Start RustFS for product-image storage:

   ```bash
   docker compose up -d rustfs
   ```

   Without it, the app falls back to storing images on the local disk.

3. Restore and run:

   ```bash
   dotnet restore
   cd src/Hosts/Stocka.MVC
   dotnet run
   ```

Note: in `Development` the app opens a native **Photino** desktop window in
addition to the web server. Inside a container the window is disabled and the
app runs headless.

### Configuration reference

The relevant settings, all overridable through environment variables
(use `__` for nesting, e.g. `ConnectionStrings__DefaultConnection`):

| Setting | Purpose | Default |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | Catalog + Inventory database | LocalDB |
| `ConnectionStrings__IdentityConnection` | Identity database | LocalDB |
| `ConnectionStrings__OrganizationConnection` | Organization database | LocalDB |
| `Storage__ServiceUrl` | S3/RustFS endpoint the app uses | empty (local-disk fallback) |
| `Storage__AccessKey` / `Storage__SecretKey` | RustFS credentials | empty |
| `Storage__BucketName` | Bucket for product images | `stocka` |
| `Storage__PublicBaseUrl` | Browser-facing storage URL | `ServiceUrl` |
| `Jwt__SecretKey` | JWT signing key | dev value |
| `Database__AutoMigrate` | Apply EF migrations on startup | `true` in Docker/Development |
| `Hosting__UseHttpsRedirection` | Redirect HTTP → HTTPS | `true` locally, `false` in Docker |
| `Hosting__UseSecureCookies` | Force `Secure` auth cookies | `true` locally, `false` in Docker |
| `Hosting__EnableDesktopWindow` | Open the Photino window | `true` in Development only |

### Production notes

- Terminate TLS at a reverse proxy / load balancer and forward the
  `X-Forwarded-*` headers, then set `Hosting__UseSecureCookies=true`.
- Replace every default secret (`MSSQL_SA_PASSWORD`, `JWT_SECRET_KEY`,
  `RUSTFS_ACCESS_KEY`, `RUSTFS_SECRET_KEY`) with strong, unique values.
- Use a least-privileged SQL login instead of `sa`, and a persistent,
  backed-up volume for SQL Server data.


---

## Project Structure

A simplified view of the intended structure:

```text
Stocka/
│
├── Modules/
│   ├── Identity/
│   │   ├── Domain/
│   │   ├── Application/
│   │   ├── Infrastructure/
│   │   └── Contracts/
│   │
│   ├── Organization/
│   ├── Catalog/
│   ├── Inventory/
│   ├── Purchasing/
│   ├── Sales/
│   └── Accounting/
│
├── Hosts/
│   └── Stocka.MVC/
│
└── README.md
```

*The actual structure may change during development.*

---

## Testing

Automated tests are planned. Each module will have its own tests that cover only that module's behavior.

*TODO: add test instructions once tests exist.*

---

## Screenshots

*Screenshots of the new interface will be added here once the UI is ready.*

<!-- TODO: add screenshots, e.g. ![Dashboard](docs/images/dashboard.png) -->

---

## Roadmap

- Complete the core business modules.
- Improve inventory and warehouse workflows.
- Add automated tests for each module.
- Add an ASP.NET Core Web API as another entry point (JWT authentication).
- Build a separate frontend with Next.js and TypeScript.
- Improve the Docker development and deployment setup (TLS terminator, CI image build).
- Consider EF Core global query filters as an additional safety layer for write operations.

The API and the separate frontend are not part of the current MVC application yet.

---

## License

*A license will be added here later.*

<!-- TODO: add a LICENSE file and update this section -->

---

## Author

**Fady Fayez**

Junior Full-Stack .NET Developer

- GitHub: [FadiFayezDev](https://github.com/FadiFayezDev)
- LinkedIn: [FadyFayezDev](https://www.linkedin.com/in/fadyfayezdev/)

---

*Stocka is an independent project. The current version is a rebuild of an earlier implementation and is still in progress.*

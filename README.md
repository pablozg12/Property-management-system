# Property management system

A web system for managing rental properties. It handles user accounts and contains the rules that track which client rents each property, how much they owe and what they have paid.

## Technologies

- ASP.NET Core MVC on .NET 10
- Entity Framework Core 9
- MySQL 8 or MariaDB
- Razor and Bootstrap 5
- xUnit and SQLite for testing
- GitHub Actions to run the tests on every pull request

## Architecture

The system is a monolithic application organized in layers, following the MVC pattern. Each layer has a single responsibility.

```mermaid
flowchart TD
    N[Browser] --> A[Authentication and permissions]
    A --> C[Controllers]
    C --> V[Views]
    V --> N
    C --> S[Services]
    S --> D[Entity Framework Core]
    D --> B[(MySQL)]
    T[Hourly debt update] --> D
```

| Layer | Folder | Responsibility |
|---|---|---|
| Presentation | `Views`, `Pages`, `wwwroot` | Screens, styles and images |
| Control | `controllers` | Receive requests and validate forms |
| Screen data | `viewModels` | Define the data that screens send and receive |
| Business | `services` | Apply the system rules |
| Data access | `data`, `Migrations` | Connect to the database and define its tables |
| Entities | `models` | Represent the stored data |

### Request flow

1. The browser sends a request.
2. The system checks the user's session and permissions.
3. The controller validates the received data.
4. The service applies the business rules.
5. Entity Framework Core reads or saves the data in MySQL.
6. The view displays the result.

## Modules

### Access and profile

Login, logout and access to the user's own profile, with three account types: superadministrator, administrator and client. Passwords are stored hashed, and sessions last 8 hours. A session ends on the next request if the account is deactivated or its role or password changes.

| Action | Superadministrator | Administrator | Client |
|---|---|---|---|
| Manage administrators | Yes | No | No |
| Register and edit clients, and view their INE | Yes | Own business | No |
| Add and edit properties | Yes | Own business | No |
| Register, edit and cancel rents, and settle deposits | Yes | Own business | No |
| Transfer properties and assign clients to other administrators | Yes | No | No |
| Delete clients and properties without rents | Yes | No | No |

### Businesses

Each administrator runs a separate business. Every property belongs to one administrator, who only sees that property, its rents and the clients registered by them or renting from them. The debt they see only includes their own rents. The superadministrator sees everything and can transfer a property, along with its rents and tenants, to another administrator.

These limits are query filters in `data/ApplicationDBContext.cs`, so they apply to every query. Code that needs to see all the data, such as the login or the total debt, must call `IgnoreQueryFilters`.

A client has a single account and can rent from several administrators. While a client belongs to more than one business, only the superadministrator can edit their data.

### Users

Clients can create their own account from the login screen; until they contact a business, only the superadministrator sees them. Login and sign-up accept up to 10 attempts per minute from the same address.

Creation, listing and editing of clients and administrators. Administrators can be deactivated but not deleted, and there is always at least one active superadministrator. Email addresses must be unique.

Registering a client requires photos of both sides of their INE (official ID). They are encrypted and stored in `PropertyManagement/id-documents`, outside the public folders and the repository. Only administrators can open them, and each access is logged. The encryption keys are managed by ASP.NET and stored outside the project (on Windows, in `%LOCALAPPDATA%\ASP.NET\DataProtection-Keys`): without them, the photos cannot be recovered.

### Properties

Registration of properties with their monthly payment and availability. A property with registered rents cannot be deleted.

### Buildings

A building groups apartments and has no price: each apartment has its own price, availability and rents. Every apartment belongs to a building and to its owner, so transferring a building moves all its apartments. Apartments without a chosen building go to one named "Sin edificio". Houses and commercial spaces do not belong to a building. A building with apartments cannot be deleted.

There is a single form for every property. Choosing the "Departamento" type registers the building together with its apartments.

### Rents

Links a client to a property for a minimum period of 1, 3 or 6 months, chosen in the contract. A rent cannot start before today. The first payment is the first month plus a deposit; every other month, the client pays only the monthly amount. Each property can only have one active rent, and each client can only have one with each administrator. Clients marked as unavailable cannot start one. When a rent ends, the property becomes available again.

### Deposits

The deposit equals one monthly payment, does not count toward the debt and is not used until the rent is cancelled. If the rent is cancelled before the minimum period, the client loses it. After that period, the property is evaluated and any damage, electricity, water and cleaning costs are deducted; the rest is returned to the client. If the costs exceed the deposit, the difference is added to the client's debt.

### Payments and debts

A client's debt is the sum of the monthly charges, plus any costs not covered by the deposit, minus the payments. Each month is charged in advance, on the same day of the month the rent started. Partial and advance payments are accepted, up to the contract total. A negative debt means the client has credit.

## Project status

| Module | Business rules | Screens |
|---|---|---|
| Access and profile | Done | Done |
| Users | Done | Done |
| Properties | Done | Done |
| Buildings | Done | Done |
| Rents | Done | Done |
| Deposits | Done | Done |
| Payments and debts | Done | Pending |
| Reports | Pending | Pending |

## Installation

### Requirements

- .NET 10 SDK
- MySQL 8 or MariaDB, running

### 1. Download the project

```bash
git clone https://github.com/pablozg12/Property-management-system.git
cd Property-management-system/PropertyManagement
```

### 2. Configure the environment

Create a `.env` file in the `PropertyManagement` folder, based on `.env.example`:

```text
DB_SERVER=localhost
DB_NAME=property_db
DB_PORT=3306
DB_USER=your_user
DB_PASSWORD=your_password
ADMIN_EMAIL=
ADMIN_PASSWORD=
```

`ADMIN_EMAIL` and `ADMIN_PASSWORD` create the first administrator, a superadministrator, on startup if there is none yet. The password must have at least 8 characters. Remove `ADMIN_PASSWORD` from the file after the first run.

### 3. Create the database

```bash
dotnet tool install --global dotnet-ef --version "10.*"
dotnet restore
dotnet ef database update
```

Run the last command again after downloading changes that include new migrations.

### 4. Run the application

```bash
dotnet run
```

The application will be available at http://localhost:5136.

## Tests

Run this command from the repository root. It does not need MySQL or the `.env` file.

```bash
dotnet test PropertyManagement.Tests
```

## Other commands

From the `PropertyManagement` folder:

| Command | Purpose |
|---|---|
| `dotnet build` | Build the project |
| `dotnet clean` | Delete the build files |
| `dotnet watch` | Run the application and apply changes while you work |
| `dotnet ef database drop` | Delete the database and all its data |

## Author
Pablo Zamora
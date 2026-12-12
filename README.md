# Propertyhub_devops_lab
Hands-on DevOps project covering Linux, CI/CD, Azure migration, Microsoft Fabric, monitoring and troubleshooting

## About This Project
This is my personal hands-on DevOps learning project.

## Project Goals
- Build a property management web application.
- Learn Git and GitHub.
- Implement CI/CD using GitHub Actions.
- Deploy applications to Linux servers.
- Practise Docker and Kubernetes.
- Learn monitoring and troubleshooting.
- Simulate on-premises infrastructure.
- Migrate applications to Microsoft Azure.
- Implement Azure Key Vault.
- Build Microsoft Fabric data pipelines.
- Practise Bronze, Silver and Gold transformations.

## Learning Approach
Build → Deploy → Test → Break → Troubleshoot → Fix → Document.


## PropertyHub Phase 1

PropertyHub is a UK-style listing site for buyers, tenants and landlords. Anyone can browse, filter and view available, under-offer, sold and rented properties. A seeker account can send enquiries. An owner account can publish and manage its own listings, photos, statuses and enquiries through the dashboard.

### Architecture

```text
Browser → PropertyHub.Web → PropertyHub.Api → PostgreSQL
          PropertyHub.Worker (independent background service)
```

| Project or file | Purpose |
| --- | --- |
| `PropertyHub.slnx` | Opens the complete solution in the .NET CLI and Visual Studio. |
| `src/PropertyHub.Web` | ASP.NET Core MVC UI. `Views/` contains Razor templates and `wwwroot/` contains Bootstrap, CSS, JavaScript and demo imagery. `Services/PropertyHubClient.cs` is the HTTP client for the API. |
| `src/PropertyHub.Api` | ASP.NET Core REST API. `Controllers/` handles authentication, listing operations, ownership and enquiries. `Data/PropertyHubDb.cs` defines the EF Core model, and `Data/Migrations/` records its PostgreSQL schema and roles. |
| `src/PropertyHub.Worker` | Runs a basic `BackgroundService` in its own process and logs startup and shutdown. |
| `src/Shared/Contracts.cs` | Request and response types and validation rules compiled into the Web and API projects. |
| `tests/PropertyHub.Tests` | xUnit tests for listing rules, filtering and upload limits. |
| `scripts/seed-demo.sql` | Inserts 100 fictional listings with generated photos and deliberately invalid postcodes. |
| `.config/dotnet-tools.json` | Pins the local `dotnet-ef` tool to the solution's EF Core version. |
| `appsettings.json` and `Properties/launchSettings.json` | Non-sensitive runtime configuration and local launch URLs. The API accepts its database connection string through .NET user secrets or an environment variable. |

### Run on Windows 11

Install Git, the .NET 10 SDK and PostgreSQL 16 or later, including the `psql` client. Add PostgreSQL's `bin` directory to PATH if PowerShell cannot find `psql`. The steps below use Windows PowerShell or PowerShell 7. The [Windows/WSL2 lab notes](docs/01-windows-wsl-setup.md) are available when you move the lab to Ubuntu.

1. Open PowerShell in your checkout and confirm the tools are available.

   ```powershell
   dotnet --version
   psql --version
   dotnet restore
   dotnet tool restore
   ```

2. Connect as the PostgreSQL admin and create a dedicated local database and login. The `\password` command prompts you to enter and confirm a password.

   ```powershell
   psql -h localhost -U postgres -d postgres
   ```

   ```sql
   CREATE ROLE propertyhub LOGIN;
   \password propertyhub
   CREATE DATABASE propertyhub OWNER propertyhub;
   \q
   ```

3. Save the API's connection string using .NET user secrets. Enter the database password when prompted.

   ```powershell
   $dbLogin = Get-Credential -UserName 'propertyhub' -Message 'Enter the local PostgreSQL password'
   $dbPassword = $dbLogin.GetNetworkCredential().Password.Replace('"', '""')
   $connection = 'Host=localhost;Port=5432;Database=propertyhub;Username=propertyhub;Password="' + $dbPassword + '"'
   & {
       $OutputEncoding = New-Object System.Text.UTF8Encoding
       @{ 'ConnectionStrings:PropertyHub' = $connection } | ConvertTo-Json -Compress |
           dotnet user-secrets set --project src/PropertyHub.Api
   }
   Remove-Variable dbLogin, dbPassword, connection
   ```

   For a shell-only setup, set `ConnectionStrings__PropertyHub` to the same connection string in the API and migration process environments. .NET user secrets are local development storage outside Git.

4. Apply the migrations and optionally load the sample listings.

   ```powershell
   $env:ASPNETCORE_ENVIRONMENT = 'Development'
   dotnet ef database update --project src/PropertyHub.Api
   psql -X -h localhost -U propertyhub -d propertyhub -f scripts/seed-demo.sql
   ```

   The seed can be rerun without duplicating records. By default the samples are browse-only. To give an owner sample listings to manage, start the apps, register an owner, then run the seed for the first time with `-v demo_owner=owner@example.test`, replacing the example with that account's email. Existing sample listings retain their owner on subsequent runs.

5. Start the API and Web app in separate terminals from the repository root. The Worker is optional and runs in a third terminal.

   ```powershell
   # Terminal 1
   dotnet run --project src/PropertyHub.Api

   # Terminal 2
   dotnet run --project src/PropertyHub.Web

   # Terminal 3
   dotnet run --project src/PropertyHub.Worker
   ```

   Open [PropertyHub](http://localhost:5080). Register an Owner to publish a listing, and use a separate Seeker account to send an enquiry from its detail page. Return to the Owner dashboard to see it. Register a second Owner to practise verifying that ownership is enforced.

### REST API and monitoring

The API listens on `http://localhost:5081` by default. Public reads use `GET`. Listing changes require an Owner bearer token issued by `POST /api/account/login`. Register with `POST /api/account/register` and a role of `Seeker` or `Owner`. The Web app keeps the token in its ASP.NET Core protected session cookie and forwards it server-side.

| Method and route | Purpose |
| --- | --- |
| `GET /api/properties` | Public search. Supports `location`, `section` (Buy, Rent, Archive), `minPrice`, `maxPrice`, `type`, `status`, `page` and `pageSize`. Sale prices and monthly rents are GBP. |
| `GET /api/properties/{id}` | Public listing details and photo IDs. |
| `POST /api/properties` | Create an owned listing from JSON. |
| `PUT /api/properties/{id}` | Update your listing, status and photos from JSON. |
| `DELETE /api/properties/{id}` | Delete your listing along with its photos and enquiries. |
| `GET /api/properties/{id}/photos/{photoId}` | Fetch a public listing photo. |
| `POST /api/properties/{id}/enquiries` | Send a message as a signed-in Seeker. |
| `GET /api/owner/properties` and `GET /api/owner/enquiries` | List your properties and dashboard counts, or your enquiry inbox. |

Listing writes accept `address`, `city`, `postcode`, `type` (Detached, SemiDetached, Terraced, Flat, Bungalow), `kind` (Sale, Rent), `price`, `status` (Available, UnderOffer, Sold, Rented), `bedrooms`, `bathrooms` and `description`. The API takes optional `newPhotos` (base64 strings for JPEG, PNG or WebP data) and `removePhotoIds` on update. The per-listing limit is five photos of up to 3 MiB each. The Web form accepts ordinary files.

Both apps expose `GET /health`. The API queries its PostgreSQL listings table and the Web health endpoint checks the API. Healthy checks return HTTP 200 and a failed dependency returns 503. The Web, API and Worker emit structured JSON console logs. API listing and enquiry operations record IDs and status changes to support troubleshooting.

### Build, test and troubleshoot

```powershell
dotnet build PropertyHub.slnx
dotnet test PropertyHub.slnx
curl.exe -i http://localhost:5081/health
curl.exe -i http://localhost:5080/health
```

| Symptom | What to check |
| --- | --- |
| SDK or solution format error | Run `dotnet --list-sdks` and confirm a .NET 10 SDK is present. |
| Connection string missing | Verify the API project has the configured user secret, the launch uses Development, or the environment variable is set in the API terminal. |
| Connection refused or password rejected | Verify the PostgreSQL Windows service is running and test with `psql -h localhost -U propertyhub -d propertyhub`. Confirm host, port, database and login match the API configuration. |
| API health is 503 or PostgreSQL reports a missing relation | Check the API console and confirm `dotnet ef database update --project src/PropertyHub.Api` ran against the configured database. |
| Web health is 503 while API health is 200 | Check the Web API URL in `src/PropertyHub.Web/appsettings.json` or the `PropertyHubApi__BaseUrl` override. |
| Address already in use | Check listeners with `Get-NetTCPConnection -LocalPort 5080,5081 -State Listen`. If you change the API port, change the Web API URL to match. |
| Sign-in is rejected | Check the entered credentials and API logs. Identity temporarily locks an account after repeated failures. |
| The homepage has no listings | Run the seed script or publish a listing as an Owner. |

For a local recovery exercise, stop PostgreSQL, observe the health responses and API logs, restart PostgreSQL, and verify both health endpoints recover. Sign-in and the Web/API HTTP URLs are intended for the local lab. Enquiries appear in the owner inbox, with replies handled by the owner's email client.

### Later phases

Each executable has its own process and configuration. The split gives later labs clear places to add Docker, GitHub Actions, Linux service deployment, Azure migration and Terraform. Health endpoints and the public REST API provide starting points for Prometheus/Grafana and k6. Microsoft Fabric can use a later data extraction path for finance pipelines. These integrations are future phases.

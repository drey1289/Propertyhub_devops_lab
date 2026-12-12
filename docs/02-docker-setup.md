# Run PropertyHub with Docker Compose on Windows 11

This lab runs PropertyHub in Linux containers on your Windows computer. You will install or check Docker Desktop, build the application, start PostgreSQL, open the website and verify that the services can talk to one another.

## 1. Understand what will run

An **image** packages a program with what it needs to run. A **container** is an instance of an image. A **volume** stores files outside a container's disposable filesystem. **Docker Compose** reads one file and builds, starts and connects the containers as a group.

| Service | What it does | How you reach it |
| --- | --- | --- |
| `web` | Shows pages, handles forms and calls the API. | [http://localhost:8080](http://localhost:8080) |
| `api` | Handles accounts, listings, media and enquiries. | [http://localhost:8081/health](http://localhost:8081/health) |
| `db` | Stores the Docker stack's data in PostgreSQL 17. | `db:5432` from another container on the Compose network. |
| `migrate` | Applies the existing Entity Framework Core migrations, which create or update the database tables. Then it exits. | Read its logs with `docker compose logs migrate`. |
| `worker` | Runs the optional background worker and logs when it starts or stops. | Read its logs with `docker compose logs worker`. |

```text
Windows browser -> web:8080 -> api:8080 -> db:5432
```

Each container has its own `localhost`. The browser uses your Windows ports. Inside Compose, the website calls the hostname `api`, and the API and migration service call `db`. Both HTTP apps can listen on port 8080 inside their own containers. Compose forwards Windows port 8080 to the website and Windows port 8081 to the API. The published ports are bound to your computer's loopback address, `127.0.0.1`. PostgreSQL stays on the Compose network.

## 2. Install or check Docker Desktop

1. Open **PowerShell** from the Windows Start menu and run the commands below. If they report a WSL version and a default version of 2, you can proceed to Docker Desktop. WSL means Windows Subsystem for Linux.

   ```powershell
   wsl --version
   wsl --status
   ```

2. If WSL is missing, open **PowerShell as administrator**, run `wsl --install` and restart Windows when prompted. If Docker Desktop asks for a newer WSL version, run `wsl --update`. Return to a regular PowerShell window for the project commands. [Microsoft WSL installation guide](https://learn.microsoft.com/en-us/windows/wsl/install)
3. If Docker Desktop is missing, download the Windows installer for your machine and use the WSL 2 backend. Start **Docker Desktop** from the Start menu. In Docker Desktop, confirm **Settings → General → Use the WSL 2 based engine** if the option is shown. Wait until the engine is running. [Install Docker Desktop on Windows](https://docs.docker.com/desktop/setup/install/windows-install/) · [Docker Desktop WSL 2 backend](https://docs.docker.com/desktop/features/wsl/)
4. Run these commands in regular PowerShell. `docker version` should show both **Client** and **Server**. `docker info` should print `linux`. Docker Desktop includes the Compose plugin. [Docker Compose installation overview](https://docs.docker.com/compose/install/)

   ```powershell
   docker version
   docker info --format '{{.OSType}}'
   docker compose version
   ```

The containers provide the .NET SDK, the .NET runtimes, PostgreSQL and `psql`. The first run needs internet access to download base images and build dependencies.

## 3. Open the project folder

Use the PowerShell window for the remaining steps. This is the path for this lab checkout. Substitute your own checkout path if it differs.

```powershell
Set-Location "$env:USERPROFILE\Documents\Propertyhub_lab\Propertyhub_devops_lab"
Get-Location
Get-Item Dockerfile, compose.yaml, .env.example
```

The last command should list all three files. Keep PowerShell in this folder for each `docker compose` command in the guide. If you open a second window for logs, change to this folder in that window too.

## 4. Create the local environment file

Compose reads `.env` in the project folder. It contains a password shared by PostgreSQL, the API and the migration service, plus the two Windows port settings. The repository tracks `.env.example` as a template and Git ignores your working `.env`. The Docker build also excludes the file. [Docker Compose variable interpolation](https://docs.docker.com/compose/how-tos/environment-variables/variable-interpolation/)

Copy this entire block into PowerShell. It creates a random password and writes `.env` only if the file is missing. The password uses hexadecimal characters so it can be passed safely through the database connection string.

```powershell
if (-not (Test-Path -LiteralPath .env)) {
    $passwordBytes = New-Object byte[] 32
    $random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $random.GetBytes($passwordBytes)
    } finally {
        $random.Dispose()
    }
    $password = [BitConverter]::ToString($passwordBytes).Replace('-', '').ToLowerInvariant()
    (Get-Content -LiteralPath .env.example) -replace '^PROPERTYHUB_DB_PASSWORD=$', "PROPERTYHUB_DB_PASSWORD=$password" |
        Set-Content -LiteralPath .env -Encoding ascii
    Remove-Variable password, passwordBytes, random
}

git check-ignore .env
docker compose config --quiet
```

`git check-ignore` should print `.env`. A successful `docker compose config --quiet` normally prints nothing. Keep this file private and retain it across restarts. The PostgreSQL image uses the password from `.env` to initialise a fresh volume. Editing the file after initialisation requires changing the existing PostgreSQL role password too. A PowerShell environment variable with the same name takes precedence over `.env`. [PostgreSQL image configuration](https://hub.docker.com/_/postgres) · [Compose interpolation precedence](https://docs.docker.com/compose/how-tos/environment-variables/variable-interpolation/)

## 5. Build and start PropertyHub

```powershell
docker compose up --build --wait --wait-timeout 180
```

- `up` creates the network, volumes and service containers, then starts them.
- `--build` builds the .NET images from the current files in the checkout. The first build can take several minutes. Subsequent builds reuse cached layers when their inputs match.
- `--wait` leaves the containers running in the background and waits for them to become ready. `--wait-timeout 180` gives startup three minutes after builds. [Docker Compose up options](https://docs.docker.com/reference/cli/docker/compose/up/)

Compose starts PostgreSQL and checks that it accepts connections. Once it is healthy, `migrate` runs `dotnet ef database update` and exits. The API starts after a successful migration and checks that it can query PostgreSQL. The website starts after the API becomes healthy and checks the API. When you run the stack again, Entity Framework applies any pending migrations using the history recorded in the database. [Compose startup order](https://docs.docker.com/compose/how-tos/startup-order/) · [Entity Framework command reference](https://learn.microsoft.com/en-us/ef/core/cli/dotnet)

## 6. Verify the services

```powershell
docker compose ps --all
docker compose logs --tail 30 migrate
curl.exe -i http://localhost:8081/health
curl.exe -i http://localhost:8080/health
```

The table should show `db`, `api` and `web` as running and healthy. `migrate` should show `Exited (0)`, meaning it finished successfully. Both HTTP checks should show `200 OK` and `Healthy`. Windows PowerShell uses `curl.exe` here to select the curl program directly.

Open [PropertyHub](http://localhost:8080) in your browser. The homepage and sign-in page should load. A fresh database has no listings. You can register an Owner and create a listing or load the demo listings below.

## 7. Load the demo listings

Run this after the migration has succeeded. The first command copies the existing SQL script into the database container. The second runs `psql` inside that container. It connects through the local PostgreSQL socket using the login created by the image.

```powershell
docker compose cp scripts/seed-demo.sql db:/tmp/propertyhub-seed-demo.sql
docker compose exec -T db psql -X -v ON_ERROR_STOP=1 -U propertyhub -d propertyhub -f /tmp/propertyhub-seed-demo.sql
(Invoke-RestMethod 'http://localhost:8081/api/properties?pageSize=1').total
```

On a fresh database, the SQL command reports `INSERT 0 120` and the API query prints `120`. Refresh the website to see homes for sale, homes to rent and the archive. Running the script again fills in missing demo entries without duplicating existing ones. Demo listings are browse-only by default. To try account and listing management, choose **List a property**, register an Owner with a password of at least 12 characters, and publish your own listing.

## 8. Start the optional Worker

The website, API and database can run on their own. To run the background Worker for the lab, enable its Compose profile and target the service.

```powershell
docker compose --profile worker up --build -d worker
docker compose --profile worker ps --all
docker compose logs --tail 20 worker
```

Look for `PropertyHub worker started`. The Worker currently waits in the background and logs its lifecycle. To stop just this service, run `docker compose --profile worker stop worker`.

## 9. Read logs and manage the stack

```powershell
docker compose logs --tail 40 db migrate api web
docker compose logs -f api web
```

The first command prints recent messages and returns you to the prompt. The second follows new messages. Press **Ctrl+C** to stop following the logs. You can also open Docker Desktop, select **Containers**, and expand the **propertyhub** group to see container status and logs.

| Goal | Command from the project folder |
| --- | --- |
| Pause the stack and keep the containers and data | `docker compose --profile worker stop` |
| Start the main stack again | `docker compose up --wait --wait-timeout 180` |
| Rebuild after changing C#, Razor views, CSS or the Dockerfile | `docker compose up --build --wait --wait-timeout 180` |
| Stop and remove the containers and network, keeping saved data | `docker compose --profile worker down` |
| See the PostgreSQL volume and the two key volumes | `docker volume ls --filter label=com.docker.compose.project=propertyhub` |

PostgreSQL stores listings, accounts, media and enquiries in the `postgres_data` volume. The `api_keys` and `web_keys` volumes hold each app's ASP.NET Core Data Protection keys used for authentication. Compose prefixes these volume names with the project name. Recreating containers with the same Compose project and saved `.env` reuses the volumes. The Docker database is separate from installations of PostgreSQL on Windows.

**To deliberately reset the lab**, use `docker compose --profile worker down --volumes`. This permanently deletes the Docker database and saved authentication keys for this project. Starting again creates a fresh database. Use the ordinary `down` command for day-to-day work.

## 10. See how the files fit together

| File | What to look for |
| --- | --- |
| [`Dockerfile`](../Dockerfile) | The build stages use the .NET 10 SDK to restore packages and publish each project. The API and Web runtime stages add curl for health checks. The Worker uses the .NET runtime. The runtime apps use the image's non-root `app` user. The migration stage uses the SDK and the pinned `dotnet-ef` tool. |
| [`compose.yaml`](../compose.yaml) | Each `service` has a name. `build.target` selects the last Dockerfile stage for that service. `depends_on` sets readiness conditions, `ports` connects Windows to a container, and `volumes` attaches saved storage. The `&` and `*` YAML markers reuse the API's database settings and the two HTTP health checks. |
| [`.dockerignore`](../.dockerignore) | Limits which files Docker receives for the build. Local build output and environment files are excluded. |
| [`.env.example`](../.env.example) | Contains the names of the settings used to create your local `.env` file. |
| [`.config/dotnet-tools.json`](../.config/dotnet-tools.json) | Pins the Entity Framework command-line tool version used to apply migrations. |
| [`scripts/seed-demo.sql`](../scripts/seed-demo.sql) | Adds the fictional listings when you run the optional seed step. |

The build copies each `.csproj` file before restoring its NuGet packages. It then copies the service's source and publishes a Release build. This lets Docker reuse the package restore layer after you edit application code. The API and Web builds each copy `src/Shared/` because their projects compile the same request and response types. Their final runtime stages receive the published files, including the Web static assets and API demo videos.

The migration container uses the same API build as the runtime image. Compose passes the database connection to both using `ConnectionStrings__PropertyHub`. In .NET environment variables, the double underscore represents the colon in `ConnectionStrings:PropertyHub`. Compose also puts `PropertyHubApi__BaseUrl` in the Web container so it uses the internal API address.

The database uses the `postgres:17` image and the .NET stages use explicit Ubuntu-based .NET 10 tags. These tags can receive patch updates. [PostgreSQL official image](https://hub.docker.com/_/postgres) · [Microsoft .NET 10 container image defaults](https://learn.microsoft.com/en-us/dotnet/core/compatibility/containers/10.0/default-images-use-ubuntu)

## 11. Troubleshoot one layer at a time

| What you see | What to check |
| --- | --- |
| `docker` is unrecognised | Install Docker Desktop and reopen PowerShell so it picks up the updated PATH. |
| `docker version` prints **Client** and an error about the engine or named pipe | Open Docker Desktop and wait for the engine. Run `docker context ls`. On Windows with Docker Desktop, `docker --context desktop-linux version` checks the Linux engine directly. |
| WSL error or the server reports `windows` | Run `wsl --status` and `wsl --update` if required. Use Docker Desktop's **Switch to Linux containers** menu item if it is offered. |
| Compose says it cannot find a configuration file | Run `Get-Location` and `Get-Item compose.yaml`. Change to the project root from step 3. |
| Compose asks for `PROPERTYHUB_DB_PASSWORD` | Create `.env` from step 4 and verify its exact filename. Windows Explorer can hide extensions such as `.txt`. |
| Docker says an address is already in use | Edit `.env` with `notepad .env` and change `PROPERTYHUB_WEB_PORT` to a free port such as `8090`, or `PROPERTYHUB_API_PORT` to `8091`. Rerun `docker compose up --wait` and use the new Windows port in the browser or health checks. |
| A download or image build fails | Recheck internet access. Run `docker compose --progress plain build` for a more readable build log and retry the failed command. |
| `migrate` exits with an error | Run `docker compose logs --tail 60 db migrate`. For password authentication errors after editing `.env`, restore the value previously used for this volume. For a fresh database, check that the password in `.env` uses the generated hexadecimal format. |
| API health fails | Run `docker compose ps --all` followed by `docker compose logs --tail 60 api db migrate`. Check PostgreSQL and the migration result first. |
| Website health fails while the API is healthy | Run `docker compose logs --tail 60 web` and check the `PropertyHubApi__BaseUrl` setting in `compose.yaml`. The internal address is `http://api:8080/` even if you change the Windows API port. |
| The site works and the homepage is empty | Run the demo seed from step 7 or publish a listing as an Owner. |
| A source edit hasn't appeared on the website | Rebuild with `docker compose up --build --wait --wait-timeout 180`, then refresh your browser. The image contains a snapshot from the last build. |

You have finished the lab when the website opens, both health endpoints return `200 OK` and you can see listings after creating one or running the demo seed.

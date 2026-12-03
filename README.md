# Framed Message Client/Server

A client reads length-prefixed messages from a binary file and sends them over TCP. A server decodes them from
ISO-8859-2, appends each one as a UTF-8 line to an output file and stores every transaction in PostgreSQL.

Frame format: 2-byte payload length, unsigned big-endian, then exactly that many payload bytes (1 to 4096).
Assumptions and trade-offs: [docs/DESIGN.md](docs/DESIGN.md). Database definition:
[docs/database-schema.sql](docs/database-schema.sql), generated from the EF Core migrations.

| Path | Contents |
|---|---|
| `src/GlobalPayments.Protocol` | Frame reading and writing, shared by client and server |
| `src/GlobalPayments.Client` | Console client |
| `src/GlobalPayments.Server` | TCP server, output file, database (EF Core code first) |
| `tests/GlobalPayments.Tests` | Unit tests and client-to-server integration tests |
| `samples/` | Sample inputs and their expected outputs |

## Prerequisites

Docker, for the database and the integration tests. .NET SDK 11.0.100 or later, unless you only use Docker.

## Run with Docker only

```powershell
Copy-Item .env.example .env    # then set POSTGRES_PASSWORD in .env
docker compose up -d --wait server
docker compose run --rm client --input /samples/sample-input-ascii.bin
docker compose exec server cat /data/received-messages.txt
docker compose exec database psql -U payments -d payments -c "select * from received_transactions order by id"
```

In Git Bash, prefix `docker compose run` with `MSYS_NO_PATHCONV=1`. Stop with `docker compose down` (`-v` also deletes
the data).

## Build, test and run with the .NET SDK

```powershell
dotnet build
dotnet test                                        # integration tests start PostgreSQL in Docker
dotnet test --filter "TestCategory!=Integration"   # unit tests only, no Docker needed
```

Start the database, give the server the password, run the server, then send a file from a second terminal:

```powershell
docker compose up -d --wait database
dotnet user-secrets set "ConnectionStrings:Payments" "Host=127.0.0.1;Port=5433;Database=payments;Username=payments;Password=<from .env>" --project src/GlobalPayments.Server
dotnet run --project src/GlobalPayments.Server
dotnet run --project src/GlobalPayments.Client -- --input samples/sample-input-hr.bin
```

If the Docker server is running, stop it first (`docker compose stop server`), since it holds port 5000. The server
applies database migrations on start and logs the full path of the output file.

**Visual Studio:** after the user secret above, pick **Server + Croatian sample** or **Server + ASCII sample** from the
Start drop-down to start both programs; the client waits until the server listens. The profiles are in
`GlobalPayments.slnLaunch` and need **Enable Multi-Project Launch Profiles** under Tools > Options > Preview Features.

## Configuration

Settings come from `appsettings.json`, environment variables (`Server__ListenPort`) or the command line
(`--Server:ListenPort 5001` or the short switch), later sources winning.

| Server setting | Switch | Default | |
|---|---|---|---|
| `Server:ListenAddress` | `--address` | `127.0.0.1` | `0.0.0.0` for all interfaces (used in Docker) |
| `Server:ListenPort` | `--port` | `5000` | `0` picks a free port |
| `Server:OutputFile` | `--output` | `received-messages.txt` | Appended to; relative to the current directory |
| `Server:IdleTimeoutSeconds` | | `30` | Silent connections are aborted after this |
| `ConnectionStrings:Payments` | | `Host=127.0.0.1;Port=5433;Database=payments;Username=payments` | Add the password via user secrets or environment |

| Client setting | Switch | Default | |
|---|---|---|---|
| `Client:InputFile` | `--input` | required | File with framed messages |
| `Client:ServerHost` | `--host` | `127.0.0.1` | |
| `Client:ServerPort` | `--port` | `5000` | |
| `Client:TimeoutSeconds` | `--timeout` | `30` | For connecting and for the server's confirmation |
| `Client:WaitForServerSeconds` | `--wait-for-server` | `0` | Keep retrying while the server is not listening yet |

Client exit codes: `0` all frames sent and stored, `1` invalid configuration or input file cannot be opened, `2` input
file malformed (earlier frames were sent), `3` server unreachable, aborted the connection or did not confirm.
The server exits with `1` if it cannot start (invalid settings, database unreachable, port in use).

## Output

- **File:** one line per message, UTF-8 without byte order mark, `\n` line endings, in the order received.
- **Table `received_transactions`:** `id`, `transaction_type`, `transaction_id`, `amount` (`numeric`), `currency`,
  `received_at_utc`. `END` and `KRAJ` are not transactions and appear only in the file.

To change the schema, edit `PaymentsDbContext` or `ReceivedTransaction`, then run `dotnet tool restore`,
`dotnet ef migrations add <Name> --project src/GlobalPayments.Server --output-dir Persistence/Migrations` and
`dotnet ef migrations script --project src/GlobalPayments.Server --output docs/database-schema.sql`.

`samples/sample-input-ascii.bin` and `samples/sample-input-hr.bin` are the files provided with the assignment. A test
checks both byte for byte against the hex dumps and ISO-8859-2 text in the assignment.

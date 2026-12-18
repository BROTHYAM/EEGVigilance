# SEED-VIG import

The API supports explicit, one-shot seed-data commands. They do not start the HTTP server and importing is never performed automatically at application startup.

The commands read only `dataset_metadata.json`, `recordings.json`, `perclos.json`, and `eeg_features.json` from the directory passed to `--seed-dir`. They validate the complete source before creating indexes or writing documents. Keep the source files outside the web project and do not publish or commit them.

The development connection string is stored in .NET User Secrets (not `appsettings.json`). To configure it on another development machine, run this from the solution directory:

```powershell
dotnet user-secrets set "MongoSettings:ConnectionString" "<connection-string>" --project .\EEGVigilance.Api
```

From the solution directory, validate the files without connecting to MongoDB:

```powershell
dotnet run --project .\EEGVigilance.Api -- --seed-validate --seed-dir "D:\path\to\SEED-VIG_JSON"
```

Import into the database configured by `MongoSettings` and verify every document and time-series value against the source files:

```powershell
dotnet run --project .\EEGVigilance.Api -- --seed-import --seed-dir "D:\path\to\SEED-VIG_JSON"
```

Verify an existing import without writing:

```powershell
dotnet run --project .\EEGVigilance.Api -- --seed-verify --seed-dir "D:\path\to\SEED-VIG_JSON"
```

The import is idempotent and uses unique indexes and upserts in batches. It does not delete collections. Existing documents with keys not present in the source, duplicate keys, or incompatible indexes cause the import to stop. A failed bulk write can leave a partial import; correct the issue and rerun the import to reconcile it.

Keep MongoDB credentials in .NET User Secrets during development or environment variables in deployment; do not expose the connection string to the browser or log it. The Blazor landing page is a static preview and does not call the API or MongoDB.

## Docker

Build from the solution directory; the build context must include both the API and Shared projects:

```powershell
docker build -f .\EEGVigilance.Api\Dockerfile -t eegvigilance-api:local .
```

The image contains the ASP.NET Core 10 runtime and listens on port 8080 as a non-root user. User Secrets are not included. Supply `MongoSettings__ConnectionString` at runtime; `MongoSettings__Database` can optionally override the database name in `appsettings.json`. For example, on a Linux host create `/etc/eegvigilance/api.env` with root-only permissions and put the following on separate lines, replacing the placeholder with the actual Atlas URI:

```text
MongoSettings__ConnectionString=<your-atlas-connection-string>
MongoSettings__Database=EEGDataBase
```

For Docker's `--env-file`, do not wrap values in quotes: quotes become part of the value. Then run:

```bash
sudo chmod 600 /etc/eegvigilance/api.env
docker run -d --name eegvigilance-api --restart unless-stopped --env-file /etc/eegvigilance/api.env -p 127.0.0.1:5080:8080 eegvigilance-api:local
```

An environment file keeps the URI out of the image and command history, but Docker administrators can inspect container environment variables. Protect Docker access and the file. The API is bound to the host loopback interface in this example; use a reverse proxy with HTTPS to expose it. Configure forwarded headers and trusted proxy addresses before relying on proxy-terminated HTTPS. Permit the server's outbound IP in Atlas and grant the database user only the required permissions.

The existing `/weatherforecast` route can be used as an HTTP startup smoke test at `http://127.0.0.1:5080/weatherforecast`; it does not test MongoDB connectivity. No import is run at startup. See the import commands above for validation and database verification. The local JSON source files are excluded from the Docker context and publication.

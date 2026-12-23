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

## Read API

MongoDB access is implemented by `EEGVigilance.Repositories`; controllers only coordinate validation and HTTP responses. The API exposes:

- `GET /api/dataset/metadata`
- `GET /api/dashboard/summary`
- `GET /api/recordings`
- `GET /api/recordings/{id}`
- `GET /api/recordings/{id}/perclos`
- `GET /api/recordings/{id}/eeg?channel=1&band=Alpha`
- `GET /api/recordings/{id}/heatmap?band=Alpha`

Channel and band filters are validated against the imported metadata. Unknown recordings return 404; invalid filters return 400. Responses are gzip/deflate eligible through ASP.NET response compression and repositories project only needed fields. `EEGVigilance.ApiClient` provides the Refit interfaces and generated JSON serialization used by the browser.

## Swagger UI in development

Swagger UI is enabled only when `ASPNETCORE_ENVIRONMENT=Development`.

- HTTP profile: `http://localhost:5080/swagger`
- HTTPS profile: `https://localhost:7138/swagger`
- OpenAPI JSON: `http://localhost:5080/swagger/v1/swagger.json` or `https://localhost:7138/swagger/v1/swagger.json`

The ASP.NET Core OpenAPI document remains available at `/openapi/v1.json` in development. Swagger routes are intentionally unavailable in production and are not exposed through the deployment Nginx configuration.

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

## GitHub Actions deployment

`.github/workflows/deploy-api.yml` deploys the API on changes to the API, Shared, Docker context configuration or workflow on `master`; it can also be started manually. It builds and smoke-tests the image on GitHub, uploads a run-specific image archive through SSH and binds the API to `127.0.0.1:5091` on CentOS. The existing Nginx server must proxy to that address. Configure these repository secrets in GitHub Actions:

- `SERVER_HOST`: SSH hostname or IP address.
- `SERVER_USER`: SSH user with permission to write to `/home/data-visualization/finalProject` and use Docker.
- `SERVER_SSH_KEY`: private SSH key for that account.

The SSH actions do not verify the server's host key in this configuration, leaving deployments vulnerable to server impersonation or interception. The client SSH key authenticates the user, not the server. Configure a verified host fingerprint if server authentication is required.

Before deploying, create `/home/data-visualization/finalProject/api.env` on the server with `MongoSettings__ConnectionString` and optionally `MongoSettings__Database`, as described above. Set restrictive ownership and permissions so only the deployment account or root can read it; the deployment user must be able to read it. Do not put this file or the SSH key in Git. Docker access is effectively root-equivalent and must be restricted to trusted administrators. Allow the server's outbound IP in Atlas and ensure port 5091 is available on localhost.

The SSH account needs Docker and `curl`, and the server must accept SSH connections from the GitHub-hosted runner. Verify its CPU architecture is compatible with the image built on `ubuntu-latest` and use a supported Docker version. The workflow retains the previous container until the new one responds to `/weatherforecast`, and attempts to restore it if startup fails. That endpoint only tests API startup, not MongoDB access. A stale candidate or backup container blocks deployment until an administrator inspects it. Archives from failed deployments and old image tags may require manual cleanup after inspection.

CentOS 7 is end-of-life; plan migration to a supported OS. The workflow deploys only the API. Frontend Nginx forwards same-origin `/api/` requests to this API on `127.0.0.1:5091`; update the server's included `EEGVigilance.Web/deployment/nginx-frontend.conf` before using the Refit client in the browser. HTTPS and forwarded-header trust remain separate reverse-proxy configuration concerns.

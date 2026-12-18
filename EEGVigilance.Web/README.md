# Blazor web client

The landing page is a static preview. It does not call the API or load EEG/PERCLOS data.

Tailwind CSS is compiled locally with the npm CLI. After changing utility classes, run:

```powershell
npm ci
npm run build:css
```

The generated stylesheet is `wwwroot/css/tailwind.generated.css` and is linked from `wwwroot/index.html`.

## Static deployment

After generating the stylesheet, publish from the solution directory:

```powershell
dotnet publish .\EEGVigilance.Web\EEGVigilance.Web.csproj -c Release -o .\publish\web
```

Copy the **contents** of `publish\web\wwwroot` to the static site's document root. Configure the web server to fall back to `index.html` for client-side routes, while returning 404 for missing static files, and use the correct base path if the application is not hosted at the domain root. The build machine needs the .NET 10 SDK; the static web server does not need .NET installed. The browser downloads the WebAssembly runtime with the published assets. This standalone client still needs the API available separately once data access is implemented.

## GitHub Actions deployment

`.github/workflows/deploy-web.yml` builds Tailwind and publishes the frontend on GitHub, then uploads and deploys the static files to `/home/data-visualization/finalProject/frontend` on changes to Web, Shared, or the workflow on `master`. It can also be started manually. It uses the repository secrets `SERVER_HOST`, `SERVER_USER`, and `SERVER_SSH_KEY`, like the API deployment. The SSH actions do not verify the server's host key, so deployments are vulnerable to server impersonation or interception.

The SSH account must be able to write to `/home/data-visualization/finalProject`, and Nginx must be able to traverse the parent directories and read the files. If SELinux is enabled, configure the appropriate persistent file context for this directory and restore it after deployment. Configure Nginx separately; this workflow does not modify its configuration or reload it. The published application currently uses `<base href="/">`, so it expects to be served at the root of a domain or subdomain; hosting under a subpath requires additional configuration.

The existing frontend is moved to a run-specific `frontend-old-*` directory before replacement and retained for rollback; a failed deployment can leave an archive or `frontend-new-*` directory for inspection. Remove only backups and temporary files you have verified are no longer needed. Replacing the directory can cause a brief interruption. The workflow verifies published files exist but does not check the public Nginx URL.

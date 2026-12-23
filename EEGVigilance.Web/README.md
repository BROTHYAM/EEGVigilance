# Blazor web client

The landing page loads the dashboard summary, recording list and dataset metadata independently. EEG and PERCLOS series are requested only on demand. Each area shows its own loading or error state; the two series are shown separately because their temporal alignment has not been verified.

The EEG explorer displays a channel-by-window canvas heatmap and an optional rotatable 3D surface. The heatmap uses all returned values; the surface samples at most 101 windows and is not an anatomical map. Both use a linear color scale over the selected heatmap's minimum and maximum. The selected channel's original series is shown separately. Band summaries are arithmetic means across windows, without normalization; they require one heatmap request per band when requested.

The PERCLOS interval controls select inclusive window indices and show statistics for the selected range. The line chart keeps a fixed 0–100% vertical scale when zooming, shows the interval mean as a dashed line, and provides per-window hover values. Constant EEG series use a padded vertical scale. The surface has labeled window, channel and value axes; the heatmap legend uses the exact same color stops as the renderer. Distribution plots use linearly interpolated quartiles at positions `(n - 1) * p`, with minimum-to-maximum whiskers. Loading the overview distribution requests one PERCLOS series per recording, at most four concurrently, and calculates summaries locally; no series are loaded for this plot until requested. Recording comparison requests two PERCLOS and two EEG series only when requested. Recordings are sessions, not necessarily different people, and their window indices do not imply simultaneous events.

## Local development

Run the API with its HTTP development profile on `http://localhost:5080` and the web project with its HTTP profile on `http://localhost:5252`. The API needs its MongoDB connection configured separately. `wwwroot/appsettings.Development.json` points the browser to the local API; the API's Development CORS policy permits this cross-origin request. If the API uses another address, update that setting. Do not put credentials in the client configuration.

In production the default is the site's own origin. Configure the public web server to proxy `/api/` to the API, as shown below; publishing the frontend does not install or activate that proxy.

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

Copy the **contents** of `publish\web\wwwroot` to the static site's document root. Configure the web server to fall back to `index.html` for client-side routes, while returning 404 for missing static files, and use the correct base path if the application is not hosted at the domain root. The build machine needs the .NET 10 SDK; the static web server does not need .NET installed. The browser downloads the WebAssembly runtime with the published assets and needs access to the separately deployed API.

## GitHub Actions deployment

`.github/workflows/deploy-web.yml` builds Tailwind and publishes the frontend on GitHub, then uploads and deploys the static files to `/home/data-visualization/finalProject/frontend` on changes to Web, Shared, or the workflow on `master`. It can also be started manually. It uses the repository secrets `SERVER_HOST`, `SERVER_USER`, and `SERVER_SSH_KEY`, like the API deployment. The SSH actions do not verify the server's host key, so deployments are vulnerable to server impersonation or interception.

The SSH account must be able to write to `/home/data-visualization/finalProject`, and Nginx must be able to traverse the parent directories and read the files. If SELinux is enabled, configure the appropriate persistent file context for this directory and restore it after deployment. The published application currently uses `<base href="/">`, so it expects to be served at the root of a domain or subdomain; hosting under a subpath requires additional configuration.

## Nginx on port 5092

`deployment/nginx-frontend.conf` is an example server block for the existing Nginx instance: it listens on HTTP port 5092 and serves `/home/data-visualization/finalProject/frontend`. Requests under `/api/` are proxied to the API on `127.0.0.1:5091`, keeping the Refit client on the same public origin and avoiding CORS. Copy the configuration to the server and, after checking that port 5092 and the destination configuration file are not already in use, install it in the directory included by the existing Nginx configuration (commonly `/etc/nginx/conf.d/`). For example, from the Windows solution directory:

```powershell
scp .\EEGVigilance.Web\deployment\nginx-frontend.conf USER@SERVER:/tmp/eegvigilance-frontend.conf
```

Then, on CentOS, after inspecting the existing Nginx configuration and the copied file:

```bash
sudo install -m 644 /tmp/eegvigilance-frontend.conf /etc/nginx/conf.d/eegvigilance-frontend.conf
sudo nginx -t
sudo systemctl reload nginx
curl -i http://127.0.0.1:5092/
```

Only reload if `nginx -t` succeeds. Do not overwrite an existing configuration without reviewing it. The Actions workflow deploys static files only; it does not install this server block or reload Nginx. Ensure firewall and SELinux policy permit the chosen port and file path if applicable. This listener uses plain HTTP: use an HTTPS reverse proxy for public access. The API remains accessible only on server loopback unless a reverse proxy is configured.

During deployment, the existing frontend is temporarily moved to `frontend-previous` and restored if the replacement fails. After a successful replacement, that temporary backup is deleted. If `frontend-previous` already exists, deployment stops so an administrator can inspect it. Old `frontend-old-*` directories from earlier versions are not deleted automatically; inspect them before removing any manually. A failed deployment can also leave an archive or `frontend-new-*` directory for inspection. Replacing the directory can cause a brief interruption. The workflow verifies published files exist but does not check the public Nginx URL.

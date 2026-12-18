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

The SSH account must be able to write to `/home/data-visualization/finalProject`, and Nginx must be able to traverse the parent directories and read the files. If SELinux is enabled, configure the appropriate persistent file context for this directory and restore it after deployment. The published application currently uses `<base href="/">`, so it expects to be served at the root of a domain or subdomain; hosting under a subpath requires additional configuration.

## Nginx on port 5092

`deployment/nginx-frontend.conf` is an example server block for the existing Nginx instance: it listens on HTTP port 5092 and serves `/home/data-visualization/finalProject/frontend`. The API separately listens on the host's loopback port 5091. Copy the configuration to the server and, after checking that port 5092 and the destination configuration file are not already in use, install it in the directory included by the existing Nginx configuration (commonly `/etc/nginx/conf.d/`). For example, from the Windows solution directory:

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

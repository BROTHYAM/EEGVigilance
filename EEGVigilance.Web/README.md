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

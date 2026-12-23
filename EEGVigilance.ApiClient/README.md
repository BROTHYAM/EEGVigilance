# EEGVigilance.ApiClient

This library defines the Refit contract for the read-only EEGVigilance HTTP API. It references only shared DTOs, Refit, and HTTP client registration dependencies; it does not reference MongoDB or ASP.NET Core server types.

`AddEegVigilanceApiClient(Uri)` registers `IEegVigilanceApi` with `IHttpClientFactory`. The JSON serializer context is source generated so the client works with Blazor WebAssembly and remains compatible with trimming/AOT constraints.

The web application defaults to its own origin as the API base address. In production, Nginx forwards same-origin `/api/` requests to the API on `127.0.0.1:5091`; `ApiBaseUrl` can override the address in Blazor configuration when needed.

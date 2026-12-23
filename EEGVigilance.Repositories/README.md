# EEGVigilance.Repositories

This library owns MongoDB access for the application. It exposes repository interfaces that return models from `EEGVigilance.Shared`; BSON details remain internal to the Mongo implementations. The library has no dependency on ASP.NET Core controllers or Blazor.

Registered repositories use the scoped `IMongoDatabase` integration configured by the API. Queries use the unique keys and indexes created by the seed importer and project only the fields needed by each response. Read operations accept `CancellationToken` and do not modify data.

The library should remain free of HTTP status codes, request validation, and browser-specific behavior. Controllers in `EEGVigilance.Api` are responsible for translating missing or invalid input into HTTP responses.

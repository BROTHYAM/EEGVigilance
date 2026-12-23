# EEGVigilance.Shared

This library contains DTOs and entity models used across application boundaries. It intentionally has no dependency on MongoDB, ASP.NET Core, Refit, or UI frameworks.

Seed-data DTOs represent the external JSON contract. Seed entities represent the imported logical model, and `EEGVigilance.Shared.Api` contains response contracts shared by controllers and the Refit client.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY EEGVigilance.Api/EEGVigilance.Api.csproj EEGVigilance.Api/
COPY EEGVigilance.Repositories/EEGVigilance.Repositories.csproj EEGVigilance.Repositories/
COPY EEGVigilance.Shared/EEGVigilance.Shared.csproj EEGVigilance.Shared/
RUN dotnet restore EEGVigilance.Api/EEGVigilance.Api.csproj

COPY EEGVigilance.Api/ EEGVigilance.Api/
COPY EEGVigilance.Repositories/ EEGVigilance.Repositories/
COPY EEGVigilance.Shared/ EEGVigilance.Shared/
RUN dotnet publish EEGVigilance.Api/EEGVigilance.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish/ ./
USER $APP_UID
ENTRYPOINT ["dotnet", "EEGVigilance.Api.dll"]

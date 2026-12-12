# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS builder
WORKDIR /src

COPY Techora.slnx ./
COPY dotnet/Techora.Shared/Techora.Shared.csproj dotnet/Techora.Shared/
COPY dotnet/Techora.Infrastructure/Techora.Infrastructure.csproj dotnet/Techora.Infrastructure/
COPY dotnet/Techora.Modules.User/Techora.Modules.User.csproj dotnet/Techora.Modules.User/
COPY dotnet/Techora.Modules.Catalog/Techora.Modules.Catalog.csproj dotnet/Techora.Modules.Catalog/
COPY dotnet/Techora.Modules.Commerce/Techora.Modules.Commerce.csproj dotnet/Techora.Modules.Commerce/
COPY dotnet/Techora.Modules.Ordering/Techora.Modules.Ordering.csproj dotnet/Techora.Modules.Ordering/
COPY dotnet/Techora.Modules.Portal/Techora.Modules.Portal.csproj dotnet/Techora.Modules.Portal/
COPY dotnet/Techora.Api/Techora.Api.csproj dotnet/Techora.Api/
RUN dotnet restore dotnet/Techora.Api/Techora.Api.csproj

COPY dotnet/ dotnet/
RUN dotnet publish dotnet/Techora.Api/Techora.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

RUN groupadd -r appgroup && useradd -r -g appgroup appuser
COPY --from=builder --chown=appuser:appgroup /app/publish ./

USER appuser
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

ENTRYPOINT ["dotnet", "Techora.Api.dll"]

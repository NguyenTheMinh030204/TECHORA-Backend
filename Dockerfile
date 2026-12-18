# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS builder
WORKDIR /src

COPY Techora.slnx ./
COPY Techora.Shared/Techora.Shared.csproj Techora.Shared/
COPY Techora.Infrastructure/Techora.Infrastructure.csproj Techora.Infrastructure/
COPY Techora.Modules.User/Techora.Modules.User.csproj Techora.Modules.User/
COPY Techora.Modules.Catalog/Techora.Modules.Catalog.csproj Techora.Modules.Catalog/
COPY Techora.Modules.Commerce/Techora.Modules.Commerce.csproj Techora.Modules.Commerce/
COPY Techora.Modules.Ordering/Techora.Modules.Ordering.csproj Techora.Modules.Ordering/
COPY Techora.Modules.Portal/Techora.Modules.Portal.csproj Techora.Modules.Portal/
COPY Techora.Api/Techora.Api.csproj Techora.Api/
RUN dotnet restore Techora.Api/Techora.Api.csproj

COPY Techora.Shared/ Techora.Shared/
COPY Techora.Infrastructure/ Techora.Infrastructure/
COPY Techora.Modules.User/ Techora.Modules.User/
COPY Techora.Modules.Catalog/ Techora.Modules.Catalog/
COPY Techora.Modules.Commerce/ Techora.Modules.Commerce/
COPY Techora.Modules.Ordering/ Techora.Modules.Ordering/
COPY Techora.Modules.Portal/ Techora.Modules.Portal/
COPY Techora.Api/ Techora.Api/
RUN dotnet publish Techora.Api/Techora.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

RUN groupadd -r appgroup && useradd -r -g appgroup appuser
COPY --from=builder --chown=appuser:appgroup /app/publish ./

USER appuser
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

ENTRYPOINT ["dotnet", "Techora.Api.dll"]

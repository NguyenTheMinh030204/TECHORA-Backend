# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS builder
WORKDIR /src

COPY Techora.slnx ./
COPY Techora.Shared/Techora.Shared.csproj Techora.Shared/
COPY Techora.Identity/Techora.Identity.csproj Techora.Identity/
COPY Techora.Catalog/Techora.Catalog.csproj Techora.Catalog/
COPY Techora.Commerce/Techora.Commerce.csproj Techora.Commerce/
COPY Techora.Ordering/Techora.Ordering.csproj Techora.Ordering/
COPY Techora.Portal/Techora.Portal.csproj Techora.Portal/
COPY Techora.Api/Techora.Api.csproj Techora.Api/
RUN dotnet restore Techora.Api/Techora.Api.csproj

COPY Techora.Shared/ Techora.Shared/
COPY Techora.Identity/ Techora.Identity/
COPY Techora.Catalog/ Techora.Catalog/
COPY Techora.Commerce/ Techora.Commerce/
COPY Techora.Ordering/ Techora.Ordering/
COPY Techora.Portal/ Techora.Portal/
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

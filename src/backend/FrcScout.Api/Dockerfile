FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Build context = repository root (see docker-compose.yml). Only the backend
# projects are needed for the API image; tests/tools/frontend are not copied.
COPY src/backend/FrcScout.Domain/FrcScout.Domain.csproj src/backend/FrcScout.Domain/
COPY src/backend/FrcScout.Application/FrcScout.Application.csproj src/backend/FrcScout.Application/
COPY src/backend/FrcScout.Infrastructure/FrcScout.Infrastructure.csproj src/backend/FrcScout.Infrastructure/
COPY src/backend/FrcScout.Api/FrcScout.Api.csproj src/backend/FrcScout.Api/
RUN dotnet restore src/backend/FrcScout.Api/FrcScout.Api.csproj
COPY src/backend/ src/backend/
RUN dotnet publish src/backend/FrcScout.Api/FrcScout.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "FrcScout.Api.dll"]

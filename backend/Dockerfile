FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY backend/Trynet.Api/Trynet.Api.csproj backend/Trynet.Api/
RUN dotnet restore backend/Trynet.Api/Trynet.Api.csproj

COPY backend/Trynet.Api/ backend/Trynet.Api/
RUN dotnet publish backend/Trynet.Api/Trynet.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
COPY frontend/ frontend/
# Kandidatprofiler lagras i databasen. Inga CV-testfiler kopieras till driftimagen.

COPY demo-mail/ /app/demo-mail/
EXPOSE 8080
ENTRYPOINT ["dotnet", "Trynet.Api.dll"]

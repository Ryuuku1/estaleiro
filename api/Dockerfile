# Multi-stage build for Render (runtime: docker). Context = ./api
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first for layer caching
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Estaleiro.Domain/Estaleiro.Domain.csproj src/Estaleiro.Domain/
COPY src/Estaleiro.Application/Estaleiro.Application.csproj src/Estaleiro.Application/
COPY src/Estaleiro.Infrastructure/Estaleiro.Infrastructure.csproj src/Estaleiro.Infrastructure/
COPY src/Estaleiro.Api/Estaleiro.Api.csproj src/Estaleiro.Api/
RUN dotnet restore src/Estaleiro.Api/Estaleiro.Api.csproj

COPY src/ src/
RUN dotnet publish src/Estaleiro.Api/Estaleiro.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
# Render injects PORT; Program.cs binds 0.0.0.0:$PORT (default 5000 locally).
ENV ASPNETCORE_ENVIRONMENT=Production
ENTRYPOINT ["dotnet", "Estaleiro.Api.dll"]

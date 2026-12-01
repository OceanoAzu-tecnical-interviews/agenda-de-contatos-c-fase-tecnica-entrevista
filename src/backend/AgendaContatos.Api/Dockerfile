# Build com contexto na RAIZ do repositorio:
#   docker build -f src/backend/AgendaContatos.Api/Dockerfile .
# (o docker-compose.yml ja faz isso).

# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copia so os .csproj primeiro: o restore fica em cache enquanto as dependencias nao mudam.
COPY global.json ./
COPY src/backend/AgendaContatos.Domain/*.csproj src/backend/AgendaContatos.Domain/
COPY src/backend/AgendaContatos.Application/*.csproj src/backend/AgendaContatos.Application/
COPY src/backend/AgendaContatos.Infrastructure/*.csproj src/backend/AgendaContatos.Infrastructure/
COPY src/backend/AgendaContatos.Api/*.csproj src/backend/AgendaContatos.Api/
RUN dotnet restore src/backend/AgendaContatos.Api

COPY src/backend/ src/backend/
RUN dotnet publish src/backend/AgendaContatos.Api -c Release -o /app --no-restore

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# Usuario sem privilegios (a imagem ja traz o usuario "app"). Porta padrao do .NET 8: 8080.
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "AgendaContatos.Api.dll"]

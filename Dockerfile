# 1. Build the React app
FROM node:22-alpine AS web
WORKDIR /repo/web
COPY web/package*.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

# 2. Build the API
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /repo
COPY src/TributaFlow.Api/TributaFlow.Api.csproj src/TributaFlow.Api/
RUN dotnet restore src/TributaFlow.Api
COPY src/ src/
COPY --from=web /repo/src/TributaFlow.Api/wwwroot src/TributaFlow.Api/wwwroot
RUN dotnet publish src/TributaFlow.Api -c Release -o /out --no-restore

# 3. Small final image, without root permissions
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=api /out .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "TributaFlow.Api.dll"]

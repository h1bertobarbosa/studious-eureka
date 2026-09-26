FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

COPY estoqueVegetal.csproj ./
RUN dotnet restore estoqueVegetal.csproj

COPY . .
RUN dotnet publish estoqueVegetal.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app
RUN apk add --no-cache krb5-libs
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "estoqueVegetal.dll"]

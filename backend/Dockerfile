# Steg 1: bygg och publicera med hela SDK:n.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Kopiera bara projektfilerna först, så att restore cachas tills ett beroende ändras.
COPY src/Returspar.Domain/Returspar.Domain.csproj src/Returspar.Domain/
COPY src/Returspar.Application/Returspar.Application.csproj src/Returspar.Application/
COPY src/Returspar.Infrastructure/Returspar.Infrastructure.csproj src/Returspar.Infrastructure/
COPY src/Returspar.Api/Returspar.Api.csproj src/Returspar.Api/
RUN dotnet restore src/Returspar.Api/Returspar.Api.csproj

COPY src/ src/
RUN dotnet publish src/Returspar.Api/Returspar.Api.csproj -c Release -o /app --no-restore

# Steg 2: kör med en liten image utan skal.
# "extra" innehåller tidszoner (Europe/Stockholm) och ICU, som vanliga chiseled saknar.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS final
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Returspar.Api.dll"]

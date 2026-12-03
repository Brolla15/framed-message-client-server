# Build context is the repository root, because the client also needs the shared protocol project.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source
COPY global.json Directory.Build.props ./
COPY src/GlobalPayments.Protocol/GlobalPayments.Protocol.csproj src/GlobalPayments.Protocol/
COPY src/GlobalPayments.Client/GlobalPayments.Client.csproj src/GlobalPayments.Client/
RUN dotnet restore src/GlobalPayments.Client/GlobalPayments.Client.csproj
COPY src/GlobalPayments.Protocol/ src/GlobalPayments.Protocol/
COPY src/GlobalPayments.Client/ src/GlobalPayments.Client/
RUN dotnet publish src/GlobalPayments.Client/GlobalPayments.Client.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/runtime:11.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "GlobalPayments.Client.dll"]

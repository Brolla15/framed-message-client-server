# Build context is the repository root, because the server also needs the shared protocol project.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source
COPY global.json Directory.Build.props ./
COPY src/GlobalPayments.Protocol/GlobalPayments.Protocol.csproj src/GlobalPayments.Protocol/
COPY src/GlobalPayments.Server/GlobalPayments.Server.csproj src/GlobalPayments.Server/
RUN dotnet restore src/GlobalPayments.Server/GlobalPayments.Server.csproj
COPY src/GlobalPayments.Protocol/ src/GlobalPayments.Protocol/
COPY src/GlobalPayments.Server/ src/GlobalPayments.Server/
RUN dotnet publish src/GlobalPayments.Server/GlobalPayments.Server.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/runtime:11.0
WORKDIR /app
COPY --from=build /app .
# The output file lives in a volume; the folder must belong to the non-root user before the volume is created from it.
RUN mkdir /data && chown $APP_UID /data
USER $APP_UID
ENV Server__ListenAddress=0.0.0.0 \
    Server__OutputFile=/data/received-messages.txt
EXPOSE 5000
ENTRYPOINT ["dotnet", "GlobalPayments.Server.dll"]

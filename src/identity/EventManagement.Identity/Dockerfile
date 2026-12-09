# Build from the REPOSITORY ROOT (needs Directory.*.props, global.json):
#   docker build -f src/identity/EventManagement.Identity/Dockerfile -t eventmgmt-identity .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/identity/ src/identity/
RUN dotnet restore src/identity/EventManagement.Identity/EventManagement.Identity.csproj
RUN dotnet publish src/identity/EventManagement.Identity/EventManagement.Identity.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
# Signing/encryption PFX files are mounted at runtime (e.g. /run/secrets) and referenced via
# Idp__SigningCertificate__Path / Idp__EncryptionCertificate__Path. Never bake them into the image.
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ForwardedHeaders__Enabled=true
EXPOSE 8080
ENTRYPOINT ["dotnet", "EventManagement.Identity.dll"]

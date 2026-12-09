# Build from the REPOSITORY ROOT (needs Directory.*.props, global.json):
#   docker build -f src/api/EventManagement.Api/Dockerfile -t eventmgmt-api .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/api/ src/api/
RUN dotnet restore src/api/EventManagement.Api/EventManagement.Api.csproj
RUN dotnet publish src/api/EventManagement.Api/EventManagement.Api.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
# Non-root user provided by the official image. TLS terminates at the ingress/load balancer.
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ForwardedHeaders__Enabled=true \
    DOTNET_gcServer=1
EXPOSE 8080
# Probes: configure the orchestrator to call /health/live (liveness) and /health/ready (readiness).
ENTRYPOINT ["dotnet", "EventManagement.Api.dll"]

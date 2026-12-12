FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS sdk
WORKDIR /source

FROM sdk AS api-build
COPY src/PropertyHub.Api/PropertyHub.Api.csproj src/PropertyHub.Api/
RUN dotnet restore src/PropertyHub.Api
COPY src/Shared/ src/Shared/
COPY src/PropertyHub.Api/ src/PropertyHub.Api/
RUN dotnet publish src/PropertyHub.Api -c Release --no-restore -o /out

FROM api-build AS migrate
COPY .config/dotnet-tools.json .config/dotnet-tools.json
RUN dotnet tool restore
ENTRYPOINT ["dotnet", "ef", "database", "update", "--project", "src/PropertyHub.Api", "--configuration", "Release", "--no-build"]

FROM sdk AS web-build
COPY src/PropertyHub.Web/PropertyHub.Web.csproj src/PropertyHub.Web/
RUN dotnet restore src/PropertyHub.Web
COPY src/Shared/ src/Shared/
COPY src/PropertyHub.Web/ src/PropertyHub.Web/
RUN dotnet publish src/PropertyHub.Web -c Release --no-restore -o /out

FROM sdk AS worker-build
COPY src/PropertyHub.Worker/PropertyHub.Worker.csproj src/PropertyHub.Worker/
RUN dotnet restore src/PropertyHub.Worker
COPY src/PropertyHub.Worker/ src/PropertyHub.Worker/
RUN dotnet publish src/PropertyHub.Worker -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble AS http-runtime
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && install -d -o app -g app /home/app/.aspnet/DataProtection-Keys
WORKDIR /app
ENV HOME=/home/app ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app

FROM http-runtime AS api
COPY --from=api-build /out/ ./
ENTRYPOINT ["dotnet", "PropertyHub.Api.dll"]

FROM http-runtime AS web
COPY --from=web-build /out/ ./
ENTRYPOINT ["dotnet", "PropertyHub.Web.dll"]

FROM mcr.microsoft.com/dotnet/runtime:10.0-noble AS worker
WORKDIR /app
COPY --from=worker-build /out/ ./
USER app
ENTRYPOINT ["dotnet", "PropertyHub.Worker.dll"]

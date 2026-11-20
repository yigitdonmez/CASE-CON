# CASE:CON game server (ASP.NET Core + SignalR) — used by Render (render.yaml) and for local container tests:
#   docker build -t casecon-server .
#   docker run --rm -p 5000:10000 casecon-server      -> http://localhost:5000/health

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# restore first (cached while only code changes)
COPY src/ProjectTrust.Shared/ProjectTrust.Shared.csproj src/ProjectTrust.Shared/
COPY src/ProjectTrust.Server/ProjectTrust.Server.csproj src/ProjectTrust.Server/
RUN dotnet restore src/ProjectTrust.Server/ProjectTrust.Server.csproj
COPY src/ProjectTrust.Shared/ src/ProjectTrust.Shared/
COPY src/ProjectTrust.Server/ src/ProjectTrust.Server/
RUN dotnet publish src/ProjectTrust.Server/ProjectTrust.Server.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_ENVIRONMENT=Production \
    PORT=10000
EXPOSE 10000
# the image's built-in unprivileged user
USER $APP_UID
ENTRYPOINT ["dotnet", "ProjectTrust.Server.dll"]

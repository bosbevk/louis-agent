FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish "demos/starter/hosts/LouisAgent.Starter.Api/LouisAgent.Starter.Api.csproj" -c Release -o /app/publish

# The starter's host needs only the runtime: it names no pack, so it runs no build and no script.
FROM mcr.microsoft.com/dotnet/aspnet:11.0
# The packages come from Azure's mirror of Ubuntu's, so the image builds while Ubuntu's own servers don't answer;
# apt checks each list against Ubuntu's key, whichever server hands it over.
RUN sed -i -E 's#http://(archive|security)\.ubuntu\.com/ubuntu/#http://azure.archive.ubuntu.com/ubuntu/#' \
        /etc/apt/sources.list.d/ubuntu.sources \
    && apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
# Whatever the agent starts runs as skill-runner (Agent:Scripts:RunAs), a user of its own, never the app's.
RUN useradd --uid 10001 --create-home --shell /usr/sbin/nologin skill-runner
# The keys behind every sign-in are the app's alone: /sign-in-keys is made here, root's with mode 700, so the empty
# named volume mounted over it takes its owner and its mode, and the API refuses to start while the runner can reach it.
RUN mkdir -p /sign-in-keys && chmod 700 /sign-in-keys
WORKDIR /app
COPY --from=build /app/publish/ .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s CMD curl -fs http://localhost:8080/health || exit 1
ENTRYPOINT ["dotnet", "LouisAgent.Starter.Api.dll"]

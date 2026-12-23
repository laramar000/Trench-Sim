# The Trenches match server (src/Match.Server) as a container. Build from the repository root:
#   docker build -f deploy/Dockerfile -t trenches-server .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/Match.Server -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
# Records, the signing key and the matches in play live in /data: mount a volume there so they survive restarts.
VOLUME /data
EXPOSE 5080
# --address 0.0.0.0 so the proxy (another container) can reach it. Do not publish this port to the internet itself:
# the proxy in front of it adds the TLS that a https page needs for wss://.
ENTRYPOINT ["dotnet", "Match.Server.dll", "--address", "0.0.0.0", "--port", "5080", "--data", "/data"]

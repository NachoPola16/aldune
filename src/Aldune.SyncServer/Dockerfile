FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:75e4e163eab3277548a21815b44d3ac4aef3ecfd86150ab7543ba9074555dc2e AS build
WORKDIR /src
COPY . .
RUN dotnet restore src/Aldune.SyncServer/Aldune.SyncServer.csproj --locked-mode
RUN dotnet publish src/Aldune.SyncServer/Aldune.SyncServer.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:48d998547a4ababd526e52f9d11420393ca8671648025978813ec7f46feae8b4 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
# No root: con RCE o un fallo de rutas el atacante no sería root dentro del contenedor. /data se crea ya del usuario `app` para que un volumen
# NUEVO herede ese dueño; uno ya existente (creado como root) hay que pasarlo con `chown -R 1654:1654` antes de actualizar (ver docs/SYNC.md).
RUN mkdir -p /data && chown $APP_UID:$APP_UID /data
USER $APP_UID
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Aldune.SyncServer.dll"]

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY infra/infra.csproj infra/
COPY service/service.csproj service/
COPY api/api.csproj api/
RUN dotnet restore api/api.csproj

COPY infra/ infra/
COPY service/ service/
COPY api/ api/
RUN dotnet publish api/api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

COPY --from=build /app/publish .

USER $APP_UID
ENTRYPOINT ["dotnet", "api.dll"]


FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so the layer is cached until a project file changes.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Irma.ServiceDefaults/Irma.ServiceDefaults.csproj src/Irma.ServiceDefaults/
COPY src/Irma.Api/Irma.Api.csproj src/Irma.Api/
RUN dotnet restore src/Irma.Api/Irma.Api.csproj

COPY src/Irma.ServiceDefaults src/Irma.ServiceDefaults
COPY src/Irma.Api src/Irma.Api
RUN dotnet publish src/Irma.Api/Irma.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

# The base image provides a non-root user.
USER $APP_UID
ENTRYPOINT ["dotnet", "Irma.Api.dll"]

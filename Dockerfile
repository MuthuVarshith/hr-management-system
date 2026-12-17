# Build and publish in the SDK image, then ship only the runtime output.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Project files first: this layer is cached until a csproj changes, so an ordinary source edit
# does not re-run the restore.
COPY HRManagement.sln ./
COPY src/HRManagement.Domain/*.csproj src/HRManagement.Domain/
COPY src/HRManagement.Application/*.csproj src/HRManagement.Application/
COPY src/HRManagement.Infrastructure/*.csproj src/HRManagement.Infrastructure/
COPY src/HRManagement.Api/*.csproj src/HRManagement.Api/
COPY tests/HRManagement.Tests/*.csproj tests/HRManagement.Tests/
COPY tests/HRManagement.IntegrationTests/*.csproj tests/HRManagement.IntegrationTests/
RUN dotnet restore

COPY . .
RUN dotnet publish src/HRManagement.Api -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Runs as a non-root user: the base image provides `app` (uid 64198) for exactly this.
USER app

COPY --from=build /app/publish .

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

ENTRYPOINT ["dotnet", "HRManagement.Api.dll"]

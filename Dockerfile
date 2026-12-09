# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY maroon1.slnx ./
COPY Directory.Build.props ./
COPY api/Maroon1.Api.csproj api/
RUN dotnet restore api/Maroon1.Api.csproj

COPY api/ api/
RUN dotnet publish api/Maroon1.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage — Linux containers on Azure App Service (Windows or Linux plans)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Maroon1.Api.dll"]
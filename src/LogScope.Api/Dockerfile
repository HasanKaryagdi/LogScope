FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/LogScope.Api/LogScope.Api.csproj src/LogScope.Api/
RUN dotnet restore src/LogScope.Api/LogScope.Api.csproj
COPY src/LogScope.Api/ src/LogScope.Api/
RUN dotnet publish src/LogScope.Api/LogScope.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "LogScope.Api.dll"]

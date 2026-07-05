FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/LogScope.Generator/LogScope.Generator.csproj src/LogScope.Generator/
RUN dotnet restore src/LogScope.Generator/LogScope.Generator.csproj
COPY src/LogScope.Generator/ src/LogScope.Generator/
RUN dotnet publish src/LogScope.Generator/LogScope.Generator.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/runtime:8.0
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "LogScope.Generator.dll"]

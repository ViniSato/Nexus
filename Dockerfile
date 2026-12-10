FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Nexos.sln", "."]
COPY ["Nexos.API/Nexos.API.csproj", "Nexos.API/"]
COPY ["Nexos.Application/Nexos.Application.csproj", "Nexos.Application/"]
COPY ["Nexos.Domain/Nexos.Domain.csproj", "Nexos.Domain/"]
COPY ["Nexos.Infrastructure/Nexos.Infrastructure.csproj", "Nexos.Infrastructure/"]
COPY ["Nexos.Tests/Nexos.Tests.csproj", "Nexos.Tests/"]
RUN dotnet restore "Nexos.sln"

COPY . .
RUN dotnet publish "Nexos.API/Nexos.API.csproj" \
    --configuration Release \
    --output /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_HTTP_PORTS=10000
EXPOSE 10000

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Nexos.API.dll"]

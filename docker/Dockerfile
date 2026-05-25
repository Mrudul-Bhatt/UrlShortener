FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["Directory.Build.props", "."]
COPY ["UrlShortener.sln", "."]
COPY ["src/UrlShortener.Api/UrlShortener.Api.csproj",                      "src/UrlShortener.Api/"]
COPY ["src/UrlShortener.Application/UrlShortener.Application.csproj",      "src/UrlShortener.Application/"]
COPY ["src/UrlShortener.Infrastructure/UrlShortener.Infrastructure.csproj","src/UrlShortener.Infrastructure/"]
COPY ["src/UrlShortener.Domain/UrlShortener.Domain.csproj",                "src/UrlShortener.Domain/"]

RUN dotnet restore "src/UrlShortener.Api/UrlShortener.Api.csproj"

COPY . .
WORKDIR "/src/src/UrlShortener.Api"
RUN dotnet publish -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

RUN addgroup --system appgroup && adduser --system --ingroup appgroup appuser
USER appuser

COPY --from=build /app/publish .

EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080

ENTRYPOINT ["dotnet", "UrlShortener.Api.dll"]

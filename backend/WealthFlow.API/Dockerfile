FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS build
WORKDIR /src
COPY WealthFlow.API.csproj ./
RUN dotnet restore WealthFlow.API.csproj
COPY . .
RUN dotnet publish WealthFlow.API.csproj -c Release --no-restore -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble
WORKDIR /app
COPY --from=build /publish/ ./
# New named volumes inherit these private, app-owned subdirectories.
RUN install -d -m 0700 -o app -g app \
    /var/lib/wealthflow/kyc/files /var/lib/wealthflow/keys/ring
USER app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "WealthFlow.API.dll"]

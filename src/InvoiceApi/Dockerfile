FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/InvoiceApi/InvoiceApi.csproj", "src/InvoiceApi/"]
RUN dotnet restore "src/InvoiceApi/InvoiceApi.csproj"

COPY . .
WORKDIR "/src/src/InvoiceApi"
RUN dotnet publish "InvoiceApi.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 80
EXPOSE 443

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "InvoiceApi.dll"]

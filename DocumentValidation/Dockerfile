FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY DocumentValidation/DocumentValidation.csproj DocumentValidation/
RUN dotnet restore DocumentValidation/DocumentValidation.csproj

COPY DocumentValidation/ DocumentValidation/
RUN dotnet publish DocumentValidation/DocumentValidation.csproj \
    --configuration Release \
    --output /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "DocumentValidation.dll"]

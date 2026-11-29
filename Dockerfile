# Stage 1: Build & Publish ASP.NET Core MVC (.NET 11)
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Restore dependencies first for better Docker layer caching
COPY devex/devex.csproj devex/
RUN dotnet restore devex/devex.csproj

# Copy the rest of the project and publish Release output
COPY devex/ devex/
RUN dotnet publish devex/devex.csproj -c Release -o /app/publish --no-restore

# Stage 2: Lightweight ASP.NET Core Runtime
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

# Program.cs automatically binds to http://0.0.0.0:$PORT when PORT is set by Vercel.
ENV ASPNETCORE_ENVIRONMENT=Production
ENV PORT=8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "devex.dll"]

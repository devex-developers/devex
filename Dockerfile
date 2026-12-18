# Stage 1: Build & Publish ASP.NET Core MVC (.NET 11)
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Restore dependencies first for better Docker layer caching
COPY devex/devex.csproj devex/
RUN dotnet restore devex/devex.csproj

# Copy the rest of the project and publish Release output
COPY devex/ devex/
RUN dotnet publish devex/devex.csproj -c Release -o /app/publish --no-restore

# Stage 2: ASP.NET Core + .NET 11 SDK runtime (required for in-container C# sandbox compilation on Vercel)
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .
COPY db/seed/ db/seed/
COPY runner/RunnerTemplate.csproj /tmp/prewarm/Runner.csproj

# Pre-warm .NET SDK / ASP.NET Core framework packs so sandbox builds run fast offline
RUN printf 'Console.WriteLine("ok");\n' > /tmp/prewarm/Program.cs && \
    dotnet build /tmp/prewarm/Runner.csproj -c Release --nologo -v quiet && \
    rm -rf /tmp/prewarm

# Program.cs automatically binds to http://0.0.0.0:$PORT when PORT is set by Vercel.
ENV ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
    DOTNET_NOLOGO=1 \
    HOME=/tmp \
    PORT=8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "devex.dll"]

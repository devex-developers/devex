# Isolated C# Execution Runner Image (Spec: FR-14, FR-16, R-01, R-03)
# Build locally with: docker build -t devex-csharp-runner:latest ./runner
FROM mcr.microsoft.com/dotnet/sdk:11.0

ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
    DOTNET_NOLOGO=1 \
    DOTNET_EnableWriteXorExecute=0 \
    HOME=/tmp

WORKDIR /opt/runner

COPY RunnerTemplate.csproj /opt/runner/RunnerTemplate.csproj
COPY entrypoint.sh /opt/runner/entrypoint.sh
RUN chmod +x /opt/runner/entrypoint.sh

# Pre-restore the template project at build time so runtime containers work with --network=none
RUN mkdir -p /tmp/prewarm && \
    cp /opt/runner/RunnerTemplate.csproj /tmp/prewarm/Runner.csproj && \
    printf 'Console.WriteLine("ok");\n' > /tmp/prewarm/Program.cs && \
    dotnet restore /tmp/prewarm/Runner.csproj && \
    rm -rf /tmp/prewarm

# Create unprivileged non-root user for executing untrusted learner code
RUN useradd --create-home --shell /bin/sh runner && \
    mkdir -p /workspace && \
    chown -R runner:runner /opt/runner /workspace

USER runner

ENTRYPOINT ["/opt/runner/entrypoint.sh"]

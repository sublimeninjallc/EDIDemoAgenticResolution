# Multi-stage build for TrueCommerce API (.NET 10)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS builder

WORKDIR /src

# Copy project files
COPY ["src/TrueCommerce.Api/TrueCommerce.Api.csproj", "src/TrueCommerce.Api/"]

# Restore dependencies (cached layer)
RUN dotnet restore "src/TrueCommerce.Api/TrueCommerce.Api.csproj"

# Copy source code
COPY ["src/TrueCommerce.Api/", "src/TrueCommerce.Api/"]

# Publish (includes build)
RUN dotnet publish "src/TrueCommerce.Api/TrueCommerce.Api.csproj" -c Release -o /app/publish --no-restore

# Runtime image
FROM mcr.microsoft.com/dotnet/aspnet:10.0

WORKDIR /app

# curl is required by the container health check (not present in the base image)
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

# Create non-root user
RUN groupadd -r dotnetuser && useradd -r -g dotnetuser dotnetuser

# Copy published files from builder
COPY --from=builder /app/publish .

# Create logs directory and set permissions for non-root user
RUN mkdir -p /app/logs && chown -R dotnetuser:dotnetuser /app/logs

# Health check - verify API endpoint is responding
HEALTHCHECK --interval=30s --timeout=3s --start-period=40s --retries=3 \
    CMD curl -f http://localhost:5000/health || exit 1

# Expose port
EXPOSE 5000

# Set environment
ENV ASPNETCORE_URLS=http://+:5000
ENV ASPNETCORE_ENVIRONMENT=Production

# Run as non-root user
USER dotnetuser

ENTRYPOINT ["dotnet", "TrueCommerce.Api.dll"]

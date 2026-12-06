# Base runtime image
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER root
RUN mkdir -p /app/wwwroot/uploads /app/PrivateUploads && chown -R app:app /app
USER app
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

# SDK image for building the application
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Copy project file first to take advantage of Docker layer caching during restore
COPY ["CML/CML.csproj", "CML/"]
COPY ["CML.Core/CML.Core.csproj", "CML.Core/"]
RUN dotnet restore "CML/CML.csproj"

# Copy the rest of the source files and build
COPY . .
WORKDIR "/src/CML"
RUN dotnet build "CML.csproj" -c $BUILD_CONFIGURATION -o /app/build

# Publish stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "CML.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# Final production stage
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

ENTRYPOINT ["dotnet", "CML.dll"]

# syntax=docker/dockerfile:1

# Build on the build machine's own architecture and cross-compile for the target (no emulation needed)
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG TARGETARCH
WORKDIR /src
COPY WissididomApi/WissididomApi.csproj WissididomApi/
RUN dotnet restore WissididomApi/WissididomApi.csproj -a $TARGETARCH
COPY WissididomApi/ WissididomApi/
# The build context has no .git folder, so skip Source Link's git queries
RUN dotnet publish WissididomApi/WissididomApi.csproj -c Release -a $TARGETARCH --no-restore -o /app \
    -p:EnableSourceControlManagerQueries=false

# "chiseled-extra": a minimal image without shell or package manager that runs as a non-root user,
# but includes ICU and time zone data, which the date/time and culture features need
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "WissididomApi.dll"]

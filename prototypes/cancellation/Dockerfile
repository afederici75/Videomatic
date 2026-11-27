# PROTOTYPE - throwaway.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY Probe Probe
RUN dotnet publish Probe -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0
RUN apt-get update \
 && apt-get install -y --no-install-recommends ffmpeg libgomp1 cuda-cudart-13-1 libcublas-13-1 python3-venv \
 && rm -rf /var/lib/apt/lists/* \
 && python3 -m venv /opt/yt && /opt/yt/bin/pip install --no-cache-dir "yt-dlp[default]==2026.11.23"
COPY --from=docker.io/library/node:22-slim /usr/local/bin/node /usr/local/bin/node
ENV LD_LIBRARY_PATH=/usr/local/cuda-13.1/targets/x86_64-linux/lib PATH=/opt/yt/bin:$PATH
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "Probe.dll"]

# PROTOTYPE - throwaway.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY ServiceDefaults ServiceDefaults
COPY Probe Probe
RUN dotnet publish Probe -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0
# cuda-*: Whisper on CUDA. libvulkan1 and libegl1: Whisper on Vulkan. Both here only to compare them.
RUN apt-get update \
 && apt-get install -y --no-install-recommends ffmpeg libgomp1 libvulkan1 libegl1 cuda-cudart-13-1 libcublas-13-1 \
 && rm -rf /var/lib/apt/lists/*
ENV LD_LIBRARY_PATH=/usr/local/cuda-13.1/targets/x86_64-linux/lib
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "Probe.dll"]

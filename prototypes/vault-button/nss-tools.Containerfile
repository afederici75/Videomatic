FROM docker.io/library/debian:bookworm-slim
RUN apt-get update -q && apt-get install -qy libnss3-tools

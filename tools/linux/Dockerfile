# A local Linux for ADR-0015: Ubuntu 24.04 with the pinned .NET SDK 10.0.401 and the system C linker.
# Build: docker build -t safesharp-linux-dev tools/linux
# The base image is pinned by digest. The apt packages are whatever Ubuntu 24.04 serves on the day of the build;
# run `docker run --rm safesharp-linux-dev versions` to see which ones a build got.
FROM mcr.microsoft.com/dotnet/sdk:10.0.401-noble-amd64@sha256:0eeb52c76e35a5431ca707ad2bc75e38006a05393045d8532ae44c15d9474523

RUN apt-get update \
    && apt-get install -y --no-install-recommends gcc libc6-dev binutils \
    && rm -rf /var/lib/apt/lists/*

COPY versions /usr/local/bin/versions
RUN chmod 0755 /usr/local/bin/versions

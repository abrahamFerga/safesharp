# A local Linux for ADR-0015: Ubuntu 24.04 with the pinned .NET SDK 11.0.101 and the system C linker.
# Build: docker build -t safesharp-linux-dev tools/linux
# The base image is pinned by digest. It is the image of SDK 10.0.401 on Ubuntu 24.04, kept as the base because MCR has
# no .NET 11 SDK image on Ubuntu 24.04, only on 26.04, which would change the Linux host of ADR-0015 (ADR-0020). SDK
# 11.0.101 is added from the same archive and SHA-512 as tools/cloud/setup.sh, and comes first on PATH, so it is the
# only SDK that `dotnet` sees. The apt packages are whatever Ubuntu 24.04 serves on the day of the build; run
# `docker run --rm safesharp-linux-dev versions` to see which ones a build got.
FROM mcr.microsoft.com/dotnet/sdk:10.0.401-noble-amd64@sha256:0eeb52c76e35a5431ca707ad2bc75e38006a05393045d8532ae44c15d9474523

ARG SDK_VERSION=11.0.101
# From https://builds.dotnet.microsoft.com/dotnet/release-metadata/11.0/releases.json, also in docs/toolchain-lock.json.
ARG SDK_SHA512=295c0ef8402bc44557afca3ec502aae5cff0fd3b0311e3aa617b15b04d5346bec039012c109fc27f116ab4db2b96f3af0846d72b38dfc5fd7d1aa2c0fc2d6c06

RUN apt-get update \
    && apt-get install -y --no-install-recommends gcc libc6-dev binutils \
    && rm -rf /var/lib/apt/lists/*

RUN curl -fsSL -o /tmp/sdk.tar.gz "https://builds.dotnet.microsoft.com/dotnet/Sdk/$SDK_VERSION/dotnet-sdk-$SDK_VERSION-linux-x64.tar.gz" \
    && echo "$SDK_SHA512  /tmp/sdk.tar.gz" | sha512sum -c - \
    && mkdir -p /opt/dotnet-$SDK_VERSION \
    && tar -xzf /tmp/sdk.tar.gz --no-same-owner -C /opt/dotnet-$SDK_VERSION \
    && rm /tmp/sdk.tar.gz

ENV DOTNET_ROOT=/opt/dotnet-$SDK_VERSION \
    PATH=/opt/dotnet-$SDK_VERSION:$PATH

COPY versions /usr/local/bin/versions
RUN chmod 0755 /usr/local/bin/versions

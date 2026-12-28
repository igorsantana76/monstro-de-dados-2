FROM mcr.microsoft.com/dotnet/sdk:9.0.102-noble AS dotnet9
FROM devkitpro/devkita64:20260219
COPY --from=dotnet9 /usr/share/dotnet /usr/share/dotnet
RUN ln -sf /usr/share/dotnet/dotnet /usr/bin/dotnet
ENV DOTNET_ROOT=/usr/share/dotnet
ENV PATH=/usr/share/dotnet:/opt/devkitpro/devkitA64/bin:/opt/devkitpro/tools/bin:${PATH}

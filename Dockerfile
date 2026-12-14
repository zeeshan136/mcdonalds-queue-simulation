FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish QueueModelingGUI/QueueModelingGUI.csproj \
    --configuration Release \
    --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
ENV DEBIAN_FRONTEND=noninteractive
RUN apt-get update \
    && apt-get install --yes --no-install-recommends \
        apache2-utils \
        bash \
        curl \
        gettext-base \
        libfontconfig1 \
        libgl1 \
        libx11-6 \
        libxext6 \
        libxrender1 \
        nginx \
        novnc \
        openssl \
        websockify \
        x11-utils \
        x11vnc \
        xauth \
        xvfb \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish/ ./
COPY deploy/nginx.conf.template /etc/nginx/templates/default.conf.template
COPY deploy/start-remote-desktop.sh /usr/local/bin/start-remote-desktop
RUN chmod 0755 /usr/local/bin/start-remote-desktop

CMD ["/usr/local/bin/start-remote-desktop"]

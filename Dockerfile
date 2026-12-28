# syntax=docker/dockerfile:1
# Arteria broker image, built from source:
#
#   docker build -t arteria .
#   docker run -d --name arteria -p 5680:5680 -p 127.0.0.1:5681:5681 \
#     -v arteria-data:/data -e ARTERIA_ADMIN_TOKEN=change-me arteria
#
# The runtime config is deploy/container.toml (no tokens baked in). Override it with a file
# mounted at /etc/arteria/arteria.toml or with ARTERIA_* environment variables; see README.md.
ARG BLOOD_VERSION=0.0.25
ARG VERSION=0.0.2

FROM registry.opensuse.org/opensuse/tumbleweed:latest AS build
ARG BLOOD_VERSION
RUN zypper --non-interactive install --no-recommends clang findutils gawk git \
  && zypper clean --all
RUN curl -fsSL https://raw.githubusercontent.com/anomalyco/blood/HEAD/tools/install/install.sh -o /tmp/install.sh \
  && sh /tmp/install.sh --version "$BLOOD_VERSION" --root /opt/blood \
  && rm /tmp/install.sh
ENV PATH="/opt/blood/bin:${PATH}"
WORKDIR /src
COPY workspace.blood package.lock ./
COPY wire/package.blood wire/package.blood
COPY broker/package.blood broker/package.blood
COPY ctl/package.blood ctl/package.blood
COPY tui/package.blood tui/package.blood
COPY client/blood/package.blood client/blood/package.blood
RUN blood pkg fetch
COPY wire ./wire
COPY broker ./broker
COPY ctl ./ctl
COPY tui ./tui
COPY client/blood ./client/blood
RUN blood build arteria.main -o /out/arteria

FROM registry.opensuse.org/opensuse/tumbleweed:latest AS runtime
ARG VERSION
LABEL org.opencontainers.image.title="Arteria" \
      org.opencontainers.image.description="Self-hosted message broker" \
      org.opencontainers.image.source="https://github.com/liidtke/arteria" \
      org.opencontainers.image.url="https://github.com/liidtke/arteria" \
      org.opencontainers.image.licenses="MIT" \
      org.opencontainers.image.version="${VERSION}"
RUN useradd --system --no-create-home --home-dir /data --shell /sbin/nologin arteria \
  && mkdir -p /data /etc/arteria \
  && chown arteria /data
COPY --from=build /out/arteria /usr/local/bin/arteria
COPY deploy/container.toml /etc/arteria/arteria.toml
USER arteria
VOLUME /data
EXPOSE 5680 5681
ENV ARTERIA_CONFIG=/etc/arteria/arteria.toml
HEALTHCHECK --interval=30s --timeout=3s --start-period=5s --retries=3 \
  CMD ["/bin/bash", "-c", "addr=${ARTERIA_ADMIN_LISTEN:-0.0.0.0:5681}; port=${addr##*:}; exec 3<>/dev/tcp/127.0.0.1/$port && printf 'GET /health HTTP/1.0\\r\\nHost: localhost\\r\\n\\r\\n' >&3 && grep -q '200 OK' <&3"]
STOPSIGNAL SIGTERM
ENTRYPOINT ["/usr/local/bin/arteria"]
CMD ["serve"]

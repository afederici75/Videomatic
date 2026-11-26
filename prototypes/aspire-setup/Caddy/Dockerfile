# PROTOTYPE - throwaway. Cloudflare stands in for whichever DNS provider holds the domain.
FROM docker.io/library/caddy:2-builder AS build
RUN xcaddy build --with github.com/caddy-dns/cloudflare

FROM docker.io/library/caddy:2
COPY --from=build /usr/bin/caddy /usr/bin/caddy
COPY Caddyfile /etc/caddy/Caddyfile

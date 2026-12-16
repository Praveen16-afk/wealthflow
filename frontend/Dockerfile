FROM node:22-bookworm-slim AS build
WORKDIR /src
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
ARG VITE_TURNSTILE_SITE_KEY
RUN test -n "$VITE_TURNSTILE_SITE_KEY" && npm run build

FROM caddy:2-alpine
COPY --from=build /src/dist/ /srv/
COPY Caddyfile /etc/caddy/Caddyfile

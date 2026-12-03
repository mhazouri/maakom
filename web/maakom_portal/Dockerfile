# syntax=docker/dockerfile:1
# MA'AKOM administrative portals – Angular production build served by unprivileged nginx under /portal/.
FROM node:24.20.0-bookworm-slim AS build
WORKDIR /app
ENV NG_CLI_ANALYTICS=false CI=true
COPY package.json package-lock.json ./
RUN --mount=type=cache,id=maakom-npm,target=/root/.npm npm ci --no-audit --no-fund
COPY . .
RUN npx ng build --configuration production --base-href /portal/

FROM nginxinc/nginx-unprivileged:1.29-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/maakom_portal/browser /usr/share/nginx/html/portal
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=3s CMD wget -qO- http://127.0.0.1:8080/healthz >/dev/null || exit 1

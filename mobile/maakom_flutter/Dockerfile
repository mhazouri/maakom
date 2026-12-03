# syntax=docker/dockerfile:1
# MA'AKOM citizen app – Flutter Web build served by unprivileged nginx under /citizen/ (port 8080).
#   docker build -t maakom/citizen-web:1.0.0 .
#   docker run --rm -p 8080:8080 maakom/citizen-web:1.0.0      →  http://localhost:8080/citizen/
# Runtime configuration: /usr/share/nginx/html/citizen/config.json (mount/override it; empty apiBaseUrl = same origin).

FROM instrumentisto/flutter:3.41.6-androidsdk36-r0 AS build
WORKDIR /src
RUN flutter config --no-analytics >/dev/null
COPY pubspec.yaml pubspec.lock ./
RUN flutter pub get
COPY . .
# Brand of the launcher/PWA icons, web manifest and first-start default (the app follows GET /api/app/branding at runtime).
ARG MAAKOM_BRAND=maakum
RUN sh tool/apply_brand.sh "$MAAKOM_BRAND" \
 && flutter build web --release --base-href /citizen/ --no-web-resources-cdn --dart-define=MAAKOM_BRAND="$MAAKOM_BRAND" \
 && test -f build/web/index.html && grep -q '<base href="/citizen/">' build/web/index.html

FROM nginxinc/nginx-unprivileged:1.29-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY maakom-headers.inc /etc/nginx/conf.d/maakom-headers.inc
COPY --from=build /src/build/web /usr/share/nginx/html/citizen
COPY web/config.json /usr/share/nginx/html/citizen/config.json
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=3s CMD wget -qO- http://127.0.0.1:8080/healthz >/dev/null || exit 1

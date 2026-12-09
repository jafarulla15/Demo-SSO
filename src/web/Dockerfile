# Build from the REPOSITORY ROOT (needs deploy/web/nginx.conf):
#   docker build -f src/web/Dockerfile -t eventmgmt-web .
# config.json is environment-specific: mount it at /usr/share/nginx/html/config.json at runtime.
FROM node:24-alpine AS build
WORKDIR /web
COPY src/web/package.json src/web/package-lock.json ./
RUN npm ci --ignore-scripts
COPY src/web/ ./
RUN npm run build

FROM nginxinc/nginx-unprivileged:stable-alpine AS runtime
COPY deploy/web/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /web/dist/event-management-web/browser /usr/share/nginx/html
EXPOSE 8080

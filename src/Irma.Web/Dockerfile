FROM node:22-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

FROM nginxinc/nginx-unprivileged:1.27-alpine AS runtime

# nginx renders /etc/nginx/templates/*.template with the container's environment at start-up.
COPY nginx.conf.template /etc/nginx/templates/default.conf.template
# Source for the headers file; the start-up script fills in the sign-in host and writes /tmp/runtime/security-headers.conf.
COPY security-headers.conf /etc/nginx/security-headers.conf.src
COPY --from=build /app/dist /usr/share/nginx/html

# Writes /tmp/runtime/config.json (API settings, Entra IDs) so the same image runs in every environment.
COPY --chmod=755 docker-entrypoint.d/40-write-config.sh /docker-entrypoint.d/40-write-config.sh

# Where /api/ requests are proxied; override per environment (Aspire sets it).
ENV API_UPSTREAM=http://api:8080
EXPOSE 8080

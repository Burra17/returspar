# Steg 1: bygg med samma Node-version som .nvmrc.
FROM node:24-alpine AS build
WORKDIR /app

# Kopiera bara package-filerna först, så att npm ci cachas tills ett beroende ändras.
COPY package.json package-lock.json ./
RUN npm ci

COPY . .
# Vite bakar in VITE_API_URL när appen byggs, inte när den körs.
ARG VITE_API_URL
ENV VITE_API_URL=$VITE_API_URL
RUN npm run build

# Steg 2: servera de byggda filerna med nginx som inte kör som root.
FROM nginxinc/nginx-unprivileged:1.30-alpine AS final
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 8080

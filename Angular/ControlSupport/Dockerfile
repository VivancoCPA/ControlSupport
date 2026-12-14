# syntax=docker/dockerfile:1
# SPA compilada servida por Nginx (design D14). La configuración de cada entorno se monta sobre
# /usr/share/nginx/html/config/config.json: la misma imagen sirve para todos los entornos.
#   docker build -t controlsupport-web Angular/ControlSupport

FROM node:24-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

FROM nginx:1.29-alpine AS web
COPY --from=build /app/dist/ControlSupport/browser /usr/share/nginx/html
EXPOSE 80

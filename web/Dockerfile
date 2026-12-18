FROM node:22-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npx ng build

FROM nginxinc/nginx-unprivileged:stable-alpine
COPY --from=build /app/dist/web/browser /usr/share/nginx/html
EXPOSE 8080

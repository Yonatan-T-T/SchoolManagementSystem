# syntax=docker/dockerfile:1
# Build either portal:  docker build -f docker/portal.Dockerfile --build-arg APP=student-portal .
FROM node:22-alpine AS build
ARG APP
RUN corepack enable
WORKDIR /repo
COPY pnpm-lock.yaml pnpm-workspace.yaml package.json turbo.json tsconfig.base.json tsconfig.json tailwind.config.js ./
COPY apps ./apps
COPY packages ./packages
RUN pnpm install --frozen-lockfile
RUN pnpm --filter ${APP}... build

FROM nginx:1.27-alpine
ARG APP
COPY docker/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /repo/apps/${APP}/dist /usr/share/nginx/html
EXPOSE 80

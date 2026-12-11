FROM oven/bun:1 AS build
WORKDIR /app

ARG BUN_PUBLIC_API_URL=https://be-exam-backend.fly.dev
ENV BUN_PUBLIC_API_URL=$BUN_PUBLIC_API_URL   

COPY package.json bun.lock ./
RUN bun install --frozen-lockfile

COPY . . 
RUN bun run build

FROM nginxinc/nginx-unprivileged:alpine AS final
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 8080
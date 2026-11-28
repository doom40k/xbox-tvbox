FROM node:22-alpine
WORKDIR /app
ENV NODE_ENV=production
RUN corepack enable && corepack prepare pnpm@9.1.3 --activate
COPY package.json pnpm-lock.yaml* ./
RUN pnpm install --prod
COPY src ./src
RUN mkdir -p /data
EXPOSE 4567
CMD ["node", "src/server.mjs"]

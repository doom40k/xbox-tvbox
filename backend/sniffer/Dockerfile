FROM mcr.microsoft.com/playwright:v1.49.1-noble
WORKDIR /app
RUN corepack enable && corepack prepare pnpm@9.1.3 --activate
COPY package.json pnpm-lock.yaml* ./
RUN pnpm install --prod
COPY server.mjs ./
EXPOSE 4568
CMD ["node", "server.mjs"]

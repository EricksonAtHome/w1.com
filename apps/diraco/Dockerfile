# ==============================================================================
# Stage 1: Build
# ==============================================================================
FROM node:22-alpine AS builder

WORKDIR /app

RUN corepack enable && corepack prepare pnpm@9.15.9 --activate

# Hoist deps so the runtime image can copy a real node_modules tree
RUN printf 'node-linker=hoisted\n' > .npmrc

COPY package.json pnpm-lock.yaml pnpm-workspace.yaml ./
COPY packages/arabicdiraco-sdk-typescript ./packages/arabicdiraco-sdk-typescript
COPY packages/prysel-sso ./packages/prysel-sso
COPY apps/diraco ./apps/diraco

RUN pnpm install --filter @arabicdiraco/sdk... --filter @prysel/sso... --filter @arabicdiraco/diraco...
RUN pnpm -C packages/arabicdiraco-sdk-typescript run build
RUN pnpm -C packages/prysel-sso run build
RUN pnpm -C apps/diraco run build

# ==============================================================================
# Stage 2: Minimal Production Runtime
# ==============================================================================
FROM node:22-alpine AS runner

WORKDIR /app

ENV NODE_ENV=production
ENV PORT=3002
ENV HOST=0.0.0.0

COPY --from=builder --chown=node:node /app/apps/diraco/build ./build
COPY --from=builder --chown=node:node /app/apps/diraco/package.json ./package.json
COPY --from=builder --chown=node:node /app/node_modules ./node_modules
COPY --from=builder --chown=node:node /app/packages/arabicdiraco-sdk-typescript ./packages/arabicdiraco-sdk-typescript
COPY --from=builder --chown=node:node /app/packages/prysel-sso ./packages/prysel-sso

USER node

EXPOSE 3002

HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
  CMD node -e "fetch('http://127.0.0.1:3002/').then(r=>process.exit(r.ok?0:1)).catch(()=>process.exit(1))"

ENTRYPOINT ["node"]
CMD ["build/index.js"]

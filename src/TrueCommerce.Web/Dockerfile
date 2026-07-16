# Build stage
# NOTE: build context is the REPO ROOT (see docker-compose.yml) so the canonical
# assignment/ documents are available to the Vite build, which bundles them into
# dist/assignment for the in-app Deliverables viewer.
FROM node:20-alpine AS builder

WORKDIR /repo/src/TrueCommerce.Web

# Copy package files
COPY src/TrueCommerce.Web/package*.json ./

# Install dependencies
RUN npm ci

# Copy web source and the canonical assignment documents
COPY src/TrueCommerce.Web/ ./
COPY assignment/ /repo/assignment/

# Build React app
RUN npm run build

# Runtime stage
FROM node:20-alpine

WORKDIR /app

# Install serve to run the app
RUN npm install -g serve

# Copy built app from builder
COPY --from=builder /repo/src/TrueCommerce.Web/dist ./dist

# Health check
HEALTHCHECK --interval=30s --timeout=3s --start-period=5s --retries=3 \
    CMD wget --quiet --tries=1 --spider http://localhost:3000 || exit 1

EXPOSE 3000

CMD ["serve", "-s", "dist", "-l", "3000"]

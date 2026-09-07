# Infinity Games

Premium digital game store, library, and launcher foundation.

Phase 1 delivers the catalog, design system, REST API, and PostgreSQL schema. Authentication, payments, downloads, and admin tools are intentionally not implemented yet.

## Requirements

* Node.js 20+
* PostgreSQL 16+ (or the bundled embedded PostgreSQL for local development)
* VS Code

## Setup

1. Clone the repository
2. Open the folder in VS Code
3. Install dependencies:

```bash
npm install
```

4. Create your environment file:

```bash
cp .env.example .env
```

5. Configure PostgreSQL. Either:

* Provide `DATABASE_URL` for an existing PostgreSQL instance, or
* Leave `EMBEDDED_POSTGRES=true` so `npm run dev` starts a local engine automatically

6. Generate the Prisma client (Prisma 7 + PostgreSQL adapter):

```bash
npx prisma generate
```

This repository also includes `npm run prisma:generate`, which works even when Prisma cannot download native engine binaries (WASM fallback).

7. Run migrations:

```bash
npx prisma migrate dev
```

If you are applying an existing migration set (including CI/production):

```bash
npx prisma migrate deploy
```

8. Seed fictional demo games:

```bash
npx prisma db seed
```

9. Start the development servers (API + web):

```bash
npm run dev
```

Then open [http://localhost:3000](http://localhost:3000).

`npm run dev` also generates Prisma, applies migrations, and seeds when the local database is empty enough to accept the seed upserts.

## Development

| Command | Description |
| --- | --- |
| `npm install` | Install workspace dependencies |
| `npm run dev` | Start embedded/local PostgreSQL (optional), migrate, seed, API, and Next.js |
| `npm run dev:web` | Next.js only, `0.0.0.0:3000` |
| `npm run dev:backend` | API only, `0.0.0.0:4000` |
| `npx prisma generate` | Generate Prisma client |
| `npx prisma migrate dev` | Create/apply development migrations |
| `npx prisma migrate deploy` | Apply migrations (production) |
| `npx prisma db seed` | Seed fictional catalog data |
| `npx prisma validate` | Validate the Prisma schema |
| `npm run typecheck` | TypeScript checks for shared, API, and web |
| `npm run lint` | ESLint |
| `npm test` | API unit/contract tests |
| `npm run build` | Production build |
| `npm start` | Production API + web |

The Next.js app proxies `/api/*` to the backend (`API_URL`, default `http://127.0.0.1:4000`). Browser code always uses relative `/api` URLs.

## Environment Variables

Copy `.env.example` to `.env`. Never commit `.env`.

| Variable | Purpose |
| --- | --- |
| `DATABASE_URL` | PostgreSQL connection string |
| `NEXT_PUBLIC_APP_URL` | Public site URL |
| `API_URL` | URL the Next.js server uses to reach the API |
| `API_PORT` | Backend listen port (default `4000`) |
| `PORT` | Frontend listen port (default `3000`) |
| `SESSION_SECRET` | Reserved for a later auth phase |
| `INITIAL_ADMIN_EMAIL` | Reserved bootstrap email |
| `INITIAL_ADMIN_PASSWORD` | Leave empty — never store a real admin password in Git |
| `GOOGLE_CLIENT_ID` / `GOOGLE_CLIENT_SECRET` | Reserved for later OAuth |
| `PAYMENT_PROVIDER` / `PAYMENT_SECRET` | Reserved for later payments |
| `STORAGE_ENDPOINT` / `STORAGE_ACCESS_KEY` / `STORAGE_SECRET_KEY` / `STORAGE_BUCKET` | Reserved for later object storage |
| `EMBEDDED_POSTGRES` | `true` to auto-start local PostgreSQL in development |
| `POSTGRES_PORT` | Local PostgreSQL port |

Production values must be set in the hosting provider. Do not put production secrets in source control.

## Architecture

```text
User
 ↓
Infinity Games website (Next.js)
 ↓  /api rewrite
Backend API (Express + TypeScript)
 ↓
PostgreSQL (Prisma)

Later phases:
Game files → object storage → signed URLs → Infinity Games launcher
```

```text
web/          Next.js App Router UI
backend/      REST API
prisma/       Schema, migrations, seed
shared/       Shared TypeScript types
tests/        Extra contract tests
```

### API (Phase 1)

* `GET /api/health`
* `GET /api/games`
* `GET /api/games/:slug`
* `GET /api/categories`
* `GET /api/genres`

Health example:

```json
{
  "status": "ok",
  "service": "infinity-games-api",
  "database": "connected",
  "timestamp": "2026-09-07T00:00:00.000Z"
}
```

If PostgreSQL is down, health returns `503` with `"status": "degraded"` and `"database": "unavailable"`. Connection strings are never included in error payloads.

## Security

* `.env` must never be committed.
* `.env.example` contains placeholders only.
* No real admin password is created or seeded.
* Payment, OAuth, and storage secrets are unused in Phase 1.
* Demo games are fictional originals with original artwork.

## Deployment

See [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) for GitHub, production environment variables, managed PostgreSQL, and hosting notes.

## License

Private project. All demo titles and artwork are original Infinity Games placeholders.

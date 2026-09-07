# Infinity Games — GitHub and production deployment

Phase 1 is a foundation. This document prepares GitHub and live hosting without enabling payments, OAuth, or real game downloads.

## Recommended architecture

```text
User
 ↓
Infinity Games website (Vercel or equivalent Next.js host)
 ↓
Backend API (Node.js host)
 ↓
Managed PostgreSQL

Game files (later phase)
 ↓
S3-compatible object storage
 ↓
Secure download URLs
 ↓
Infinity Games launcher
```

Do not serve game binaries from the public website.

## GitHub workflow

```text
VS Code
 ↓
Make changes
 ↓
Test locally (`npm run typecheck`, `npm test`, `npm run build`)
 ↓
git status
 ↓
git add .
 ↓
git commit
 ↓
git push
 ↓
GitHub Actions CI
 ↓
Hosting deploys (once connected)
 ↓
Live Infinity Games website
```

This Arena session tracks branch `arena/01a07c86-spark-ai`. Do not force work onto another branch name from this environment.

## Security checklist before every push

Confirm Git will **not** include:

* `.env`
* `.env.local`
* database passwords
* admin passwords
* API keys
* OAuth secrets
* payment secrets
* storage credentials
* session/JWT secrets

The repository **must** contain `.env.example` and **must not** contain `.env`.

## Production environment variables

Set these in the hosting provider — never in GitHub files:

```env
DATABASE_URL=
NEXT_PUBLIC_APP_URL=
API_URL=
API_PORT=4000
SESSION_SECRET=
INITIAL_ADMIN_EMAIL=
INITIAL_ADMIN_PASSWORD=
GOOGLE_CLIENT_ID=
GOOGLE_CLIENT_SECRET=
PAYMENT_PROVIDER=
PAYMENT_SECRET=
STORAGE_ENDPOINT=
STORAGE_ACCESS_KEY=
STORAGE_SECRET_KEY=
STORAGE_BUCKET=
EMBEDDED_POSTGRES=false
```

`SESSION_SECRET`, payment, Google, and storage values are required only when those phases ship. Generate strong unique values; do not reuse development placeholders.

`INITIAL_ADMIN_PASSWORD` must be configured privately if an admin bootstrap is added later. Do not commit it.

## Database (production)

Use managed PostgreSQL.

```bash
npx prisma generate
npx prisma migrate deploy
```

Do **not** run `prisma migrate dev` against production.

After migrate, seed **only** if you want the fictional demo catalog in that environment:

```bash
npx prisma db seed
```

Production storefronts that should not show demo titles can skip seed.

## Frontend hosting

Deploy `web/` as a Next.js application (Vercel or equivalent).

Configure:

* `NEXT_PUBLIC_APP_URL` — public https origin
* `API_URL` — backend origin used by Next.js rewrites (`/api/*` → API)
* HTTPS
* Preview/production domains allowed by the host

The app binds to `0.0.0.0` in `npm run dev` / `npm start` so preview hosts work.

## Backend hosting

Deploy `backend/` as a Node.js service (`npm run build -w backend` then `npm run start -w backend`).

Configure:

* `DATABASE_URL`
* `API_PORT`
* CORS is currently reflective so the website and preview origins can call the API if the rewrite is bypassed. Tighten origin allowlists before a public launch.

## Continuous deployment

`.github/workflows/ci.yml` runs validate, typecheck, lint, test, and production build on push/PR.

Once Vercel (or similar) is connected to GitHub:

* pushes to `main` deploy production after checks
* pull requests receive preview deployments where the host supports them

Connect the GitHub repository in the hosting dashboard. This environment cannot create a third-party production account for you.

## Custom domain

Prepare DNS for a domain such as `infinitygames.com` when you own it:

1. Add the domain on the frontend host
2. Point `A`/`CNAME` records as instructed
3. Set `NEXT_PUBLIC_APP_URL` to `https://infinitygames.com`
4. Set `API_URL` to the API origin (or keep same-origin rewrites)

Do not claim a domain is live until DNS and TLS succeed.

## Post-deploy checks

* `/` homepage
* `/store` catalog
* `/store/infinity-racer` (or another seeded slug)
* `/login` and `/register` placeholders
* `/library` placeholder
* `/get-infinity-games` launcher placeholder
* `GET /api/health`
* `GET /api/games`
* `GET /api/games/:slug`
* `GET /api/categories`
* `GET /api/genres`
* HTTPS
* No secrets in client bundles or error pages

## What is not live yet

* Real authentication / Google OAuth
* Real payments
* Real game file downloads
* Launcher installer binaries
* Admin authentication
* Production object storage

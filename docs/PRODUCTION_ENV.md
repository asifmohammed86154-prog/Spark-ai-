# Production environment checklist

Configure these on the host. Never commit values.

## Required to run Phase 1 in production

- `DATABASE_URL` — managed PostgreSQL URL
- `NEXT_PUBLIC_APP_URL` — public https origin of the website
- `API_URL` — backend origin used by Next.js `/api` rewrites

## Reserved for later phases (set only when implementing them)

- `SESSION_SECRET`
- `INITIAL_ADMIN_EMAIL`
- `INITIAL_ADMIN_PASSWORD` (host secret store only)
- `GOOGLE_CLIENT_ID`
- `GOOGLE_CLIENT_SECRET`
- `PAYMENT_PROVIDER`
- `PAYMENT_SECRET`
- `STORAGE_ENDPOINT`
- `STORAGE_ACCESS_KEY`
- `STORAGE_SECRET_KEY`
- `STORAGE_BUCKET`

Set `EMBEDDED_POSTGRES=false` in production.

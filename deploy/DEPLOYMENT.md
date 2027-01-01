# Billing deployment (staging)

A push to the `staging` branch builds Billing on GitHub and deploys it to the staging EC2 server.
Production runs on a different server and is not covered here.

| | Value |
|---|---|
| Domain | `billing-beta.everinn.io` (behind Cloudflare) |
| API | `127.0.0.1:5226`, service `billing-api-staging` |
| API folder | `/opt/billing-staging/api` |
| Settings | `/opt/billing-staging/config/api.env` |
| Web folder | `/var/www/billing-staging` |
| Uploads | `/var/lib/billing-staging/uploads` |
| Database | `billing_staging` |
| Workflow | `.github/workflows/deploy-staging.yml` |

Billing and Everinn call each other through their domains: `https://beta.everinn.io` and `https://billing-beta.everinn.io`.

## First-time setup

See [SERVER_SETUP.md](SERVER_SETUP.md). It sets up the server for both Billing and Everinn.

## Deploying

Push to `staging`, or run **Deploy Staging** from the Actions tab. Each script keeps the previous
release and goes back to it if the health check fails. Database changes are not rolled back, so take a
backup first when a release has migrations:

```bash
sudo -u postgres pg_dump billing_staging > billing_staging_$(date +%F).sql
```

## When something fails

- API logs: `journalctl -u billing-api-staging -n 100`
- nginx: `sudo nginx -t` and `/var/log/nginx/error.log`
- The nginx file is copied to the server on the first deploy only. After changing it, copy it by hand.

# Staging server: first-time setup

Sets up one new EC2 server to run both staging apps. Do it once. After that, a push to `staging` deploys.

| | Everinn | Billing |
|---|---|---|
| Domain | `beta.everinn.io` | `billing-beta.everinn.io` |
| API port (local only) | 5065 | 5226 |
| Service | `suite360-api-staging` | `billing-api-staging` |
| Settings file | `/opt/suite360-staging/config/api.env` | `/opt/billing-staging/config/api.env` |
| Web folder | `/var/www/suite360-staging` | `/var/www/billing-staging` |
| Uploads | `/var/lib/suite360-staging/uploads` | `/var/lib/billing-staging/uploads` |
| Database | `suite360_staging` | `billing_staging` |

Replace `<ip>` with the server's Elastic IP and `<key.pem>` with the path to your login key.
"On your PC" commands are for Git Bash. Everything else runs on the server.

> **Before Everinn's first deploy:** its repository still targets `suite-staging.stack360.co`.
> In `.github/workflows/deploy-staging.yml`, `WEB_HEALTH_URL` must become `https://beta.everinn.io/`
> and `WEB_NGINX_SITE` must become `/etc/nginx/sites-available/beta.everinn.io.conf`.

## 1. AWS

- Ubuntu 24.04. `t3.large` (8 GB) is comfortable; 4 GB is tight. At least 30 GB of disk.
- Attach an **Elastic IP**, so the address survives a stop and start.
- Security group, inbound: 80 and 443, and 22 (GitHub's runners need it, and their addresses change).
  Do not open 5432, 5065 or 5226.

## 2. Cloudflare

1. DNS: `A` records `beta` and `billing-beta`, both to `<ip>`, proxy on.
2. SSL/TLS mode: **Full (strict)**.
3. SSL/TLS > Origin Server > Create Certificate, for `beta.everinn.io` and `billing-beta.everinn.io`.
   Keep the certificate and the private key for step 6. The key is shown only once.

## 3. Software

```bash
ssh -i <key.pem> ubuntu@<ip>      # on your PC

sudo apt-get update && sudo apt-get upgrade -y
sudo apt-get install -y nginx postgresql aspnetcore-runtime-8.0 aspnetcore-runtime-10.0
dotnet --list-runtimes            # must list both 8.0 and 10.0
```

## 4. Databases

```bash
openssl rand -hex 24              # the database password
sudo -u postgres psql -c "CREATE USER app WITH PASSWORD '<database password>';"
sudo -u postgres psql -c "CREATE DATABASE suite360_staging OWNER app;"
sudo -u postgres psql -c "CREATE DATABASE billing_staging OWNER app;"
```

The APIs create their tables when they start. To bring data over from an older Everinn server,
do section 11 before the first deploy.

## 5. Folders

```bash
mkdir -p /home/ubuntu/suite360-staging/releases /home/ubuntu/billing-staging/releases

sudo mkdir -p /opt/suite360-staging/{api,config} /opt/billing-staging/{api,config}
sudo mkdir -p /var/www/suite360-staging /var/www/billing-staging
sudo mkdir -p /var/lib/suite360-staging/uploads /var/lib/billing-staging/uploads
sudo chown -R www-data:www-data /opt/suite360-staging /opt/billing-staging \
  /var/www/suite360-staging /var/www/billing-staging \
  /var/lib/suite360-staging /var/lib/billing-staging
```

## 6. Certificate and Cloudflare addresses

```bash
sudo mkdir -p /etc/ssl/cloudflare
sudo nano /etc/ssl/cloudflare/everinn.io.pem     # paste the certificate
sudo nano /etc/ssl/cloudflare/everinn.io.key     # paste the private key
sudo chmod 600 /etc/ssl/cloudflare/everinn.io.key

# Lets nginx see the visitor's address instead of Cloudflare's (used by Everinn's site below).
{ curl -fsS https://www.cloudflare.com/ips-v4; echo; curl -fsS https://www.cloudflare.com/ips-v6; echo; } \
  | sed '/^$/d; s/.*/set_real_ip_from &;/' | sudo tee /etc/nginx/snippets/cloudflare-realip.conf
echo 'real_ip_header CF-Connecting-IP;' | sudo tee -a /etc/nginx/snippets/cloudflare-realip.conf
```

## 7. Settings files

Create both files so only `www-data` can read them:

```bash
sudo install -m 600 -o www-data -g www-data /dev/null /opt/suite360-staging/config/api.env
sudo install -m 600 -o www-data -g www-data /dev/null /opt/billing-staging/config/api.env
```

Make one shared secret, used by both apps: `openssl rand -hex 32`. Make every other key the same way,
and do not reuse values that are in git.

### Billing

`sudo nano /opt/billing-staging/config/api.env`, starting from `deploy/api/.env.example` in the Billing repo.

### Everinn

`sudo nano /opt/suite360-staging/config/api.env`, starting from `deploy/api/.env.example` in the Everinn repo.
Everinn's `appsettings.json` is not in git, so this file must hold every setting. Change these:

```ini
CONNECTIONSTRINGS__DEFAULTCONNECTION="Host=localhost;Port=5432;Database=suite360_staging;Username=app;Password=<database password>;Maximum Pool Size=12"
HOSTING__LISTENPORTS__STAGING=5065
CORSORIGINS__0=https://beta.everinn.io
CORSORIGINS__1=https://beta.everinn.io
SECURITYHEADERS__HANGFIREFRAMEANCESTORS__0='self'
SECURITYHEADERS__HANGFIREFRAMEANCESTORS__1=https://beta.everinn.io
SECURITYHEADERS__HANGFIREFRAMEANCESTORS__2=https://beta.everinn.io
SECURITYHEADERS__HANGFIREFRAMEANCESTORS__3=https://beta.everinn.io
APPSETTINGS__APPURL=beta.everinn.io
APPSETTINGS__BASEURL=https://beta.everinn.io
FILESTORAGE__TYPE=LocalStorage
FILESTORAGE__LOCALSTORAGE__UPLOADPATH=/var/lib/suite360-staging/uploads
Serilog__Properties__Environment=Staging
```

Also set new values for `JWT__KEY`, `ENCRYPTION__*`, `SECURITYKEYSETTING__SECURITYKEYVALUE`,
`SECURITYHELPERSETTING__KEY`, `APPSETTINGS__DEFAULTPASSWORD` and `EMAILCONFIGURATION__*`
(unless you are moving data, see section 11). Set `SENTRY__DSN` to your own or leave it empty.

Add these, which the example file does not have:

```ini
Billing__BaseUrl=https://billing-beta.everinn.io
Billing__SigningSecret=<the same shared secret as Billing>
Billing__Stripe__Enabled=true
Billing__Stripe__Environment=Sandbox
Billing__Stripe__SecretKey=<Stripe test secret key>
Billing__Stripe__PublishableKey=<Stripe test publishable key>
```

### Front ends

The web apps need **no keys and no file on the server**. Their settings are built into the JavaScript
when GitHub builds them, so anyone can read them: never put a secret in a `VITE_` setting.

**Billing** reads one setting, `VITE_API_BASE_URL`. Leave it empty: the web app then calls `/api` on its
own domain, and nginx forwards that to the API. There is nothing to add in GitHub.

**Everinn** reads these. Its staging workflow has the right defaults, so add nothing:

| Setting | Default in the workflow |
|---|---|
| `VITE_API_URL` | `/` (same domain) |
| `VITE_SIGNALR_HUB_URL` | `/connectionHub` |
| `VITE_APP_ENVIRONMENT` | `Staging` |
| `VITE_APP_VERSION` | the commit id, set by the workflow |

A GitHub variable overrides the first three. In Everinn's repository, open Settings > Environments >
`staging` > Environment variables, and delete any that still point to `suite-staging.stack360.co`.

## 8. Services

On your PC:

```bash
scp -i <key.pem> /c/Shahab/Projects/CompanySuite/deploy/api/systemd/suite360-api-staging.service \
  /c/Shahab/Projects/Billing/deploy/api/systemd/billing-api-staging.service ubuntu@<ip>:~
```

On the server:

```bash
sudo cp ~/suite360-api-staging.service ~/billing-api-staging.service /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable suite360-api-staging billing-api-staging   # the first deploys start them
```

## 9. Everinn's nginx site

Billing's deploy installs its own. Create Everinn's by hand:

```bash
sudo tee /etc/nginx/sites-available/beta.everinn.io.conf > /dev/null <<'EOF'
server {
    listen 443 ssl;
    server_name beta.everinn.io;
    ssl_certificate     /etc/ssl/cloudflare/everinn.io.pem;
    ssl_certificate_key /etc/ssl/cloudflare/everinn.io.key;
    include /etc/nginx/snippets/cloudflare-realip.conf;

    root /var/www/suite360-staging;
    index index.html;
    client_max_body_size 25m;
    large_client_header_buffers 4 16k;

    gzip on;
    gzip_types text/plain text/css application/json application/javascript text/xml application/xml image/svg+xml;

    location = /version.json { add_header Cache-Control "no-store"; try_files $uri =404; }
    location = /index.html   { add_header Cache-Control "no-store"; }
    location /assets/        { expires 1y; add_header Cache-Control "public, immutable"; }
    location /               { try_files $uri $uri/ /index.html; }

    location ~ ^/(api/|connectionHub|boardHub|hangfire) {
        proxy_pass http://127.0.0.1:5065;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection $http_connection;
        proxy_read_timeout 100s;
    }
}

server {
    listen 80;
    server_name beta.everinn.io;
    return 301 https://$host$request_uri;
}
EOF
sudo ln -s /etc/nginx/sites-available/beta.everinn.io.conf /etc/nginx/sites-enabled/
sudo rm -f /etc/nginx/sites-enabled/default
sudo nginx -t && sudo systemctl reload nginx
```

## 10. GitHub

Make a key used only for deploying. On your PC:

```bash
ssh-keygen -t ed25519 -f ~/.ssh/staging_deploy -N "" -C "github-actions-staging"
cat ~/.ssh/staging_deploy.pub | ssh -i <key.pem> ubuntu@<ip> "cat >> ~/.ssh/authorized_keys"
ssh -i ~/.ssh/staging_deploy ubuntu@<ip> "sudo -n true && echo OK"    # must print OK
```

In **both** repositories: Settings > Environments > `staging` > add these secrets.

| Secret | Value |
|---|---|
| `STAGING_EC2_HOST` | `<ip>` (not the domain: SSH does not pass through Cloudflare) |
| `STAGING_EC2_USER` | `ubuntu` |
| `STAGING_EC2_SSH_KEY` | the whole of `~/.ssh/staging_deploy`, including the BEGIN and END lines |

## 11. Optional: bring data from an older Everinn server

Do this before Everinn's first deploy.

```bash
# on the old server
sudo -u postgres pg_dump -Fc <old database name> > everinn.dump
sudo tar -czf everinn-uploads.tar.gz -C /var/lib/suite360-staging/uploads .

# copy both files to the new server, then there
sudo -u postgres pg_restore --no-owner --role=app -d suite360_staging < everinn.dump
sudo tar -xzf everinn-uploads.tar.gz -C /var/lib/suite360-staging/uploads
sudo chown -R www-data:www-data /var/lib/suite360-staging/uploads
```

Then copy `ENCRYPTION__*` and `SECURITYHELPERSETTING__KEY` from the old server's `api.env`.
With new values, data already encrypted in the database cannot be read.

## 12. First deploy

1. Commit the code for staging in both repositories and push each to its `staging` branch.
2. Deploy Everinn first, then Billing, and watch each run in the Actions tab.
3. Check on the server:

```bash
systemctl status suite360-api-staging billing-api-staging
curl -fsS http://127.0.0.1:5065/swagger/index.html > /dev/null && echo Everinn OK
curl -fsS http://127.0.0.1:5226/health && echo
```

4. Sign in at `https://beta.everinn.io` and `https://billing-beta.everinn.io`.
5. Set the Polar sandbox webhook to `https://billing-beta.everinn.io/api/webhooks/polar`.

## If something fails

| Problem | Look at |
|---|---|
| API does not start | `journalctl -u billing-api-staging -n 100` (or `suite360-api-staging`) |
| 502 in the browser | the API is not running, or listens on another port: `sudo ss -tlnp` |
| Cloudflare error 521 or 522 | nginx is stopped, or port 443 is closed in the security group |
| Cloudflare error 525 or 526 | the certificate or key in `/etc/ssl/cloudflare` is wrong |
| GitHub cannot connect | port 22 in the security group, and the `STAGING_EC2_*` secrets |

# FixTrack monitoring

Uptime Kuma checks the five targets below from inside the Compose network. Open its dashboard on the Docker host at [localhost:3001](http://localhost:3001). Kuma stores its administrator, monitors, history and notification settings in the `uptime-kuma-data` volume.

## Set up the dashboard

1. Start the stack from the repository root with `docker compose up --build --wait -d`. Check the services with `docker compose ps`.
2. Open the dashboard. On a fresh volume, create the administrator account and keep the password in your password manager. On an existing volume, sign in to the existing account.
3. Select **Add New Monitor** and choose **HTTP(s)**. Copy the friendly name and URL from one row below. Use **GET** and accept HTTP **200–299**.
4. Set **Heartbeat Interval** to **60 seconds**, **Retries** to **2**, and **Heartbeat Retry Interval** to **60 seconds**. Two retries after the initial failure give three consecutive failures before Down. Set **Request Timeout** as shown below and leave repeat notifications disabled.
5. Save and repeat for the other four rows. Wait for five green monitors before testing an outage.

| Friendly name (also appears in Telegram) | URL inside Compose | Timeout |
| --- | --- | --- |
| [CRITICAL] FixTrack web application is unavailable. | `http://frontend:80` | 10 s |
| [CRITICAL] FixTrack backend is unavailable. | `http://backend:8080/health` | 10 s |
| [CRITICAL] FixTrack database connection failed. | `http://backend:8080/health/db` | 10 s |
| [WARNING] FixTrack backend response time exceeded two seconds. | `http://backend:8080/health` | 2 s |
| [CRITICAL] FixTrack AI service is unavailable. | `http://ai-service:8000/health` | 10 s |

The database endpoint exercises the backend's connection to PostgreSQL. A backend outage can therefore affect the backend, database and response-time monitors together. Check all three before attributing the incident to the database.

![Kuma dashboard showing five healthy monitors](../monitoring/screenshots/dashboard.png)

## Connect Telegram

1. In Telegram, open the official **@BotFather**, send `/newbot` and follow the prompts. Store its token in the root `.env` as `TELEGRAM_BOT_TOKEN`. Open the new bot and press **Start** for a private chat. For a group, add the bot and send it a command addressed to its username. [Telegram bot tutorial](https://core.telegram.org/bots/tutorial)
2. Identify the destination chat. For a new bot using polling, the command below lists only chat IDs from pending message updates. Run it privately in the repository root, select the intended chat, and enter its ID as `TELEGRAM_CHAT_ID` in `.env`. If the list is empty, send a fresh message to the bot and retry. A bot using a webhook needs its existing integration to supply the chat ID. [Telegram getUpdates](https://core.telegram.org/bots/api#getupdates)

   ```powershell
   docker compose run --rm --no-deps -e TELEGRAM_BOT_TOKEN ai-service python -c "import os,httpx; t=os.environ['TELEGRAM_BOT_TOKEN']; r=httpx.get('https://api.telegram.org/bot'+t+'/getUpdates',timeout=10); print(sorted({u['message']['chat']['id'] for u in r.json().get('result',[]) if 'message' in u}))"
   ```

3. In Kuma, open the account menu → **Settings** → **Notifications** → **Setup Notification**. Choose **Telegram**, give it the friendly name **FixTrack alerts**, and enter the bot token and chat ID. Click **Test** and confirm the test message reaches the intended chat. Click **Save**.
4. Edit each monitor, enable **FixTrack alerts** under **Notifications**, and save. Kuma v1 includes the friendly name, state and check result in its standard Telegram message. Read **Down** or **Up** to distinguish a failure from recovery.
5. For the backend sender, apply changed environment variables with `docker compose up -d backend`. Kuma uses the credentials saved in its own settings. Keep credential fields out of screenshots and protect the Kuma volume and its backups.

## Test failures and recovery

Use a local integration stack with no active demo. Start each test with the target Up. Wait for Down and its Telegram message **before** restoring the service. The first failure can occur anywhere in the next minute. With two one-minute retries, detection usually takes about two to three minutes plus request timeouts. Recovery is reported on the next successful check. Compare the monitor name, state and time on the dashboard and in the chat.

| Test | Trigger | Restore and verify |
| --- | --- | --- |
| Web application | `docker compose stop frontend` | `docker compose start frontend`. Open the frontend and wait for Up. |
| Backend | `docker compose stop backend` | `docker compose start backend`. The backend, response-time and database monitors should recover. |
| Database | `docker compose stop postgres` | `docker compose start postgres`. Wait for PostgreSQL to accept connections and the DB monitor to recover. |
| Response time | Use the three-second test endpoint below with the monitor's two-second timeout. | Restore the original URL, save, wait for Up and remove the test container. |
| AI service | `docker compose stop ai-service` | `docker compose start ai-service`. Verify the AI Down and Up messages belong to the same monitor. |

To test the latency threshold independently, use **only on the demo stack**. For a default checkout named FixTrack, the network is `fixtrack_default`. Use `docker network ls` to find the actual project network if you selected a different Compose project name.

```powershell
docker run -d --name fixtrack-delay --network fixtrack_default python:3.12-slim python -u -c "from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer; import time; Handler=type('Handler',(BaseHTTPRequestHandler,),{'do_GET':lambda self:(time.sleep(3),self.send_response(200),self.end_headers())}); ThreadingHTTPServer(('0.0.0.0',8080),Handler).serve_forever()"
```

Edit only the warning monitor's URL to `http://fixtrack-delay:8080/health`, save, and wait for three timeouts. Restore `http://backend:8080/health` before running `docker rm -f fixtrack-delay`.

![AI monitor incident history after stopping and restarting its container](../monitoring/screenshots/ai-recovery.png)

### Local drill results, 2 December 2026

Kuma recorded Down for all five drills. Stopping PostgreSQL produced an HTTP 503 from the database health endpoint while the backend health check remained Up. The three-second fixture produced a 2,000 ms timeout on the warning monitor. The AI monitor recorded two pending failures, then Down, and returned to Up with HTTP 200 after restart. Telegram delivery was tested separately on 6 December (next section).

### Kuma Telegram test, 6 December 2026

The **FixTrack alerts** notification sends to the team's Telegram group and is enabled on all five monitors. Kuma's **Test** message reached the group. At 17:05:32 Baku time the AI service was stopped. Kuma recorded two pending retries, marked the AI monitor Down at 17:08:14 and sent the Down message. After `docker compose start ai-service` at 17:08:46, the monitor returned to Up with HTTP 200 at 17:09:22 and Kuma sent the recovery message. Detection took about 2 minutes 40 seconds, which matches the 60-second interval with two retries.

![Telegram group showing Kuma's test message and the AI service Down and Up alerts.](../monitoring/screenshots/kuma-telegram-alerts.png)

## Backend alerts for integration day

The backend logs both alerts and queues them for Telegram. Set `TELEGRAM_BOT_TOKEN` and `TELEGRAM_CHAT_ID` in the root `.env`, then run `docker compose up --build -d backend` to apply the settings and build the merged sender. With either value empty, the dispatcher logs that Telegram alerts are off. Kuma has its own notification settings.

| Expected Telegram message | Local demo action | Evidence to check |
| --- | --- | --- |
| [SECURITY] Repeated failed sign-ins were detected. | Using a seeded demo account on the local login page, submit ten incorrect passwords within five minutes. | Compare the timestamp of the backend warning with the Telegram message. The default monitor suppresses duplicate alerts for the next five-minute window. |
| [REVIEW] Case FT-xxxx has an estimate outside the AI range and requires manager review. | With the AI service healthy, sign in as a demo technician. Save an assessment on an editable demo case with an estimate outside the model range and an explanation of at least 20 characters. | Confirm the saved assessment is flagged, the manager sees it awaiting review, and Telegram shows the actual tracking code. |

Use `docker compose logs --since 10m backend` to match each alert with its dispatch result. For each test, capture the corresponding message and timestamp in the destination chat. If delivery fails, report the alert type, time and dispatcher warning to Rashad.

On 5 December 2026 at 14:40 Baku time, the isolated demo backend recorded ten HTTP 401 responses and queued the security alert. A technician then saved a flagged assessment on `FT-84A2` with reason `COST_ABOVE_RANGE`. The dispatcher logged two successful Telegram sends at 10:40:30 UTC.

![Telegram chat showing both alerts at 14:40: ten failed sign-ins in five minutes and a manager review for case FT-84A2 with reason COST_ABOVE_RANGE.](../monitoring/screenshots/backend-telegram-alerts.png)

# FixTrack frontend

The React app runs on Node.js 22 LTS (22.12 or later) and uses the [FixTrack API v2](../docs/API_V2.md).

## Start the frontend

From the repository root:

```powershell
cd frontend
npm ci
npm run dev
```

Open http://localhost:5173. The default API URL is http://localhost:5072. To use the Docker API, add this line to `frontend/.env.local`:

```dotenv
VITE_API_BASE_URL=http://localhost:8080
```

Restart Vite after changing the file. Production builds read the URL at build time. Set it to the API origin without `/api/v1`.

## Start the backend

Start Docker Desktop, then run these commands from the repository root. The PostgreSQL container only needs to be created once. For later runs, use `docker start fixtrack-postgres`.

```powershell
docker run -d --name fixtrack-postgres -e POSTGRES_USER=fixtrack -e POSTGRES_PASSWORD=fixtrack_dev -e POSTGRES_DB=fixtrack -p 55432:5432 -v fixtrack-pgdata:/var/lib/postgresql/data postgres:17-alpine
dotnet run --project backend/src/FixTrack.Api
```

If you do not have the .NET 10 SDK, build and run the API in Docker instead:

```powershell
docker build -t fixtrack-backend backend
$fixTrackDevKey = [Guid]::NewGuid().ToString('N') + [Guid]::NewGuid().ToString('N')
docker run --rm -p 8080:8080 -e "ConnectionStrings__FixTrack=Host=host.docker.internal;Port=55432;Database=fixtrack;Username=fixtrack;Password=fixtrack_dev" -e "JWT_SIGNING_KEY=$fixTrackDevKey" -e Database__SeedDemoData=true fixtrack-backend
```

Check `/health/db` on port 5072 or 8080 before signing in. The [backend README](../backend/README.md) lists the available demo accounts. Use a manager account to check the Dashboard link and a technician or front desk account to check the restricted navigation.

## Checks

Run these commands from `frontend/`:

```powershell
npm run lint
npm test
npm run build
```

The build writes to `dist/`.

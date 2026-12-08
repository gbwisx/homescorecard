# Home Scorecard

Mobile-first app for rating houses and shopping centers on a house-hunting trip.
See [docs/PLAN.md](docs/PLAN.md) for the full spec.

## Run locally

Two terminals:

```bash
# API on http://localhost:5080 (dev access key: dev-key)
cd api/HomeScorecard.Api
ASPNETCORE_ENVIRONMENT=Development dotnet run --urls http://localhost:5080

# Web app on http://localhost:5173, proxying /api to the API
cd web
npm install
npm run dev
```

Open <http://localhost:5173/?key=dev-key>. In development the data file is a
copy of `itinerary_locations.json` at `api/HomeScorecard.Api/data/` (git-ignored),
so ratings made locally never touch the seed file. Delete that folder to reset.

## Tests

```bash
dotnet test api/HomeScorecard.sln
cd web && npm run type-check
```

## Docker

```bash
ACCESS_KEY=$(uuidgen) docker compose -f docker-compose.build.yml up --build
```

Then open `http://localhost:3015/?key=<ACCESS_KEY>`. Production deploys through
the GitHub Action in `.github/workflows/docker-portainer-deploy.yml`; set
`ACCESS_KEY` in the Portainer stack environment. See the Hosting section of the
plan for the required GitHub variables and secrets.

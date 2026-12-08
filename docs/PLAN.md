# Home Scorecard

A mobile-first web app for rating candidate homes and nearby shopping centers
while driving from address to address on house-hunting days in the Twin Cities
(Minneapolis) area. This document is the implementation spec.

## Purpose

Three users (me, my mom, my sister) are relocating to Minneapolis. We have a
curated itinerary of 83 stops over three days (Dec 27-29), mixing residential
addresses, shopping centers, and a couple of restaurant breaks in visit order. In the car, on iPhones, we tap a
quick rating, a few criteria, and optional notes for each stop so we can
compare and decide afterward.

## Key Decisions

- **Shared rating.** The group produces one rating per stop (not one per
  person). There is no login and no user identity. Anyone with the URL can edit.
- **`itinerary_locations.json` is the database.** It lives on the server only,
  holds the stop details and the ratings, and is the single source of truth.
- **Only rating, criteria, and notes are editable.** All other fields are
  read-only.
- **Speed over ceremony.** Every choice is a big button. Changes autosave.
- **Restaurant stops are breaks, not evaluations.** They show details and a
  "Break Time" message only; tapping Next marks them done.
- **Simple access control.** A secret GUID in the URL (`?key=<guid>`) gates
  the app. See [Access Control](#access-control).

## Stack

- **Frontend:** React (Vite, TypeScript), mobile-first CSS, no UI framework.
  Target: iPhone Safari, one-handed use, minimum 44px tap targets.
- **Backend:** ASP.NET Core minimal API on .NET 10.
- **Storage:** `itinerary_locations.json` on the server's disk. See
  [Storage](#storage).

## Data Source: `itinerary_locations.json`

A JSON array. Array order is the visit order (grouped by day, in sequence).
Every entry has these fields:

| Field | Type | Editable | Notes |
|---|---|---|---|
| `date` | string | no | Display label, e.g. `"Sunday, December 27th"`. Entries are grouped by this value in file order. |
| `address` | string | no | An address for houses, a place name for shopping centers (e.g. `"Target"`). **Not unique** ("Target" appears twice). |
| `type` | string | no | `"house"`, `"shopping center"`, or `"restaurant"`. Drives the criteria list and whether the stop is rated (restaurants are not). |
| `photoUrl` | string or null | no | Remote image URL. Null for 2 entries (both houses): show a placeholder. |
| `itineraryNote` | string or null | no | Neighborhood or visit hint, e.g. `"Morris Park"`. Hide if null. |
| `timeToNextDestination` | string | no | e.g. `"4 min"`. Shown on the detail view. |
| `distanceToNextDestination` | string | no | e.g. `"1.3 mi"`. Shown on the detail view. |
| `rating` | string or null | **yes** | `null` until rated. One of the rating values below. |
| `hasBeenRated` | boolean | derived | "Done" flag. For houses and shopping centers it is `true` once `rating` is non-null. For restaurants it is set to `true` by the complete endpoint (Next button). The client never sends it directly. |
| `criteria` | array | **yes** | Selected criteria, each `{ "name": string, "sentiment": "plus" or "minus" }`. Empty by default. |
| `notes` | string or null | **yes** | Free text. `null` or empty means no notes. |

### Stop identity

The file has no id field and addresses repeat, so a stop's **id is its
zero-based index in the array**. The server derives it on load and returns it
in API responses. The server never reorders, inserts, or removes entries, so
ids are stable. Do not edit the array order or length once rating begins.

### Current data

83 stops: 59 houses, 22 shopping centers, and 2 restaurants (The Cheesecake
Factory on Sunday, J. Selby's on Tuesday). Dec 27 has 38
stops, Dec 28 has 28, and Dec 29 has 17. No stop is rated yet. Restaurant
stops never have a rating, criteria, or notes.

The server validates on startup and fails fast with a clear message if any
entry has a type other than `house`, `shopping center`, or `restaurant`.

### Rating values

Exactly one per stop, stored as these strings:

| Stored value | Button label |
|---|---|
| `very-negative` | Very Negative |
| `negative` | Negative |
| `ok` | OK |
| `positive` | Positive |
| `very-positive` | Very Positive |

### Criteria by property type

Criteria names are stored in the JSON exactly as written here. The server
holds this mapping as a single constant (a config class), and the API serves it
so the client has no duplicate list.

**House:** Upkeep, Affluence, Aesthetics, Safety, Pollution (Noise,
Environmental, etc.), Industrial Feel, Politics, Parking, Lighting, Sidewalks,
Nature Access, Traffic.

**Shopping center:** Store Selection, Anchor Stores, Restaurants, Upkeep,
Aesthetics, Parking, Traffic, Safety, Crowding, Convenience.

Each selected criterion carries a sentiment: `plus` (property does this well)
or `minus` (property does this poorly). Each criterion can be selected at most
once per stop. Restaurant stops have no criteria.

## UX

### Overall

- Two views: the **list** (main) and the **detail**. Navigation is by URL
  (`/` and `/stops/:id`) so the browser back button and refreshing both work.
  The access key is preserved across navigation (see
  [Access Control](#access-control)).
- Mobile-first, single column, large buttons, readable in a car (high
  contrast, large text).

### List view (`/`)

- Every stop from the JSON, in file order, with a sticky day header per
  `date` value.
- Each row shows:
  - a small thumbnail (placeholder if `photoUrl` is null)
  - the address
  - the property type (House, Shopping Center, or Restaurant)
  - the current rating, if any (shown as a colored label, color-coded from
    very negative to very positive). Restaurants show a "Break" label instead.
  - a checkmark if `hasBeenRated` is true
- On load, the list automatically scrolls to the first stop where
  `hasBeenRated` is false, placing it near the top. If all are done, stay at
  the top.
- Tapping a row opens its detail view.
- Show a small progress indicator, e.g. "23 / 83 done".

### Detail view (`/stops/:id`)

Top to bottom:

1. **Large photo** (placeholder if none). Only the `freeImageSmall` image is
   available, so display it scaled to full width with `object-fit: cover` in a
   fixed-aspect container. Accept some softness; do not upscale beyond the
   container.
2. **Address, type, and other details:** `date`, `itineraryNote` (if any),
   and the time and distance to the next stop. Read-only. The address links to
   Apple Maps (`https://maps.apple.com/?q=<address>, Minnesota`; the suffix
   keeps names like "Target" from resolving to a store outside the state).
3. **Rating:** five separate buttons in a row or stack: Very Negative,
   Negative, OK, Positive, Very Positive. At most one can be selected.
   Tapping another replaces the selection; tapping the selected button clears
   it. The selected one is clearly highlighted.
4. **Criteria:** one button per criterion for the stop's type. Zero to many
   can be selected.
   - Tapping an unselected criterion expands a **Plus / Minus** choice for it.
   - The user must choose Plus or Minus. A criterion only counts as selected
     once a sign is chosen. Closing the choice without picking one leaves it
     unselected.
   - A selected criterion shows its sign on the button (e.g. "Safety +").
   - Tapping a selected criterion lets the user switch the sign or clear it.
5. **Notes:** a multi-line text area, optional.
6. **Footer actions:**
   - **Next:** advances to the next unrated stop (see below).
   - **Close:** returns to the list view.

**Restaurant stops** show only items 1, 2, and the footer. Instead of the
rating, criteria, and notes sections, show a prominent **"Break Time"**
message (e.g. "Break Time - we're stopping to eat"). Next marks the stop done
(see below).

### Saving

- **Autosave.** Each change is sent to the API right away: rating and criteria
  immediately, notes debounced (~800ms) and also flushed on blur, Next, and
  Close.
- The first rating tap sets the stop as rated (`hasBeenRated`) and shows the
  checkmark. Criteria and notes can be edited without a rating, but the stop
  is not "done" until a rating is chosen.
- Clearing a rating marks the stop unrated again without removing criteria or
  notes.
- Show a subtle "Saved" / "Saving..." / "Couldn't save, retrying" indicator.
  On failure keep the edits in memory and retry; never silently drop them.

### Next button

- Goes to the next stop, in file order, after the current one that has
  `hasBeenRated` false, wrapping around to the start of the list if needed.
- On a **restaurant** stop, Next first calls the complete endpoint to mark it
  done, then advances. Restaurants are the only stops Next marks as done.
- On a house or shopping center, Next does not require the current stop to be
  rated and does not mark it done.
- If no unrated stops remain, return to the list and show an "All stops done"
  message.

### Concurrency

Three people may edit at once. Edits are merged per field, last write wins:
the API accepts partial updates, so one person's notes edit does not overwrite
another's rating. The detail view loads fresh data when opened. No real-time
sync.

## API

All routes are under `/api`, JSON in and out, and every `/api` request must
carry the access key (see [Access Control](#access-control)).

| Method | Route | Description |
|---|---|---|
| GET | `/api/stops` | All stops in file order, each with its derived `id`. |
| GET | `/api/stops/{id}` | A single stop. 404 if the id is out of range. |
| PATCH | `/api/stops/{id}` | Update any of `rating`, `criteria`, `notes`. Omitted fields are unchanged. Returns the updated stop. 400 for restaurant stops. |
| POST | `/api/stops/{id}/complete` | Marks a **restaurant** stop done (`hasBeenRated = true`). Idempotent. 400 for non-restaurant stops. Returns the updated stop. |
| GET | `/api/criteria` | The criteria lists keyed by type, and the rating values with labels. |
| GET | `/health` | Health check for Docker and CI. No key required. |

`PATCH` validation (return 400 on failure):

- Restaurant stops cannot be rated, tagged, or annotated.
- `rating`, if present, must be null or one of the five rating values.
- Each criterion's `name` must be in the list for that stop's type, `sentiment`
  must be `plus` or `minus`, and names must not repeat.
- `notes` is trimmed and limited to 5000 characters. Empty becomes `null`.
- Unknown fields, and any attempt to change read-only fields, are ignored.

For houses and shopping centers the server sets
`hasBeenRated = (rating != null)` on every write.

## Access Control

Simple obscurity, not real authentication. Anyone with the full URL gets in.

- A single secret GUID is configured on the server as `Access:Key` (environment
  variable `Access__Key`, set as an env var on the Portainer stack, never
  committed to the repo).
- Users open `https://home.gbwisx.com/?key=<guid>`.
- **Client:** on load, read `key` from the query string and save it to
  `localStorage`, then use it for all API calls. Keep it in the URL when
  navigating (or fall back to the saved one) so refresh and an iPhone Home
  Screen bookmark both keep working. The client sends it on every API call as
  the `X-Access-Key` header. If no key is in the URL or storage, render an
  **"Access denied"** page and make no API calls. If the API returns 401,
  clear the saved key and show the same page.
- **Server:** middleware on `/api/*` returns 401 unless `X-Access-Key` matches
  the configured key. Compare in constant time. `/health` and the static
  frontend files are exempt (they contain no data). If `Access:Key` is not
  configured, the server refuses to start.
- Serve over HTTPS only (Caddy) so the key is not sent in clear text. Add
  `Referrer-Policy: no-referrer` so the URL is not leaked to the photo host,
  and do not log query strings.
- Use a random GUID (e.g. `uuidgen`). To rotate, change the env var and
  redeploy.

## Storage

- The file path comes from configuration (`Storage:FilePath`). Locally it
  defaults to `./itinerary_locations.json`. In Docker it is
  `/app/data/itinerary_locations.json`.
- The server loads the file into memory at startup (validating it) and keeps it
  there for reads.
- All writes are serialized with a lock, update the in-memory copy, and
  persist the whole file **atomically** (write a temp file in the same
  directory, then rename over the original).
- Property names and casing in the file are preserved (camelCase). Write with
  indentation so the file stays diffable.
- **Seeding in Docker:** the data volume starts empty. The image contains a
  copy of the file as the seed. On startup, if the configured file does not
  exist, copy the seed to it. An existing file is never overwritten, so
  ratings survive redeploys.
- **Back up:** because the volume holds the only copy of the ratings,
  download or copy the file from the volume once the trip is over.

## Photos

Photos are remote URLs (from the Wanderlog static host) and are loaded by the
browser directly. Only the `freeImageSmall` variant exists, so the same URL is
used for the thumbnail and the detail photo (see the detail view for how it is
scaled). Use `loading="lazy"` on list thumbnails. If an image fails to load,
show the placeholder. Photos are not downloaded or cached by the server in v1.

## Project Layout

```
/api                          .NET 10 minimal API (+ tests)
/web                          React + Vite app
/docs                         Documentation (this file)
itinerary_locations.json      Seed data (copied into the image)
Dockerfile
docker-compose.yml
.github/workflows/docker-portainer-deploy.yml
```

## Hosting and Deployment

Modeled on the `hub` project (`Dockerfile`, `docker-compose.yml`,
`.github/workflows/docker-portainer-deploy.yml`, `CONTAINER_DEPLOYMENT.md`).

### Runtime

- Docker Compose stack run in Portainer on a Linux VM hosted on Proxmox,
  behind the Caddy reverse proxy.
- **Single container:** the .NET 10 API also serves the built React files
  (static files plus a fallback to `index.html` for client-side routes), so
  there is no nginx container and no CORS to configure.
- Multi-stage `Dockerfile`: Node builds `/web`, the .NET SDK publishes `/api`
  (with the React build copied into `wwwroot`), and the ASP.NET runtime image
  runs it. `curl` is installed in the runtime image for the health check.
- `docker-compose.yml`:
  - image `registry.gbwisx.com/gbwisx-homescorecard:latest`
  - `container_name: homescorecard`
  - ports `"3015:3000"` (host 3015, container 3000, same pattern as hub's
    `3003:3000`); the app listens on 3000 inside the container
    (`ASPNETCORE_URLS=http://+:3000`)
  - external Docker network `proxy` (shared with Caddy)
  - `restart: unless-stopped`
  - healthcheck: `curl -f http://localhost:3000/health`
    (30s interval, 10s timeout, 3 retries, 5s start period)
  - environment: `Access__Key` (from the Portainer stack env), and
    `Storage__FilePath=/app/data/itinerary_locations.json`
  - a named volume mounted at `/app/data` so the JSON file survives redeploys
- `docker-compose.build.yml` (optional) for building the image locally.
- Public hostname: `home.gbwisx.com`, proxied by Caddy to the VM's port 3015.
  Access is gated by the key described in
  [Access Control](#access-control).

### CI/CD (GitHub Actions)

Workflow `docker-portainer-deploy.yml`, triggered on push to `main` and
`workflow_dispatch`:

1. Check out the code.
2. Build and test: `dotnet build` and `dotnet test` for the API, and
   `npm ci`, type check, and `npm run build` for the web app.
3. Build the Docker image, tagged with the commit SHA and `latest`.
4. Log in to the private registry using repository secrets.
5. Push the image to the registry.
6. Smoke test: run the container in CI with a throwaway `Access__Key` and poll
   `/health` until it succeeds (up to 30 tries, 2s apart).
7. `POST` to the Portainer stack webhook so Portainer redeploys and pulls
   the new image.
8. Always log out of the registry and remove the CI test container.

The webhook is only called if every earlier step succeeded.

### Required GitHub configuration

| Kind | Name | Purpose |
|---|---|---|
| Variable | `DOCKER_REGISTRY_URL` | Registry host, e.g. `registry.gbwisx.com` |
| Variable | `DOCKER_IMAGE_NAME` | Image name: `gbwisx-homescorecard` |
| Variable | `PORTAINER_WEBHOOK_URL` | Portainer stack redeploy webhook |
| Secret | `DOCKER_REGISTRY_USERNAME` | Registry username |
| Secret | `DOCKER_REGISTRY_PASSWORD` | Registry password |

### One-time setup

1. Create the Portainer stack from `docker-compose.yml` and enable its webhook.
2. Add the Caddy site entry for `home.gbwisx.com` pointing at port 3015.
3. Add the GitHub variables and secrets above.

## Testing

- **API tests** (xUnit, `WebApplicationFactory` against a temp copy of the
  JSON): PATCH validation rules, `hasBeenRated` derivation, partial updates,
  criteria-by-type enforcement, restaurant stops (PATCH rejected, complete
  endpoint marks done), the access key (401 without or with a wrong key,
  `/health` exempt, startup failure with no key configured), atomic
  persistence, and startup validation of bad `type` values.
- **Web:** type check and build in CI. Manual check on an iPhone for tap
  targets, the Access denied page, auto-scroll to the first unrated stop, the
  Break Time screen, and the Next flow.

## Non-Goals (v1)

Real authentication or per-person ratings, editing read-only fields, adding or
removing stops in the UI, offline mode, photo caching,
real-time sync, map view, summary or comparison screens.

## Milestones

1. Scaffold the API and web app.
2. API: load and validate the file, access key middleware, `GET` endpoints,
   `PATCH` and `complete` with validation, atomic writes, tests.
3. Access denied gate and list view with auto-scroll and progress.
4. Detail view: rating, criteria with plus/minus, notes, autosave, Break Time
   for restaurants, Next/Close.
5. Dockerfile, compose file, and GitHub Actions workflow.
6. Portainer stack (with `Access__Key`) and Caddy setup for
   `home.gbwisx.com`; first deploy; on-device test.

## Open Questions

None. All previously open questions are resolved.

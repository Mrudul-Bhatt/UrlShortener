# URL Shortener

A production-scale URL shortener built in **C# / ASP.NET Core 8**, designed for hands-on understanding of real system design concepts (bit.ly-style).

---

## Tech Stack

| Layer | Technology |
|---|---|
| API | ASP.NET Core 8 — Controller-based |
| Database | PostgreSQL 16 (EF Core 8 + Npgsql) |
| Cache | Redis 7 (StackExchange.Redis, LRU eviction) |
| ID Generation | Redis INCR (atomic counter) |
| Encoding | Base62 with HMAC-seeded shuffled alphabet |
| Infrastructure | Docker Compose |
| Validation | FluentValidation |

---

## Project Structure

```
UrlShortener/
├── frontend/
│   └── index.html                        # Standalone HTML frontend (open in browser)
├── src/
│   ├── UrlShortener.Domain/              # Entities, exceptions, repository interfaces
│   ├── UrlShortener.Application/         # Use-case services, DTOs, validators
│   ├── UrlShortener.Infrastructure/      # EF Core, Redis, Base62 — all I/O adapters
│   └── UrlShortener.Api/                 # Controllers, middleware, Program.cs
├── tests/
│   └── UrlShortener.Tests/
├── docker/
│   ├── Dockerfile
│   └── clickhouse/init.sql
├── docker-compose.yml
└── README.md
```

**Dependency rule:** `Api → Infrastructure → Application → Domain`. Nothing flows the other way.

---

## How to Run

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- [Docker Desktop](https://www.docker.com/products/docker-desktop)

### Step 1 — Start infrastructure

```bash
docker compose up -d
```

This starts **PostgreSQL** (port 5432) and **Redis** (port 6379).

### Step 2 — Run the API

```bash
dotnet run --project src/UrlShortener.Api --urls "http://localhost:8080"
```

EF Core migrations are applied automatically on startup in Development mode.

### Step 3 — Open the frontend

Open `frontend/index.html` directly in any browser. No additional server needed.

### Hot reload (auto-restart on file save)

```bash
dotnet watch run --project src/UrlShortener.Api --urls "http://localhost:8080"
```

### Stop infrastructure

```bash
docker compose down
```

---

## Phase 1 — Features Built

### Core Algorithm: Base62 Encoding

Auto-increment IDs are encoded into 7-character short codes using Base62.

```
ID:    1, 2, 3 ...
Code:  ffffffw, ffffffg, ffffffA ...
```

- **Alphabet:** `0-9 a-z A-Z` = 62 symbols → `62^7 = 3.52 trillion` unique codes (~96 years at 100M/day)
- **Shuffled alphabet:** The alphabet is Fisher-Yates shuffled using `HMACSHA256(salt)` as a seed. This makes codes non-sequential and non-guessable — an attacker cannot enumerate URLs by incrementing the code.
- **Deterministic:** Same salt = same shuffle every restart, so existing codes always resolve correctly. The salt must never be rotated after first use.

### ID Generation

Redis `INCR` is used to atomically generate unique IDs.

```
Redis INCR urlshortener:id_counter → 1, 2, 3 ...
```

- Atomic — no two requests ever get the same ID
- At 3,500 writes/sec peak, this uses < 0.3% of Redis throughput capacity

### Caching Strategy

Redis is used as a read-through cache in front of PostgreSQL.

```
GET /{code}
  → Redis HIT  → return long URL instantly (< 1ms)
  → Redis MISS → query PostgreSQL → store in Redis → return
```

- **TTL:** `min(24h, seconds_until_expiry)` — cache self-cleans when a URL expires
- **Eviction:** `allkeys-lru` — least recently used URLs evicted when memory is full
- **On delete:** Cache key is immediately removed (`DEL`) so deleted URLs cannot be served from cache

### Redirect: 302 not 301

The redirect endpoint returns **302 Temporary Redirect**, not 301.

- **301** = browser caches permanently → bypasses server → no analytics possible
- **302** = browser always asks server → every click is trackable (Phase 3)

---

## API Reference

### POST /shorten — Create a short URL

**Request:**
```json
{
  "url": "https://example.com/very/long/path",
  "alias": "my-brand",
  "ttlDays": 30
}
```

- `url` — required. Must be a valid absolute HTTP/HTTPS URL, max 2048 chars.
- `alias` — optional. Custom slug (1–20 chars, `a-z A-Z 0-9 _ -`). Reserved words (`api`, `admin`, `stats`, `health`, `login`) are blocked.
- `ttlDays` — optional. Expiry in days (1–3650). If omitted, URL never expires.

**Responses:**

| Status | Meaning |
|---|---|
| `201 Created` | Short URL created successfully |
| `400 Bad Request` | Validation failed (invalid URL format, alias format, etc.) |
| `409 Conflict` | Alias is already taken |

**201 Response body:**
```json
{
  "shortUrl": "http://localhost:8080/ffffffw",
  "code": "ffffffw",
  "expiresAt": "2026-06-23T00:00:00Z"
}
```

---

### GET /{code} — Redirect to original URL

```
GET /ffffffw
```

**Responses:**

| Status | Meaning |
|---|---|
| `302 Found` | Redirects to the original long URL |
| `404 Not Found` | Code does not exist |
| `410 Gone` | URL has been deleted or has expired |

---

### DELETE /{code} — Deactivate a short URL

```
DELETE /ffffffw
```

**Responses:**

| Status | Meaning |
|---|---|
| `204 No Content` | Successfully deactivated |
| `404 Not Found` | Code does not exist |

The record is **soft-deleted** (marked `IsActive = false`) — not physically removed. This preserves analytics history and prevents ID reuse.

---

## Health Checks

| Endpoint | What it checks |
|---|---|
| `GET /health/live` | API process is alive |
| `GET /health/ready` | PostgreSQL + Redis are reachable |

```bash
curl http://localhost:8080/health/live
# → Healthy

curl http://localhost:8080/health/ready
# → Healthy
```

---

## Swagger UI

Interactive API documentation available at:

```
http://localhost:8080/swagger
```

---

## Database Schema

```sql
urls (
  Id          BIGINT        PRIMARY KEY  GENERATED BY DEFAULT AS IDENTITY,
  ShortCode   VARCHAR(20)   UNIQUE NOT NULL,
  LongUrl     TEXT          NOT NULL,
  CreatedAt   TIMESTAMP     DEFAULT NOW(),
  ExpiresAt   TIMESTAMP     NULL,
  IsActive    BOOLEAN       DEFAULT TRUE,
  ClickCount  BIGINT        DEFAULT 0
)

-- Only index that matters: redirect path always queries by ShortCode, never by Id
CREATE UNIQUE INDEX idx_urls_short_code ON urls("ShortCode");
```

---

## Inspecting Data

### PostgreSQL (via Docker)

```bash
# View all URLs
docker exec urlshortener-postgres psql -U urlshortener -d urlshortener \
  -c 'SELECT "Id", "ShortCode", "LongUrl", "IsActive", "ExpiresAt" FROM urls;'

# View only active URLs
docker exec urlshortener-postgres psql -U urlshortener -d urlshortener \
  -c 'SELECT * FROM urls WHERE "IsActive" = true;'
```

### Redis (via Docker)

```bash
# View all keys
docker exec urlshortener-redis redis-cli KEYS "urlshortener:*"

# View cached long URL for a code
docker exec urlshortener-redis redis-cli GET "urlshortener:url:<code>"

# View current ID counter
docker exec urlshortener-redis redis-cli GET "urlshortener:id_counter"

# View TTL remaining on a cached key (seconds)
docker exec urlshortener-redis redis-cli TTL "urlshortener:url:<code>"
```

### GUI Tools

| Tool | Use for |
|---|---|
| [TablePlus](https://tableplus.com) | PostgreSQL — browse tables, run queries |
| [RedisInsight](https://redis.io/redis-insight) | Redis — browse keys, values, TTLs |

---

## Testing the API with curl

```bash
# Shorten a URL
curl -s -X POST http://localhost:8080/shorten \
  -H "Content-Type: application/json" \
  -d '{"url":"https://github.com/dotnet/aspnetcore"}' | jq .

# Shorten with custom alias and TTL
curl -s -X POST http://localhost:8080/shorten \
  -H "Content-Type: application/json" \
  -d '{"url":"https://example.com","alias":"my-brand","ttlDays":7}' | jq .

# Redirect (follow the redirect)
curl -L http://localhost:8080/<code>

# Check redirect headers only
curl -s -o /dev/null -w "Status: %{http_code}\nRedirects to: %{redirect_url}\n" \
  http://localhost:8080/<code>

# Delete a short URL
curl -s -o /dev/null -w "Status: %{http_code}\n" \
  -X DELETE http://localhost:8080/<code>

# Validation error (bad URL)
curl -s -X POST http://localhost:8080/shorten \
  -H "Content-Type: application/json" \
  -d '{"url":"not-a-url"}' | jq .

# 404 for unknown code
curl -s http://localhost:8080/doesnotexist | jq .

# 409 for duplicate alias
curl -s -X POST http://localhost:8080/shorten \
  -H "Content-Type: application/json" \
  -d '{"url":"https://other.com","alias":"my-brand"}' | jq .
```

---

## What's Next

| Phase | Feature |
|---|---|
| **Phase 2** | Custom aliases + TTL expiry + background cleanup job |
| **Phase 3** | Analytics pipeline — Kafka → ClickHouse, `GET /stats/{code}` |
| **Phase 4** | Rate limiting + Google SafeBrowsing URL safety check |

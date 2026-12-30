# HTTP API usage

Phase 5 exposes the six existing use cases through Minimal APIs. See [ADR-009](decisions/ADR-009-http-adapter.md) for HTTP/error/initialization decisions and [persistence](persistence.md) for transactional guarantees.

## Initialize and run

Run from the repository root in bash/zsh:

```sh
dotnet restore HexagonalBooking.slnx
dotnet build HexagonalBooking.slnx --no-restore
dotnet tool restore
export ConnectionStrings__Booking="Data Source=$PWD/booking.db"
dotnet ef database update --project src/Booking.Infrastructure --startup-project src/Booking.Infrastructure --connection "$ConnectionStrings__Booking"
dotnet dev-certs https --trust
dotnet run --project src/Booking.Api --launch-profile https
```

The API uses ConnectionStrings:Booking from normal .NET configuration, including appsettings files, environment variables, and command-line configuration. The environment key uses two underscores. Its default is a relative booking.db path; API and migration processes may have different working directories, so the absolute shared connection string above is recommended. BOOKING_CONNECTION_STRING is a separate design-time factory variable and is not the API configuration key. Database files are ignored by Git.

Normal startup never applies migrations or creates business tables. Apply the migration explicitly before business requests. /health still returns 200 Healthy without a database because it tests process liveness only; uninitialized business storage produces a sanitized 500. Only isolated test setup migrates automatically.

The HTTPS launch profile serves https://localhost:7080 and redirects http://localhost:5080 to HTTPS. Trust the local certificate to use curl/browser normally. OpenAPI is at /openapi/v1.json and Swagger UI at /swagger in Development only. Other environments return 404 for those documentation routes.

## Routes and response contracts

| Method | Route | Success body/status | Expected errors |
| --- | --- | --- | --- |
| POST | /api/rooms | 201, `{ "id": "guid" }` | 400, 415, 503, 500 |
| GET | /api/rooms | 200, RoomDto array | 503, 500 |
| POST | /api/bookings | 201, `{ "id": "guid" }` | 400, 404, 409, 415, 503, 500 |
| POST | /api/bookings/{id}/cancel | 204, empty body | 400, 404, 503, 500 |
| GET | /api/rooms/{id}/bookings | 200, BookingDto array | 400, 404, 503, 500 |
| GET | /api/rooms/{id}/availability | 200, RoomAvailabilityDto | 400, 404, 409, 503, 500 |

Creation responses deliberately omit Location: no per-resource GET endpoint exists. Use the room collection or per-room booking history to read state. Cancellation requires no body and returns 204 for every successful repeat; an absent booking returns 404.

RoomDto contains id, name, capacity, and isActive. BookingDto contains id, roomId, start, end, and status. RoomAvailabilityDto contains roomId, start, end, and isAvailable. Status is the readable string Confirmed or Cancelled. JSON names are camelCase; no domain aggregate or persistence row is exposed. Empty collections are successful empty arrays.

## Request validation and time

CreateRoom requires name (string) and capacity (JSON integer). CreateBooking requires roomId (Guid string), start, and end (timestamp strings). Missing/null/wrongly typed required values and malformed JSON return Validation/400. Numeric strings such as capacity="8" are rejected. Empty identifiers and business-invalid values also return Validation/400, through the existing use cases. Non-JSON creation requests return 415 with code Validation.

Timestamp input uses the supported ISO 8601 profile `yyyy-MM-ddTHH:mm:ss[.fffffff](Z|+HH:mm|-HH:mm)`. The date/time separator is uppercase T; UTC designator is uppercase Z. Include seconds and an explicit offset, with at most seven fractional digits. Examples:

```text
2030-01-15T13:00:00Z
2030-01-15T18:30:00.1234567+05:30
2030-01-15T09:00:00-04:00
```

Date-only values, timestamps without an offset, invalid calendar dates/offsets, and excess precision are rejected rather than assumed local or truncated. JSON and query parameters share these rules. URL-encode positive offsets: an unescaped + in a query becomes a space. The curl examples below use --data-urlencode. All output timestamps represent UTC; original offsets are not retained.

Booking creation enforces start at/after the server's injected current time, end after start, and inclusive duration of 30 minutes through four hours. Existing room activity and confirmed overlap rules are enforced by use cases and the protected database operation. Adjacent half-open intervals are allowed. Cancelled bookings do not block.

## Query semantics

GetRooms includes inactive rooms, ordered by ordinal name and identifier. Booking history requires an existing room but remains readable when it is inactive. It includes both statuses and is ordered by start then identifier.

For booking history, omit both start/end for all history, or provide both to select any interval overlapping `[start, end)`. Partial filters and end at/before start are invalid. Filtering uses overlap rather than containment or start-inside-range semantics. Exact adjacency is excluded; cancelled bookings are still included in history.

Availability requires both start/end and an active existing room. A confirmed overlap returns 200 with isAvailable=false, never 409 merely because the query reports occupied. Inactive rooms return RoomInactive/409. Availability/history may inspect historical intervals and any positive range length; creation-specific future/duration limits do not apply to occupancy queries. Availability is a snapshot, not a reservation.

## Reproducible curl workflow

These optional shell examples use curl and Python 3 only to generate future UTC timestamps and extract returned identifiers; Python is not an application/runtime dependency. Keep the API running in another terminal. Run these commands against a freshly initialized local database or create a new room each time:

```sh
export BOOKING_BASE=https://localhost:7080
ROOM_ID=$(curl -fsS "$BOOKING_BASE/api/rooms" -H 'Content-Type: application/json' -d '{"name":"Board Room","capacity":8}' | python3 -c 'import json,sys; print(json.load(sys.stdin)["id"])')
curl -fsS "$BOOKING_BASE/api/rooms"

BOOKING_START=$(python3 -c 'from datetime import datetime,timedelta,timezone; print((datetime.now(timezone.utc)+timedelta(hours=1)).replace(microsecond=0).isoformat())')
BOOKING_END=$(python3 -c 'from datetime import datetime,timedelta; import sys; print((datetime.fromisoformat(sys.argv[1])+timedelta(hours=1)).isoformat())' "$BOOKING_START")
BOOKING_PAYLOAD=$(python3 -c 'import json,sys; print(json.dumps({"roomId":sys.argv[1],"start":sys.argv[2],"end":sys.argv[3]}))' "$ROOM_ID" "$BOOKING_START" "$BOOKING_END")
BOOKING_ID=$(curl -fsS "$BOOKING_BASE/api/bookings" -H 'Content-Type: application/json' -d "$BOOKING_PAYLOAD" | python3 -c 'import json,sys; print(json.load(sys.stdin)["id"])')

curl -fsS "$BOOKING_BASE/api/rooms/$ROOM_ID/bookings"
curl -fsS -G "$BOOKING_BASE/api/rooms/$ROOM_ID/availability" --data-urlencode "start=$BOOKING_START" --data-urlencode "end=$BOOKING_END"
curl -fsS -G "$BOOKING_BASE/api/rooms/$ROOM_ID/bookings" --data-urlencode "start=$BOOKING_START" --data-urlencode "end=$BOOKING_END"

curl -i -X POST "$BOOKING_BASE/api/bookings/$BOOKING_ID/cancel"
curl -i -X POST "$BOOKING_BASE/api/bookings/$BOOKING_ID/cancel"
curl -fsS -G "$BOOKING_BASE/api/rooms/$ROOM_ID/availability" --data-urlencode "start=$BOOKING_START" --data-urlencode "end=$BOOKING_END"
```

The first availability response is false; both cancellations return 204; the last availability response is true. History retains the Cancelled booking. A second confirmed booking for the same occupied interval returns 409/BookingConflict. A booking beginning exactly at the first booking's end may succeed. [Booking.Api.http](../src/Booking.Api/Booking.Api.http) provides individual IDE-friendly requests; replace its identifier/time variables before use.

## ProblemDetails and error codes

Failures always return application/problem+json, even for Accept: text/plain or application/xml, with type, status, title, path-only instance, detail where appropriate, and extensions code/traceId. This deliberately ignores Accept for errors; see [ADR-010](decisions/ADR-010-consistent-error-contract.md). Application error codes keep their existing names. Binding/format failures use Validation; unexpected technical errors use the API-only UnexpectedError code, and generic routing errors use HttpError.

| HTTP | code | Meaning |
| --- | --- | --- |
| 400 | Validation | Malformed input, invalid identifier/timestamp, or invalid business input |
| 404 | RoomNotFound / BookingNotFound | Valid identifier has no matching aggregate |
| 409 | RoomInactive | A command/availability query requires an active room |
| 409 | BookingConflict | Preliminary or authoritative write check detected a confirmed overlap |
| 503 | StorageContention | Finite database lock wait failed; distinct from a real overlap |
| 415 | Validation | Unsupported creation-request media type |
| 500 | UnexpectedError | Unexpected technical failure; no SQL, paths, stack traces, or exception details are exposed |
| 404/405 | HttpError | Unknown route or unsupported method |

A representative conflict response is:

```json
{
  "title": "Booking conflict",
  "status": 409,
  "detail": "A confirmed booking overlaps the requested interval.",
  "instance": "/api/bookings",
  "code": "BookingConflict",
  "traceId": "request-specific-trace-id"
}
```

The server logs technical exceptions with method, path, and trace identifier for diagnosis; request bodies and query strings are not added to that log. Client errors contain safe messages and trace identifiers, never exception details. Bad-request details do not echo request bodies. Development uses the same safe exception policy. Request cancellation is forwarded to use cases/adapters; a disconnected client is not a completed business result.

## Guarantees and current limits

Concurrent HTTP requests use separate scopes, DbContexts, and connections. The existing immediate transaction remains authoritative for reservation integrity; the API introduces no process-local lock or separate persistence path. The small Phase 5 correction normalizes busy/locked faults from other repository operations into a provider-independent fault, enabling consistent 503 mapping without provider exception types in API.

SQLite remains single-writer with finite per-command waits; cancellation may be delayed inside a native lock wait. Ambiguous outcomes after a committed write are not an exactly-once guarantee. Direct SQL inserts bypass repository overlap protection. Queries are not paginated, cancellation has no deadline, and no authentication, authorization, frontend, or deployment automation is supplied. See [deployment requirements](deployment.md) before exposing this demonstration beyond local use.

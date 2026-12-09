# trade-imports-fis-simulator-api

A simulator for the Fish Import Service (FIS). It lets other Trade Imports services be developed and tested
against IUU (Illegal, Unreported and Unregulated fishing) notifications without the real FIS.

When an IUU notification is created or updated, the simulator:

1. Stores it in MongoDB, in the `iuunotifications` collection.
2. Publishes the `IuuNotification` to the `trade_imports_iuunotification_sim_upserted` SNS topic.

The message has the shape the
[Trade Imports Processor](https://github.com/DEFRA/trade-imports-processor) consumes from FIS, in its
`Models/Iuu/IuuNotification` class. The FIS message format is not final, so that model, and this one, may change.

* [Endpoints](#endpoints)
* [Published messages](#published-messages)
* [Solution layout](#solution-layout)
* [Configuration](#configuration)
* [Running locally](#running-locally)
* [Testing](#testing)
* [Build and deployment](#build-and-deployment)

## Endpoints

| Method   | Path                            | Description                                                                                                                         | Responses                                                            |
|----------|---------------------------------|-------------------------------------------------------------------------------------------------------------------------------------|----------------------------------------------------------------------|
| `GET`    | `/iuunotification`              | Returns stored notifications ordered by creation time. See [query parameters](#listing-notifications).                            | `200` with an array of notifications, `400` if a parameter is invalid |
| `GET`    | `/iuunotification/{reference}`  | Returns the stored `IuuNotification` for a reference.                                                                               | `200` with the notification, `404` if the reference does not exist   |
| `POST`   | `/iuunotification/{reference}`  | Creates a notification, stores it and publishes it.                                                                                 | `201` with the notification, `400` if `iuuCheckOutcome` is missing or blank, `409` if the reference already exists |
| `PUT`    | `/iuunotification/{reference}`  | Updates a notification's check outcome and `lastUpdated`, stores the change and publishes it.                                       | `200` with the notification, `400` if `iuuCheckOutcome` is missing or blank, `404` if the reference does not exist |
| `DELETE` | `/iuunotification/{reference}`  | Deletes a notification from MongoDB. No event is published.                                                                         | `204`, `404` if the reference does not exist                         |
| `POST`   | `/admin/reset`                  | Deletes every document in every collection in the simulator's database, except the `counters` collection. Indexes are kept.        | `204`                                                                |
| `GET`    | `/admin/nextId`                 | Returns the next reference to use. See [next id](#next-id).                                                                         | `200` with `{ "nextId": "GBN-FIS-26-00001B" }`, or `"GBN-FIS-26-000001"` if none created this year |
| `GET`    | `/health`                       | Health check.                                                                                                                       | `200`                                                                |

`POST` and `PUT` take the IUU check outcome as the request body:

```json
{ "iuuCheckOutcome": "IUUOK" }
```

The values the processor accepts are `IUUOK`, `IUUNA` and `IUUNotCompliant`. `iuuCheckOutcome` must be sent, but
it can be `null`, for a notification with no outcome yet; it is then published as `"iuuCheckOutcome": null`. The
simulator refuses only a missing or blank value, so other values can be sent to test how consumers handle them.

Example:

```bash
curl -X POST http://localhost:8085/iuunotification/GBN-FIS-26-000001 \
  -H "Content-Type: application/json" \
  -H "x-cdp-request-id: my-trace-id" \
  -d '{ "iuuCheckOutcome": "IUUOK" }'
```

### Listing notifications

`GET /iuunotification` returns the stored notifications, ordered by the time they were created. With no
query string it returns the 10 most recently created. Notifications created at the same time are ordered by reference.

| Parameter   | Description                                        | Default |
|-------------|----------------------------------------------------|---------|
| `skip`      | Number of notifications to skip. 0 or more.        | `0`     |
| `limit`     | Maximum number of notifications to return. 1 or more. | `10`  |
| `sortOrder` | `asc` (oldest first) or `desc` (newest first). Not case sensitive. | `desc` |

```bash
curl "http://localhost:8085/iuunotification?skip=10&limit=5&sortOrder=desc"
```

### FIS references

FIS numbers its notifications in the format `GBN-FIS-YY-XXXXXX`, matching
`^GBN-FIS-[0-9]{2}-[0-9A-HJKMNP-TV-Z]{6}$`, and `GET /admin/nextId` issues references in it:

- `YY` is the two digit year, e.g. `26` for 2026.
- `XXXXXX` is a sequence number in [Crockford base 32](https://www.crockford.com/base32.html), zero padded: the digits
  `0`-`9` and the capital letters `A`-`Z` except `I`, `L`, `O` and `U`. So `000009` is followed by `00000A`, and
  `00000Z` by `000010`.

The simulator does not enforce the format: any reference is accepted, so consumers can be tested with references
they do not expect. Only references in the FIS format move the next id.

### Next id

Each time a notification is created, its reference is recorded in the `counters` collection, one counter per year,
if its sequence number is larger than the one already recorded for that year. `GET /admin/nextId` takes the current
year's reference and adds one to its sequence number, so `GBN-FIS-26-00001A` gives `GBN-FIS-26-00001B`. The first of
each year is `GBN-FIS-YY-000001`.

- The counters are not cleared by `/admin/reset` or by deleting notifications, so ids are not reused after the data is
  cleared. To start again from 000001, delete the `counters` collection in MongoDB.
- Calling `nextId` does not reserve the id. It changes only when a notification with a larger number is created.

## Published messages

Each message body is the `IuuNotification`, the same for creates and updates:

```json
{
  "reference": "GBN-FIS-26-000001",
  "lastUpdated": "2026-10-28T06:49:21.6869234Z",
  "iuuCheckOutcome": "IUUOK"
}
```

`lastUpdated` is set to the current time on every create and update. The processor uses it to ignore messages older
than the notification it already has.

The only SNS message attribute is `x-cdp-request-id`, the trace id from the incoming request's `x-cdp-request-id`
header, when it was sent. No `MessageType` attribute is sent: the processor's consumer is bound to its own
`IuuNotification` type and would fail to resolve any other type name.

In MongoDB each notification is stored with its reference as `_id` and the time it was created:

```json
{ "_id": "GBN-FIS-26-000001", "created": "...", "iuuNotification": { "reference": "...", "lastUpdated": "...", "iuuCheckOutcome": "IUUOK" } }
```

## Solution layout

```
src/TradeImportsFisSimulatorApi                   The API
  Admin/                                          /admin endpoints and the MongoDB reset service
  IuuNotifications/
    Endpoints/                                    /iuunotification endpoints
    Models/                                       Request and response models
    Services/                                     MongoDB repository, next id counter, SNS publisher and reference generator
  Config/                                         Strongly typed configuration
  Utils/                                          CDP template utilities: logging, tracing, MongoDB, HTTP, trust store
tests/TradeImportsFisSimulatorApi.Test            Unit tests
tests/TradeImportsFisSimulatorApi.IntegrationTests Integration tests, run against Docker Compose
compose/                                          floci setup script and AWS environment for Docker Compose
```

## Configuration

| Setting                            | Description                                                                 | Default                                                                                 |
|------------------------------------|-----------------------------------------------------------------------------|-----------------------------------------------------------------------------------------|
| `Mongo:DatabaseUri`                | MongoDB connection string                                                   | Set automatically in CDP                                                                |
| `Mongo:DatabaseName`               | MongoDB database                                                            | `trade-imports-fis-simulator-api`                                                       |
| `IuuNotificationTopic:TopicName`   | Name of the topic events are published to                                   | `trade_imports_iuunotification_sim_upserted`                                            |
| `TraceHeader`                      | Header holding the trace id, which is copied onto published messages        | `x-cdp-request-id`                                                                      |
| `AWS:ServiceUrl`                   | AWS endpoint override, used to point at floci                               | `http://localhost:4566` in Development                                                  |
| `AWS:AuthenticationRegion`         | Region used to sign requests to floci                                       | `eu-west-2` in Development                                                              |

Only the topic name is configured, so nothing needs setting per environment. On the first publish the service builds
the ARN, `arn:aws:sns:<region>:<account id>:<topic name>`, and caches it:

- The region comes from the SNS client, which uses `AWS_REGION` in CDP and `AWS:AuthenticationRegion` locally.
- The account id comes from STS `GetCallerIdentity`, which needs no IAM permissions. Locally floci returns
  `000000000000`.

The topic itself must exist in the environment, created through cdp-tenant-config.

## Running locally

### Docker Compose

[compose.yml](compose.yml) starts a local environment with:

- [floci](https://floci.io), a LocalStack replacement, for SNS and SQS.
  [compose/scripts/ready.d/10-init-floci.sh](compose/scripts/ready.d/10-init-floci.sh) creates the
  `trade_imports_iuunotification_sim_upserted` topic and subscribes the
  `trade_imports_iuunotification_sim_upserted_queue` queue to it, so published messages can be read back.
- MongoDB, as a single node replica set.
- This service, on port 8085.

The image restores packages from the DEFRA GitHub NuGet feed, so set `DEFRA_NUGET_PAT` to a GitHub token with
`read:packages` first:

```bash
docker compose up --build -d --wait
```

To read the messages the simulator has published:

```bash
aws --endpoint-url=http://localhost:4566 sqs receive-message \
  --queue-url http://localhost:4566/000000000000/trade_imports_iuunotification_sim_upserted_queue \
  --message-attribute-names All
```

### From your IDE or the command line

Start MongoDB and floci, then run the API with the `Development` launch profile. It listens on
`http://localhost:8085`:

```bash
docker compose up -d --wait mongodb floci
dotnet run --project src/TradeImportsFisSimulatorApi
```

### Inspect MongoDB

```bash
mongosh "mongodb://127.0.0.1:27017/trade-imports-fis-simulator-api?directConnection=true"
```

You can use the CDP Terminal to access MongoDB in CDP environments.

## Testing

Unit tests run the API in memory with `WebApplicationFactory`, with MongoDB and SNS replaced by substitutes. They cover
the endpoints, the SNS publisher (message body, attributes and trace id) and the reference generator:

```bash
dotnet test --filter "Category!=IntegrationTest"
```

Integration tests run against the Docker Compose environment. They call the API on port 8085, check MongoDB directly
and read published messages from the SQS queue in floci:

```bash
docker compose up --build -d --wait
dotnet test --filter "Category=IntegrationTest"
```

Code is formatted with [CSharpier](https://csharpier.com/), and the Docker build fails if it is not formatted:

```bash
dotnet tool restore
dotnet csharpier format .
```

## Build and deployment

- The [Dockerfile](Dockerfile) checks formatting, runs the unit tests and publishes the API.
- [check-pull-request.yml](.github/workflows/check-pull-request.yml) runs the unit and integration tests, builds the
  image and scans it with Trivy.
- [publish.yml](.github/workflows/publish.yml) runs the tests and builds and publishes the image to CDP on every push to
  `main`. [publish-hotfix.yml](.github/workflows/publish-hotfix.yml) publishes a hotfix on demand.
- [sonarcloud.yml](.github/workflows/sonarcloud.yml) runs the SonarCloud scan. It is commented out in
  `check-pull-request.yml` and `publish.yml` for now. To enable it, set up the `DEFRA_trade-imports-fis-simulator-api`
  project in SonarCloud, add the `SONAR_TOKEN` repository secret and uncomment the `sonarcloud-scan` jobs.
- Dependabot is configured in [.github/dependabot.yml](.github/dependabot.yml).

## About the licence

The Open Government Licence (OGL) was developed by the Controller of Her Majesty's Stationery Office (HMSO) to enable
information providers in the public sector to license the use and re-use of their information under a common open
licence.

It is designed to encourage use and re-use of information freely and flexibly, with only a few conditions.

# WissididomApi

A small ASP.NET Core API (.NET 10) with helper endpoints, mostly meant for chat bots. Every endpoint returns **plain text**, so a bot can post the response straight into chat.

## Endpoints

All parameters are passed as query string parameters. Parameter names are case-insensitive.

### `GET /api/info`

Returns the API's assembly, file and product versions as a small text table.

### `GET /api/chat/settings`

Returns the active restrictions of a Twitch channel's chat, such as emote-only, follower-only, slow, subscriber-only and unique-chat mode, joined with ` | `. If no restrictions are active, it returns `All good, no restrictions detected!`.

| Parameter          | Description                                         |
|--------------------|-----------------------------------------------------|
| `broadcasterId`    | Twitch user id of the channel                       |
| `broadcasterLogin` | Twitch login name of the channel                    |
| `moderatorId`      | Optional Twitch user id of a moderator              |
| `moderatorLogin`   | Optional Twitch login name of a moderator           |

Give exactly one of `broadcasterId` or `broadcasterLogin`. `moderatorId` and `moderatorLogin` can't be combined.

```
GET /api/chat/settings?broadcasterLogin=somechannel
→ emote-only mode enabled | 10 minutes follower-only mode enabled
```

If Twitch returns an error, the endpoint responds with Twitch's status code and `Twitch Error: <message>`.

### `GET /legacy/chat/settings`

Old URL scheme, kept for existing bot commands. `?channelName=<login>` permanently redirects (`301`) to `https://<NEW_DOMAIN>/api/chat/settings?BroadcasterLogin=<login>`.

### `GET /api/datetime/convert`

Converts a date/time between formats, cultures and time zones.

| Parameter            | Description                                                                                                       | Default            |
|----------------------|-------------------------------------------------------------------------------------------------------------------|--------------------|
| `value` (required)   | The date/time to convert                                                                                          |                    |
| `from`               | Input format: a [.NET format string](https://learn.microsoft.com/dotnet/standard/base-types/custom-date-and-time-format-strings) such as `dd.MM.yyyy HH:mm`, or `iso`, `unix` (seconds) or `unixms` (milliseconds) | parsed leniently   |
| `to`                 | Output format, same options as `from`                                                                             | `iso`              |
| `culture`            | Culture used for parsing and formatting, e.g. `de-DE`                                                             | invariant          |
| `fromTimeZone`       | IANA or Windows time zone for input values without an offset                                                      | `UTC`              |
| `toTimeZone`         | Time zone to convert the result to                                                                                | `fromTimeZone`     |

If the input contains an offset (e.g. `2026-12-24T18:30:00+01:00`), that offset wins over `fromTimeZone`.

```
GET /api/datetime/convert?value=24.12.2026 18:30&from=dd.MM.yyyy HH:mm&fromTimeZone=Europe/Berlin&toTimeZone=UTC
→ 2026-12-24T17:30:00.0000000+00:00

GET /api/datetime/convert?value=1798133400&from=unix&to=dddd, dd. MMMM yyyy HH:mm&culture=de-DE&toTimeZone=Europe/Berlin
→ Donnerstag, 24. Dezember 2026 18:30
```

### `GET /api/datetime/weekday`

Returns the weekday name of a date, or of today if no date is given.

| Parameter  | Description                                                     | Default            |
|------------|-----------------------------------------------------------------|--------------------|
| `date`     | The date to get the weekday of                                  | today              |
| `format`   | Format of `date`, same options as `from` above                  | parsed leniently   |
| `culture`  | Language of the weekday name, e.g. `de-DE` → `Donnerstag`       | invariant (English)|
| `timeZone` | Time zone used to work out "today", or to read `date`           | `UTC`              |

```
GET /api/datetime/weekday?date=2026-12-24
→ Thursday

GET /api/datetime/weekday?timeZone=Europe/Berlin&culture=de-DE
→ the current weekday in Berlin, in German
```

### Errors

Invalid input, such as missing or conflicting parameters, an unparseable date, or an unknown culture or time zone, returns `400 Bad Request` with a message saying what's wrong.

## Configuration

The API reads configuration from environment variables. On startup it also loads a `.env` file from the working directory if one exists (see [`example.env`](WissididomApi/example.env)).

| Variable               | Used by                  | Description                                                                 |
|------------------------|--------------------------|-----------------------------------------------------------------------------|
| `TWITCH_CLIENT_ID`     | `/api/chat/settings`     | Client id of your [Twitch application](https://dev.twitch.tv/console/apps)  |
| `TWITCH_CLIENT_SECRET` | `/api/chat/settings`     | Client secret of that application                                           |
| `NEW_DOMAIN`           | `/legacy/chat/settings`  | Host name the legacy endpoint redirects to, e.g. `api.example.com`          |

## Development

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```sh
# run the API (http://localhost:5072)
dotnet run --project WissididomApi

# run the tests
dotnet test
```

[`WissididomApi.http`](WissididomApi/WissididomApi.http) has sample requests you can send from Rider, Visual Studio or VS Code.

The tests in `WissididomApi.Tests` host the API in memory. Twitch is replaced by a fake HTTP handler and the clock is fixed, so the tests need no credentials or network access.

## Building releases

`build-linux.sh`, `build-windows.sh` and `build-macos.sh` publish self-contained builds for each supported platform. CI runs them on every push and publishes the results as the `nightly-build` release.

## License

[MIT](LICENSE)

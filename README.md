# WissididomApi

A small ASP.NET Core API (.NET 10) with helper endpoints for streamers' chat bots. Every endpoint returns **plain text**, so a bot can post the response straight into chat, for example with Nightbot's `$(urlfetch https://…/api/twitch/uptime?channel=$(channel))`.

None of the endpoints need a login or API key from the caller.

- [Twitch](#twitch): [uptime](#get-apitwitchuptime), [account age](#get-apitwitchaccountage), [game](#get-apitwitchgame-and-get-apitwitchtitle), [title](#get-apitwitchgame-and-get-apitwitchtitle), [shoutout](#get-apitwitchshoutout), [schedule](#get-apitwitchschedule), [clip](#get-apitwitchclip), [emotes](#get-apitwitchemotes), [chat settings](#get-apichatsettings)
- [Date and time](#date-and-time): [now](#get-apidatetimenow), [countdown](#get-apidatetimeuntil), [convert](#get-apidatetimeconvert), [weekday](#get-apidatetimeweekday)
- [Fun and utilities](#fun-and-utilities): [dice](#get-apirandomdice), [coin](#get-apirandomcoin), [8-ball](#get-apirandom8ball), [pick](#get-apirandompick), [number](#get-apirandomnumber), [math](#get-apimath), [units](#get-apiunitsconvert)
- [External data](#external-data): [weather](#get-apiweather), [currency](#get-apicurrencyconvert)
- [Info](#get-apiinfo)

All parameters are query string parameters. Parameter names are case-insensitive. Twitch logins may start with `@`, so bots can pass `@user` as typed in chat.

## Twitch

These endpoints use the API's own Twitch app token. Viewers and streamers don't need to authorize anything. Answers are cached briefly (30 seconds for uptime, up to 10 minutes for other data) to stay within Twitch's rate limits.

If a channel doesn't exist, the response is `404 Twitch user '<login>' does not exist.`

### `GET /api/twitch/uptime`

| Parameter   | Description                                     | Default |
|-------------|-------------------------------------------------|---------|
| `channel`   | Twitch login                                    |         |
| `precision` | Number of units in the duration (1–7)           | `3`     |

```
GET /api/twitch/uptime?channel=somechannel
→ SomeChannel has been live for 2 hours, 13 minutes, 5 seconds.
→ SomeChannel is offline.
```

### `GET /api/twitch/accountage`

| Parameter   | Description                            | Default |
|-------------|----------------------------------------|---------|
| `user`      | Twitch login                           |         |
| `precision` | Number of units in the duration (1–7)  | `3`     |

```
GET /api/twitch/accountage?user=someone
→ Someone created their account 4 years, 9 months, 1 week ago (2022-03-01).
```

### `GET /api/twitch/game` and `GET /api/twitch/title`

The channel's current (or last) category and stream title. Both take `channel`.

```
GET /api/twitch/game?channel=somechannel   → Celeste
GET /api/twitch/title?channel=somechannel  → Any% attempts until I cry
```

### `GET /api/twitch/shoutout`

```
GET /api/twitch/shoutout?channel=coolstreamer
→ Go check out CoolStreamer at https://twitch.tv/coolstreamer! They were last seen playing Minecraft.
```

### `GET /api/twitch/schedule`

The next scheduled stream from the channel's Twitch schedule. Canceled segments are skipped and vacations are reported.

| Parameter  | Description                                                     | Default      |
|------------|-----------------------------------------------------------------|--------------|
| `channel`  | Twitch login                                                    |              |
| `timeZone` | IANA or Windows time zone the time is shown in                  | `UTC`        |
| `culture`  | Culture used for formatting, e.g. `de-DE`                       | invariant    |
| `format`   | .NET format string, or `iso`, `unix`, `unixms`                  | `f`          |

```
GET /api/twitch/schedule?channel=somechannel&timeZone=Europe/Berlin
→ SomeChannel's next stream is on Monday, 14 December 2026 18:00 (Europe/Berlin), in 1 day, 2 hours: Speedruns - Celeste
→ SomeChannel is on vacation until Sunday, 20 December 2026 00:00 (Europe/Berlin).
→ SomeChannel has no upcoming streams scheduled.
```

### `GET /api/twitch/clip`

A clip from the channel's 100 most viewed clips.

| Parameter | Description                               | Default  |
|-----------|-------------------------------------------|----------|
| `channel` | Twitch login                              |          |
| `mode`    | `random`, or `top` for the most viewed    | `random` |

```
GET /api/twitch/clip?channel=somechannel&mode=top
→ That one jump (clipped by Viewer123, 5321 views): https://clips.twitch.tv/…
```

### `GET /api/twitch/emotes`

The channel's custom emotes, separated by spaces. Takes `channel`.

### `GET /api/chat/settings`

Returns the active restrictions of a channel's chat, such as emote-only, follower-only, slow, subscriber-only and unique-chat mode, joined with ` | `. If no restrictions are active, it returns `All good, no restrictions detected!`.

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

`GET /legacy/chat/settings?channelName=<login>` is the old URL, kept for existing bot commands. It permanently redirects (`301`) to `https://<NEW_DOMAIN>/api/chat/settings?BroadcasterLogin=<login>`.

### Twitch errors

If Twitch rejects a request, the endpoint responds with Twitch's status code and `Twitch Error: <message>`. If Twitch can't be reached, it responds with `503 Twitch is currently unavailable. Please try again later.`

## Date and time

Every endpoint here accepts IANA or Windows time zone ids (e.g. `Europe/Berlin`), cultures such as `de-DE`, and these formats:
- a [.NET format string](https://learn.microsoft.com/dotnet/standard/base-types/custom-date-and-time-format-strings), e.g. `dd.MM.yyyy HH:mm`
- `iso`
- `unix` (seconds)
- `unixms` (milliseconds)

### `GET /api/datetime/now`

| Parameter  | Description                        | Default   |
|------------|------------------------------------|-----------|
| `timeZone` | Time zone                          | `UTC`     |
| `format`   | Output format                      | `F`       |
| `culture`  | Culture used for formatting        | invariant |

```
GET /api/datetime/now?timeZone=Asia/Tokyo
→ Sunday, 13 December 2026 08:30:00

GET /api/datetime/now?timeZone=Europe/Berlin&format=HH:mm
→ 00:30
```

### `GET /api/datetime/until`

A countdown to a date, or the time since it if the date has passed. Good for events, subathons and birthdays.

| Parameter   | Description                                         | Default           |
|-------------|-----------------------------------------------------|-------------------|
| `date`      | Target date/time                                    |                   |
| `format`    | Format of `date`                                    | parsed leniently  |
| `culture`   | Culture used for parsing                            | invariant         |
| `timeZone`  | Time zone for a `date` without an offset            | `UTC`             |
| `precision` | Number of units in the duration (1–7)               | `3`               |

```
GET /api/datetime/until?date=2026-12-24 18:00&timeZone=Europe/Berlin
→ 1 week, 4 days, 17 hours

GET /api/datetime/until?date=2026-12-01
→ 1 week, 4 days, 23 hours ago
```

### `GET /api/datetime/convert`

Converts a date/time between formats, cultures and time zones.

| Parameter            | Description                                                   | Default            |
|----------------------|---------------------------------------------------------------|--------------------|
| `value` (required)   | The date/time to convert                                      |                    |
| `from`               | Input format                                                  | parsed leniently   |
| `to`                 | Output format                                                 | `iso`              |
| `culture`            | Culture used for parsing and formatting                       | invariant          |
| `fromTimeZone`       | Time zone for input values without an offset                  | `UTC`              |
| `toTimeZone`         | Time zone to convert the result to                            | `fromTimeZone`     |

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
| `format`   | Format of `date`                                                | parsed leniently   |
| `culture`  | Language of the weekday name, e.g. `de-DE` → `Donnerstag`       | invariant (English)|
| `timeZone` | Time zone used to work out "today", or to read `date`           | `UTC`              |

```
GET /api/datetime/weekday?date=2026-12-24
→ Thursday
```

## Fun and utilities

### `GET /api/random/dice`

`roll` takes dice notation (default `1d6`): up to 100 dice with 2 to 1,000,000 sides, plus an optional modifier. Use `%2B` for `+` in URLs.

```
GET /api/random/dice?roll=d20      → 🎲 1d20: 17
GET /api/random/dice?roll=3d8%2B2  → 🎲 3d8+2: [4, 7, 1] + 2 = 14
```

### `GET /api/random/coin`

`Heads` or `Tails`.

### `GET /api/random/8ball`

An answer to a yes/no question, e.g. `Without a doubt.` or `Ask again later.`

### `GET /api/random/pick`

Picks one of up to 100 options, separated by `separator` (default `,`).

```
GET /api/random/pick?options=pizza,sushi,tacos  → sushi
GET /api/random/pick?options=yes, really|no&separator=|  → yes, really
```

### `GET /api/random/number`

A random whole number between `min` and `max`, both inclusive (default 1–100).

### `GET /api/math`

A calculator. `expr` can be up to 256 characters long. `decimals` sets the decimal places (0–15, default 6).
- **Operators:** `+ - * / % ^` and parentheses. `^` is right-associative, so `2^3^2` = `2^9`.
- **Functions:** `sqrt`, `cbrt`, `abs`, `round(x[, digits])`, `floor`, `ceil`, `sin`, `cos`, `tan`, `asin`, `acos`, `atan`, `ln`, `log(x[, base])`, `exp`, `min`, `max`.
- **Constants:** `pi`, `e` and `tau`.

The expression is parsed, never executed as code. Use `%2B` for `+` in URLs.

```
GET /api/math?expr=(2%2B3)*4   → 20
GET /api/math?expr=sqrt(2)     → 1.414214
GET /api/math?expr=1/0         → 400 The result is not a finite number. Did you divide by zero?
```

### `GET /api/units/convert`

Converts `value` from one unit to another. `decimals` sets the decimal places (default 2). Values below 1 keep three significant digits.

| Kind        | Units                                                                 |
|-------------|-----------------------------------------------------------------------|
| Length      | `mm`, `cm`, `m`, `km`, `in`, `ft`, `yd`, `mi`, `nmi`                  |
| Mass        | `mg`, `g`, `kg`, `t`, `oz`, `lb`, `st`                                |
| Volume      | `ml`, `cl`, `dl`, `l`, `tsp`, `tbsp`, `floz`, `cup`, `pt`, `qt`, `gal` (US) |
| Speed       | `m/s`, `km/h`, `mph`, `kn`                                            |
| Temperature | `c`, `f`, `k`                                                         |
| Data        | `B`, `kB`, `MB`, `GB`, `TB`, `KiB`, `MiB`, `GiB`, `TiB`               |

Full names such as `kilometers`, `pounds` and `celsius` work too.

```
GET /api/units/convert?value=30&from=c&to=f      → 30 °C = 86 °F
GET /api/units/convert?value=10&from=km&to=miles → 10 km = 6.21 mi
```

## External data

These endpoints use free services that need no API key. If a service is down, they respond with `503 <service> is currently unavailable. Please try again later.` and the rest of the API keeps working.

### `GET /api/weather`

Current weather from [Open-Meteo](https://open-meteo.com). Cached for 10 minutes per location.

| Parameter  | Description                              | Default  |
|------------|------------------------------------------|----------|
| `location` | City or place name (max. 100 characters) |          |
| `units`    | `metric` or `imperial`                   | `metric` |

```
GET /api/weather?location=Berlin
→ Berlin, Germany: 3.1 °C (feels like -0.9 °C), light rain, humidity 90%, wind 14.8 km/h
```

### `GET /api/currency/convert`

Converts between currencies using the European Central Bank's daily reference rates, via [Frankfurter](https://frankfurter.dev). Rates are refreshed at most once an hour. If Frankfurter is down, the last known rates are used for up to three days.

| Parameter | Description                      | Default |
|-----------|----------------------------------|---------|
| `amount`  | Amount to convert                | `1`     |
| `from`    | Three-letter currency code       |         |
| `to`      | Three-letter currency code       |         |

```
GET /api/currency/convert?amount=100&from=EUR&to=USD
→ 100 EUR = 108.2 USD
```

## `GET /api/info`

Returns the API's assembly, file and product versions as a small text table.

## Errors

| Status | Meaning                                                                              |
|--------|--------------------------------------------------------------------------------------|
| `400`  | Invalid input. The message says what's wrong.                                        |
| `404`  | The Twitch user or weather location doesn't exist.                                   |
| `429`  | Too many requests from your IP (see [Rate limiting](#rate-limiting)).                |
| `503`  | Twitch or an external service is unavailable.                                        |
| `500`  | Something went wrong on the server. Details are only logged, never sent to clients.  |

## Configuration

The API reads configuration from environment variables. On startup it also loads a `.env` file from the working directory if one exists (see [`example.env`](WissididomApi/example.env)).

| Variable               | Used by                  | Description                                                                 |
|------------------------|--------------------------|-----------------------------------------------------------------------------|
| `TWITCH_CLIENT_ID`     | Twitch endpoints         | Client id of your [Twitch application](https://dev.twitch.tv/console/apps)  |
| `TWITCH_CLIENT_SECRET` | Twitch endpoints         | Client secret of that application                                           |
| `NEW_DOMAIN`           | `/legacy/chat/settings`  | Host name the legacy endpoint redirects to, e.g. `api.example.com`          |

### Rate limiting

Each client IP may make `PermitLimit` requests per `WindowSeconds` (default: 60 per 60 seconds). Set `PermitLimit` to `0` to turn it off. Configure it in `appsettings.json` or with the environment variables `RateLimiting__PermitLimit` and `RateLimiting__WindowSeconds`.

Bot services such as Nightbot or StreamElements send the requests of many channels from a few IPs. If you host the API for many channels, you may need to raise the limit.

### Reverse proxies

Behind a reverse proxy, the API takes the client IP from the `X-Forwarded-For` header, so each client gets its own rate limit. To keep clients from spoofing their IP, the header is only trusted from these sources:

- loopback addresses, i.e. a proxy on the same machine;
- the IP addresses listed in `ForwardedHeaders:KnownProxies`;
- the CIDR ranges listed in `ForwardedHeaders:KnownNetworks`.

Requests from any other proxy count as coming from the proxy itself, so all clients share one rate limit.

For example, if a reverse proxy or tunnel such as [Pangolin](https://github.com/fosrl/pangolin)'s Newt runs in a Docker container on the network `172.18.0.0/16`:

```json
"ForwardedHeaders": {
  "KnownNetworks": [ "172.18.0.0/16" ]
}
```

or as environment variables: `ForwardedHeaders__KnownNetworks__0=172.18.0.0/16` (and `ForwardedHeaders__KnownProxies__0=172.18.0.5` for a single IP). An invalid entry stops the API at startup with an error message.

## Development

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```sh
# run the API (http://localhost:5072)
dotnet run --project WissididomApi

# run the tests
dotnet test
```

[`WissididomApi.http`](WissididomApi/WissididomApi.http) has sample requests for every endpoint. You can send them from Rider, Visual Studio or VS Code.

The tests in `WissididomApi.Tests` host the API in memory. Twitch, Open-Meteo and Frankfurter are replaced by fake HTTP handlers and the clock is fixed, so the tests need no credentials or network access.

## Building releases

`build-linux.sh`, `build-windows.sh` and `build-macos.sh` publish self-contained builds for each supported platform. CI runs them on every push and publishes the results as the `nightly-build` release.

## License

[MIT](LICENSE)

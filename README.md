# WissididomApi

A small ASP.NET Core API (.NET 10) with helper endpoints for streamers' chat bots. Every endpoint returns **plain text**, so a bot can post the response straight into chat, for example with Nightbot's `$(urlfetch https://…/api/twitch/uptime?channel=$(channel))`.

None of the endpoints need a login or API key from the caller.

- [Twitch](#twitch): [uptime](#get-apitwitchuptime), [viewers](#get-apitwitchviewers), [last seen](#get-apitwitchlastseen), [top streams](#get-apitwitchtop), [account age](#get-apitwitchaccountage), [game](#get-apitwitchgame-and-get-apitwitchtitle), [title](#get-apitwitchgame-and-get-apitwitchtitle), [shoutout](#get-apitwitchshoutout), [schedule](#get-apitwitchschedule), [clip](#get-apitwitchclip), [emotes](#get-apitwitchemotes), [team](#get-apitwitchteam), [chat settings](#get-apichatsettings)
- [Date and time](#date-and-time): [now](#get-apidatetimenow), [countdown](#get-apidatetimeuntil), [convert](#get-apidatetimeconvert), [weekday](#get-apidatetimeweekday)
- [Fun and utilities](#fun-and-utilities): [dice](#get-apirandomdice), [coin](#get-apirandomcoin), [8-ball](#get-apirandom8ball), [pick](#get-apirandompick), [number](#get-apirandomnumber), [love](#get-apirandomlove), [math](#get-apimath), [units](#get-apiunitsconvert)
- [External data](#external-data): [weather](#get-apiweather), [sunrise and sunset](#get-apisun), [currency](#get-apicurrencyconvert), [speedrun WR](#get-apispeedrunwr), [define](#get-apidefine), [Wikipedia](#get-apiwikipedia), [YouTube](#get-apiyoutubelatest), [joke](#get-apijoke), [holidays](#get-apiholidaysnext)
- [Info](#get-apiinfo), [health and OpenAPI](#health-check-and-openapi)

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

### `GET /api/twitch/viewers`

```
GET /api/twitch/viewers?channel=somechannel
→ SomeChannel is live with 12,345 viewers.
→ SomeChannel is offline.
```

### `GET /api/twitch/lastseen`

When the channel was last live, based on the end of its latest past broadcast. Channels that don't keep VODs report no past broadcasts.

| Parameter   | Description                            | Default |
|-------------|----------------------------------------|---------|
| `channel`   | Twitch login                           |         |
| `precision` | Number of units in the duration (1–7)  | `2`     |

```
GET /api/twitch/lastseen?channel=somechannel
→ SomeChannel was last live 2 days, 3 hours ago: Chill stream
→ SomeChannel is live right now!
→ SomeChannel has no recent past broadcasts.
```

### `GET /api/twitch/top`

The most watched live streams, overall or in one category.

| Parameter  | Description                                                                     | Default |
|------------|---------------------------------------------------------------------------------|---------|
| `game`     | Category name. Exact names work best; otherwise Twitch's category search is used | all     |
| `language` | Stream language as a two-letter code (e.g. `de`), or `other`                    | all     |
| `count`    | Number of streams (1–10)                                                         | `3`     |

```
GET /api/twitch/top?game=Celeste
→ Top Celeste streams: SpeedrunsEspanol (129 viewers), esteb_74 (35 viewers), KitsukeYume (15 viewers)

GET /api/twitch/top
→ Top streams on Twitch: KaiCenat (124,283 viewers, Just Chatting), WorldofTanks (44,655 viewers, World of Tanks), ramzes (35,026 viewers, Dota 2)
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

### `GET /api/twitch/team`

Which members of a Twitch team are live right now, most viewers first.

| Parameter | Description                                                                         |
|-----------|-------------------------------------------------------------------------------------|
| `channel` | A team member's Twitch login; uses their (first) team                               |
| `team`    | Team name, e.g. `speedgang`. Alone, or with `channel` to choose one of their teams |

```
GET /api/twitch/team?channel=relaxbeats
→ Live from Keak Squad: RelaxBeats (Music)
→ Nobody from Keak Squad is live right now.
```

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

| Parameter  | Description                                                              | Default   |
|------------|--------------------------------------------------------------------------|-----------|
| `timeZone` | Time zone                                                                | `UTC`     |
| `location` | A place name instead of a time zone, e.g. `Tokyo` (looked up with [Open-Meteo](https://open-meteo.com)) |           |
| `format`   | Output format                                                            | `F`       |
| `culture`  | Culture used for formatting                                              | invariant |

```
GET /api/datetime/now?timeZone=Asia/Tokyo
→ Sunday, 13 December 2026 08:30:00

GET /api/datetime/now?location=Tokyo
→ Tokyo, Japan: Sunday, 13 December 2026 08:30:00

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

### `GET /api/random/love`

A "compatibility" percentage for two names, `a` and `b`. It is computed from the names, so the same pair always gets the same result, in any order and ignoring case and a leading `@`.

```
GET /api/random/love?a=Alice&b=Bob
→ 💘 Alice and Bob are 41% compatible. There's potential.
```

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

These endpoints use free services that need no API key. If a service is down or returns something unexpected, only its own endpoints respond with `503 <service> is currently unavailable. Please try again later.` The rest of the API keeps working. Long texts are shortened to fit into a Twitch chat message (500 characters).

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

### `GET /api/sun`

Today's sunrise, sunset and daylight duration for a place, in its local time, from [Open-Meteo](https://open-meteo.com). "Today" is the current date at that place.

| Parameter  | Description                                                    | Default |
|------------|----------------------------------------------------------------|---------|
| `location` | City or place name (max. 100 characters)                       |         |
| `format`   | .NET time format, e.g. `h:mm tt` for 12-hour times             | `HH:mm` |

```
GET /api/sun?location=Berlin
→ Berlin, Germany: sunrise 08:07, sunset 15:51 (7 hours, 43 minutes of daylight)

GET /api/sun?location=Longyearbyen
→ Longyearbyen: polar night, the sun doesn't rise today.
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

### `GET /api/speedrun/wr`

The world record of a full-game category on [speedrun.com](https://www.speedrun.com). Cached for 10 minutes.

| Parameter  | Description                                                                      | Default             |
|------------|----------------------------------------------------------------------------------|---------------------|
| `game`     | speedrun.com abbreviation (e.g. `sm64`) or game name (e.g. `Super Mario 64`)    |                     |
| `category` | Category name; `any`, `any%` and `100` all work                                  | the first category  |

The leaderboard is the category's default one, so subcategories (e.g. platform or version filters) are not taken into account.

```
GET /api/speedrun/wr?game=celeste&category=any%25
→ The Celeste - Any% WR is 24:44.083 by secureaccount (2026-10-18) https://www.speedrun.com/celeste/runs/z54n5v5m
```

If the category doesn't exist, the response is a `404` listing the game's categories.

### `GET /api/define`

The first English definition of `word`, from the [Free Dictionary API](https://dictionaryapi.dev).

```
GET /api/define?word=serendipity
→ serendipity /ˌsɛ.ɹən.ˈdɪ.pɪ.ti/ (noun): A combination of events which have come together by chance to make a surprisingly good or wonderful outcome.
```

### `GET /api/wikipedia`

The summary of the Wikipedia article that best matches `query`, followed by its link.

| Parameter | Description                                  | Default |
|-----------|----------------------------------------------|---------|
| `query`   | What to look up                              |         |
| `lang`    | Wikipedia language code, e.g. `de`           | `en`    |

```
GET /api/wikipedia?query=celeste video game
→ Celeste is a 2018 platform video game developed and published by indie studio Maddy Makes Games. … https://en.wikipedia.org/wiki/Celeste_(video_game)
```

### `GET /api/youtube/latest`

The latest upload of a YouTube channel, or the latest video of a playlist, from YouTube's public RSS feeds. Cached for 10 minutes. Give either `channelId` or `playlistId`.

| Parameter    | Description                                                            | Default  |
|--------------|------------------------------------------------------------------------|----------|
| `channelId`  | The channel id, which starts with `UC` (not the `@handle`)             |          |
| `type`       | With `channelId`: `videos` (no Shorts), `shorts` or `all`             | `videos` |
| `playlistId` | The playlist id, the `list=` part of a playlist link                  |          |
| `order`      | With `playlistId`: `newest` or `first` (see below)                    | `newest` |

To find a channel's id, open the channel on YouTube, click *more* in the description, then *Share channel* → *Copy channel ID*.

```
GET /api/youtube/latest?channelId=UCX6OQ3DkcsbYNE6H8uQQuVA
→ Latest from MrBeast: Drive Around Earth In Lamborghini, Keep It! (1 week ago) https://www.youtube.com/watch?v=6C-xmYnZ_Rc

GET /api/youtube/latest?playlistId=PLFgquLnL59alCl_2TQvOiD5Vgm1hCaGSI
→ Newest in Popular Music Videos: Lil Uzi Vert - Red Moon [Official Music Video] (2 years ago) https://www.youtube.com/watch?v=2NzuR5OLvnQ
```

YouTube's playlist feeds have two limits:
- They are in the playlist's own order, not sorted by date. `order=newest` returns the most recently *published* video, which isn't necessarily the one added to the playlist last. `order=first` returns the playlist's first video, which suits playlists that get new videos added at the top.
- They contain only the first 15 videos. In a longer playlist that gets new videos added at the end, the newest ones are missing from the feed.

Private or deleted playlists return `404`.

### `GET /api/joke`

A joke from [JokeAPI](https://jokeapi.dev). Always requested in safe mode with every content flag (NSFW, religious, political, racist, sexist, explicit) excluded.

`category`: `any` (default), `misc`, `programming`, `pun`, `spooky` or `christmas`.

```
GET /api/joke?category=programming
→ Why do programmers prefer dark mode? … Because light attracts bugs.
```

### `GET /api/holidays/next`

The next public holiday(s) of a country, from [Nager.Date](https://date.nager.at).

| Parameter | Description                                                                   | Default |
|-----------|-------------------------------------------------------------------------------|---------|
| `country` | Two-letter country code (`DE`) or English name (`Germany`)                   |         |
| `region`  | Only holidays that apply in this region, e.g. `DE-BY` for Bavaria            | all     |
| `count`   | Number of holidays (1–5)                                                      | `1`     |

Without `region`, holidays that only apply in some regions are marked as such.

```
GET /api/holidays/next?country=DE
→ Next public holiday in Germany: Christmas Day (Erster Weihnachtstag) on Fri, 25 Dec 2026 (in 13 days)

GET /api/holidays/next?country=JP
→ Next public holiday in Japan: New Year's Day (元日) on Fri, 1 Jan 2027 (in 20 days)
```

"Today" is based on UTC.

## `GET /api/info`

Returns the API's assembly, file and product versions as a small text table.

## Health check and OpenAPI

- `GET /health` returns `Healthy` while the API is running. It is meant for health checks, e.g. in Pangolin or Docker. It doesn't check Twitch or other services, so their outages don't take the API offline, and it isn't rate limited.
- `GET /openapi/v1.json` is an [OpenAPI](https://www.openapis.org) description of all endpoints, which tools such as Postman or Bruno can import.

## Errors

| Status | Meaning                                                                              |
|--------|--------------------------------------------------------------------------------------|
| `400`  | Invalid input. The message says what's wrong.                                        |
| `404`  | The Twitch user or weather location doesn't exist.                                   |
| `429`  | Too many requests from your IP (see [Rate limiting](#rate-limiting)).                |
| `503`  | Twitch or an external service is unavailable.                                        |
| `500`  | Something went wrong on the server. Details are only logged, never sent to clients.  |

## Configuration

The API reads configuration from environment variables. On startup it also loads a `.env` file from the working directory if one exists. Note that `dotnet run --project WissididomApi` uses the `WissididomApi` folder as working directory (see [`example.env`](WissididomApi/example.env)).

| Variable               | Used by                  | Description                                                                 |
|------------------------|--------------------------|-----------------------------------------------------------------------------|
| `TWITCH_CLIENT_ID`     | Twitch endpoints         | Client id of your [Twitch application](https://dev.twitch.tv/console/apps)  |
| `TWITCH_CLIENT_SECRET` | Twitch endpoints         | Client secret of that application                                           |
| `NEW_DOMAIN`           | `/legacy/chat/settings`  | Host name the legacy endpoint redirects to, e.g. `api.example.com`          |
| `UserAgent`            | external services        | Optional User-Agent for requests to third-party services. Default: `WissididomApi/<version> (+https://github.com/Wissididom/WissididomApi)`. Wikimedia asks clients to include a way to contact them, so if you run a fork, point it to your own repository. |

Each call to `/legacy/chat/settings` is logged with the channel and the bot's User-Agent, so the logs show whether anyone still uses it.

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

### OpenTelemetry

The API can send traces, metrics and logs via [OTLP](https://opentelemetry.io/docs/specs/otlp/) to an OpenTelemetry collector or a backend such as Grafana, Jaeger or SigNoz. It only sends anything if `OTEL_EXPORTER_OTLP_ENDPOINT` is set:

| Variable                      | Description                                                                         |
|-------------------------------|-------------------------------------------------------------------------------------|
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Collector URL, e.g. `http://otel-collector:4317`. Unset: nothing is exported.       |
| `OTEL_EXPORTER_OTLP_PROTOCOL` | `grpc` (default) or `http/protobuf` (then usually port `4318`)                      |
| `OTEL_EXPORTER_OTLP_HEADERS`  | Headers such as an API key of a hosted backend, e.g. `Authorization=Bearer abc`     |
| `OTEL_SERVICE_NAME`           | Service name. Default: `WissididomApi`                                              |

The other [standard `OTEL_*` variables](https://opentelemetry.io/docs/languages/sdk-configuration/) work too.

- **Traces** cover incoming requests (except `/health`) and the API's requests to Twitch and other services. Query strings are recorded as `Redacted`, so channel names or other user input in them aren't exported.
- **Metrics** include request durations and counts, .NET runtime metrics, `wissididomapi.upstream.failures` (failed requests to Twitch or a third-party service, by `service`) and `wissididomapi.legacy.requests` (calls to `/legacy/chat/settings`).
- **Logs** are the same messages the API writes to the console, including the channel names logged by the legacy endpoint.

If the collector is unreachable, the API keeps working; the telemetry is dropped.

## Docker

Every push to `main` publishes an image for `linux/amd64` and `linux/arm64` to `ghcr.io/wissididom/wissididomapi` (tags `latest` and `sha-<commit>`). A version tag `v1.2.3` adds the image tags `1.2.3` and `1.2`. The image runs as a non-root user and listens on port 8080. Pass the configuration as environment variables, for example with Docker Compose:

```yaml
services:
  wissididomapi:
    image: ghcr.io/wissididom/wissididomapi:latest
    restart: unless-stopped
    env_file: .env
    ports:
      - "127.0.0.1:8080:8080"
```

To build the image yourself: `docker build -t wissididomapi .`

## Development

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```sh
# run the API (http://localhost:5072)
dotnet run --project WissididomApi

# run the tests
dotnet test
```

[`WissididomApi.http`](WissididomApi/WissididomApi.http) has sample requests for every endpoint. You can send them from Rider, Visual Studio or VS Code.

The tests in `WissididomApi.Tests` host the API in memory. Twitch and all third-party services are replaced by fake HTTP handlers and the clock is fixed, so the tests need no credentials or network access.

## Building releases

CI builds a self-contained zip for each supported platform, one job per platform:

- On pull requests the zips can be downloaded from the run's page in the Actions tab (kept for 7 days), to try out a change without building it yourself.
- Every push to `main` updates the `nightly-build` prerelease.
- Pushing a version tag creates a release for it, with release notes generated from the merged pull requests. Version tags always start with `v`, like `v1.2.3`; other tags don't create a release. The version also shows in `/api/info`. Tags with a suffix, such as `v1.2.3-beta.1`, become prereleases.

  ```sh
  git tag v1.0.0
  git push origin v1.0.0
  ```

  You can also create the release with a new tag in GitHub's web interface. CI then attaches the zips to it and keeps your title and notes.

The release zips and the Docker images come with a signed [build provenance attestation](https://docs.github.com/en/actions/security-for-github-actions/using-artifact-attestations/using-artifact-attestations-to-establish-provenance-for-builds). It proves that they were built by this repository's workflows, from a specific commit. To check a download or an image:

```sh
gh attestation verify WissididomApi-linux-x64.zip --repo Wissididom/WissididomApi
gh attestation verify oci://ghcr.io/wissididom/wissididomapi:latest --repo Wissididom/WissididomApi
```

To create such a build locally, pass a [runtime identifier](https://learn.microsoft.com/en-us/dotnet/core/rid-catalog) such as `linux-x64`, `linux-musl-x64`, `win-x64` or `osx-arm64`:

```sh
dotnet publish WissididomApi/WissididomApi.csproj -c Release -r linux-x64 --self-contained -o publish
```

## License

[MIT](LICENSE)

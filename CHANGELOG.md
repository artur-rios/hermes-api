# Changelog

All notable changes to the Hermes API are recorded in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.2.1] - 2026-12-17

### Upgrading

- Hermes now refuses to start when a client's `SENDERS` lists an address twice, or repeats its `SENDER`: check each
  client's `HERMES_CLIENTS__<n>__SENDERS__<i>` before deploying.

### Fixed

- `senderName` also refuses invisible formatting characters, such as a bidirectional override, a zero-width space,
  a byte order mark or a line or paragraph separator, with `400` "senderName must not hold control or invisible
  formatting characters or any of \" < > @ \\.".
- A client's `SENDERS` listing an address twice, or repeating `SENDER`'s, stops startup with "SENDERS lists an
  address more than once, or repeats SENDER's.", instead of being accepted.
- `GET /api/senders` answers each sender's display name unquoted and unescaped.

## [1.2.0] - 2026-12-17

### Added

- A client may list other senders besides its default one (`HERMES_CLIENTS__<n>__SENDERS__<i>`), each checked at
  startup like `SENDER`. A request may name one of them as `sender` and give a display name as `senderName`; any other
  address is refused with 400 "This client may not send from this address." (UC-07).
- `GET /api/senders` answers a client, with its key, the addresses it may send from.

## [1.1.1] - 2026-12-13

### Changed

- The `ArturRios.*` packages are on their newest releases: `ArturRios.Util.WebApi` 5.2.0 → 6.0.0,
  `ArturRios.Messaging` 1.5.0 → 1.5.1, `ArturRios.Util` 2.2.0 → 2.2.1 and, test-only, `ArturRios.Util.Test` 5.0.1 →
  6.0.0. `ArturRios.Util.WebApi` 6.0.0 brings `ArturRios.Configuration` 2.0.0, which no longer lets a `.env` file
  override an environment variable the process already has, and `Swashbuckle.AspNetCore` 11.0.1 on `Microsoft.OpenApi`
  3.11.0. Hermes reads its settings from the environment and loads no `.env` file, and serves no OpenAPI document, so
  neither changes how it runs. The HTTP API is unchanged.

### Security

- GHSA-jhxf-6qff-p2jg (a denial of service in `Microsoft.Bcl.Cryptography` up to 10.0.15, which failed NuGet's
  restore audit with `NU1903`): `ArturRios.Util.WebApi` 6.0.2 → 6.0.3, which brings `ArturRios.Jwt` 1.5.1, and,
  test-only, `ArturRios.Util.Test` 6.1.2 → 6.1.3. They require the fixed 10.0.16 themselves, in place of the 10.0.2
  that `Microsoft.IdentityModel.Tokens` asks for, so no pin is needed.

## [1.1.0] - 2026-11-10

### Added

- `GET /internal/health` on the metrics port (9464) reports whether Mailgun is reachable, as `Healthy`, `Degraded`
  (unreachable or answering 5xx, with a reason word) or `NotConfigured`, in a bare JSON report that holds only
  names, statuses and reasons. It needs no credential, is never served on the application port, and sends no email.

## [1.0.0] - 2026-11-09

### Added

- The `heimdall-signals` client is specified and documented: Heimdall's security alert job sends under its own client,
  from `heimdall-signals@` the mail domain, to one fixed address, at 5 messages a minute and 200 a day.
- The project scaffold: the solution, shared build settings, environment configuration, JSON console logs,
  `/healthcheck`, Prometheus metrics on port 9464, the container image and the `test` and `docker` checks.
- Clients are read from the environment at startup. Hermes refuses to start, naming the client and the setting, when a
  client is invalid, when two clients share an identifier or a key, when a sender is off the Mailgun domain, or when
  production has no Mailgun credentials or alert address.
- `POST /api/emails` sends one plain text email for the client the API key belongs to, under that client's sender,
  recipient policy and per-minute and per-day limits. Outside production without Mailgun, it logs instead of sending.
- The owner is emailed once per client per UTC day when a client's message uses up the last of its daily limit. A failed
  alert is logged and does not change the client's answer.

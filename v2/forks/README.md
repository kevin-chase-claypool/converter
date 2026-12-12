# Converter V2 Forks

This directory contains pinned upstream source snapshots used for controlled
Converter V2 migration. A staged fork is reference source until its build,
license, runtime, and safety boundaries are explicitly accepted.

| Fork | Upstream baseline | Status |
|---|---|---|
| [`ioSender`](ioSender/FORK.md) | `terjeio/ioSender` `2.0.48`, commit `288736578c8deed6301b650b1fcec78d98257dd5` | Source staged; .NET 10 migration not started |

These snapshots are not added to `ConverterV2.slnx` automatically. Missing
targeting packs, private binaries, framework-only APIs, and unsafe control
surfaces must be resolved in a scoped migration first.

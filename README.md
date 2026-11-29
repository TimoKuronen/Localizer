# Localizer

Local-first localization authoring and QA utility for .NET applications and games. A local model proposes drafts; deterministic code owns identity, validation, approval, and export. Consumers exchange files — they do not load Localizer assemblies.

[![CI](https://github.com/TimoKuronen/Localizer/actions/workflows/ci.yml/badge.svg)](https://github.com/TimoKuronen/Localizer/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

![Localizer desktop app](docs/images/desktop.png)

## Highlights

- Engine-neutral catalog with stable keys, BCP 47 locales, and Draft/Approved workflow
- Derived Missing and Stale status from fingerprints so approved text survives source changes
- Deterministic validators for `plain` and indexed `composite` placeholders (`{0}`, `{1}`)
- Local Ollama drafting through a provider port; drafts stay unapproved until a human Approves
- Compact per-locale runtime JSON export, a draft preview export, source strings JSON import, and Unity Localization String Table CSV import/export
- Avalonia desktop host for catalog authoring, review, and project-folder handoff
- Keyboard review: F6 and Shift+F6 step through Draft and Stale translations, F7 edits the highlighted one, F8 approves it
- Repeated source strings can be approved together, and those with matching notes, context, and constraints share draft requests
- Removal of catalog entries whose keys a source file no longer lists, confirmed entry by entry
- Source text search that marks matching translations Stale in bulk, with an optional glossary term
- Layered Core / Application / Infrastructure / Desktop solution; dependencies point inward

## Architecture

```text
Localizer.Core
      ^
Localizer.Application
      ^
Localizer.Infrastructure
      ^
Localizer.Desktop
```

Pipeline: `Sources -> Neutral catalog -> Drafting and QA -> Review -> Generated outputs`.

Projects: `Localizer.Core` (domain, lifecycle, validation), `Localizer.Application` (ports and use cases), `Localizer.Infrastructure` (JSON persistence, Ollama drafting, compact locale export, source strings JSON and Unity CSV adapters), `Localizer.Desktop` (Avalonia composition root), plus Core/Application/Infrastructure/Desktop test projects.

Details: [docs/architecture.md](docs/architecture.md)

## Stack

- C# / .NET 10
- Avalonia
- [Ollama](https://ollama.com/) local HTTP API; drafting uses a running local server with a chat-capable model
- System.Text.Json
- NUnit

## Docs

- [Architecture](docs/architecture.md)
- [Catalog and format contract](docs/catalog-and-formats.md)

## License

[MIT](LICENSE)

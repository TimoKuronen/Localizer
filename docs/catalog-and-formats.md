# Catalog and Format Contract

This document defines the catalog and file-format semantics.

## Authoritative catalog

The catalog is a human-readable UTF-8 JSON document. It stores authoring metadata, workflow state, provenance, and translations. It is not optimized for runtime delivery.

Illustrative shape:

```json
{
  "schemaVersion": 1,
  "catalogId": "runner-game",
  "sourceLocale": "en",
  "requiredLocales": ["es", "fi"],
  "defaultSyntaxProfile": "composite",
  "entries": [
    {
      "key": "menu_start_button",
      "category": "ui",
      "sourceText": "Start",
      "developerNotes": "Main menu button. Use a short verb.",
      "context": {
        "surface": "main-menu",
        "intent": "begin a new run"
      },
      "constraints": {
        "maxGraphemes": 12
      },
      "externalIds": {},
      "translations": {
        "fi": {
          "text": "Aloita",
          "state": "approved",
          "basedOnFingerprint": "sha256:example",
          "origin": "human"
        }
      }
    }
  ]
}
```

The document uses LF line endings on every platform. Null is accepted only for optional fields; a null entry, translation, map value, or term is rejected.

The example fingerprint is a placeholder and is not a valid production value.

## Catalog-level fields

### `schemaVersion`

Required positive integer. Version `1` is the supported version; readers reject other values with a clear error.

### `catalogId`

Required stable identifier for the catalog. It is not a file path or display name.

### `sourceLocale`

Required BCP 47 language tag identifying the source language.

### `requiredLocales`

Ordered set of target BCP 47 language tags. A source locale cannot also be a target locale. Duplicate or differently cased equivalents are invalid.

### `defaultSyntaxProfile`

Required profile applied when an entry does not override it.

### `projectContext`

Optional free text describing the product, its audience, and the intended tone. It is sent with every drafting request and is not part of any fingerprint, so editing it never makes translations stale.

### `glossary`

Optional free text with one preferred translation per line. A line that starts with a locale code and a colon applies to that locale only. It is sent with every drafting request and is not part of any fingerprint.

### `entries`

Required collection of uniquely keyed entries. Persistence and export use ordinal key ordering for deterministic output.

## Entry fields

### `key`

Required stable string identifier. Keys are independent of source wording. Keys allow ASCII letters, digits, underscore, hyphen, and period.

Key policy: case-sensitive storage, and a key that differs from an existing key only in case is rejected. This prevents ambiguous use on consumers with different key rules.

### `category`

Optional organizational label. It must not control core behavior unless a documented policy refers to it explicitly.

### `sourceText`

Required source-language text. Empty source text is allowed only when the entry sets `allowEmptyText` to true; otherwise it is a validation error.

### `allowEmptyText`

Optional boolean entry flag defaulting to false. When false, empty `sourceText` and empty translation `text` are validation errors. When true, empty strings are permitted for that entry.

### `developerNotes`

Optional human-authored translation guidance. It contains intent, ambiguity resolution, speaker information, or layout guidance. The name remains neutral and maps to format-specific comment fields only at import or export boundaries.

### `context`

Optional structured string values used for prompting and review. Context is a small, extensible map rather than a fixed hierarchy.

Every context field participates in the source fingerprint.

### `constraints`

Optional deterministic restrictions:

- Maximum grapheme count.
- Maximum UTF-8 byte count.
- Maximum line count.
- Required or forbidden terms.

Every length constraint names its measurement. A UTF-16 code-unit count is never reported as a character count.

### `syntaxProfile`

Optional entry override of the catalog default. Validators use the selected profile to parse source and translation messages.

### `externalIds`

Optional mapping from a namespace to an opaque string value. These identifiers support round-tripping with external tools without introducing their terminology or numeric assumptions into the domain.

An importer or exporter owns the interpretation of its namespace. Core stores the values without interpreting them.

### `translations`

Mapping from normalized target locale to translation object. Absence means Missing. Missing work is never represented by a placeholder translation with empty text.

## Translation fields

### `text`

Localized text. Empty text requires the entry `allowEmptyText` flag to be true.

### `state`

Stored workflow state:

- `draft`: generated or human-edited text awaiting approval.
- `approved`: explicitly approved text.

Missing and Stale are derived statuses and are never persisted as workflow states.

### `basedOnFingerprint`

Required fingerprint of the translation-relevant source inputs used to produce or approve this text.

If it differs from the entry's current calculated fingerprint, the translation is Stale regardless of its stored workflow state.

### `origin`

Required provenance category such as `human`, `model`, or `import`.

Model-generated drafts also record provider name, model name, and generation time in an optional provenance object. Provider-specific response objects must not be persisted directly.

## Effective status

Status is calculated in this order:

1. No translation object: Missing.
2. Fingerprint mismatch: Stale.
3. Stored state is Draft: Draft.
4. Stored state is Approved: Approved.

Validation results are separate from status. An Approved translation can acquire a validation error after policy changes; export policy must still block it.

## Fingerprint contract

Fingerprints use a named algorithm and a canonical input representation:

```text
sha256:<lowercase hexadecimal digest>
```

Canonical input includes:

- fingerprint contract version;
- source locale;
- source text;
- effective syntax profile;
- context and developer notes;
- wording constraints.

Map keys are sorted ordinally. Before hashing, normalize newlines by converting `\r\n` and `\r` to `\n`. Source text and developer notes are written as sections that end with a newline, so a value and the same value with one more trailing newline produce the same canonical input. Context values and terms are written line by line and keep their trailing newlines. Operational metadata and translations are excluded.

A change to canonicalization requires a new fingerprint contract version.

## Locale handling

- Locale values have the shape of BCP 47 tags: a language subtag of 2 to 8 ASCII letters, or the private use marker `x` with at least one subtag, followed by subtags of 1 to 8 ASCII letters or digits. Other values are rejected, so a locale is always usable as a file name. Subtags are not checked against the IANA registry.
- Store one canonical representation: trim whitespace, convert underscores to hyphens, lowercase the language subtag, title-case 4-letter script subtags, uppercase 2-letter region subtags, and lowercase other subtags.
- Compare locale identity using the stored canonical value.
- Locales are not assumed to be two-letter language codes.
- Fallback behavior is outside the translation lifecycle.

## Message syntax profiles

Two profiles exist:

### `plain`

No placeholders. Source and translation text are literal strings subject only to plain-text constraints.

### `composite`

Indexed placeholders in a subset of .NET composite format syntax:

- A placeholder is `{index}` or `{index:format}` with a zero-based index in ASCII digits, such as `{0}` or `{1:N2}`. Other content between braces is an error.
- Literal braces are escaped as `{{` and `}}`.
- Each placeholder index occurs as often in the translation as in the source. Order is free, because word order differs between languages.
- Source text made only of placeholders and whitespace, such as `{0} {1}`, produces the advisory warning `source.placeholder_only`. It does not block approval or export.
- Placeholders are indexed only; named placeholders, ICU MessageFormat selectors, and plural branches are not parsed.

Each profile provides:

- Source and translation parser.
- Literal and placeholder segment model.
- Escaping rules.
- Diagnostic codes and source locations.

Validators compare placeholder structure while permitting translated literals to change. Format text after an index, as in `{0:N2}`, is parsed and is not part of the comparison.

## Production runtime JSON

The production exporter writes one file per locale as a compact key-value object:

```json
{"menu_start_button":"Aloita","score_label":"Pisteet: {0}"}
```

Contract:

- UTF-8 without byte order mark.
- Deterministic ordinal key ordering.
- No authoring metadata, provenance, workflow state, or comments.
- JSON escaping performed by a standards-compliant serializer.
- Only current, Approved, error-free translations.
- Export fails with structured diagnostics when required entries are not releasable.
- Each exported file ends with one trailing newline and is covered by golden tests.

Each file is named `{locale}.json` after its normalized locale.

## Draft preview JSON

A separate, non-production export writes the same compact per-locale files for testing a consumer before every entry is approved. It does not change the catalog.

Contract:

- Same file format as the production runtime JSON: one flat key-value object per required locale, UTF-8 without byte order mark, ordinal key ordering, one trailing newline.
- Includes Approved, Draft, and Stale translation text.
- Leaves out Missing entries and translations with blocking validation errors, so a consumer never receives text that fails its placeholder structure.
- Produces a report per locale with counts of included Approved, Draft, and Stale text and of left-out Missing and Invalid entries, plus every left-out entry with its reason.
- Files carry no marker of their preview status. The output folder has its own folder prompt, and files there with the same names, including a production export, are replaced.

## Source strings JSON

Source-side import for consumers that supply a list of keyed source strings. It reads source text and authoring metadata only, never translations, and is independent of any engine or application.

```json
{
  "schemaVersion": 1,
  "sourceLocale": "en",
  "entries": [
    {
      "key": "dialog.delete.confirm",
      "sourceText": "Delete \"{0}\"?",
      "category": "dialog",
      "developerNotes": "Confirmation prompt. {0} is the item name.",
      "context": { "surface": "confirmation-dialog" },
      "constraints": { "maxLines": 2 },
      "externalIds": { "app": "dlg-017" }
    }
  ]
}
```

Contract:

- UTF-8 without byte order mark. Documents with a byte order mark are rejected.
- `schemaVersion` is required; `1` is the supported version and other values are rejected.
- `sourceLocale` is a required BCP 47 tag, normalized as described under locale handling. Import fails when it differs from the open catalog's `sourceLocale`.
- `entries` is required. Each entry requires `key` and `sourceText`. Keys follow the entry key rules and are unique within the file (ordinal comparison).
- Optional entry fields use the catalog entry shape and names: `category`, `allowEmptyText`, `developerNotes`, `context`, `constraints`, `syntaxProfile` (`plain` or `composite`), and `externalIds`.
- Unknown properties are rejected so misspelled fields never pass silently.
- A source text containing an indexed placeholder, with or without format text, selects the `composite` profile unless `syntaxProfile` states otherwise or the existing entry already carries an override.
- Merge adds keys that are new, and for existing keys updates `sourceText` and every optional field the file supplies. A field the file omits keeps its catalog value, so authoring done in the catalog is not erased. `context` and `constraints` replace the catalog value as a whole; `externalIds` merge per namespace.
- Entries absent from the file are left in place.
- Translations are never read, written, or removed. A changed source input changes the entry fingerprint, which makes existing translations Stale; current Approved text is never overwritten.
- Reports added, updated, and unchanged counts. An entry whose merged source-side fields equal the catalog values counts as unchanged.
- A null entry, map value, or term is rejected.
- Rows are processed in ordinal key order. Invalid input fails the whole import with a structured error code, and a failed import leaves the catalog as it was.

## Source comparison

Listing the entries that a source no longer contains reads source strings JSON, or a Unity String Table CSV when the file extension is `.csv`.

- The bound project folder's import file is the source when a folder is set; a missing file is an error.
- Keys are compared ordinally, so a key that differs only in case counts as absent.
- A file with no keys, or with a source locale other than the catalog's `sourceLocale`, is rejected.
- The comparison reads keys only and does not merge the file into the catalog.

## CSV interchange

CSV is interchange, not authoritative storage. The Unity Localization preset below defines the layout and merge behavior. No CSV import silently overwrites current Approved content.

## Unity Localization String Table CSV

Adapter for `com.unity.localization` String Table CSV export/import. This is a consumer-specific interchange format, not authoritative catalog storage.

Illustrative shape:

```text
Key,Id,English(en),Spanish(es)
ui.example.title,10000000001,Victory!,
ui.example.score,10000000002,Score: {0},
```

Contract:

- UTF-8 without byte order mark. Import accepts records ending in LF or CRLF; export ends every record with LF.
- Fields that contain a comma, quote, or line break are quoted, and a quote inside a quoted field is doubled.
- Every row has as many fields as the header. Rows with another field count, an unclosed quote, or a misplaced quote are rejected with their row number, because their text could be cut or merged. Blank rows are skipped.
- Required columns: `Key`, `Id`, one source locale column, zero or more target locale columns.
- Locale column headers use `{LanguageName}({localeCode})` (for example `English(en)`, `Spanish(es)`), where the code follows the locale rules.
- The source locale column is the header whose locale code matches the open catalog's `sourceLocale` (case-insensitive). Import fails if that column is missing or duplicated. English is not assumed.
- `Id` maps to catalog `externalIds.unity` for round-trip with Unity-generated identifiers.
- Source import reads `Key`, `Id`, and source locale text only. Target locale columns from a source-side export are ignored so empty or stale consumer cells cannot overwrite catalog translations.
- Import fails when a target locale column is not one of the catalog's required locales (case-insensitive).
- Merge adds new keys, updates changed source text and Unity ids, and preserves existing translations (changed source marks translations Stale via fingerprints).
- A new entry takes the part of its key before the first period as its category.
- A source text containing an indexed placeholder, with or without format text, selects the `composite` profile unless the existing entry already carries an override.
- Invalid input fails the whole import with a structured error code, and a failed import leaves the catalog as it was.
- Merge must never silently overwrite current Approved translations.
- Export is permissive: every catalog entry is written; source text and `Id` are always present; target locale cells contain approved translation text only, otherwise an empty cell.
- Deterministic ordinal row ordering by key.
- Import and export file names are host configuration (project folder binding), not domain behavior.

Other engine formats are separate importers and exporters, not extensions of this Unity CSV contract.

## Save safety

Every file the system writes (catalog, settings, exports, draft previews) goes through one replacement sequence:

1. Serialize the complete new document in memory.
2. Write it to a temporary file beside the destination.
3. Replace the destination with the temporary file, or move it into place when no destination exists.
4. Remove the temporary file when the write fails or is cancelled.

The destination is never updated partially in place. The sequence does not flush to disk before the replace and keeps no backup copy.

Every file the system reads as text must be UTF-8 without a byte order mark. A file with a byte order mark or invalid UTF-8 bytes is rejected instead of being decoded with replacement characters. A catalog whose entry holds two translations whose locales normalize to the same tag (`pt-br` and `pt-BR`) is rejected on load.

## Format evolution

- Every authoritative document carries `schemaVersion`.
- Unsupported versions produce clear errors.
- The catalog reader ignores unrecognized properties, and saving writes only the properties of the catalog schema.
- A golden fixture covers reading and writing the supported version.

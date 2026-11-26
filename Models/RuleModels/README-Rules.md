# Rules API

## Shape
`{ id, campaignId, slug, title, category, tags[], content, source?, updatedAt }`

- `content` is markdown. Link another rule with `[Cover](#cover)` (the slug).
- `category` is free text; the UI groups by it.
- `slug` is generated from the title on create, unique per campaign, and never changes.
- `campaignId: null` is a core rule (shared, read-only, superadmin only). A campaign rule with the same slug replaces the core one for that campaign.

## Endpoints
- `GET /api/rules` → every rule visible in the current campaign (`X-Campaign-Id`), sorted by category then title.
- `POST /api/rules` → create from `{ title, category?, tags?, content?, source? }`. Only `title` is required.
- `PUT /api/rules/{id}` → update the same fields.
- `DELETE /api/rules/{id}`

Search and filtering happen in the client (`features/rules/ruleSearch.ts`).

## Migration
`RuleModelMigration` runs at startup and folds the old fields (`summary`, `body[]`, `examples[]`, `references[]`, `relatedRuleSlugs[]`, `source{title,page}`) into `content` and `sourceText`. Old fields stay in the documents untouched.

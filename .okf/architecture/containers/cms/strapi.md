---
type: Container
title: "Strapi CMS"
description: "The content management system for customer-facing content and AI-agent knowledge, read by the API over REST."
resource: cms
tags: [container, c4, cms, strapi, knowledge, ai-agents]
status: stable
generated:
  by: anthropic/claude-opus-5-5
  at: 2026-12-06T00:00:00Z
---

# Strapi CMS

A [Strapi](../../../engineering/technologies/strapi.md) 5 (TypeScript, Node.js) server in `cms/`. It is where
customer-facing content is written and published. Why it exists alongside `.okf/` is in
[ADR 0017](../../../adr/0017-strapi-for-customer-facing-knowledge.md).

| Aspect | Value |
|---|---|
| Source | `cms/` |
| Users | Content editors (admin panel at `/admin`); the [Web.Api Container](../api/web-api.md) (REST at `/api`) |
| Data | Its own `cms` database on the [PostgreSQL Database](../api/postgres.md) server |
| Local run | Started by [AppHost](../api/apphost.md) on http://localhost:1337 |
| CI | `cms-build` job in [CI Pipeline](../../delivery/ci-pipeline.md): `npm ci` and `npm run build` |

## Content types

| Content type | Schema | Read by the API as |
|---|---|---|
| Knowledge Article | [schema.json](../../../../cms/src/api/knowledge-article/content-types/knowledge-article/schema.json) | `GET /api/v1/knowledge-articles`, `GET /api/v1/knowledge-articles/{slug}` |
| Knowledge Category | [schema.json](../../../../cms/src/api/knowledge-category/content-types/knowledge-category/schema.json) | the `category` of an article |

Articles use draft and publish, and only **published** entries are returned to the API. An article's
`summary` is written as a direct answer an agent can quote, and `body` is Markdown.

## Who can read what

* **Locally**, [`cms/src/index.ts`](../../../../cms/src/index.ts) grants the public role `find` and `findOne`
  on the content types above when `CMS_PUBLIC_READ=true`, which AppHost sets. No token is needed.
* **Deployed**, leave `CMS_PUBLIC_READ` unset, create a read-only API token in the admin panel, and give it to
  the API as `Cms:Strapi:ApiToken`.

## Adding a content type

1. Create it in the admin panel while running `npm run develop` (or write the schema under
   `cms/src/api/<name>/`), and grant read access in `PUBLIC_READ_CONTENT_TYPES` in `cms/src/index.ts` if it
   is public.
2. Add a method to [`IContentProvider`](../../../../api/src/Application/Abstractions/Cms/IContentProvider.cs),
   a record mirroring the schema in `api/src/Infrastructure/Cms/Strapi/`, and the mapping in
   [`StrapiContentProvider`](../../../../api/src/Infrastructure/Cms/Strapi/StrapiContentProvider.cs).
3. Add a query slice and endpoint as usual - [Add a Feature](../../../workflows/engineering/add-a-feature.md).

Schema changes in Strapi are applied by Strapi itself on start; there are no EF migrations for this database.

## Configuration

Environment variables (see [`cms/.env.example`](../../../../cms/.env.example)): `DATABASE_URL` (or the
`DATABASE_*` set), `APP_KEYS`, `API_TOKEN_SALT`, `ADMIN_JWT_SECRET`, `TRANSFER_TOKEN_SALT`, `JWT_SECRET`,
`ENCRYPTION_KEY`. AppHost generates the secrets once and keeps them in its user secrets.

---
type: Technology
title: "Strapi"
description: "Headless CMS in cms/ where customer-facing content and AI-agent knowledge are written, read by the API over REST."
resource: https://strapi.io
tags: [technology, cms, strapi, nodejs]
status: stable
generated:
  by: anthropic/claude-opus-5-5
  at: 2026-12-06T00:00:00Z
---

# Strapi

## What it is used for **here**

Strapi 5 (pinned in [`cms/package.json`](../../../cms/package.json)) is the [Strapi CMS](../../architecture/containers/cms/strapi.md)
container: editors publish knowledge articles there, and the API serves them to customer apps and
customer-facing AI agents. Why Strapi and not `.okf/` or the API database:
[ADR 0017](../../adr/0017-strapi-for-customer-facing-knowledge.md).

## How it is wrapped

Nothing in the API references Strapi except
[`StrapiContentProvider`](../../../api/src/Infrastructure/Cms/Strapi/StrapiContentProvider.cs), an
`internal` implementation of [`IContentProvider`](../../../api/src/Application/Abstractions/Cms/IContentProvider.cs).
It calls the Strapi 5 REST API (flat attributes, `filters[...]`, `populate[...]`, `pagination[pageSize]`)
with a typed `HttpClient`, so it gets the standard resilience handler from
[ServiceDefaults](../../architecture/components/service-defaults.md), and caches results in
[HybridCache](hybrid-cache.md) under the `content` tag.
[`NullContentProvider`](../../../api/src/Infrastructure/Cms/NullContentProvider.cs) is the local fallback.

## Configuration

API side, section `Cms` ([`CmsOptions`](../../../api/src/Application/Abstractions/Cms/CmsOptions.cs), validated
by [`CmsOptionsValidator`](../../../api/src/Application/Abstractions/Cms/CmsOptionsValidator.cs)):

| Key | Meaning |
|---|---|
| `Cms:Provider` | `Strapi` to read from Strapi; anything else serves no content |
| `Cms:Strapi:BaseUrl` | Strapi root URL, e.g. `http://localhost:1337` - required when the provider is `Strapi` |
| `Cms:Strapi:ApiToken` | Read-only Strapi API token; optional only when the public role may read |
| `Cms:Strapi:CacheDurationSeconds` | How long content is cached (default 300) |

AppHost sets `Cms__Provider` and `Cms__Strapi__BaseUrl` for the API. Never commit a token.

## Upgrading

`npm run upgrade:dry` then `npm run upgrade` in `cms/` (Strapi's codemod-based upgrade tool). Run the
`cms-build` CI job's commands (`npm ci && npm run build`) before pushing.

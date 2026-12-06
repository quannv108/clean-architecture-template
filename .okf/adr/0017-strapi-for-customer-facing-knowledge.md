---
type: ADR
title: "ADR 0017: Strapi for customer-facing content, .okf for back-office knowledge"
description: "Manage customer-facing content and the knowledge AI agents serve to customers in a Strapi CMS read through the API, keeping .okf for engineering and back-office knowledge only."
tags: [adr, cms, strapi, knowledge, ai-agents, monorepo]
status: stable
generated:
  by: anthropic/claude-opus-5-5
  at: 2026-12-06T00:00:00Z
---

# ADR 0017: Strapi for customer-facing content, .okf for back-office knowledge

**Status:** Accepted - 2026-12-06

## Context

The template already has a knowledge base: [`.okf/`](../index.md) ([ADR 0015](0015-adopt-okf-knowledge-base.md)).
It is written for engineers and coding agents, lives in git, changes through pull requests, and describes
how the system is built. None of that suits a second kind of knowledge a product needs: **content its
customers read**, such as help articles, FAQs and policies, and the same material handed to customer-facing
AI agents (support bots, assistants) as grounding. That content is written by non-engineers, changes daily,
needs a draft/publish workflow, and must never include back-office detail.

Putting it in `.okf/` would force writers through pull requests and mix public and internal knowledge in one
store, where a single wrong link leaks internals to customers. Putting it in the application database would
mean building an editing UI, drafts, media and roles ourselves.

## Decision

* **Two knowledge stores, split by audience.** `.okf/` holds back-office knowledge (engineering, operations,
  decisions) and is never served to customers. The **CMS** holds customer-facing content and is the only
  source customer-facing agents are grounded in. If a fact belongs to both audiences, the customer-facing
  wording lives in the CMS and `.okf/` links to the content type, not the text.
* **The CMS is [Strapi](../engineering/technologies/strapi.md)** (v5, TypeScript), in `cms/` at the
  repository root - a sibling of `api/`, per [ADR 0016](0016-monorepo-backend-in-api.md). It is a server,
  not a client app, so it does not follow the `apps/<audience>-<platform>` rule.
* **Strapi gets its own database (`cms`) on the same PostgreSQL server.** The CMS owns that schema; the API
  never reads it directly.
* **Clients and agents read content through the API**, not Strapi. The API reads Strapi's REST API behind
  [`IContentProvider`](../../api/src/Application/Abstractions/Cms/IContentProvider.cs), caches it in
  [HybridCache](../engineering/technologies/hybrid-cache.md), and exposes it under `/api/v1/knowledge-articles`.
  One public surface means one place for auth, rate limiting, versioning and caching, and Strapi can stay on
  a private network.
* **Strapi is optional**, like every dependency except PostgreSQL. With `Cms:Provider` unset the API uses
  [`NullContentProvider`](../../api/src/Infrastructure/Cms/NullContentProvider.cs) and returns no content.

## Consequences

**Good.** Writers get an editor, drafts, media and roles for free. Only published entries reach the API,
so a draft can never reach a customer or an agent. Back-office knowledge and customer-facing knowledge
cannot leak into each other by accident because they are in different systems. The API's content contract
does not change if the CMS is swapped.

**Costly.** A second runtime (Node.js) in the repository and in CI, with its own upgrade cadence and
security advisories. Content types are defined twice: as Strapi schemas in `cms/src/api/` and as the
records the API maps them to in [`Infrastructure/Cms/Strapi/`](../../api/src/Infrastructure/Cms/Strapi/StrapiContentProvider.cs);
changing a field means changing both. Content is cached, so an edit can take up to
`Cms:Strapi:CacheDurationSeconds` to show.

**Alternatives rejected.**

* **Content in `.okf/` (Markdown in git).** Forces non-engineers through pull requests, has no draft
  workflow, and mixes internal and public knowledge in one store.
* **Content in the API's own database with custom endpoints.** Means building and maintaining an editor,
  drafts, media handling and roles - the parts a CMS exists to provide.
* **Clients and agents call Strapi directly.** Two public APIs with different auth and error formats, and
  every client couples to Strapi's query language.
* **A hosted SaaS CMS.** Possible later behind the same `IContentProvider`; rejected as the default because
  the template must run locally with no accounts.

## When to revisit

When customer-facing agents need retrieval beyond keyword search (embeddings, a vector index), decide
whether the API indexes CMS content itself or the CMS feeds a dedicated retrieval service. Revisit the CMS
choice if Strapi's licence or self-hosting story changes.

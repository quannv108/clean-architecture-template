# cms — Strapi CMS

Customer-facing content and the knowledge customer-facing AI agents are grounded in. Back-office and
engineering knowledge lives in [`.okf/`](../.okf/index.md), never here — see
[ADR 0017](../.okf/adr/0017-strapi-for-customer-facing-knowledge.md).

Customer apps and agents read this content through the API (`/api/v1/knowledge-articles`), not from Strapi
directly. Everything else (content types, access, configuration, adding a type) is in
[Strapi CMS](../.okf/architecture/containers/cms/strapi.md).

## Run

Normally via Aspire, which starts Postgres, this CMS and the API together:

```bash
dotnet run --project api/src/AppHost
```

On its own (needs a Postgres `cms` database):

```bash
cp .env.example .env    # then replace the secrets
npm install
npm run develop         # admin panel at http://localhost:1337/admin
```

`npm run build` is what CI runs.

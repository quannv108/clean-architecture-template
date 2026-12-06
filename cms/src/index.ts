import type { Core } from '@strapi/strapi';

// Content types whose published entries are readable without a token. Everything here is
// customer-facing by definition: anything back-office belongs in .okf/, not in this CMS.
const PUBLIC_READ_CONTENT_TYPES = [
  'api::knowledge-article.knowledge-article',
  'api::knowledge-category.knowledge-category',
];

const PUBLIC_READ_ACTIONS = ['find', 'findOne'];

/**
 * Grants the users-permissions "public" role read access to the customer-facing content types,
 * so the API and AI agents can read published content locally without minting an API token.
 * Opt-in via CMS_PUBLIC_READ=true (the Aspire AppHost sets it). Idempotent.
 */
async function grantPublicRead(strapi: Core.Strapi): Promise<void> {
  const publicRole = await strapi.db
    .query('plugin::users-permissions.role')
    .findOne({ where: { type: 'public' } });

  if (!publicRole) {
    strapi.log.warn('CMS_PUBLIC_READ is set but the public role does not exist yet.');
    return;
  }

  for (const contentType of PUBLIC_READ_CONTENT_TYPES) {
    for (const action of PUBLIC_READ_ACTIONS) {
      const permissionAction = `${contentType}.${action}`;
      const existing = await strapi.db
        .query('plugin::users-permissions.permission')
        .findOne({ where: { action: permissionAction, role: publicRole.id } });

      if (!existing) {
        await strapi.db
          .query('plugin::users-permissions.permission')
          .create({ data: { action: permissionAction, role: publicRole.id } });
        strapi.log.info(`Granted public read: ${permissionAction}`);
      }
    }
  }
}

export default {
  register(/* { strapi }: { strapi: Core.Strapi } */) {},

  async bootstrap({ strapi }: { strapi: Core.Strapi }) {
    if (process.env.CMS_PUBLIC_READ === 'true') {
      await grantPublicRead(strapi);
    }
  },
};

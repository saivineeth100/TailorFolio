// Use the same workspace and API paths as Nginx on the public dev origin.
module.exports = {
  '^/admin(/|$)': { target: process.env.TAILORFOLIO_EDITOR, ws: true },
  '/viewer/*/file': { target: process.env.TAILORFOLIO_API },
  '/viewer/*/download': { target: process.env.TAILORFOLIO_API },
  '/l/**': { target: process.env.TAILORFOLIO_API },
  '/v1/**': { target: process.env.TAILORFOLIO_API },
};

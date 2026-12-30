// Use the same workspace and API paths as Nginx on the public dev origin.
module.exports = {
  '/viewer/*/file': { target: process.env.TAILORFOLIO_API },
  '/viewer/*/download': { target: process.env.TAILORFOLIO_API },
  '/l/**': { target: process.env.TAILORFOLIO_API },
  '/v1/**': { target: process.env.TAILORFOLIO_API },
};

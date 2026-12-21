// Use the same workspace and API paths as Nginx on the public dev origin.
module.exports = {
  '^/admin(/|$)': { target: process.env.TAILORFOLIO_EDITOR, ws: true },
  '/v1/**': { target: process.env.TAILORFOLIO_API },
};

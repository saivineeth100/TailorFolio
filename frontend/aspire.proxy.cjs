// Only the owner editor needs the same-origin API routes during local development.
module.exports = {
  '/v1/**': { target: process.env.TAILORFOLIO_API },
};

# Contributing

Thanks for wanting to help with Junn Project Hub. Small bug fixes, usability improvements, documentation updates, and ideas for future project pages are welcome.

## Before opening an issue

- Search existing issues first.
- For bugs, include the steps to reproduce, what you expected, and what happened. Do not include passwords, session cookies, or private account data.
- For feature ideas, describe the user problem and keep the first version focused.

## Pull requests

1. Fork the repository and create a branch for your change.
2. Keep the change focused and preserve the calculator's documented assumptions.
3. Add or update tests for behavior changes.
4. Run `npm run check`, `npm test`, `npm run build`, and `npm run test:browser`.
5. Explain the behavior change and any Cloudflare migration or configuration impact in the pull request.

Database changes should update the Drizzle schema and include a generated D1 migration in `drizzle/`. Never commit `.env`, secrets, account data, or local database state. Do not add a Cloudflare resource ID that belongs to a personal account.

## Project conventions

- Keep each project page and its logic in a focused route or `src/lib` module; avoid a plugin system until it is needed.
- Validate submitted data on the server and scope private database reads, updates, and deletes to the signed-in user.
- Keep calculator assumptions visible and editable.
- Prefer accessible native form controls and responsive layouts.

By submitting a contribution, you agree that it may be distributed under this repository's MIT License.

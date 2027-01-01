# GitHub Actions deployment

The `Validate and deploy` workflow automates production releases:

- Pull requests targeting `main` install dependencies, run `svelte-check` and unit tests, build the production app, and open the built page in Chrome with a faked Haneoka event. They do not deploy.
- A push to `main` (or a manual run on `main`) runs the same checks. If `CLOUDFLARE_ACCOUNT_ID` and `CLOUDFLARE_D1_DATABASE_ID` are configured, it also applies unapplied D1 migrations and deploys the Worker. Without either variable, validation still succeeds and the deploy job is skipped.
- The validation build uses clearly marked, build-only auth placeholders. The deploy job receives the production origin and auth secret from GitHub Actions, then uploads them with `cf deploy --secrets-file`; the temporary file is removed when the step ends.
- CI does not generate migrations. If the schema changes, run `npm run db:generate` locally and commit the generated SQL and Drizzle journal update.

## One-time setup

### D1 migration history

The migration filenames and Drizzle journal were renamed before the public repository's initial commit. The `cloudflare.config.ts` binding now points to a fresh D1 database, and migrations `0000` through `0006` have been applied there. The previous database is left untouched; its accounts and saved plans were not copied. Keep the GitHub `CLOUDFLARE_D1_DATABASE_ID` variable synchronized with the ID in `cloudflare.config.ts`. Never point this renamed migration set at a database that already ran the previous filenames, because Cloudflare may treat them as new and attempt to recreate tables or columns.

### Cloudflare

1. Create a Cloudflare API token restricted to the account that owns this Worker. Grant **Workers: Edit** and **D1: Edit** permissions so CI can deploy the Worker and apply migrations. Do not put the token in the repository.
2. Find the Cloudflare account ID in the dashboard.
3. Use the D1 database ID from `cloudflare.config.ts`.
4. Set the production values in GitHub Actions as described below. `ORIGIN` must exactly match the production HTTPS URL. The current URL is `https://junn-project-hub.lordjunn.workers.dev`; if the account's Workers subdomain changes, update it too. `BETTER_AUTH_SECRET` must be a high-entropy secret of at least 32 characters. The deploy job uploads both values to the Worker using a temporary, ignored secrets file.

### GitHub

In the repository, open **Settings → Secrets and variables → Actions** and add:

- Repository secret `CLOUDFLARE_API_TOKEN`: the token created above.
- Repository secret `BETTER_AUTH_SECRET`: a high-entropy production secret (generate one with `node -e "console.log(require('node:crypto').randomBytes(32).toString('base64url'))"`).
- Repository variable `ORIGIN`: `https://junn-project-hub.lordjunn.workers.dev` (update if your production URL differs).
- Repository variable `CLOUDFLARE_ACCOUNT_ID`: the account ID.
- Repository variable `CLOUDFLARE_D1_DATABASE_ID`: the D1 database UUID used by the migration command.

Once these values are configured, push to `main` to validate, apply pending migrations, and deploy. Before they are configured, the workflow can still be tested on a pull request or push; validation runs, and deployment is skipped. Pull requests never deploy. The workflow token is available only to the deploy job and is never exposed to forked pull requests.

## Safety notes

- CI applies D1 migrations before deploying the Worker, so schema changes should be additive and compatible with the currently running app until deployment finishes.
- Review destructive or data-transforming migrations carefully before merging; the migration step changes the production database.
- A failed validation prevents both the migration and deployment steps from running.
- If you use a different Cloudflare account or D1 database, update the GitHub variables and the binding in `cloudflare.config.ts` together.

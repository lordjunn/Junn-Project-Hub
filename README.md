# Junn Project Hub

Junn Project Hub (display name: **Junn's Workshop**) is an open-source home for small web projects and experiments. The hub is intended to grow beyond its first project; each project should have its own guide and assumptions.

The hub uses SvelteKit and TypeScript, runs on Cloudflare Workers, stores accounts and saved plans in Cloudflare D1, and uses Better Auth for email/password sign-up and sign-in. R2 and file uploads are intentionally out of scope for now.

## Projects

### BanG Dream! Event Reward Planner

The first project is a calculator for planning Event PT, event badges, challenge points, regular lives, and rewards. It is currently the main project in the hub and is available from the home page and the [deployed site](https://junn-project-hub.lordjunn.workers.dev).

See the [Event Reward Planner guide](./docs/projects/bang-dream-event-reward-planner.md) for its inputs, assumptions, skip behavior, and charts.

### BanG Dream! Our Notes Card Sync

The second project is a Windows app for BanG Dream! Our Notes. It uses USB debugging to go through your cards on an Android phone, reads their stats and your account ranks from the screen, and lets you check them before copying a JSON into Haneoka. It can also record videos, but Haneoka's own importer reads only part of them. It does not read private game files.

See the [Our Notes Card Sync guide](./docs/projects/our-notes-card-sync.md) for its scope and privacy boundary.

## Repository layout

- `src/routes/` contains the hub pages and project experiences.
- `docs/projects/` contains documentation specific to each project.
- `drizzle/` contains the D1 schema migrations.

Keep the hub general-purpose: projects should remain separate routes/modules, without adding a plugin system until one is needed.

## Local development

Use Node.js 24 LTS. The project `.npmrc` keeps npm's cache in the ignored `.npm-cache` directory inside this checkout, so dependency downloads stay on the same drive as the project. `node_modules` is also installed here.

1. Install dependencies:

   ```sh
   npm ci
   ```

2. Copy `.env.example` to `.env`. Set `ORIGIN` to `http://localhost:5173` and generate a local Better Auth secret:

   ```sh
   node -e "console.log(require('node:crypto').randomBytes(32).toString('base64url'))"
   ```

   Put the generated value in `.env` as `BETTER_AUTH_SECRET`. Keep `.env` private; it is ignored by Git.

3. Generate and apply the D1 migration to the local database:

   ```sh
   npm run db:generate
   npx cf d1 migrations apply <DATABASE_ID> --local --dir drizzle
   ```

   Use the database ID from `cloudflare.config.ts`. The `--local` flag applies the migrations to the local simulator.

4. Start the app:

   ```sh
   npm run dev
   ```

Before opening a pull request, run:

```sh
npm run check
npm test
npm run build
npm run test:browser
```

The browser test opens the output of `npm run build` in your installed Google Chrome with a faked Haneoka event, so build first. It needs no `.env` values or database of its own.

## Deploy to Cloudflare

The app is configured for Cloudflare Workers and D1. For automatic deploys from GitHub Actions, see the [deployment guide](./docs/deployment.md). Pull requests run checks; pushes to `main` apply pending D1 migrations and deploy the Worker.

For a manual deployment, you need a Cloudflare account and the Cloudflare CLI (`cf`), already included in the project dependencies.

1. Log in:

   ```sh
   npx cf auth login
   ```

2. For a new Cloudflare setup, create a D1 database and copy the UUID returned by the command. This project already has a database configured:

   ```sh
   npx cf d1 create --name junn-project-hub
   ```

3. If you created a new database, replace the D1 ID in `cloudflare.config.ts`. Generate migrations only when the schema changes, then apply any unapplied migrations remotely:

   ```sh
   npm run db:generate
   npx cf d1 migrations apply <DATABASE_ID> --dir drizzle
   ```

4. For the first deployment, create `.cloudflare/deploy-secrets.env` with the production origin and a new Better Auth secret:

   ```sh
   ORIGIN=https://<WORKER>.<ACCOUNT_SUBDOMAIN>.workers.dev
   BETTER_AUTH_SECRET=<generate-a-new-secret-with-at-least-32-characters>
   ```

   Generate a secret with:

   ```sh
   node -e "console.log(require('node:crypto').randomBytes(32).toString('base64url'))"
   ```

   Keep this file private; `.cloudflare/` is ignored by Git. Run the deployment with the secrets file:

   ```sh
   npm run deploy -- --secrets-file=.cloudflare/deploy-secrets.env
   ```

   The deploy script runs the type check and unit tests first, then builds and uploads the Worker. For later deployments, `npm run deploy` reuses the configured Worker secrets. If you need to change a secret, use the Cloudflare dashboard's **Settings → Variables and Secrets** or `npx cf workers secrets update`.

For a preview, use a separate preview Worker and D1 database (or configure a Cloudflare Workers Builds preview branch). Do not point preview deployments at production user data. Set preview-specific `ORIGIN` and `BETTER_AUTH_SECRET` values before testing account flows.

## Contributing

Issues and pull requests are welcome. See [CONTRIBUTING.md](./CONTRIBUTING.md) for the lightweight contribution guide. The project is licensed under the [MIT License](./LICENSE).

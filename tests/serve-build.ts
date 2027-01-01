// Serves the output of `npm run build` in the local Workers runtime, for the browser test only.
// Every outgoing request from the Worker lands in `fakeInternet`, so the test never reaches the
// real Haneoka site and the app needs no test switch.
import { readdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { Miniflare, Response } from 'miniflare';

const port = Number(process.env.PORT);
const buildDirectory = resolve('.cloudflare/output/v1/workers/default');
const bundleDirectory = join(buildDirectory, 'bundle');
const dayMilliseconds = 86400000;

function fakeInternet(request: { url: string }) {
	if (request.url !== 'https://haneoka.org/api/v1/servers/intl/events') {
		return new Response('Not faked', { status: 404 });
	}

	const now = Date.now();
	return Response.json({
		entries: {
			9: {
				id: 9,
				kind: 'game-event',
				startAt: [null, now - 2 * dayMilliseconds],
				endAt: [null, now + 5 * dayMilliseconds]
			}
		}
	});
}

const { manifest, ...config } = JSON.parse(
	readFileSync(join(buildDirectory, 'worker.config.json'), 'utf8')
);
const modules = Object.fromEntries(
	readdirSync(bundleDirectory, { recursive: true, encoding: 'utf8' })
		.filter((file) => file.endsWith('.js'))
		.map((file) => [
			file.replaceAll('\\', '/'),
			{ type: 'esm' as const, contents: readFileSync(join(bundleDirectory, file), 'utf8') }
		])
);

// The D1 binding is a new, empty local database. The test stays signed out and never queries it.
const server = new Miniflare({
	port,
	cf: false,
	telemetry: { enabled: false },
	workers: [
		{
			config: {
				...config,
				env: {
					...config.env,
					ORIGIN: { type: 'text', value: `http://localhost:${port}` },
					BETTER_AUTH_SECRET: {
						type: 'text',
						value: 'browser-test-only-not-a-real-secret-000000000000'
					}
				},
				manifest: { mainModule: manifest.mainModule, modulesRoot: bundleDirectory, modules },
				assets: {
					...config.assets,
					directory: join(buildDirectory, 'assets'),
					hasUserWorker: true
				}
			},
			dev: { outboundService: { type: 'fetcher', handler: fakeInternet } }
		}
	]
});

await server.ready;
console.log(`Serving the built Worker on http://localhost:${port}`);

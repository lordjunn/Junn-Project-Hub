import { defineConfig, bindings } from 'cf/config';

export default defineConfig({
	worker: {
		name: 'junn-project-hub',
		compatibilityDate: '2026-12-29',
		compatibilityFlags: ['nodejs_compat'],
		workersDev: true,
		env: {
			DB: bindings.d1({
				id: '65bb8778-0a5f-4e1f-9ba8-c0b5ef0b265a',
				name: 'junn-project-hub-clean'
			}),
			ORIGIN: bindings.secret(),
			BETTER_AUTH_SECRET: bindings.secret()
		}
	}
});

import { defineConfig, devices } from '@playwright/test';

const port = 4180;

export default defineConfig({
	testDir: 'tests',
	forbidOnly: !!process.env.CI,
	reporter: process.env.CI ? [['github'], ['list']] : 'list',
	use: {
		...devices['Desktop Chrome'],
		// Uses the installed Google Chrome, which GitHub's Ubuntu runners include, so nothing is downloaded.
		channel: 'chrome',
		baseURL: `http://localhost:${port}`,
		trace: 'retain-on-failure'
	},
	webServer: {
		command: 'node tests/serve-build.ts',
		env: { PORT: String(port) },
		url: `http://localhost:${port}`,
		timeout: 30_000
	}
});

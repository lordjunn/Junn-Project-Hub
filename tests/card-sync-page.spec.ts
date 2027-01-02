// Runs Card Sync's own two pages in Chrome. The app behind them is faked here, so no phone, no Windows
// and no .NET is needed. All names and values are invented.
import { readFileSync } from 'node:fs';
import { expect, test } from '@playwright/test';
import type { Page, Route } from '@playwright/test';

const site = 'http://localhost:4999';
const key = 'TESTKEY';
const ids = ['playerId', 'tgwLevel', 'bandItems', 'ranks', 'members', 'snapshots'];
const startedAt = '2027-01-02T14:30:00+08:00';
/** The rules that `LocalServer.cs` sends with every answer. */
const headers = {
	'content-security-policy':
		"default-src 'none'; img-src 'self'; connect-src 'self'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; frame-ancestors 'none'"
};
const picture = Buffer.from(
	'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==',
	'base64'
);

type Part = {
	id: string;
	state: string;
	count: number;
	total: number | null;
	detail: string | null;
	result: string | null;
	toCheck: number;
};

const part = (id: string, change: Partial<Part> = {}): Part => ({
	id,
	state: 'unchosen',
	count: 0,
	total: null,
	detail: null,
	result: null,
	toCheck: 0,
	...change
});

const parts = (changes: Record<string, Partial<Part>> = {}) =>
	ids.map((id) => part(id, changes[id]));

const nothingRead = {
	version: 1,
	device: {
		state: 'ready',
		name: 'Test Phone',
		choices: null as null | { serial: string; name: string }[],
		problem: null as string | null
	},
	running: false,
	stopping: false,
	startedAt: null as string | null,
	endedAt: null as string | null,
	stoppedByUser: false,
	server: null as string | null,
	parts: parts(),
	log: [] as { id: number; at: string; text: string; warn: boolean }[],
	question: null as null | { id: number; text: string; canSkip: boolean },
	ready: [] as { part: string; words: string; names: string; sure: boolean }[],
	recordings: [] as string[],
	picture: 0
};

/** Answers the page like `RunServer.cs`: a question about the state waits until something changes. */
class FakeApp {
	state = structuredClone(nothingRead);
	posts: { path: string; body: Record<string, unknown> }[] = [];
	startProblem: string | null = null;
	closed = false;
	checkData: unknown = null;
	private waiting: (() => void)[] = [];

	constructor(private page: Page) {}

	async open(path = '/') {
		await this.page.route(`${site}/**`, (route) => this.answer(route));
		await this.page.goto(`${site}${path}?key=${key}`);
	}

	change(change: Partial<typeof nothingRead>) {
		this.state = { ...this.state, ...change, version: this.state.version + 1 };
		this.wake();
	}

	close() {
		this.closed = true;
		this.wake();
	}

	sent(path: string) {
		return this.posts.filter((post) => post.path === path).map((post) => post.body);
	}

	private wake() {
		for (const done of this.waiting.splice(0)) done();
	}

	private async answer(route: Route) {
		const request = route.request();
		const url = new URL(request.url());
		// Chrome asks for this one by itself.
		if (url.pathname === '/favicon.ico') return route.fulfill({ status: 404 });
		if (url.searchParams.get('key') !== key) {
			this.posts.push({ path: 'request without the key', body: { url: request.url() } });
			return route.fulfill({ status: 403 });
		}

		if (this.closed) return route.abort('connectionrefused');
		if (request.method() === 'POST') {
			this.posts.push({ path: url.pathname, body: JSON.parse(request.postData() || '{}') });
			if (url.pathname === '/start') return route.fulfill({ json: { problem: this.startProblem } });
			if (url.pathname === '/save')
				return route.fulfill({
					json: { saved: true, path: 'C:\\test\\save.json', json: '{}', problems: [] }
				});
			return route.fulfill({ status: 204 });
		}

		switch (url.pathname) {
			case '/':
				return route.fulfill({
					headers,
					contentType: 'text/html; charset=utf-8',
					body: readFileSync('tools/card-sync/run.html')
				});
			case '/check':
				return route.fulfill({
					headers,
					contentType: 'text/html; charset=utf-8',
					body: readFileSync('tools/card-sync/review.html')
				});
			case '/state':
				if (Number(url.searchParams.get('seen')) === this.state.version)
					await new Promise<void>((done) => this.waiting.push(done));
				return this.closed
					? route.abort('connectionrefused')
					: route.fulfill({ json: this.state });
			case '/screen':
			case '/image':
				return route.fulfill({ contentType: 'image/png', body: picture });
			case '/data':
				return route.fulfill({ json: this.checkData });
			default:
				return route.fulfill({ status: 404 });
		}
	}
}

let app: FakeApp;
let pageErrors: Error[];

test.beforeEach(({ page }) => {
	app = new FakeApp(page);
	pageErrors = [];
	page.on('pageerror', (error) => pageErrors.push(error));
});

test.afterEach(async ({ page }) => {
	await page.unrouteAll({ behavior: 'ignoreErrors' });
	expect(pageErrors).toEqual([]);
	expect(app.sent('request without the key')).toEqual([]);
});

const row = (page: Page, name: string) => page.getByRole('listitem').filter({ hasText: name });
const grip = (page: Page, name: string) => page.getByRole('button', { name: `Move ${name}` });
const numbers = (page: Page) => page.locator('.grip b').allTextContents();

const running = (changes: Record<string, Partial<Part>>) => ({
	running: true,
	startedAt,
	server: 'intl',
	parts: parts(changes)
});

test('says what is wrong with the device and goes on by itself', async ({ page }) => {
	const device = nothingRead.device;
	app.state.device = { ...device, state: 'none', name: '' };
	await app.open();
	await expect(page.getByRole('heading', { name: 'Connect your phone or tablet' })).toBeVisible();

	app.change({ device: { ...device, state: 'notAllowed' } });
	await expect(page.getByRole('heading', { name: 'Allow this PC on your device' })).toBeVisible();

	app.change({ device: { ...device, state: 'problem', problem: 'ADB is busy.' } });
	await expect(page.getByText('ADB is busy.')).toBeVisible();

	const choices = [
		{ serial: 'A1', name: 'Test Phone' },
		{ serial: 'B2', name: 'Test Tablet' }
	];
	app.change({ device: { ...device, state: 'several', choices } });
	await page.getByRole('button', { name: 'Test Tablet · B2' }).click();
	await expect.poll(() => app.sent('/device')).toEqual([{ serial: 'B2' }]);

	app.change({ device: { ...device, name: 'Test Tablet' } });
	await expect(page.getByText('Test Tablet connected')).toBeVisible();
	await expect(page.getByRole('button', { name: 'Read 6 parts' })).toBeVisible();
});

test('sends only the chosen parts and options', async ({ page }) => {
	await app.open();
	await expect(page.getByText('about 20 minutes', { exact: true })).toBeVisible();
	await page.getByLabel('Include all bonds').uncheck();
	await expect(page.getByText('about 13 minutes', { exact: true })).toBeVisible();
	for (const name of ['Player ID', 'T.G.W card level', 'Band items'])
		await page.getByRole('checkbox', { name }).uncheck();
	await row(page, 'Member cards').getByLabel('Only the first').check();
	await page.getByLabel('Number of member cards').fill('7');
	await page.getByLabel('Number of member cards').press('ArrowUp');
	await page.getByRole('button', { name: 'Japan' }).click();
	await page.getByLabel("Open the game's screens for me").uncheck();
	await expect(page.getByLabel('Check Awaken marks')).toBeDisabled();
	await page.getByRole('button', { name: 'Read 3 parts' }).click();

	await expect
		.poll(() => app.sent('/start'))
		.toEqual([
			{
				parts: ['ranks', 'members', 'snapshots'],
				server: 'jp',
				openScreens: false,
				bonds: false,
				pieces: true,
				video: false,
				memberLimit: 8,
				snapshotLimit: null
			}
		]);
});

test('needs at least one part and shows why a run did not start', async ({ page }) => {
	app.startProblem = 'Connect the phone or tablet first.';
	await app.open();
	await page.getByRole('button', { name: 'Read 6 parts' }).click();
	await expect(page.getByText('Connect the phone or tablet first.')).toBeVisible();
	for (const box of await page.locator('.choice > li > .tick input').all()) await box.uncheck();
	await expect(page.getByRole('button', { name: 'Choose a part' })).toBeDisabled();
});

test('dragging shows a copy, moves the part and changes what is read first', async ({ page }) => {
	await app.open();
	await page.getByRole('checkbox', { name: 'T.G.W card level' }).uncheck();
	expect(await numbers(page)).toEqual(['1', '–', '2', '3', '4', '5']);

	const from = (await grip(page, 'Member cards').boundingBox())!;
	const to = (await row(page, 'Player ID').boundingBox())!;
	await page.mouse.move(from.x + 8, from.y + from.height / 2);
	await page.mouse.down();
	await page.mouse.move(from.x + 8, to.y + 10, { steps: 12 });
	await expect(page.locator('#ghost')).toContainText('Member cards');
	await expect(page.locator('#ghost .grip b')).toHaveText('1');
	await expect(page.locator('.landing')).toContainText('Member cards');
	await page.mouse.up();
	await expect(page.locator('#ghost')).toHaveCount(0);
	await expect(page.locator('.landing')).toHaveCount(0);

	// The focus stays on the handle, so the key can be pressed again.
	await grip(page, 'Snapshots').focus();
	for (let press = 0; press < 4; press++) await page.keyboard.press('ArrowUp');
	await expect(grip(page, 'Snapshots')).toBeFocused();
	expect(await numbers(page)).toEqual(['1', '2', '3', '–', '4', '5']);

	await page.getByRole('button', { name: 'Read 5 parts' }).click();
	await expect
		.poll(() => app.sent('/start')[0]?.parts)
		.toEqual(['members', 'snapshots', 'playerId', 'bandItems', 'ranks']);
});

test('shows the progress, and stops or skips the part it names', async ({ page }) => {
	await app.open();
	app.change({
		...running({
			playerId: { state: 'done', result: 'Read' },
			ranks: { state: 'reading', count: 14, total: 75, detail: '14 of 25 characters, 0 of 50 bonds' },
			members: { state: 'waiting' }
		}),
		picture: 1
	});
	await expect(page).toHaveTitle('14/75 Character ranks · Card Sync');
	await expect(row(page, 'Character ranks')).toContainText('14 of 75');
	await expect(row(page, 'Member cards')).toContainText('Next');
	await expect(page.getByAltText("The device's screen")).toBeVisible();
	await expect(page.getByText('Check and save', { exact: true })).toHaveAttribute(
		'aria-disabled',
		'true'
	);

	await page.getByRole('button', { name: 'Skip Character ranks' }).click();
	await expect.poll(() => app.sent('/skip')).toEqual([{ part: 'ranks' }]);

	// Cards have no known total.
	app.change(running({ members: { state: 'reading', count: 3, detail: 'Example Song' } }));
	await expect(row(page, 'Member cards')).toContainText('the total is not known yet');
	await page.getByRole('button', { name: 'Stop reading' }).click();
	await expect.poll(() => app.sent('/stop')).toHaveLength(1);
	app.change({ stopping: true });
	await expect(page.getByRole('button', { name: 'Stopping' })).toBeDisabled();
});

test('the whole page changes colour when it needs the user', async ({ page }) => {
	await app.open();
	app.change(running({ members: { state: 'reading' } }));
	await expect(page.getByRole('button', { name: 'Stop reading' })).toBeVisible();
	const calm = await page.evaluate(() => getComputedStyle(document.body).backgroundColor);

	app.change({ question: { id: 5, text: 'Open the Member List.', canSkip: true } });
	await expect(page.getByRole('alert')).toContainText('Open the Member List.');
	await expect(page).toHaveTitle('(!) Card Sync needs you');
	expect(await page.evaluate(() => getComputedStyle(document.body).backgroundColor)).not.toBe(calm);
	await expect(page.getByRole('button', { name: 'It is open, go on' })).toBeFocused();
	await page.keyboard.press('Enter');
	await expect.poll(() => app.sent('/go-on')).toEqual([{ question: 5 }]);

	app.change({ question: { id: 6, text: 'Go to Home.', canSkip: false } });
	await expect(page.getByRole('alert')).toContainText('Go to Home.');
	await expect(page.getByRole('button', { name: /^Skip/ })).toHaveCount(0);

	app.change({ question: null });
	await expect(page.getByRole('alert')).toHaveCount(0);
});

test('messages show the time since the start, and the clock time when pointed at', async ({
	page
}) => {
	await app.open();
	app.change({
		...running({ playerId: { state: 'reading' } }),
		log: [{ id: 1, at: '2027-01-02T14:31:52+08:00', text: 'Player ID read.', warn: false }]
	});
	const time = page.locator('.log time');
	await expect(time).toHaveText('1:52');
	await time.hover();
	const clock = await page.evaluate(() =>
		new Date('2027-01-02T14:31:52+08:00').toLocaleTimeString([], {
			hour: '2-digit',
			minute: '2-digit',
			second: '2-digit'
		})
	);
	await expect(page.getByRole('tooltip')).toHaveText(clock);
	await page.mouse.move(0, 0);
	await expect(page.getByRole('tooltip')).toBeHidden();
});

test('lists what is ready to upgrade and leads to the correction page', async ({ page }) => {
	await app.open();
	const ready = [
		{ part: 'members', words: '1 can be awakened', names: 'Example Song (Person One)', sure: true },
		// Names come from outside, so they must never be taken for HTML.
		{ part: 'members', words: '1 marked', names: '<img src=x onerror=alert(1)>', sure: false }
	];
	const read = { state: 'done', result: '14 read', toCheck: 2 };
	app.change({ ...running({ members: read, snapshots: { state: 'reading' } }), ready });
	await expect(page.getByText('1 can be awakened:')).toBeVisible();
	await expect(page.getByText('<img src=x onerror=alert(1)>')).toBeVisible();

	app.change({
		running: false,
		endedAt: '2027-01-02T14:37:05+08:00',
		parts: parts({ members: read, snapshots: { state: 'done', result: '9 read' } })
	});
	await expect(page.getByText('Finished in 7:05. 2 cards to check.')).toBeVisible();
	await expect(page.getByText('1 can be awakened:')).toBeVisible();
	await expect(page.getByRole('link', { name: 'Check and save', exact: true })).toHaveAttribute(
		'href',
		`/check?key=${key}`
	);

	// "Read again" only chooses the part. Nothing starts until Read is pressed.
	await row(page, 'Member cards').getByRole('button', { name: 'Read again' }).click();
	await expect(page.getByRole('button', { name: 'Read 1 part' })).toBeVisible();
	await expect(page.getByText('Reading again replaces the 14 read before')).toBeVisible();
	await expect(page.getByRole('button', { name: 'Japan' })).toBeDisabled();
	expect(app.sent('/start')).toEqual([]);
});

test('says when the app was closed and goes on when it is back', async ({ page }) => {
	await app.open();
	await expect(page.getByRole('button', { name: 'Read 6 parts' })).toBeVisible();
	app.close();
	await expect(page.getByText('Card Sync is not running any more.')).toBeVisible();
	await expect(page.locator('main')).toHaveAttribute('inert', '');
	app.closed = false;
	await expect(page.getByRole('button', { name: 'Read 6 parts' })).toBeVisible();
	await expect(page.locator('main')).not.toHaveAttribute('inert', '');
});

test('the correction page saves what was checked for its own run', async ({ page }) => {
	app.checkData = {
		cards: [
			{
				kind: 0, id: 1, title: 'Example Song', name: 'Person One', rarity: 3, levelGroup: 1,
				rankGroup: 1, characterId: 1, characterIds: [1]
			}
		],
		characters: [{ id: 1, name: 'Person One', band: 1 }, { id: 2, name: 'Person Two', band: 1 }],
		bands: [{ id: 1, name: 'Example Band' }],
		bonds: [{ id: 1, first: 1, second: 2 }],
		bandItems: [],
		memberCaps: [{ key: 3, stage: 1, cap: 40 }],
		snapshotCaps: [],
		readings: [
			{
				kind: 0, index: 0, cardId: 1, level: 30, training: 1, rank: 1, liveSkill: 1, gekisoSkill: 1,
				upgrades: [0], otherPieces: null, neededPieces: null, skip: false, checked: false,
				notes: ['The title was not clear.']
			}
		],
		bonuses: {
			playerId: '30000000001', tgwRank: 4, characterRanks: {}, bondRanks: {}, bandItems: {},
			readyBandItems: []
		},
		run: 3
	};
	await app.open('/check');
	await expect(page.getByRole('link', { name: 'Read from device' })).toHaveAttribute(
		'href',
		`/?key=${key}`
	);
	await expect(page.getByRole('button', { name: 'Awaken 1' })).toBeVisible();
	await page.locator('.note button').click();
	await page.getByRole('button', { name: 'Save JSON' }).click();
	await expect(page.getByText('Saved: C:\\test\\save.json')).toBeVisible();
	const [saved] = app.sent('/save');
	expect(saved).toMatchObject({ run: 3, playerId: '30000000001', tgwRank: 4 });
	expect(saved.cards).toMatchObject([{ kind: 0, index: 0, cardId: 1, level: 30, checked: true }]);
});

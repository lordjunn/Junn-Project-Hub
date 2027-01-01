import { expect, test } from '@playwright/test';
import type { Page } from '@playwright/test';

let pageErrors: Error[];

test.beforeEach(async ({ page }) => {
	pageErrors = [];
	page.on('pageerror', (error) => pageErrors.push(error));
	await page.goto('/');

	// The server sends a complete page, so retry a click until the scripts have made it interactive.
	const target = page.getByRole('button', { name: '900,000 Pts' });
	await expect(async () => {
		await target.click();
		await expect(target).toHaveAttribute('aria-pressed', 'true', { timeout: 250 });
	}).toPass({ timeout: 10_000 });
});

test.afterEach(() => {
	expect(pageErrors).toEqual([]);
});

const calculator = (page: Page) => page.getByRole('region', { name: 'Set your numbers' });

const resultCard = (page: Page, name: string) =>
	page.getByRole('heading', { level: 4, name, exact: true }).locator('..');

test('updates the results when numbers and rewards change', async ({ page }) => {
	// Shown only when the faked event list was not understood.
	await expect(page.getByText('Could not check the current event date')).toHaveCount(0);

	// A day count keeps the daily figures independent of the time the test runs.
	await page.getByLabel('Time remaining input').selectOption('Days remaining');
	await page.getByRole('spinbutton', { name: 'Days remaining' }).fill('10');
	await page.getByLabel('Current Event Pts').fill('125000');
	await page.getByLabel('Current Event Badges').fill('10000');
	await page.getByLabel('Flames per Free Live').fill('5');

	// Rank B gives 175 Pts, 210 badges and 25 CP per flame. The default 100% bonus doubles Pts and
	// badges but not CP, and each Free Live uses 5 flames.
	await expect(page.getByText('1,750 Event Pts / Free Live')).toBeVisible();
	await expect(page.getByText('2,100 Event Badges / Free Live')).toBeVisible();
	await expect(page.getByText('125 CP / Free Live')).toBeVisible();

	await page.getByRole('combobox', { name: 'Reward name' }).fill('song');
	await page.getByRole('option', { name: 'Song Ticket' }).click();
	await expect(page.getByRole('listbox', { name: 'Event Shop items' })).toHaveCount(0);

	// The shop sells 10 Song Tickets at 5,000 badges each.
	await expect(page.getByLabel('Event Badges per item')).toHaveValue('5000');
	await expect(page.getByLabel('Quantity')).toHaveValue('10');
	await expect(page.getByText('Selected Event Badge goal: 50,000')).toBeVisible();

	// 50,000 - 10,000 = 40,000 badges: 4,000 a day, and 40,000 / 2,100 rounds up to 20 Free Lives.
	const badges = resultCard(page, 'Event Badges');
	await expect(badges).toContainText(/40,000\s*Event Badges to go/);
	await expect(badges).toContainText(/Event Badges per day\s*4,000/);
	await expect(badges).toContainText(/Free Live count \(excluding Challenge Live\)\s*20/);

	// 900,000 - 125,000 = 775,000 Pts: 77,500 a day, and 775,000 / 1,750 rounds up to 443 Free Lives.
	const points = resultCard(page, 'Event Pts');
	await expect(points).toContainText(/775,000\s*Event Pts to go/);
	await expect(points).toContainText(/Event Pts per day\s*77,500/);
	await expect(points).toContainText(/Free Live count \(excluding Challenge Live\)\s*443/);
});

test('switches the charts between separate and together', async ({ page }) => {
	const separate = page.getByRole('button', { name: 'Separate', exact: true });
	const together = page.getByRole('button', { name: 'Together', exact: true });
	const pointsChart = page.getByRole('region', { name: 'Event Pts and challenge points over time' });
	const badgesChart = page.getByRole('region', {
		name: 'Event Badges and challenge points over time'
	});
	const combinedChart = page.getByRole('region', { name: 'comparison over time' });

	await expect(separate).toHaveAttribute('aria-pressed', 'true');
	await expect(pointsChart).toBeVisible();
	await expect(badgesChart).toBeVisible();

	await together.click();
	await expect(together).toHaveAttribute('aria-pressed', 'true');
	await expect(combinedChart).toBeVisible();
	await expect(pointsChart).toHaveCount(0);
	await expect(badgesChart).toHaveCount(0);

	await separate.click();
	await expect(separate).toHaveAttribute('aria-pressed', 'true');
	await expect(pointsChart).toBeVisible();
	await expect(badgesChart).toBeVisible();
	await expect(combinedChart).toHaveCount(0);
});

test('keeps its styling and layout', async ({ page }) => {
	await expect(page.locator('body')).toHaveCSS('background-color', 'rgb(245, 244, 241)');
	await expect(calculator(page)).toHaveCSS('background-color', 'rgb(255, 255, 255)');
	await expect(calculator(page)).toHaveCSS('padding', '30px');
	await expect(page.getByLabel('Current Event Pts')).toHaveCSS('border-radius', '10px');

	const badges = resultCard(page, 'Event Badges');
	await expect(badges).toHaveCSS('background-color', 'rgb(255, 255, 255)');
	await expect(badges).toHaveCSS('padding', '18px');

	// Fields and result cards sit in two columns on a desktop screen.
	for (const [left, right] of [
		[page.getByLabel('Current Event Pts'), page.getByLabel('Target Event Pts')],
		[badges, resultCard(page, 'Event Pts')]
	]) {
		const leftBox = (await left.boundingBox())!;
		const rightBox = (await right.boundingBox())!;
		expect(rightBox.y).toBeCloseTo(leftBox.y, 0);
		expect(rightBox.x).toBeGreaterThan(leftBox.x + leftBox.width);
	}

	// The shop list opens over the page instead of pushing it down.
	await page.getByRole('combobox', { name: 'Reward name' }).fill('');
	const shop = page.getByRole('listbox', { name: 'Event Shop items' });
	await expect(shop).toHaveCSS('position', 'absolute');
	await expect(shop).toHaveCSS('background-color', 'rgb(255, 255, 255)');
});

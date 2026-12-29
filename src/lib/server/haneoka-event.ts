const FIRST_EVENT_ID = 9;
const MAX_EVENT_PAGES_TO_CHECK = 100;
const EVENT_URL = 'https://haneoka.org/intl/en/events';

export interface HaneokaEventDeadline {
	eventId: number;
	endAt: number;
	isCurrent: boolean;
}

function parseEndTime(description: string, now: number): number | null {
	const match = description.match(
		/End time:\s*([A-Za-z]{3})\s+(\d{1,2})(?:,\s*(\d{4}))?\s+(\d{1,2}):(\d{2})\s*(AM|PM)/i
	);
	if (!match) return null;

	const months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
	const month = months.findIndex((value) => value.toLowerCase() === match[1].toLowerCase());
	const day = Number(match[2]);
	const explicitYear = match[3] ? Number(match[3]) : null;
	let hour = Number(match[4]) % 12;
	if (match[6].toUpperCase() === 'PM') hour += 12;
	const minute = Number(match[5]);
	const currentYear = new Date(now).getUTCFullYear();
	const years = explicitYear === null ? [currentYear - 1, currentYear, currentYear + 1] : [explicitYear];
	const candidates = years.map((year) => Date.UTC(year, month, day, hour, minute));
	const endAt = candidates.reduce((closest, candidate) =>
		Math.abs(candidate - now) < Math.abs(closest - now) ? candidate : closest
	);
	const parsed = new Date(endAt);

	return (
		month >= 0 &&
		day >= 1 &&
		parsed.getUTCMonth() === month &&
		parsed.getUTCDate() === day &&
		parsed.getUTCHours() === hour &&
		parsed.getUTCMinutes() === minute
	)
		? endAt
		: null;
}

function getDescription(html: string): string | null {
	const tags = html.match(/<meta\b[^>]*>/gi) ?? [];
	const tag = tags.find((value) => /\bname=["']description["']/i.test(value));
	return tag?.match(/\bcontent="([^"]*)"/i)?.[1] ?? null;
}

function parseEventEndAt(html: string, now: number): number | null {
	const description = getDescription(html);
	return description ? parseEndTime(description, now) : null;
}

export async function findCurrentHaneokaEvent(
	fetcher: typeof fetch,
	now = Date.now()
): Promise<HaneokaEventDeadline | null> {
	let latestEvent: HaneokaEventDeadline | null = null;

	for (let eventId = FIRST_EVENT_ID; eventId < FIRST_EVENT_ID + MAX_EVENT_PAGES_TO_CHECK; eventId += 1) {
		const response = await fetcher(`${EVENT_URL}/${eventId}/`, {
			headers: { accept: 'text/html' },
			signal: AbortSignal.timeout(5000)
		});

		if (response.status === 404) return latestEvent;
		if (!response.ok) {
			throw new Error(`Haneoka event ${eventId} returned HTTP ${response.status}.`);
		}

		const endAt = parseEventEndAt(await response.text(), now);
		if (endAt === null) {
			throw new Error(`Could not read the end time for Haneoka event ${eventId}.`);
		}

		latestEvent = { eventId, endAt, isCurrent: endAt > now };
		if (latestEvent.isCurrent) return latestEvent;
	}

	throw new Error(`No missing event page found within ${MAX_EVENT_PAGES_TO_CHECK} Haneoka events.`);
}

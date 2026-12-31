const EVENT_LIST_URL = 'https://haneoka.org/api/v1/servers/intl/events';

export interface HaneokaEventDeadline {
	eventId: number;
	endAt: number;
	isCurrent: boolean;
}

interface ListedEvent {
	id?: unknown;
	kind?: unknown;
	startAt?: unknown;
	endAt?: unknown;
}

interface DatedEvent {
	eventId: number;
	startAt: number;
	endAt: number;
}

// Haneoka lists each date as an array of slots and leaves the unused ones null.
function readTimestamp(slots: unknown): number | null {
	if (!Array.isArray(slots)) return null;
	const values = new Set(slots.filter((slot) => slot !== null));
	const [value] = values;
	return values.size === 1 && Number.isSafeInteger(value) ? value : null;
}

function readEvent(event: ListedEvent): DatedEvent | null {
	const eventId = Number(event.id);
	const startAt = readTimestamp(event.startAt);
	const endAt = readTimestamp(event.endAt);
	return Number.isSafeInteger(eventId) && eventId > 0 && startAt !== null && endAt !== null
		? { eventId, startAt, endAt }
		: null;
}

/**
 * Finds the event to plan for from one request to Haneoka's public event list, which covers the
 * current event and its neighbours. Nothing is remembered between calls, so nothing can go stale.
 */
export async function findCurrentHaneokaEvent(
	fetcher: typeof fetch,
	now = Date.now()
): Promise<HaneokaEventDeadline | null> {
	const response = await fetcher(EVENT_LIST_URL, {
		headers: { accept: 'application/json' },
		signal: AbortSignal.timeout(5000)
	});
	if (!response.ok) {
		throw new Error(`Haneoka event list returned HTTP ${response.status}.`);
	}

	const body = (await response.json()) as { entries?: Record<string, ListedEvent> } | null;
	const listed = Object.values(body?.entries ?? {}).filter((event) => event.kind === 'game-event');
	if (listed.length === 0) throw new Error('Haneoka event list contained no events.');

	const events = listed
		.map(readEvent)
		.filter((event) => event !== null)
		.sort((a, b) => a.endAt - b.endAt);
	const next = events.find((event) => event.endAt > now);

	// Without a running event, one with unreadable dates might be the current one, so do not guess.
	const unreadable = listed.find((event) => readEvent(event) === null);
	if (unreadable && !(next && next.startAt <= now)) {
		throw new Error(`Could not read the dates for Haneoka event ${unreadable.id}.`);
	}

	const event = next ?? events[events.length - 1];
	return { eventId: event.eventId, endAt: event.endAt, isCurrent: event.endAt > now };
}

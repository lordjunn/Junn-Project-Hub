import { describe, expect, it, vi } from 'vitest';
import { findCurrentHaneokaEvent } from './haneoka-event';

const DAY = 86_400_000;
const EVENT_9 = {
	id: 9,
	startAt: Date.UTC(2026, 11, 19, 6),
	endAt: Date.UTC(2026, 11, 28, 5, 59, 59)
};
const EVENT_10 = {
	id: 10,
	startAt: Date.UTC(2026, 11, 29, 6),
	endAt: Date.UTC(2027, 0, 7, 5, 59, 59)
};
const EVENT_11 = {
	id: 11,
	startAt: Date.UTC(2027, 0, 8, 6),
	endAt: Date.UTC(2027, 0, 17, 5, 59, 59)
};

interface ListedEvent {
	id: number;
	startAt: number | null;
	endAt: number | null;
	kind?: string;
}

// Haneoka repeats every date in five slots and fills only the first one for the Global server.
function eventList(...events: ListedEvent[]): Response {
	return Response.json({
		entries: Object.fromEntries(
			events.map(({ id, startAt, endAt, kind = 'game-event' }) => [
				String(id),
				{
					id: String(id),
					kind,
					startAt: [startAt, null, null, null, null],
					endAt: [endAt, null, null, null, null]
				}
			])
		),
		hasGameEvents: events.length > 0
	});
}

function respondWith(response: Response) {
	return vi.fn<typeof fetch>().mockResolvedValue(response);
}

describe('Haneoka event lookup', () => {
	it('finds the current event with one request however many events are listed', async () => {
		const pastEvents = Array.from({ length: 200 }, (_, index) => ({
			id: index + 1,
			startAt: EVENT_10.startAt - (200 - index) * 10 * DAY,
			endAt: EVENT_10.startAt - (200 - index) * 10 * DAY + 9 * DAY
		}));
		const fetcher = respondWith(eventList(...pastEvents, { ...EVENT_10, id: 201 }));

		const result = await findCurrentHaneokaEvent(fetcher, EVENT_10.startAt + DAY);

		expect(result).toEqual({ eventId: 201, endAt: EVENT_10.endAt, isCurrent: true });
		expect(fetcher).toHaveBeenCalledTimes(1);
	});

	it('keeps the running event when the next event is already listed', async () => {
		const fetcher = respondWith(eventList(EVENT_11, EVENT_10, EVENT_9));

		const result = await findCurrentHaneokaEvent(fetcher, EVENT_10.endAt - 1);

		expect(result).toEqual({ eventId: 10, endAt: EVENT_10.endAt, isCurrent: true });
	});

	it('moves on to the next listed event once the running event ends', async () => {
		const fetcher = respondWith(eventList(EVENT_9, EVENT_10, EVENT_11));

		const result = await findCurrentHaneokaEvent(fetcher, EVENT_10.endAt);

		expect(result).toEqual({ eventId: 11, endAt: EVENT_11.endAt, isCurrent: true });
	});

	it('returns the latest ended event as not current when the next event is unpublished', async () => {
		const fetcher = respondWith(eventList(EVENT_10, EVENT_9));

		const result = await findCurrentHaneokaEvent(fetcher, EVENT_10.endAt + DAY);

		expect(result).toEqual({ eventId: 10, endAt: EVENT_10.endAt, isCurrent: false });
		expect(fetcher).toHaveBeenCalledTimes(1);
	});

	it('finds the right event after many events pass between lookups', async () => {
		const lateEvent = {
			id: 40,
			startAt: EVENT_10.startAt + 300 * DAY,
			endAt: EVENT_10.endAt + 300 * DAY
		};
		const beforeGap = respondWith(eventList(EVENT_9, EVENT_10));
		const afterGap = respondWith(eventList(EVENT_9, EVENT_10, EVENT_11, lateEvent));

		await findCurrentHaneokaEvent(beforeGap, EVENT_10.startAt + DAY);
		const result = await findCurrentHaneokaEvent(afterGap, lateEvent.startAt + DAY);

		expect(result).toEqual({ eventId: 40, endAt: lateEvent.endAt, isCurrent: true });
		expect(afterGap).toHaveBeenCalledTimes(1);
	});

	it('ignores listed entries that are not game events', async () => {
		const fetcher = respondWith(
			eventList(EVENT_9, EVENT_10, {
				id: 900,
				kind: 'campaign',
				startAt: EVENT_10.startAt,
				endAt: EVENT_10.startAt + 2 * DAY
			})
		);

		const result = await findCurrentHaneokaEvent(fetcher, EVENT_10.startAt + DAY);

		expect(result).toEqual({ eventId: 10, endAt: EVENT_10.endAt, isCurrent: true });
	});

	it('keeps the running event when a later event has no dates yet', async () => {
		const fetcher = respondWith(eventList(EVENT_10, { id: 11, startAt: null, endAt: null }));

		const result = await findCurrentHaneokaEvent(fetcher, EVENT_10.startAt + DAY);

		expect(result).toEqual({ eventId: 10, endAt: EVENT_10.endAt, isCurrent: true });
	});

	it('refuses to guess when an event without dates could be the running one', async () => {
		const fetcher = respondWith(
			eventList(EVENT_9, { id: 10, startAt: null, endAt: null }, EVENT_11)
		);

		await expect(findCurrentHaneokaEvent(fetcher, EVENT_10.startAt + DAY)).rejects.toThrow(
			'Could not read the dates for Haneoka event 10.'
		);
	});

	it('refuses to guess when the date slots disagree', async () => {
		const fetcher = respondWith(
			Response.json({
				entries: {
					'10': {
						id: '10',
						kind: 'game-event',
						startAt: [EVENT_10.startAt, null, null, null, null],
						endAt: [EVENT_10.endAt, EVENT_10.endAt + DAY, null, null, null]
					}
				}
			})
		);

		await expect(findCurrentHaneokaEvent(fetcher, EVENT_10.startAt + DAY)).rejects.toThrow(
			'Could not read the dates for Haneoka event 10.'
		);
	});

	it.each([404, 503])('reports HTTP %i from the event list without retrying', async (status) => {
		const fetcher = respondWith(new Response(null, { status }));

		await expect(findCurrentHaneokaEvent(fetcher, EVENT_10.startAt)).rejects.toThrow(
			`Haneoka event list returned HTTP ${status}.`
		);
		expect(fetcher).toHaveBeenCalledTimes(1);
	});

	it('reports a request that times out', async () => {
		const fetcher = vi
			.fn<typeof fetch>()
			.mockRejectedValue(new DOMException('The operation timed out.', 'TimeoutError'));

		await expect(findCurrentHaneokaEvent(fetcher, EVENT_10.startAt)).rejects.toThrow(
			'The operation timed out.'
		);
		expect(fetcher).toHaveBeenCalledTimes(1);
	});

	it.each([
		['no entries field', {}],
		['no events', { entries: {}, hasGameEvents: false }],
		['a null body', null]
	])('reports an event list with %s', async (_label, body) => {
		const fetcher = respondWith(Response.json(body));

		await expect(findCurrentHaneokaEvent(fetcher, EVENT_10.startAt)).rejects.toThrow(
			'Haneoka event list contained no events.'
		);
	});
});

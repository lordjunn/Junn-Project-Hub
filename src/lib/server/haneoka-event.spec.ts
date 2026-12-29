import { describe, expect, it, vi } from 'vitest';
import { findCurrentHaneokaEvent } from './haneoka-event';

function eventPage(endTime: string): Response {
	return new Response(`<meta name="description" content="Sample event, End time: ${endTime}, Event item: Badge">`);
}

describe('Haneoka event lookup', () => {
	it('moves past ended event pages and chooses the next event that has not ended', async () => {
		const fetcher = vi
			.fn<typeof fetch>()
			.mockResolvedValueOnce(eventPage('Dec 28 05:59 AM'))
			.mockResolvedValueOnce(eventPage('Jan 7, 2027 05:59 AM'));

		const result = await findCurrentHaneokaEvent(fetcher, Date.UTC(2026, 11, 29, 12));

		expect(result).toEqual({
			eventId: 10,
			endAt: Date.UTC(2027, 0, 7, 5, 59),
			isCurrent: true
		});
		expect(fetcher).toHaveBeenCalledTimes(2);
	});

	it('returns the latest ended event when the next event page is not published yet', async () => {
		const fetcher = vi
			.fn<typeof fetch>()
			.mockResolvedValueOnce(eventPage('Dec 28 05:59 AM'))
			.mockResolvedValueOnce(new Response(null, { status: 404 }));

		const result = await findCurrentHaneokaEvent(fetcher, Date.UTC(2026, 11, 29, 12));

		expect(result).toEqual({
			eventId: 9,
			endAt: Date.UTC(2026, 11, 28, 5, 59),
			isCurrent: false
		});
	});

	it('reports unexpected source failures instead of treating them as missing events', async () => {
		const fetcher = vi.fn<typeof fetch>().mockResolvedValue(new Response(null, { status: 503 }));

		await expect(findCurrentHaneokaEvent(fetcher, Date.UTC(2026, 11, 29))).rejects.toThrow(
			'Haneoka event 9 returned HTTP 503.'
		);
	});
});

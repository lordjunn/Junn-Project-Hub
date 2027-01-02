import { describe, expect, it } from 'vitest';
import { getAdResetDays, getNaturalFlameGainDays, getNextAdResetTimestamp } from './event-schedule';

// Ad resets are fixed to UTC+8; natural gains use local time, so those tests build local dates.
describe('getNextAdResetTimestamp', () => {
	it('uses the same day before 3 a.m. Malaysia Time and the next day from 3 a.m. on', () => {
		const reset = Date.UTC(2027, 0, 3, 19);
		expect(getNextAdResetTimestamp(reset - 1)).toBe(reset);
		expect(getNextAdResetTimestamp(reset)).toBe(Date.UTC(2027, 0, 4, 19));
	});
});

describe('getAdResetDays', () => {
	it('counts resets up to and including the event end', () => {
		const now = Date.UTC(2027, 0, 3, 7);
		expect(getAdResetDays(now, Date.UTC(2027, 0, 4, 19))).toEqual([0.5, 1.5]);
		expect(getAdResetDays(now, Date.UTC(2027, 0, 4, 19) - 1)).toEqual([0.5]);
	});

	it('returns nothing for an ended event or an invalid end', () => {
		expect(getAdResetDays(1000, 1000)).toEqual([]);
		expect(getAdResetDays(1000, NaN)).toEqual([]);
	});
});

describe('getNaturalFlameGainDays', () => {
	const end = new Date(2027, 0, 7, 9).getTime();

	it('counts today from 9 a.m. and leaves out a gain at the event end', () => {
		expect(getNaturalFlameGainDays(new Date(2027, 0, 4, 9).getTime(), end)).toHaveLength(3);
	});

	it('waits for the next 9 a.m. from 9 p.m. on', () => {
		expect(getNaturalFlameGainDays(new Date(2027, 0, 4, 20, 59).getTime(), end)[0]).toBe(0);
		const lateGains = getNaturalFlameGainDays(new Date(2027, 0, 4, 21).getTime(), end);
		expect(lateGains).toHaveLength(2);
		expect(lateGains[0]).toBe(0.5);
	});

	it('returns nothing for an ended event or an invalid end', () => {
		expect(getNaturalFlameGainDays(end, end)).toEqual([]);
		expect(getNaturalFlameGainDays(end, NaN)).toEqual([]);
	});
});

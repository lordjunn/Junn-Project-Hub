import { describe, expect, it } from 'vitest';
import {
	formatChallengeBundleSummary,
	formatDailyRegularPlayTime,
	formatDateTimeInput,
	formatEstimatedPlayTime
} from './format';

describe('planner formatting', () => {
	it('formats a timestamp for a local date and time field', () => {
		expect(formatDateTimeInput(new Date(2027, 0, 4, 9, 5).getTime())).toBe('2027-01-04T09:05');
	});

	it('formats estimated play time in hours and minutes', () => {
		expect(formatEstimatedPlayTime(3, 1)).toBe('20 min');
		expect(formatEstimatedPlayTime(12, 0)).toBe('1 hr');
		expect(formatEstimatedPlayTime(12, 1)).toBe('1 hr 5 min');
	});

	it('rounds daily play up to a whole Free Live and never below zero', () => {
		expect(formatDailyRegularPlayTime(20, 3, 1, 0)).toBe('10 Free Lives · 50 min/day');
		expect(formatDailyRegularPlayTime(5, 3, 0, 8)).toBe('0 Free Lives · 0 min/day');
	});

	it('groups challenge bundles by size', () => {
		expect(formatChallengeBundleSummary([4, 1, 4])).toBe('2× 4-live + 1× 1-live');
	});
});

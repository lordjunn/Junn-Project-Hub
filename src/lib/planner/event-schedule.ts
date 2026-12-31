export const DAY_MILLISECONDS = 86400000;

const gameResetOffsetMilliseconds = 8 * 60 * 60 * 1000;
const gameResetHour = 3;
const naturalFlameGainHour = 9;

/** Ads reset at 3 a.m. Malaysia Time (UTC+8). */
export function getNextAdResetTimestamp(timestamp: number): number {
	const gameDate = new Date(timestamp + gameResetOffsetMilliseconds);
	const resetToday =
		Date.UTC(
			gameDate.getUTCFullYear(),
			gameDate.getUTCMonth(),
			gameDate.getUTCDate(),
			gameResetHour
		) - gameResetOffsetMilliseconds;
	return resetToday > timestamp ? resetToday : resetToday + DAY_MILLISECONDS;
}

function getNextNaturalFlameGainTimestamp(timestamp: number): number {
	const nextGain = new Date(timestamp);
	nextGain.setHours(naturalFlameGainHour, 0, 0, 0);
	if (nextGain.getTime() <= timestamp) nextGain.setDate(nextGain.getDate() + 1);
	return nextGain.getTime();
}

/** Days from `now` until each ad reset, up to and including the event end. */
export function getAdResetDays(now: number, endTimestamp: number): number[] {
	if (!Number.isFinite(endTimestamp) || endTimestamp <= now) return [];
	const resetDays: number[] = [];
	for (
		let resetAt = getNextAdResetTimestamp(now);
		resetAt <= endTimestamp;
		resetAt += DAY_MILLISECONDS
	) {
		resetDays.push((resetAt - now) / DAY_MILLISECONDS);
	}
	return resetDays;
}

/**
 * Days from `now` until each local 9 a.m. flame gain before the event end. Between 9 a.m. and 9 p.m.
 * today's gain still counts, as day zero.
 */
export function getNaturalFlameGainDays(now: number, endTimestamp: number): number[] {
	if (!Number.isFinite(endTimestamp) || endTimestamp <= now) return [];
	const gainDays: number[] = [];
	const todayAtNine = new Date(now);
	todayAtNine.setHours(naturalFlameGainHour, 0, 0, 0);
	const todayAtNinePm = new Date(todayAtNine);
	todayAtNinePm.setHours(21, 0, 0, 0);
	if (now >= todayAtNine.getTime() && now < todayAtNinePm.getTime()) {
		gainDays.push(0);
	}

	const nextGain = new Date(getNextNaturalFlameGainTimestamp(now));
	while (nextGain.getTime() < endTimestamp) {
		gainDays.push((nextGain.getTime() - now) / DAY_MILLISECONDS);
		nextGain.setDate(nextGain.getDate() + 1);
	}
	return gainDays;
}

import { ESTIMATED_LIVE_DURATION_MINUTES, FLAMES_PER_AD } from '#lib/calculator.ts';

export const numberFormat = new Intl.NumberFormat('en-US');
export const oneDecimalFormat = new Intl.NumberFormat('en-US', { maximumFractionDigits: 1 });

/** Formats a timestamp as the local value expected by `<input type="datetime-local">`. */
export function formatDateTimeInput(timestamp: number): string {
	const date = new Date(timestamp);
	return new Date(timestamp - date.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
}

export function formatDateTimeLabel(timestamp: number): string {
	return new Intl.DateTimeFormat(undefined, {
		weekday: 'short',
		month: 'short',
		day: 'numeric',
		hour: 'numeric',
		minute: '2-digit',
		timeZoneName: 'short'
	}).format(new Date(timestamp));
}

export function formatEstimatedPlayTime(regularPlays: number, challengePlays: number): string {
	const totalMinutes =
		(regularPlays + challengePlays) * ESTIMATED_LIVE_DURATION_MINUTES;
	const hours = Math.floor(totalMinutes / 60);
	const minutes = totalMinutes % 60;
	if (hours === 0) return `${minutes} min`;
	return minutes === 0 ? `${hours} hr` : `${hours} hr ${minutes} min`;
}

export function formatDailyRegularPlayTime(
	flamesGained: number,
	flamesPerPlay: number,
	adsPerDay: number,
	skipFlamesPerDay: number
): string {
	const dailyFlames = Math.max(
		0,
		flamesGained + adsPerDay * FLAMES_PER_AD - skipFlamesPerDay
	);
	const regularLivesPerDay = Math.ceil(dailyFlames / flamesPerPlay);
	const minutesPerDay = regularLivesPerDay * ESTIMATED_LIVE_DURATION_MINUTES;
	return `${oneDecimalFormat.format(regularLivesPerDay)} Free Lives · ${numberFormat.format(minutesPerDay)} min/day`;
}

export function formatChallengeBundleSummary(bundleSizes: number[]): string {
	const groups: { size: number; count: number }[] = [];
	for (const size of bundleSizes) {
		const existing = groups.find((group) => group.size === size);
		if (existing) existing.count += 1;
		else groups.push({ size, count: 1 });
	}

	return groups
		.map(({ size, count }) => `${numberFormat.format(count)}× ${numberFormat.format(size)}-live`)
		.join(' + ');
}

export const CHALLENGE_POINTS_PER_LIVE = 200;
export const CHALLENGE_LIVES_PER_PLAY_OPTIONS = [1, 2, 4, 8] as const;
export const ESTIMATED_LIVE_DURATION_MINUTES = 5;
export const FLAMES_PER_AD = 10;
export const MAX_ADS_PER_DAY = 2;
export const SCORE_RANKS = ['D', 'C', 'B', 'A', 'S', 'SS'] as const;
export const EVENT_CHARACTER_REWARD_POINTS = [75000, 125000, 200000, 300000, 525000] as const;
const eventCharacterRewardPointSet = new Set<number>(EVENT_CHARACTER_REWARD_POINTS);
export const EVENT_PT_TARGETS = [
	500, 1000, 2000, 3000, 4000, 5000, 6000, 7000, 8000, 9000, 10000, 12000, 14000, 16000,
	18000, 20000, 22000, 24000, 27000, 30000, 35000, 40000, 45000, 50000, 55000, 60000,
	65000, 70000, 75000, 80000, 85000, 90000, 100000, 105000, 110000, 115000, 120000,
	125000, 130000, 135000, 140000, 145000, 150000, 155000, 160000, 165000, 170000, 175000,
	180000, 185000, 190000, 195000, 200000, 210000, 220000, 230000, 240000, 250000, 260000,
	270000, 280000, 290000, 300000, 330000, 375000, 450000, 525000, 600000, 675000, 750000,
	825000, 900000, 1000000, 1250000, 1500000, 2000000
] as const;

export type ScoreRank = (typeof SCORE_RANKS)[number];
export type TimeMode = 'days' | 'deadline';

export interface FlameUsageRecommendation {
	flamesGainedPerDay: number;
	adsPerDay: number;
	totalAdditionalAds: number;
}

export function recommendFlameUsage(
	shortfall: number,
	flamesGainedPerDay: number,
	adsPerDay: number,
	flameDays: number,
	adResetCount: number
): FlameUsageRecommendation | null {
	if (shortfall <= 0) return null;

	for (let recommendedAds = adsPerDay + 1; recommendedAds <= MAX_ADS_PER_DAY; recommendedAds += 1) {
		const extraAdFlames =
			adResetCount * (recommendedAds - adsPerDay) * FLAMES_PER_AD;
		if (extraAdFlames >= shortfall) {
			return {
				flamesGainedPerDay,
				adsPerDay: recommendedAds,
				totalAdditionalAds: (recommendedAds - adsPerDay) * adResetCount
			};
		}
	}

	if (flamesGainedPerDay > 30 || flameDays <= 0) return null;

	const remainingAfterMaxAds =
		shortfall - (MAX_ADS_PER_DAY - adsPerDay) * adResetCount * FLAMES_PER_AD;
	const extraFlamesPerDay = Math.ceil(Math.max(0, remainingAfterMaxAds) / flameDays);
	const recommendedFlamesPerDay = flamesGainedPerDay + extraFlamesPerDay;
	if (recommendedFlamesPerDay > 30) return null;

	return {
		flamesGainedPerDay: recommendedFlamesPerDay,
		adsPerDay: MAX_ADS_PER_DAY,
		totalAdditionalAds: (MAX_ADS_PER_DAY - adsPerDay) * adResetCount
	};
}

export function estimateGoalCompletionDays(
	currentFlames: number,
	regularPlays: number,
	flamesPerPlay: number,
	projectedSkipFlames: number,
	gainedPerDay: number,
	flameDays: number,
	adResetDays: number[],
	adsPerDay: number,
	flameGainDays?: number[]
): number | null {
	const flamesRequired = regularPlays * flamesPerPlay + projectedSkipFlames;
	if (!Number.isSafeInteger(flamesRequired)) return null;
	if (currentFlames >= flamesRequired) return 0;

	const naturalGainDays =
		flameGainDays ?? Array.from({ length: flameDays }, (_, index) => index + 1);
	const flameGains = [
		...naturalGainDays.map((day) => ({ day, flames: gainedPerDay })),
		...adResetDays.map((day) => ({ day, flames: adsPerDay * FLAMES_PER_AD }))
	].sort((first, second) => first.day - second.day);

	let availableFlames = currentFlames;
	for (const gain of flameGains) {
		availableFlames += gain.flames;
		if (availableFlames >= flamesRequired) return gain.day;
	}

	return null;
}

interface RankYield {
	freeEventPoints: number;
	freeBadges: number;
	freeChallengePoints: number;
	challengeEventPoints: number;
	challengeBadges: number;
}

export const SCORE_RANK_YIELDS: Readonly<Record<ScoreRank, RankYield>> = {
	D: {
		freeEventPoints: 75,
		freeBadges: 90,
		freeChallengePoints: 15,
		challengeEventPoints: 1500,
		challengeBadges: 2150
	},
	C: {
		freeEventPoints: 125,
		freeBadges: 150,
		freeChallengePoints: 20,
		challengeEventPoints: 2000,
		challengeBadges: 2650
	},
	B: {
		freeEventPoints: 175,
		freeBadges: 210,
		freeChallengePoints: 25,
		challengeEventPoints: 2750,
		challengeBadges: 3400
	},
	A: {
		freeEventPoints: 250,
		freeBadges: 300,
		freeChallengePoints: 30,
		challengeEventPoints: 3500,
		challengeBadges: 4150
	},
	S: {
		freeEventPoints: 375,
		freeBadges: 450,
		freeChallengePoints: 40,
		challengeEventPoints: 4500,
		challengeBadges: 4900
	},
	SS: {
		freeEventPoints: 500,
		freeBadges: 600,
		freeChallengePoints: 50,
		challengeEventPoints: 5500,
		challengeBadges: 5650
	}
};

export interface LiveYieldInput {
	rank: ScoreRank;
	characterBonusPercent: number;
	snapshotBonusPercent: number;
}

export type LiveYieldResult<T> =
	| { ok: true; yields: T }
	| { ok: false; error: string };

export interface FreeLiveYields {
	eventPointsPerPlay: number;
	badgesPerPlay: number;
	challengePointsPerPlay: number;
}

export interface ChallengeLiveYields {
	eventPointsPerLive: number;
	badgesPerLive: number;
}

function applyEventBonus(base: number, eventBonusPercent: number): number | null {
	const multiplier = 100 + eventBonusPercent;
	const adjustedBase = base * multiplier;
	if (!Number.isSafeInteger(multiplier) || !Number.isSafeInteger(adjustedBase)) {
		return null;
	}

	return Math.floor(adjustedBase / 100);
}

export function calculateFreeLiveYields(
	input: LiveYieldInput & { flamesPerPlay: number }
): LiveYieldResult<FreeLiveYields> {
	if (
		!SCORE_RANKS.includes(input.rank) ||
		!Number.isSafeInteger(input.characterBonusPercent) ||
		input.characterBonusPercent < 0 ||
		!Number.isSafeInteger(input.snapshotBonusPercent) ||
		input.snapshotBonusPercent < 0 ||
		!Number.isSafeInteger(input.flamesPerPlay) ||
		input.flamesPerPlay < 1
	) {
		return {
			ok: false,
			error: 'Enter whole-number character and snapshot bonuses and at least one flame per play.'
		};
	}

	const rank = SCORE_RANK_YIELDS[input.rank];
	const eventPointsPerFlame = applyEventBonus(rank.freeEventPoints, input.characterBonusPercent);
	const badgesPerFlame = applyEventBonus(rank.freeBadges, input.snapshotBonusPercent);
	if (eventPointsPerFlame === null || badgesPerFlame === null) {
		return { ok: false, error: 'The event bonus is too large to calculate safely.' };
	}

	const yields = {
		eventPointsPerPlay: eventPointsPerFlame * input.flamesPerPlay,
		badgesPerPlay: badgesPerFlame * input.flamesPerPlay,
		challengePointsPerPlay: rank.freeChallengePoints * input.flamesPerPlay
	};
	if (!Object.values(yields).every(Number.isSafeInteger)) {
		return { ok: false, error: 'The selected flame count creates a value that is too large to calculate safely.' };
	}

	return { ok: true, yields };
}

export function calculateChallengeLiveYields(
	input: LiveYieldInput
): LiveYieldResult<ChallengeLiveYields> {
	if (
		!SCORE_RANKS.includes(input.rank) ||
		!Number.isSafeInteger(input.characterBonusPercent) ||
		input.characterBonusPercent < 0 ||
		!Number.isSafeInteger(input.snapshotBonusPercent) ||
		input.snapshotBonusPercent < 0
	) {
		return {
			ok: false,
			error: 'Enter whole-number character and snapshot bonuses and a valid score rank.'
		};
	}

	const rank = SCORE_RANK_YIELDS[input.rank];
	const eventPointsPerLive = applyEventBonus(
		rank.challengeEventPoints,
		input.characterBonusPercent
	);
	const badgesPerLive = applyEventBonus(rank.challengeBadges, input.snapshotBonusPercent);
	if (eventPointsPerLive === null || badgesPerLive === null) {
		return { ok: false, error: 'The event bonus is too large to calculate safely.' };
	}

	return { ok: true, yields: { eventPointsPerLive, badgesPerLive } };
}

export interface ProgressTrackInput {
	current: number;
	target: number;
	pointsPerPlay: number;
	pointsPerChallengeLive: number;
	checkpoints: number[];
}

export interface BadgeReward {
	name: string;
	badgesPerItem: number;
	quantity: number;
}

export interface ChallengeInput {
	currentPoints: number;
	spendThreshold: number;
	livesPerPlay: number;
}

export interface FlameInput {
	current: number;
	gainedPerDay: number;
	adsPerDay: number;
	flamesPerPlay: number;
	adResetDays: number[];
}

export interface SkipInput {
	flamesPerDay: number;
	eventPointsPerFlame?: number;
	eventBadgesPerFlame?: number;
	challengePointsPerFlame?: number;
}

export interface CalculatorInput {
	daysRemaining: number;
	flameDays: number;
	flameGainDays?: number[];
	eventCurrency: ProgressTrackInput;
	eventPoints: ProgressTrackInput;
	challenge: ChallengeInput;
	flames: FlameInput;
	skips: SkipInput;
	challengePointsPerRegularPlay: number;
}

export interface TrackResult {
	remaining: number;
	requiredPerDay: number | null;
	estimatedRegularPlays: number;
	projectedTotal: number;
	checkpoints: number[];
}

export interface ChallengeSpendResult {
	runs: number;
	plays: number;
	bundleSizes: number[];
	pointsEarnedFromRegularPlays: number;
	pointsEarnedFromSkips: number;
	pointsAvailable: number;
	pointsSpent: number;
	pointsLeft: number;
	checkpointTarget: number | null;
	regularPlaysToCheckpoint: number | null;
	reason:
		| 'goal'
		| 'threshold'
		| 'checkpoint'
		| 'wait-for-checkpoint'
		| 'checkpoint-opportunity'
		| 'save'
		| 'insufficient'
		| 'complete';
}

export interface FlameProjection {
	flamesFromAds: number;
	challengePointsPerDay: number;
	regularPlaysAvailableToday: number;
	baseFlamesAvailable: number;
	totalAvailable: number;
	regularPlayCapacity: number;
	requiredRegularPlays: number;
	plannedRegularPlays: number;
	flamesRequired: number;
	additionalFlamesNeeded: number;
	canReachWithFlames: boolean;
	flamesUsedForSkips: number;
	fundedSkipFlames: number;
	unfundedSkipFlames: number;
}

export interface TimelinePoint {
	timeDays: number;
	eventPoints: number;
	eventBadges: number;
	challengePoints: number;
	challengeLives: number;
	challengePointsSpent: number;
	action: 'start' | 'daily-skip' | 'regular-live' | 'challenge-live' | 'end';
	playNumber: number | null;
}

export type CalculationResult =
	| {
			ok: true;
			eventCurrency: TrackResult;
			eventPoints: TrackResult;
			challengeSpend: ChallengeSpendResult;
			flameProjection: FlameProjection;
			timeline: TimelinePoint[];
	  }
	| {
			ok: false;
			error: string;
	  };

function isValidTrack(track: ProgressTrackInput): boolean {
	return (
		Number.isSafeInteger(track.current) &&
		track.current >= 0 &&
		Number.isSafeInteger(track.target) &&
		track.target >= 0 &&
		Number.isSafeInteger(track.pointsPerPlay) &&
		track.pointsPerPlay > 0 &&
		Number.isSafeInteger(track.pointsPerChallengeLive) &&
		track.pointsPerChallengeLive > 0 &&
		track.checkpoints.length <= 5 &&
		track.checkpoints.every(
			(value) => Number.isSafeInteger(value) && value > 0 && value < track.target
		) &&
		new Set(track.checkpoints).size === track.checkpoints.length
	);
}

function isValidChallenge(challenge: ChallengeInput): boolean {
	return (
		Number.isSafeInteger(challenge.currentPoints) &&
		challenge.currentPoints >= 0 &&
		Number.isSafeInteger(challenge.spendThreshold) &&
		challenge.spendThreshold > 0 &&
		CHALLENGE_LIVES_PER_PLAY_OPTIONS.includes(
			challenge.livesPerPlay as (typeof CHALLENGE_LIVES_PER_PLAY_OPTIONS)[number]
		)
	);
}

function isValidFlameInput(flames: FlameInput): boolean {
	return (
		Number.isSafeInteger(flames.current) &&
		flames.current >= 0 &&
		Number.isSafeInteger(flames.gainedPerDay) &&
		flames.gainedPerDay >= 0 &&
		Number.isSafeInteger(flames.adsPerDay) &&
		flames.adsPerDay >= 0 &&
		flames.adsPerDay <= MAX_ADS_PER_DAY &&
		Number.isSafeInteger(flames.flamesPerPlay) &&
		flames.flamesPerPlay > 0 &&
		Array.isArray(flames.adResetDays) &&
		flames.adResetDays.every((day) => Number.isFinite(day) && day > 0)
	);
}

function isValidSkipInput(skips: SkipInput): boolean {
	return (
		Number.isSafeInteger(skips.flamesPerDay) &&
		skips.flamesPerDay >= 0 &&
		skips.flamesPerDay <= 16 &&
		[skips.eventPointsPerFlame, skips.eventBadgesPerFlame, skips.challengePointsPerFlame].every(
			(value) => value === undefined || (Number.isSafeInteger(value) && value >= 0)
		)
	);
}

function skipOpportunityDays(input: CalculatorInput): number[] {
	if (input.daysRemaining <= 0) return [];
	return [0, ...input.flames.adResetDays.filter((day) => day < input.daysRemaining)];
}

function getNaturalFlameGainDays(input: CalculatorInput): number[] {
	return (
		input.flameGainDays ??
		Array.from({ length: input.flameDays }, (_, index) => index + 1).filter(
			(day) => day <= input.daysRemaining
		)
	);
}

function fundedSkipFlames(input: CalculatorInput): number {
	const naturalGainDays = getNaturalFlameGainDays(input);
	const skipWindows = skipOpportunityDays(input);
	const timelineDays = [...naturalGainDays, ...input.flames.adResetDays, ...skipWindows]
		.sort((first, second) => first - second)
		.filter((day, index, days) => index === 0 || day !== days[index - 1]);
	let flameBalance = input.flames.current;
	let completedFlameGains = 0;
	let completedAdResets = 0;
	let completedSkipWindows = 0;
	let skipUsedInWindow = false;
	let fundedFlames = 0;

	for (const elapsedDays of timelineDays) {
		while (
			completedFlameGains < naturalGainDays.length &&
			(naturalGainDays[completedFlameGains] ?? Number.POSITIVE_INFINITY) <= elapsedDays
		) {
			flameBalance += input.flames.gainedPerDay;
			completedFlameGains += 1;
		}
		while (
			completedAdResets < input.flames.adResetDays.length &&
			(input.flames.adResetDays[completedAdResets] ?? Number.POSITIVE_INFINITY) <= elapsedDays
		) {
			flameBalance += input.flames.adsPerDay * FLAMES_PER_AD;
			completedAdResets += 1;
		}
		while (
			completedSkipWindows < skipWindows.length &&
			(skipWindows[completedSkipWindows] ?? Number.POSITIVE_INFINITY) <= elapsedDays
		) {
			completedSkipWindows += 1;
			skipUsedInWindow = false;
		}

		if (
			input.skips.flamesPerDay > 0 &&
			completedSkipWindows > 0 &&
			!skipUsedInWindow &&
			flameBalance >= input.skips.flamesPerDay
		) {
			flameBalance -= input.skips.flamesPerDay;
			fundedFlames += input.skips.flamesPerDay;
			skipUsedInWindow = true;
		}
	}

	return fundedFlames;
}

function remainingAfterRegularPlays(track: ProgressTrackInput, plays: number): number {
	return Math.max(0, track.target - track.current - plays * track.pointsPerPlay);
}

function challengePointsPerPlay(input: CalculatorInput): number {
	return CHALLENGE_POINTS_PER_LIVE * input.challenge.livesPerPlay;
}

function challengeRunsNeeded(input: CalculatorInput, regularPlays: number): number {
	const pointsNeeded = remainingAfterRegularPlays(input.eventPoints, regularPlays);
	const currencyNeeded = remainingAfterRegularPlays(input.eventCurrency, regularPlays);
	return Math.max(
		Math.ceil(pointsNeeded / input.eventPoints.pointsPerChallengeLive),
		Math.ceil(currencyNeeded / input.eventCurrency.pointsPerChallengeLive)
	);
}

function canReachWithRegularPlays(input: CalculatorInput, plays: number): boolean | null {
	const pointsEarned = plays * input.challengePointsPerRegularPlay;
	const pointsAvailable = input.challenge.currentPoints + pointsEarned;
	if (!Number.isSafeInteger(pointsEarned) || !Number.isSafeInteger(pointsAvailable)) {
		return null;
	}

	const requiredChallengeRuns = challengeRunsNeeded(input, plays);
	return requiredChallengeRuns * CHALLENGE_POINTS_PER_LIVE <= pointsAvailable;
}

function minimumRegularPlays(input: CalculatorInput): number | null {
	const eventPointPlays = Math.ceil(
		Math.max(0, input.eventPoints.target - input.eventPoints.current) /
			input.eventPoints.pointsPerPlay
	);
	const badgePlays = Math.ceil(
		Math.max(0, input.eventCurrency.target - input.eventCurrency.current) /
			input.eventCurrency.pointsPerPlay
	);
	let low = 0;
	let high = Math.max(eventPointPlays, badgePlays);
	if (!Number.isSafeInteger(high)) return null;

	while (low < high) {
		const middle = low + Math.floor((high - low) / 2);
		const reachable = canReachWithRegularPlays(input, middle);
		if (reachable === null) return null;
		if (reachable) high = middle;
		else low = middle + 1;
	}

	return low;
}

function projectFlames(input: CalculatorInput): FlameProjection | null {
	const { flames } = input;
	const flamesFromAds = flames.adResetDays.length * flames.adsPerDay * FLAMES_PER_AD;
	const dailyFlames = flames.gainedPerDay + flames.adsPerDay * FLAMES_PER_AD;
	const naturalGainDays = getNaturalFlameGainDays(input);
	const naturalGainCount = naturalGainDays.length;
	const dailyFlameGains = naturalGainCount * flames.gainedPerDay;
	const baseFlamesAvailable = flames.current + dailyFlameGains + flamesFromAds;
	const skipDays = skipOpportunityDays(input).length;
	const dailySkipFlames = skipDays > 0 ? input.skips.flamesPerDay : 0;
	const flamesUsedForSkips = dailySkipFlames * skipDays;
	const fundedSkipFlamesValue = fundedSkipFlames(input);
	const unfundedSkipFlames = Math.max(0, flamesUsedForSkips - fundedSkipFlamesValue);
	const totalAvailable = Math.max(0, baseFlamesAvailable - flamesUsedForSkips);
	const adResetsToday = flames.adResetDays.filter((day) => day <= 1).length;
	const hasNaturalGainToday = naturalGainDays.some((day) => day <= 1);
	const flamesAvailableTodayBeforeSkips =
		flames.current +
		(hasNaturalGainToday ? flames.gainedPerDay : 0) +
		adResetsToday * flames.adsPerDay * FLAMES_PER_AD;
	const flamesAvailableToday = Math.max(
		0,
		flamesAvailableTodayBeforeSkips - dailySkipFlames
	);
	const dailyChallengePointsNumerator = dailyFlames * input.challengePointsPerRegularPlay;
	const challengePointsPerDay = dailyChallengePointsNumerator / flames.flamesPerPlay;
	const requiredRegularPlays = minimumRegularPlays(input);
	const flamesRequired =
		requiredRegularPlays === null ? null : requiredRegularPlays * flames.flamesPerPlay;
	const totalFlamesRequired =
		flamesRequired === null ? null : flamesRequired + flamesUsedForSkips;
	if (
		requiredRegularPlays === null ||
		flamesRequired === null ||
		totalFlamesRequired === null ||
		![
			flamesFromAds,
			dailyFlames,
			dailyFlameGains,
			baseFlamesAvailable,
			totalAvailable,
			flamesUsedForSkips,
			fundedSkipFlamesValue,
			skipDays,
			flamesAvailableToday,
			unfundedSkipFlames,
			flamesRequired,
			totalFlamesRequired
		].every(
			Number.isSafeInteger
		) ||
		!Number.isSafeInteger(dailyChallengePointsNumerator) ||
		!Number.isFinite(challengePointsPerDay)
	) {
		return null;
	}

	const regularPlayCapacity = Math.floor(totalAvailable / flames.flamesPerPlay);
	const regularPlaysAvailableToday = Math.floor(flamesAvailableToday / flames.flamesPerPlay);
	const plannedRegularPlays = Math.min(requiredRegularPlays, regularPlayCapacity);

	return {
		flamesFromAds,
		challengePointsPerDay,
		regularPlaysAvailableToday,
		baseFlamesAvailable,
		totalAvailable,
		regularPlayCapacity,
		requiredRegularPlays,
		plannedRegularPlays,
		flamesRequired,
		additionalFlamesNeeded: Math.max(0, totalFlamesRequired - baseFlamesAvailable),
		canReachWithFlames:
			requiredRegularPlays <= regularPlayCapacity && unfundedSkipFlames === 0,
		flamesUsedForSkips,
		fundedSkipFlames: fundedSkipFlamesValue,
		unfundedSkipFlames
	};
}

function projectedTrackCurrent(track: ProgressTrackInput, regularPlays: number): number {
	return track.current + regularPlays * track.pointsPerPlay;
}

function runsToNextCheckpoint(track: ProgressTrackInput, current: number): number | null {
	const nextCheckpoint = [...track.checkpoints, track.target]
		.filter((value) => value > current)
		.sort((a, b) => a - b)[0];

	return nextCheckpoint === undefined
		? null
		: Math.ceil((nextCheckpoint - current) / track.pointsPerChallengeLive);
}

function challengeRunMilestones(
	input: CalculatorInput,
	regularPlays: number,
	maximumRuns: number
): number[] {
	const eventPointsCurrent = projectedTrackCurrent(input.eventPoints, regularPlays);
	const eventBadgesCurrent = projectedTrackCurrent(input.eventCurrency, regularPlays);
	return [
		...input.eventPoints.checkpoints.map((value) =>
			Math.ceil((value - eventPointsCurrent) / input.eventPoints.pointsPerChallengeLive)
		),
		...input.eventCurrency.checkpoints.map((value) =>
			Math.ceil((value - eventBadgesCurrent) / input.eventCurrency.pointsPerChallengeLive)
		),
		Math.ceil((input.eventPoints.target - eventPointsCurrent) / input.eventPoints.pointsPerChallengeLive),
		Math.ceil((input.eventCurrency.target - eventBadgesCurrent) / input.eventCurrency.pointsPerChallengeLive)
	]
		.filter((value) => value > 0 && value <= maximumRuns)
		.sort((first, second) => first - second)
		.filter((value, index, values) => index === 0 || value !== values[index - 1]);
}

function challengeBundlesForRuns(
	input: CalculatorInput,
	runs: number,
	regularPlays: number
): number[] {
	const bundleSizes = CHALLENGE_LIVES_PER_PLAY_OPTIONS
		.filter((size) => size <= input.challenge.livesPerPlay)
		.sort((first, second) => second - first);
	const bundles: number[] = [];
	let bundledRuns = 0;
	for (const checkpointRuns of [...challengeRunMilestones(input, regularPlays, runs), runs]) {
		let segmentRuns = checkpointRuns - bundledRuns;
		while (segmentRuns > 0) {
			const bundleSize = bundleSizes.find((size) => size <= segmentRuns);
			if (bundleSize === undefined) break;
			bundles.push(bundleSize);
			segmentRuns -= bundleSize;
			bundledRuns += bundleSize;
		}
	}

	return bundles;
}

interface EventPointCheckpointStrategy {
	action: 'none' | 'wait' | 'one-live';
	target: number | null;
	regularPlays: number | null;
}

function planEventPointCheckpointStrategy(
	input: CalculatorInput,
	flameProjection: FlameProjection
): EventPointCheckpointStrategy {
	const fixedCheckpoints = input.eventPoints.checkpoints.filter((value) =>
		eventCharacterRewardPointSet.has(value)
	);
	const targetIsFixedCheckpoint = eventCharacterRewardPointSet.has(input.eventPoints.target);
	const checkpoint = [
		...fixedCheckpoints,
		...(targetIsFixedCheckpoint ? [input.eventPoints.target] : [])
	]
		.filter((value) => value > input.eventPoints.current)
		.sort((a, b) => a - b)[0];
	if (checkpoint === undefined) {
			return { action: 'none', target: null, regularPlays: null };
		}

	const eventPointsNeeded = checkpoint - input.eventPoints.current;
	const regularPlaysWithoutChallenge = Math.ceil(
		eventPointsNeeded / input.eventPoints.pointsPerPlay
	);
	if (
		regularPlaysWithoutChallenge <= flameProjection.regularPlaysAvailableToday &&
		regularPlaysWithoutChallenge <= flameProjection.regularPlayCapacity
	) {
		return {
			action: 'wait',
			target: checkpoint,
			regularPlays: regularPlaysWithoutChallenge
		};
	}

	let bestCandidate: { challengeRuns: number; regularPlays: number; overrun: number } | null = null;
	for (let challengeRuns = 1; challengeRuns <= input.challenge.livesPerPlay; challengeRuns += 1) {
		const regularPlaysForPoints = Math.ceil(
			Math.max(
				0,
				eventPointsNeeded - input.eventPoints.pointsPerChallengeLive * challengeRuns
			) / input.eventPoints.pointsPerPlay
		);
		const challengePointsNeeded = challengeRuns * CHALLENGE_POINTS_PER_LIVE;
		const challengePointsShortfall = Math.max(0, challengePointsNeeded - input.challenge.currentPoints);
		const regularPlaysForChallengePoints =
			challengePointsShortfall === 0
				? 0
				: input.challengePointsPerRegularPlay === 0
					? Number.POSITIVE_INFINITY
					: Math.ceil(challengePointsShortfall / input.challengePointsPerRegularPlay);
		const regularPlays = Math.max(regularPlaysForPoints, regularPlaysForChallengePoints);
		if (
			regularPlays > flameProjection.regularPlaysAvailableToday ||
			regularPlays > flameProjection.regularPlayCapacity
		) {
			continue;
		}

		const overrun =
			regularPlays * input.eventPoints.pointsPerPlay +
			challengeRuns * input.eventPoints.pointsPerChallengeLive -
			eventPointsNeeded;
		if (
			bestCandidate === null ||
			regularPlays < bestCandidate.regularPlays ||
			(regularPlays === bestCandidate.regularPlays && overrun < bestCandidate.overrun) ||
			(regularPlays === bestCandidate.regularPlays &&
				overrun === bestCandidate.overrun &&
				challengeRuns > bestCandidate.challengeRuns)
		) {
			bestCandidate = { challengeRuns, regularPlays, overrun };
		}
	}

	if (bestCandidate !== null) {
		return {
			action: 'one-live',
			target: checkpoint,
			regularPlays: bestCandidate.regularPlays
		};
	}

	return { action: 'none', target: checkpoint, regularPlays: null };
}

function recommendChallengeSpend(
	input: CalculatorInput,
	regularPlays: number,
	pointsAvailable: number,
	pointsEarnedFromRegularPlays: number,
	pointsEarnedFromSkips: number,
	checkpointStrategy: EventPointCheckpointStrategy
): ChallengeSpendResult {
	const preferredBundleCost = challengePointsPerPlay(input);
	const runsForGoal = challengeRunsNeeded(input, regularPlays);
	const milestones = [
		...challengeRunMilestones(input, regularPlays, runsForGoal),
		runsForGoal
	].filter((value, index, values) => index === 0 || value !== values[index - 1]);
	let runs = 0;
	let pointsLeft = pointsAvailable;
	let usedCheckpoint = false;
	let usedPreferredBundle = false;

	while (runs < runsForGoal) {
		const nextMilestone = milestones.find((value) => value > runs) ?? runsForGoal;
		const milestoneRuns = nextMilestone - runs;
		const affordableRuns = Math.floor(pointsLeft / CHALLENGE_POINTS_PER_LIVE);
		if (milestoneRuns <= affordableRuns) {
			runs += milestoneRuns;
			pointsLeft -= milestoneRuns * CHALLENGE_POINTS_PER_LIVE;
			if (runs < runsForGoal) usedCheckpoint = true;
			continue;
		}

		if (pointsLeft >= input.challenge.spendThreshold) {
			const affordablePreferredRuns =
				Math.floor(pointsLeft / preferredBundleCost) * input.challenge.livesPerPlay;
			const fallbackRuns = Math.min(runsForGoal - runs, affordablePreferredRuns);
			if (fallbackRuns > 0) {
				runs += fallbackRuns;
				pointsLeft -= fallbackRuns * CHALLENGE_POINTS_PER_LIVE;
				usedPreferredBundle = true;
				continue;
			}
		}
		break;
	}

	let reason: ChallengeSpendResult['reason'] = 'save';
	if (runsForGoal === 0 || runs === runsForGoal) {
		reason = 'goal';
	} else if (usedCheckpoint && checkpointStrategy.action === 'one-live') {
		reason = 'checkpoint-opportunity';
	} else if (usedCheckpoint) {
		reason = 'checkpoint';
	} else if (usedPreferredBundle) {
		reason = 'threshold';
	} else if (Math.floor(pointsAvailable / CHALLENGE_POINTS_PER_LIVE) === 0) {
		reason = checkpointStrategy.action === 'wait' ? 'wait-for-checkpoint' : 'insufficient';
	}

	const bundleSizes = challengeBundlesForRuns(input, runs, regularPlays);
	return {
		runs,
		plays: bundleSizes.length,
		bundleSizes,
		pointsEarnedFromRegularPlays,
		pointsEarnedFromSkips,
		pointsAvailable,
		pointsSpent: pointsAvailable - pointsLeft,
		pointsLeft,
		checkpointTarget: checkpointStrategy.target,
		regularPlaysToCheckpoint: checkpointStrategy.regularPlays,
		reason
	};
}

function calculateTrack(
	track: ProgressTrackInput,
	daysRemaining: number,
	regularPlays: number,
	challengeRuns: number
): TrackResult {
	const remaining = Math.max(0, track.target - track.current);
	const projectedTotal =
		track.current +
		regularPlays * track.pointsPerPlay +
		challengeRuns * track.pointsPerChallengeLive;

	return {
		remaining,
		requiredPerDay:
			remaining === 0
				? 0
				: daysRemaining === 0
					? null
					: Math.ceil(remaining / daysRemaining),
		estimatedRegularPlays: Math.ceil(remaining / track.pointsPerPlay),
		projectedTotal,
		checkpoints: [...track.checkpoints].sort((a, b) => a - b)
	};
}

function projectTimeline(
	input: CalculatorInput,
	regularPlays: number,
	challengeBundles: number[],
	challengePointsPerRegularPlay: number,
	checkpointStrategy: EventPointCheckpointStrategy
): TimelinePoint[] {
	const duration = input.daysRemaining;
	const stepCount = Math.max(1, Math.min(60, Math.ceil(duration)));
	let flameBalance = input.flames.current;
	let completedFlameGains = 0;
	let completedAdResets = 0;
	let completedRegularPlays = 0;
	let completedChallengeRuns = 0;
	let completedSkipWindows = 0;
	let completedSkipDays = 0;
	let skipUsedInWindow = false;
	const skipWindows = skipOpportunityDays(input);
	const naturalGainDays = getNaturalFlameGainDays(input);
	const timelineDays = [
		...Array.from({ length: stepCount }, (_, index) => duration * ((index + 1) / stepCount)),
		...naturalGainDays,
		...input.flames.adResetDays,
		...skipWindows
	]
		.sort((first, second) => first - second)
		.filter((day, index, days) => index === 0 || day !== days[index - 1]);
	let eventPoints = input.eventPoints.current;
	let eventBadges = input.eventCurrency.current;
	let challengePoints = input.challenge.currentPoints;
	const timeline: TimelinePoint[] = [
		{
			timeDays: 0,
			eventPoints,
			eventBadges,
			challengePoints,
			challengeLives: 0,
			challengePointsSpent: 0,
			action: 'start',
			playNumber: null
		}
	];
	const addTimelinePoint = (
		timeDays: number,
		action: TimelinePoint['action'],
		playNumber: number | null,
		challengeLives = 0,
		challengePointsSpent = 0
	) => {
		timeline.push({
			timeDays,
			eventPoints,
			eventBadges,
			challengePoints,
			challengeLives,
			challengePointsSpent,
			action,
			playNumber
		});
	};

	for (let dayIndex = 0; dayIndex < timelineDays.length; dayIndex += 1) {
		const elapsedDays = timelineDays[dayIndex] ?? duration;
		const nextElapsedDays = timelineDays[dayIndex + 1] ?? duration;
		const intervalDays = Math.max(0, nextElapsedDays - elapsedDays);
		const nextElapsedProgress = duration > 0 ? nextElapsedDays / duration : 1;
		while (
			completedFlameGains < naturalGainDays.length &&
			(naturalGainDays[completedFlameGains] ?? Number.POSITIVE_INFINITY) <= elapsedDays
		) {
			flameBalance += input.flames.gainedPerDay;
			completedFlameGains += 1;
		}
		while (
			completedAdResets < input.flames.adResetDays.length &&
			(input.flames.adResetDays[completedAdResets] ?? Number.POSITIVE_INFINITY) <= elapsedDays
		) {
			flameBalance += input.flames.adsPerDay * FLAMES_PER_AD;
			completedAdResets += 1;
		}

		while (
			completedSkipWindows < skipWindows.length &&
			(skipWindows[completedSkipWindows] ?? Number.POSITIVE_INFINITY) <= elapsedDays
		) {
			completedSkipWindows += 1;
			skipUsedInWindow = false;
		}
		if (
			input.skips.flamesPerDay > 0 &&
			completedSkipWindows > 0 &&
			!skipUsedInWindow &&
			flameBalance >= input.skips.flamesPerDay
		) {
			flameBalance -= input.skips.flamesPerDay;
			eventPoints += input.skips.flamesPerDay * (input.skips.eventPointsPerFlame ?? 0);
			eventBadges += input.skips.flamesPerDay * (input.skips.eventBadgesPerFlame ?? 0);
			challengePoints +=
				input.skips.flamesPerDay * (input.skips.challengePointsPerFlame ?? 0);
			completedSkipDays += 1;
			skipUsedInWindow = true;
			addTimelinePoint(elapsedDays, 'daily-skip', completedSkipDays);
		}

		const targetRegularPlays = Math.floor(regularPlays * nextElapsedProgress);
		const targetChallengePlays = Math.floor(challengeBundles.length * nextElapsedProgress);
		const intervalActionCount =
			Math.max(0, targetRegularPlays - completedRegularPlays) +
			Math.max(0, targetChallengePlays - completedChallengeRuns);
		let scheduledActionCount = 0;
		const nextActionTime = () => {
			scheduledActionCount += 1;
			return elapsedDays + (intervalDays * scheduledActionCount) / (intervalActionCount + 1);
		};
		while (
			completedRegularPlays < targetRegularPlays &&
			flameBalance >= input.flames.flamesPerPlay
		) {
			const futureSkipWindows = skipWindows.length - completedSkipWindows;
			const currentSkipReserve =
				completedSkipWindows > 0 && !skipUsedInWindow ? input.skips.flamesPerDay : 0;
			const reservedSkipFlames =
				(futureSkipWindows * input.skips.flamesPerDay) + currentSkipReserve;
			if (flameBalance - input.flames.flamesPerPlay < reservedSkipFlames) break;
			completedRegularPlays += 1;
			flameBalance -= input.flames.flamesPerPlay;
			challengePoints += challengePointsPerRegularPlay;
			eventPoints += input.eventPoints.pointsPerPlay;
			eventBadges += input.eventCurrency.pointsPerPlay;
			addTimelinePoint(nextActionTime(), 'regular-live', completedRegularPlays);
		}

		const checkpointReached =
			checkpointStrategy.action !== 'wait' ||
			eventPoints >= (checkpointStrategy.target ?? Number.POSITIVE_INFINITY);
		while (checkpointReached && completedChallengeRuns < targetChallengePlays) {
			const bundleSize = challengeBundles[completedChallengeRuns] ?? 0;
			const challengeCost = CHALLENGE_POINTS_PER_LIVE * bundleSize;
			if (bundleSize <= 0 || challengePoints < challengeCost) break;

			completedChallengeRuns += 1;
			challengePoints -= challengeCost;
			eventPoints += input.eventPoints.pointsPerChallengeLive * bundleSize;
			eventBadges += input.eventCurrency.pointsPerChallengeLive * bundleSize;
			addTimelinePoint(
				nextActionTime(),
				'challenge-live',
				completedChallengeRuns,
				bundleSize,
				challengeCost
			);
		}
	}

	addTimelinePoint(duration, 'end', null);
	return timeline;
}

export function calculateEventPlan(input: CalculatorInput): CalculationResult {
	if (!Number.isFinite(input.daysRemaining) || input.daysRemaining < 0) {
		return { ok: false, error: 'Days remaining must be a non-negative number.' };
	}
	if (!Number.isSafeInteger(input.flameDays) || input.flameDays < 0) {
		return { ok: false, error: 'Natural flame gain days must be a whole, non-negative number.' };
	}
	if (
		input.flameGainDays?.some(
			(day, index, gainDays) =>
				!Number.isFinite(day) ||
				day < 0 ||
				day > input.daysRemaining ||
				(index > 0 && day <= (gainDays[index - 1] ?? 0))
			)
	) {
		return {
			ok: false,
			error: 'Natural flame gain times must be ordered and within the event duration.'
		};
	}

	if (
		!isValidTrack(input.eventCurrency) ||
		!isValidTrack(input.eventPoints) ||
		!isValidChallenge(input.challenge) ||
		!isValidFlameInput(input.flames) ||
		!isValidSkipInput(input.skips) ||
		input.flames.adResetDays.some(
			(day, index, resets) =>
				day > input.daysRemaining || (index > 0 && day <= (resets[index - 1] ?? 0))
		) ||
		!Number.isSafeInteger(input.challengePointsPerRegularPlay) ||
		input.challengePointsPerRegularPlay < 0
	) {
		return {
			ok: false,
			error:
				'Some settings are invalid. Use non-negative whole numbers, keep goals and per-play values positive, limit ads to 0–2 per reset, and use unique checkpoints below each goal.'
		};
	}

	const baseFlamesAvailable =
		input.flames.current +
		getNaturalFlameGainDays(input).length * input.flames.gainedPerDay +
		input.flames.adResetDays.length * input.flames.adsPerDay * FLAMES_PER_AD;
	if (!Number.isSafeInteger(baseFlamesAvailable)) {
		return {
			ok: false,
			error: 'The projected flame, challenge-point, or play totals exceed the supported whole-number range.'
		};
	}

	const fundedSkips = fundedSkipFlames(input);
	const skipEventPoints = fundedSkips * (input.skips.eventPointsPerFlame ?? 0);
	const skipEventBadges = fundedSkips * (input.skips.eventBadgesPerFlame ?? 0);
	const skipChallengePoints = fundedSkips * (input.skips.challengePointsPerFlame ?? 0);
	const planningInput: CalculatorInput = {
		...input,
		eventCurrency: {
			...input.eventCurrency,
			current: input.eventCurrency.current + skipEventBadges
		},
		eventPoints: {
			...input.eventPoints,
			current: input.eventPoints.current + skipEventPoints
		},
		challenge: {
			...input.challenge,
			currentPoints: input.challenge.currentPoints + skipChallengePoints
		}
	};
	if (
		![skipEventPoints, skipEventBadges, skipChallengePoints, planningInput.eventCurrency.current,
			planningInput.eventPoints.current, planningInput.challenge.currentPoints].every(Number.isSafeInteger)
	) {
		return {
			ok: false,
			error: 'The projected skip reward totals exceed the supported whole-number range.'
		};
	}

	const flameProjection = projectFlames(planningInput);
	if (!flameProjection) {
		return {
			ok: false,
			error: 'The projected flame, challenge-point, or play totals exceed the supported whole-number range.'
		};
	}

	const checkpointStrategy = planEventPointCheckpointStrategy(planningInput, flameProjection);
	if (checkpointStrategy.regularPlays !== null) {
		flameProjection.plannedRegularPlays = Math.max(
			flameProjection.plannedRegularPlays,
			checkpointStrategy.regularPlays
		);
	}
	const pointsEarnedFromRegularPlays =
		flameProjection.plannedRegularPlays * input.challengePointsPerRegularPlay;
	const pointsAvailable = planningInput.challenge.currentPoints + pointsEarnedFromRegularPlays;
	if (!Number.isSafeInteger(pointsAvailable)) {
		return {
			ok: false,
			error: 'The projected flame, challenge-point, or play totals exceed the supported whole-number range.'
		};
	}

	const challengeSpend = recommendChallengeSpend(
		planningInput,
		flameProjection.plannedRegularPlays,
		pointsAvailable,
		pointsEarnedFromRegularPlays,
		skipChallengePoints,
		checkpointStrategy
	);
	const eventCurrency = calculateTrack(
		planningInput.eventCurrency,
		input.daysRemaining,
		flameProjection.plannedRegularPlays,
		challengeSpend.runs
	);
	const eventPoints = calculateTrack(
		planningInput.eventPoints,
		input.daysRemaining,
		flameProjection.plannedRegularPlays,
		challengeSpend.runs
	);
	if (
		!Number.isSafeInteger(eventCurrency.projectedTotal) ||
		!Number.isSafeInteger(eventPoints.projectedTotal)
	) {
		return {
			ok: false,
			error: 'The projected event totals exceed the supported whole-number range.'
		};
	}

	return {
		ok: true,
		eventCurrency,
		eventPoints,
		challengeSpend,
		flameProjection,
		timeline: projectTimeline(
			input,
			flameProjection.plannedRegularPlays,
			challengeSpend.bundleSizes,
			input.challengePointsPerRegularPlay,
			checkpointStrategy
		)
	};
}

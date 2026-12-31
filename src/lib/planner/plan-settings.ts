import type { BadgeReward, ScoreRank, TimeMode } from '#lib/calculator.ts';
import { formatDateTimeInput } from './format.ts';
import { createEmptyReward, presetIdForReward } from './reward-shop.ts';
import type { RewardDraft } from './reward-shop.ts';
import { DAY_MILLISECONDS } from './event-schedule.ts';

export const DEFAULT_SETTINGS = {
	timeMode: 'days' as TimeMode,
	daysRemaining: 7,
	currentPoints: 0,
	targetPoints: 525000,
	regularCharacterBonusPercent: 100,
	regularSnapshotBonusPercent: 100,
	regularScoreRank: 'B' as ScoreRank,
	flamesPerPlay: 3,
	currentBadges: 0,
	challengeCharacterBonusPercent: 100,
	challengeSnapshotBonusPercent: 100,
	challengeScoreRank: 'B' as ScoreRank,
	currentChallengePoints: 0,
	challengeSpendThreshold: 1600,
	challengeLivesPerPlay: 1,
	currentFlames: 0,
	flamesGainedPerDay: 20,
	adsPerDay: 0,
	skipFlamesPerDay: 0,
	defaultBadgeReward: {
		name: 'Max out character',
		badgesPerItem: 475000,
		quantity: 1,
		presetId: 'maxedCharacter' as const
	}
};

interface PlanNumbers {
	currentPoints: number;
	regularCharacterBonusPercent: number;
	regularSnapshotBonusPercent: number;
	regularScoreRank: ScoreRank;
	flamesPerPlay: number;
	currentBadges: number;
	challengeCharacterBonusPercent: number;
	challengeSnapshotBonusPercent: number;
	challengeScoreRank: ScoreRank;
	currentChallengePoints: number;
	challengeSpendThreshold: number;
	challengeLivesPerPlay: number;
	currentFlames: number;
	flamesGainedPerDay: number;
	adsPerDay: number;
	skipFlamesPerDay: number;
}

/** Everything the visitor can edit in the calculator form. */
export interface PlanInputs extends PlanNumbers {
	targetPoints: number | undefined;
	timeMode: TimeMode;
	daysRemaining: number | undefined;
	/** Local `datetime-local` value, used in deadline mode. */
	deadline: string;
	rewards: RewardDraft[];
}

/** The parts of a stored plan the planner page reads. */
export interface SavedPlan extends PlanNumbers {
	id: string;
	name: string;
	createdAt: Date;
	updatedAt: Date | null;
	targetPoints: number;
	timeMode: TimeMode;
	deadlineAt: number | null;
	daysRemaining: number;
	targetBadges: number;
	badgeRewards: BadgeReward[];
}

/** Default inputs, using the running event's end as the deadline when it is known. */
export function createPlanInputs(now: number, eventEndAt: number | null): PlanInputs {
	const { defaultBadgeReward, ...settings } = DEFAULT_SETTINGS;
	return {
		...settings,
		timeMode: eventEndAt === null ? settings.timeMode : 'deadline',
		deadline: formatDateTimeInput(eventEndAt ?? now + settings.daysRemaining * DAY_MILLISECONDS),
		rewards: [{ ...defaultBadgeReward }]
	};
}

/** Inputs for a saved plan. Plans stored as a day count keep the deadline already entered. */
export function planInputsFromSavedPlan(plan: SavedPlan, enteredDeadline: string): PlanInputs {
	return {
		currentPoints: plan.currentPoints,
		targetPoints: plan.targetPoints,
		timeMode: plan.timeMode,
		daysRemaining: plan.daysRemaining,
		deadline:
			plan.timeMode === 'deadline' && plan.deadlineAt !== null
				? formatDateTimeInput(plan.deadlineAt)
				: enteredDeadline,
		regularCharacterBonusPercent: plan.regularCharacterBonusPercent,
		regularSnapshotBonusPercent: plan.regularSnapshotBonusPercent,
		regularScoreRank: plan.regularScoreRank,
		flamesPerPlay: plan.flamesPerPlay,
		currentBadges: plan.currentBadges,
		rewards:
			plan.badgeRewards.length > 0
				? plan.badgeRewards.map((reward) => ({ ...reward, presetId: presetIdForReward(reward) }))
				: [createEmptyReward()],
		challengeCharacterBonusPercent: plan.challengeCharacterBonusPercent,
		challengeSnapshotBonusPercent: plan.challengeSnapshotBonusPercent,
		challengeScoreRank: plan.challengeScoreRank,
		currentChallengePoints: plan.currentChallengePoints,
		challengeSpendThreshold: plan.challengeSpendThreshold,
		challengeLivesPerPlay: plan.challengeLivesPerPlay,
		currentFlames: plan.currentFlames,
		flamesGainedPerDay: plan.flamesGainedPerDay,
		adsPerDay: plan.adsPerDay,
		skipFlamesPerDay: plan.skipFlamesPerDay
	};
}

/**
 * Compares equal while a loaded plan has no unsaved changes. Only the active time field counts, and
 * quick-add preset markers are ignored because they are not saved.
 */
export function planFingerprint(name: string, inputs: PlanInputs): string {
	const { timeMode, daysRemaining, deadline, targetPoints, rewards, ...numbers } = inputs;
	return JSON.stringify({
		...numbers,
		name: name.trim(),
		targetPoints: targetPoints ?? null,
		timeMode,
		daysRemaining: timeMode === 'days' ? daysRemaining : null,
		deadline: timeMode === 'deadline' ? deadline : null,
		badgeRewards: rewards.map(({ name, badgesPerItem, quantity }) => ({
			name,
			badgesPerItem: badgesPerItem ?? null,
			quantity: quantity ?? null
		}))
	});
}

/** A name for a copy of a plan that does not clash with any existing plan name. */
export function uniquePlanCopyName(name: string, plans: Pick<SavedPlan, 'name'>[]): string {
	const existingNames = new Set(plans.map((plan) => plan.name.trim().toLowerCase()));
	const baseName = `${name} copy`;
	let candidate = baseName;
	let suffix = 2;
	while (existingNames.has(candidate.toLowerCase())) {
		candidate = `${baseName} ${suffix}`;
		suffix += 1;
	}
	return candidate;
}

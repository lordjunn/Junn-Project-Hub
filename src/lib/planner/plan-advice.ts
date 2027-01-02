import {
	CHALLENGE_POINTS_PER_LIVE,
	estimateGoalCompletionDays,
	recommendFlameUsage
} from '#lib/calculator.ts';
import type { CalculationResult, ChallengeSpendResult } from '#lib/calculator.ts';
import { DAY_MILLISECONDS } from './event-schedule.ts';
import { formatDateTimeLabel, numberFormat } from './format.ts';
import type { PlanInputs } from './plan-settings.ts';

/** Explains when to spend challenge points. */
export function describeChallengeSpend(
	spend: ChallengeSpendResult,
	challengeSpendThreshold: number,
	challengeLivesPerPlay: number
): string {
	if (spend.reason === 'complete' || spend.runs === 0) {
		return 'The planned Free Lives and funded daily skips already cover both selected goals.';
	}
	if (spend.reason === 'wait-for-checkpoint') {
		return `Use ${numberFormat.format(spend.regularPlaysToCheckpoint ?? 0)} Free Lives first to reach the next Event Pts checkpoint at ${numberFormat.format(spend.checkpointTarget ?? 0)} Pts; the preferred bundle isn't affordable yet.`;
	}
	if (spend.reason === 'checkpoint-opportunity') {
		const regularPlays = spend.regularPlaysToCheckpoint ?? 0;
		const freeLivesLabel = regularPlays === 1 ? 'Free Live' : 'Free Lives';
		return `Checkpoint opportunity: one Challenge Live plus ${numberFormat.format(regularPlays)} ${freeLivesLabel} can reach ${numberFormat.format(spend.checkpointTarget ?? 0)} Event Pts. Use the Free Lives first; the plan uses Challenge Live bundles sized for this checkpoint.`;
	}
	if (spend.regularPlaysToCheckpoint !== null) {
		const regularPlays = spend.regularPlaysToCheckpoint;
		const freeLivesLabel = regularPlays === 1 ? 'Free Live' : 'Free Lives';
		return `Use ${numberFormat.format(regularPlays)} ${freeLivesLabel} first to reach ${numberFormat.format(spend.checkpointTarget ?? 0)} Event Pts, then use Challenge Live ${spend.plays} time${spend.plays === 1 ? '' : 's'} as CP allows.`;
	}
	if (spend.reason === 'goal') {
		return `Use Challenge Live ${spend.plays} time${spend.plays === 1 ? '' : 's'} to reach both goals, including CP earned from funded daily skips and planned Free Lives.`;
	}
	if (spend.reason === 'threshold') {
		return `The projected CP balance reaches the ${numberFormat.format(challengeSpendThreshold)} CP threshold. Use Challenge Live ${spend.plays} time${spend.plays === 1 ? '' : 's'}.`;
	}
	if (spend.reason === 'checkpoint') {
		return `Below the CP threshold, but Challenge Live ${spend.plays} time${spend.plays === 1 ? '' : 's'} can reach the next fixed or selected reward checkpoint.`;
	}
	if (spend.reason === 'insufficient') {
		return `The current and projected CP balance does not cover one Challenge Live at ${numberFormat.format(CHALLENGE_POINTS_PER_LIVE * challengeLivesPerPlay)} CP.`;
	}
	return `Save your CP for now. Consider spending at ${numberFormat.format(challengeSpendThreshold)} CP or when a Challenge Live reaches a checkpoint.`;
}

interface FlameAdviceInput {
	result: Extract<CalculationResult, { ok: true }>;
	inputs: Pick<
		PlanInputs,
		'targetPoints' | 'currentFlames' | 'flamesPerPlay' | 'flamesGainedPerDay' | 'adsPerDay'
	>;
	badgeTarget: number;
	daysRemaining: number;
	naturalFlameGainDays: number[];
	adResetDays: number[];
	now: number;
}

/** Suggests how to close a flame shortfall, or when both goals will be met. */
export function describeFlameAction({
	result,
	inputs: { targetPoints, currentFlames, flamesPerPlay, flamesGainedPerDay, adsPerDay },
	badgeTarget,
	daysRemaining,
	naturalFlameGainDays,
	adResetDays,
	now
}: FlameAdviceInput): string | null {
	if (typeof targetPoints !== 'number') return null;
	const projection = result.flameProjection;
	if (!projection.canReachWithFlames) {
		const recommendation = recommendFlameUsage(
			projection.additionalFlamesNeeded,
			flamesGainedPerDay,
			adsPerDay,
			naturalFlameGainDays.length,
			adResetDays.length
		);
		if (!recommendation) return null;

		const actions: string[] = [];
		if (recommendation.totalAdditionalAds > 0) {
			const additionalAdsPerReset = recommendation.adsPerDay - adsPerDay;
			actions.push(
				`watch ${numberFormat.format(recommendation.totalAdditionalAds)} additional ads total across ${numberFormat.format(adResetDays.length)} remaining resets (${numberFormat.format(additionalAdsPerReset)} more per reset; ${numberFormat.format(recommendation.adsPerDay)} per reset total)`
			);
		}
		if (recommendation.flamesGainedPerDay > flamesGainedPerDay) {
			actions.push(
				`aim for about ${recommendation.flamesGainedPerDay} natural flames per day by playing before regeneration caps`
			);
		} else if (flamesGainedPerDay > 0 && flamesGainedPerDay <= 30) {
			actions.push(
				`use your ${flamesGainedPerDay} daily natural flames before they cap; do not sacrifice sleep`
			);
		}

		return actions.length > 0 ? `To close the shortfall, ${actions.join(' and ')}.` : null;
	}

	const alreadyReached =
		result.eventCurrency.remaining === 0 && result.eventPoints.remaining === 0;
	if (
		!alreadyReached &&
		(result.eventCurrency.projectedTotal < badgeTarget ||
			result.eventPoints.projectedTotal < targetPoints)
	) {
		return null;
	}

	const completionDays = estimateGoalCompletionDays(
		currentFlames,
		projection.requiredRegularPlays,
		flamesPerPlay,
		projection.flamesUsedForSkips,
		flamesGainedPerDay,
		naturalFlameGainDays.length,
		adResetDays,
		adsPerDay,
		naturalFlameGainDays
	);
	if (completionDays === null || (!alreadyReached && completionDays >= daysRemaining)) {
		return null;
	}
	if (completionDays === 0) {
		return 'Both goals are already met. You can stop playing for these goals now.';
	}
	return `Both goals are estimated to be reached around ${formatDateTimeLabel(now + completionDays * DAY_MILLISECONDS)}. You can stop playing for these goals then.`;
}

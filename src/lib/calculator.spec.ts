import { describe, expect, it } from 'vitest';
import {
	calculateChallengeLiveYields,
	calculateEventPlan,
	calculateFreeLiveYields,
	estimateGoalCompletionDays,
	recommendFlameUsage
} from './calculator';
import type { CalculatorInput } from './calculator';

function sampleInput(): CalculatorInput {
	return {
		daysRemaining: 4,
		flameDays: 4,
		eventCurrency: {
			current: 120,
			target: 501,
			pointsPerPlay: 200,
			pointsPerChallengeLive: 500,
			checkpoints: [300, 100]
		},
		eventPoints: {
			current: 1000,
			target: 5000,
			pointsPerPlay: 2500,
			pointsPerChallengeLive: 1600,
			checkpoints: [3000, 2000]
		},
		challenge: {
			currentPoints: 1600,
			spendThreshold: 1600
		},
		flames: { current: 0, gainedPerDay: 0, adsPerDay: 0, flamesPerPlay: 1, adResetDays: [] },
		skips: { flamesUsed: 0 },
		challengePointsPerRegularPlay: 50
	};
}

describe('skip flame reservation', () => {
	it('accepts any whole flame reservation from zero through 16', () => {
		for (let flamesUsed = 0; flamesUsed <= 16; flamesUsed += 1) {
			const input = sampleInput();
			input.flames.current = 16;
			input.skips.flamesUsed = flamesUsed;
			expect(calculateEventPlan(input).ok).toBe(true);
		}

		const input = sampleInput();
		input.skips.flamesUsed = 17;
		expect(calculateEventPlan(input)).toMatchObject({ ok: false });
		input.skips.flamesUsed = -1;
		expect(calculateEventPlan(input)).toMatchObject({ ok: false });
	});

	it('reserves the exact flame amount without adding skip yields or playtime', () => {
		const input = sampleInput();
		input.daysRemaining = 1;
		input.flameDays = 0;
		input.eventCurrency.current = 0;
		input.eventCurrency.target = 14;
		input.eventCurrency.pointsPerPlay = 1;
		input.eventCurrency.pointsPerChallengeLive = 100;
		input.eventCurrency.checkpoints = [];
		input.eventPoints.current = 0;
		input.eventPoints.target = 14;
		input.eventPoints.pointsPerPlay = 1;
		input.eventPoints.pointsPerChallengeLive = 100;
		input.eventPoints.checkpoints = [];
		input.challenge.currentPoints = 0;
		input.challengePointsPerRegularPlay = 0;
		input.flames = {
			current: 10,
			gainedPerDay: 0,
			adsPerDay: 0,
			flamesPerPlay: 1,
			adResetDays: []
		};
		input.skips.flamesUsed = 10;

		const result = calculateEventPlan(input);

		expect(result.ok).toBe(true);
		if (!result.ok) return;
		expect(result.flameProjection).toMatchObject({
			baseFlamesAvailable: 10,
			flamesUsedForSkips: 10,
			totalAvailable: 0,
			regularPlayCapacity: 0,
			plannedRegularPlays: 0
		});
		expect(result.eventPoints.projectedTotal).toBe(0);
		expect(result.eventCurrency.projectedTotal).toBe(0);
		expect(result.challengeSpend.pointsAvailable).toBe(0);
		expect(result.timeline).toHaveLength(2);
	});

	it('deducts selected skip flames before calculating regular-live capacity', () => {
		const input = sampleInput();
		input.daysRemaining = 1;
		input.flameDays = 0;
		input.eventCurrency.current = 0;
		input.eventCurrency.target = 14;
		input.eventCurrency.pointsPerPlay = 1;
		input.eventCurrency.pointsPerChallengeLive = 100;
		input.eventCurrency.checkpoints = [];
		input.eventPoints.current = 0;
		input.eventPoints.target = 14;
		input.eventPoints.pointsPerPlay = 1;
		input.eventPoints.pointsPerChallengeLive = 100;
		input.eventPoints.checkpoints = [];
		input.challenge.currentPoints = 0;
		input.challengePointsPerRegularPlay = 0;
		input.flames = {
			current: 50,
			gainedPerDay: 0,
			adsPerDay: 0,
			flamesPerPlay: 3,
			adResetDays: []
		};
		input.skips.flamesUsed = 13;

		const result = calculateEventPlan(input);

		expect(result.ok).toBe(true);
		if (!result.ok) return;
		expect(result.flameProjection).toMatchObject({
			baseFlamesAvailable: 50,
			flamesUsedForSkips: 13,
			totalAvailable: 37,
			regularPlayCapacity: 12,
			plannedRegularPlays: 12
		});
		expect(result.eventPoints.projectedTotal).toBe(12);
		expect(result.eventCurrency.projectedTotal).toBe(12);
	});
});

describe('flame guidance', () => {
	it('recommends the minimum added ads that covers the current flame shortfall', () => {
		expect(recommendFlameUsage(46, 30, 0, 7, 7)).toEqual({
			flamesGainedPerDay: 30,
			adsPerDay: 1
		});
	});

	it('combines the maximum ad rate with up to 30 natural flames per day when needed', () => {
		expect(recommendFlameUsage(200, 10, 0, 5, 5)).toEqual({
			flamesGainedPerDay: 30,
			adsPerDay: 2
		});
		expect(recommendFlameUsage(201, 10, 0, 5, 5)).toBeNull();
	});

	it('estimates when flames can fund regular plays and a skip flame reserve', () => {
		expect(estimateGoalCompletionDays(2, 4, 3, 10, 3, 4, [0.5], 1)).toBe(4);
		expect(estimateGoalCompletionDays(22, 4, 3, 10, 0, 0, [], 0)).toBe(0);
		expect(estimateGoalCompletionDays(0, 4, 3, 10, 0, 0, [], 0)).toBeNull();
	});
});

describe('rank-based live yields', () => {
	it('uses the supplied free-live base values and keeps CP bonus-independent', () => {
		expect(
			calculateFreeLiveYields({
				rank: 'SS',
				characterBonusPercent: 0,
				snapshotBonusPercent: 0,
				flamesPerPlay: 1
			})
		).toEqual({
			ok: true,
			yields: {
				eventPointsPerPlay: 500,
				badgesPerPlay: 600,
				challengePointsPerPlay: 50
			}
		});

		expect(
			calculateFreeLiveYields({
				rank: 'SS',
				characterBonusPercent: 286,
				snapshotBonusPercent: 286,
				flamesPerPlay: 2
			})
		).toEqual({
			ok: true,
			yields: {
				eventPointsPerPlay: 3860,
				badgesPerPlay: 4632,
				challengePointsPerPlay: 100
			}
		});
	});

	it('applies character and snapshot bonuses independently and scales by flames per play', () => {
		expect(
			calculateFreeLiveYields({
				rank: 'B',
				characterBonusPercent: 100,
				snapshotBonusPercent: 100,
				flamesPerPlay: 3
			})
		).toEqual({
			ok: true,
			yields: {
				eventPointsPerPlay: 1050,
				badgesPerPlay: 1260,
				challengePointsPerPlay: 75
			}
		});

		expect(
			calculateFreeLiveYields({
				rank: 'B',
				characterBonusPercent: 100,
				snapshotBonusPercent: 0,
				flamesPerPlay: 3
			})
		).toMatchObject({
			ok: true,
			yields: { eventPointsPerPlay: 1050, badgesPerPlay: 630, challengePointsPerPlay: 75 }
		});
	});

	it('applies character and snapshot bonuses independently to challenge-live rewards', () => {
		expect(
			calculateChallengeLiveYields({
				rank: 'B',
				characterBonusPercent: 100,
				snapshotBonusPercent: 100
			})
		).toEqual({
			ok: true,
			yields: { eventPointsPerLive: 5500, badgesPerLive: 6800 }
		});

		expect(
			calculateChallengeLiveYields({
				rank: 'SS',
				characterBonusPercent: 286,
				snapshotBonusPercent: 286
			})
		).toEqual({
			ok: true,
			yields: { eventPointsPerLive: 21230, badgesPerLive: 21809 }
		});
	});
});

describe('calculateEventPlan', () => {
	it('calculates both tracks and spends only the challenge lives needed to reach both goals', () => {
		const result = calculateEventPlan(sampleInput());

		expect(result).toMatchObject({
			ok: true,
			eventCurrency: {
				remaining: 381,
				requiredPerDay: 96,
				estimatedRegularPlays: 2,
				projectedTotal: 1620,
				checkpoints: [100, 300]
			},
			eventPoints: {
				remaining: 4000,
				requiredPerDay: 1000,
				estimatedRegularPlays: 2,
				projectedTotal: 5800,
				checkpoints: [2000, 3000]
			},
			challengeSpend: {
				runs: 3,
				pointsEarnedFromRegularPlays: 0,
				pointsAvailable: 1600,
				pointsSpent: 600,
				pointsLeft: 1000,
				reason: 'goal'
			},
			flameProjection: {
				requiredRegularPlays: 0,
				plannedRegularPlays: 0,
				canReachWithFlames: true
			}
		});

		if (result.ok) {
			expect(result.timeline.at(-1)).toEqual({
				timeDays: 4,
				eventPoints: result.eventPoints.projectedTotal,
				eventBadges: result.eventCurrency.projectedTotal,
				challengePoints: result.challengeSpend.pointsLeft,
				action: 'end',
				playNumber: null
			});
		}
	});

	it('records each live as a separate timeline step', () => {
		const result = calculateEventPlan(sampleInput());

		expect(result.ok).toBe(true);
		if (!result.ok) return;
		expect(result.timeline.map(({ action }) => action)).toEqual([
			'start',
			'challenge-live',
			'challenge-live',
			'challenge-live',
			'end'
		]);
		expect(result.timeline.map(({ challengePoints }) => challengePoints)).toEqual([
			1600, 1400, 1200, 1000, 1000
		]);
	});

	it('spends below the threshold when a whole challenge live reaches a checkpoint', () => {
		const input = sampleInput();
		input.challenge.currentPoints = 1000;
		input.eventPoints.target = 100000;

		const result = calculateEventPlan(input);

		expect(result.ok).toBe(true);
		if (!result.ok) return;
		expect(result.challengeSpend).toMatchObject({
			runs: 1,
			pointsSpent: 200,
			pointsLeft: 800,
			reason: 'checkpoint'
		});
	});

	it('uses the threshold to spend affordable whole lives when goals remain out of reach', () => {
		const input = sampleInput();
		input.eventCurrency.target = 10000;
		input.eventPoints.target = 100000;

		const result = calculateEventPlan(input);

		expect(result.ok).toBe(true);
		if (!result.ok) return;
		expect(result.challengeSpend).toMatchObject({
			runs: 8,
			pointsSpent: 1600,
			pointsLeft: 0,
			reason: 'threshold'
		});
	});

	it('preserves challenge points below the threshold when no checkpoint is reachable', () => {
		const input = sampleInput();
		input.challenge.currentPoints = 400;
		input.eventCurrency.target = 10000;
		input.eventCurrency.checkpoints = [6000];
		input.eventPoints.target = 10000;
		input.eventPoints.checkpoints = [6000];

		const result = calculateEventPlan(input);

		expect(result.ok).toBe(true);
		if (!result.ok) return;
		expect(result.challengeSpend).toMatchObject({
			runs: 0,
			pointsSpent: 0,
			pointsLeft: 400,
			reason: 'save'
		});
	});

	it('counts regular-live CP, two ads per day, and the minimum regular lives needed', () => {
		const input = sampleInput();
		input.daysRemaining = 2;
		input.flameDays = 2;
		input.eventCurrency.target = 1000;
		input.eventCurrency.checkpoints = [];
		input.eventPoints.target = 10000;
		input.eventPoints.checkpoints = [];
		input.challenge.currentPoints = 0;
		input.flames = {
			current: 2,
			gainedPerDay: 3,
			adsPerDay: 2,
			flamesPerPlay: 1,
			adResetDays: [0.5, 1.5]
		};

		const result = calculateEventPlan(input);

		expect(result.ok).toBe(true);
		if (!result.ok) return;
		expect(result.flameProjection).toMatchObject({
			flamesFromAds: 40,
			challengePointsPerDay: 1150,
			regularPlaysAvailableToday: 25,
			totalAvailable: 48,
			requiredRegularPlays: 4,
			plannedRegularPlays: 4,
			flamesRequired: 4,
			regularPlayCapacity: 48,
			additionalFlamesNeeded: 0,
			canReachWithFlames: true
		});
		expect(result.challengeSpend).toMatchObject({
			pointsEarnedFromRegularPlays: 200,
			pointsAvailable: 200,
			runs: 1,
			pointsSpent: 200,
			pointsLeft: 0,
			reason: 'goal'
		});
	});

	it('counts ads only at reset times that fall before the event ends', () => {
		const input = sampleInput();
		input.flames = {
			current: 0,
			gainedPerDay: 0,
			adsPerDay: 2,
			flamesPerPlay: 1,
			adResetDays: [0.5]
		};
		input.eventCurrency.target = input.eventCurrency.current;
		input.eventCurrency.checkpoints = [];
		input.eventPoints.target = input.eventPoints.current;
		input.eventPoints.checkpoints = [];

		const result = calculateEventPlan(input);

		expect(result.ok).toBe(true);
		if (!result.ok) return;
		expect(result.flameProjection).toMatchObject({
			flamesFromAds: 20,
			totalAvailable: 20,
			regularPlaysAvailableToday: 20
		});
	});

	it('holds CP while free lives can reach the next Event PT checkpoint today', () => {
		const input = sampleInput();
		input.eventPoints.current = 74000;
		input.eventPoints.target = 75000;
		input.eventPoints.pointsPerPlay = 250;
		input.eventPoints.pointsPerChallengeLive = 1600;
		input.eventPoints.checkpoints = [];
		input.challenge.currentPoints = 200;
		input.flames = { current: 0, gainedPerDay: 4, adsPerDay: 0, flamesPerPlay: 1, adResetDays: [] };

		const result = calculateEventPlan(input);

		expect(result.ok).toBe(true);
		if (!result.ok) return;
		expect(result.flameProjection.plannedRegularPlays).toBe(4);
		expect(result.challengeSpend).toMatchObject({
			runs: 0,
			checkpointTarget: 75000,
			regularPlaysToCheckpoint: 4,
			pointsLeft: 400,
			reason: 'wait-for-checkpoint'
		});
	});

	it("suggests one challenge live with today's free lives when they can reach the next checkpoint", () => {
		const input = sampleInput();
		input.eventPoints.current = 74000;
		input.eventPoints.target = 100000;
		input.eventPoints.pointsPerPlay = 200;
		input.eventPoints.pointsPerChallengeLive = 900;
		input.eventPoints.checkpoints = [75000];
		input.challenge.currentPoints = 0;
		input.challenge.spendThreshold = 10000;
		input.challengePointsPerRegularPlay = 200;
		input.flames = { current: 0, gainedPerDay: 1, adsPerDay: 0, flamesPerPlay: 1, adResetDays: [] };

		const result = calculateEventPlan(input);

		expect(result.ok).toBe(true);
		if (!result.ok) return;
		expect(result.flameProjection.plannedRegularPlays).toBeGreaterThanOrEqual(1);
		expect(result.challengeSpend).toMatchObject({
			runs: 1,
			checkpointTarget: 75000,
			regularPlaysToCheckpoint: 1,
			pointsSpent: 200,
			reason: 'checkpoint-opportunity'
		});
	});

	it('reports a flame shortfall and rejects more than two ads per day', () => {
		const input = sampleInput();
		input.challenge.currentPoints = 0;
		input.flames = { current: 0, gainedPerDay: 0, adsPerDay: 0, flamesPerPlay: 1, adResetDays: [] };

		const shortfall = calculateEventPlan(input);

		expect(shortfall.ok).toBe(true);
		if (!shortfall.ok) return;
		expect(shortfall.flameProjection).toMatchObject({
			requiredRegularPlays: 2,
			additionalFlamesNeeded: 2,
			canReachWithFlames: false
		});

		input.flames.adsPerDay = 3;
		expect(calculateEventPlan(input)).toMatchObject({ ok: false });
	});

	it('accepts fractional days from a date/time deadline for pace calculations', () => {
		const input = sampleInput();
		input.daysRemaining = 0.5;
		input.flameDays = 0;
		input.eventCurrency.current = input.eventCurrency.target;
		input.eventPoints.current = 1000;

		const result = calculateEventPlan(input);

		expect(result.ok).toBe(true);
		if (!result.ok) return;
		expect(result.eventPoints.requiredPerDay).toBe(8000);
	});

	it('spends challenge points only in whole 200-point lives', () => {
		const input = sampleInput();
		input.challenge.currentPoints = 399;
		input.challenge.spendThreshold = 200;
		input.eventCurrency.target = 10000;
		input.eventCurrency.checkpoints = [6000];
		input.eventPoints.target = 10000;
		input.eventPoints.checkpoints = [6000];

		const result = calculateEventPlan(input);

		expect(result.ok).toBe(true);
		if (!result.ok) return;
		expect(result.challengeSpend).toMatchObject({
			runs: 1,
			pointsSpent: 200,
			pointsLeft: 199,
			reason: 'threshold'
		});
	});

	it('rejects projected event totals outside the safe whole-number range', () => {
		const input = sampleInput();
		input.eventCurrency.current = 100;
		input.eventCurrency.target = Number.MAX_SAFE_INTEGER;
		input.eventCurrency.pointsPerChallengeLive = Number.MAX_SAFE_INTEGER;
		input.eventPoints.target = 1;
		input.eventPoints.current = 0;
		input.eventPoints.checkpoints = [];
		input.challenge.currentPoints = 200;

		expect(calculateEventPlan(input)).toMatchObject({
			ok: false,
			error: 'The projected event totals exceed the supported whole-number range.'
		});
	});

	it('rejects duplicate, excessive, and invalid checkpoints', () => {
		const input = sampleInput();
		input.eventCurrency.checkpoints = [100, 100];
		expect(calculateEventPlan(input)).toMatchObject({ ok: false });

		input.eventCurrency.checkpoints = [1, 2, 3, 4, 5, 6];
		expect(calculateEventPlan(input)).toMatchObject({ ok: false });

		input.eventCurrency.checkpoints = [501];
		expect(calculateEventPlan(input)).toMatchObject({ ok: false });
	});
});

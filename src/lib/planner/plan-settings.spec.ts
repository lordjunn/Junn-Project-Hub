import { describe, expect, it } from 'vitest';
import {
	createPlanInputs,
	planFingerprint,
	planInputsFromSavedPlan,
	uniquePlanCopyName
} from './plan-settings';
import type { SavedPlan } from './plan-settings';

const now = new Date(2027, 0, 4, 10, 17).getTime();

const savedPlan: SavedPlan = {
	id: 'plan-1',
	name: 'Alpha',
	createdAt: new Date(now),
	updatedAt: null,
	currentPoints: 1000,
	targetPoints: 900000,
	timeMode: 'days',
	deadlineAt: null,
	daysRemaining: 5,
	regularCharacterBonusPercent: 120,
	regularSnapshotBonusPercent: 80,
	regularScoreRank: 'S',
	flamesPerPlay: 2,
	currentBadges: 500,
	targetBadges: 75000,
	badgeRewards: [{ name: 'Character', badgesPerItem: 75000, quantity: 1 }],
	challengeCharacterBonusPercent: 130,
	challengeSnapshotBonusPercent: 90,
	challengeScoreRank: 'A',
	currentChallengePoints: 900,
	challengeSpendThreshold: 1200,
	challengeLivesPerPlay: 4,
	currentFlames: 40,
	flamesGainedPerDay: 25,
	adsPerDay: 2,
	skipFlamesPerDay: 6
};

describe('createPlanInputs', () => {
	it('starts in days mode with a deadline one default period away', () => {
		const inputs = createPlanInputs(now, null);
		expect(inputs.timeMode).toBe('days');
		expect(inputs.deadline).toBe('2027-01-11T10:17');
		expect(inputs.rewards).toHaveLength(1);
	});

	it('uses a running event end as the deadline', () => {
		const inputs = createPlanInputs(now, new Date(2027, 0, 9, 9).getTime());
		expect(inputs.timeMode).toBe('deadline');
		expect(inputs.deadline).toBe('2027-01-09T09:00');
	});
});

describe('planInputsFromSavedPlan', () => {
	it('copies saved values and restores the quick-add preset', () => {
		const inputs = planInputsFromSavedPlan(savedPlan, '2027-02-01T09:00');
		expect(inputs).toMatchObject({ targetPoints: 900000, daysRemaining: 5, skipFlamesPerDay: 6 });
		expect(inputs.rewards[0].presetId).toBe('character');
		expect(inputs.deadline).toBe('2027-02-01T09:00');
	});

	it('restores a saved deadline', () => {
		const deadlineAt = new Date(2027, 0, 8, 21).getTime();
		const plan: SavedPlan = { ...savedPlan, timeMode: 'deadline', deadlineAt };
		expect(planInputsFromSavedPlan(plan, '').deadline).toBe('2027-01-08T21:00');
	});

	it('shows one blank row when no rewards were saved', () => {
		const inputs = planInputsFromSavedPlan({ ...savedPlan, badgeRewards: [] }, '');
		expect(inputs.rewards).toEqual([{ name: '', badgesPerItem: undefined, quantity: undefined }]);
	});
});

describe('planFingerprint', () => {
	const inputs = planInputsFromSavedPlan(savedPlan, '2027-02-01T09:00');
	const original = planFingerprint('Alpha', inputs);

	it.each([
		['a number', { currentFlames: 41 }],
		['a rank', { regularScoreRank: 'SS' as const }],
		['the target', { targetPoints: undefined }],
		['the active time field', { daysRemaining: 6 }],
		['the time mode', { timeMode: 'deadline' as const }],
		['a reward', { rewards: [{ ...inputs.rewards[0], quantity: 2 }] }]
	])('changes with %s', (_, change) => {
		expect(planFingerprint('Alpha', { ...inputs, ...change })).not.toBe(original);
	});

	it('ignores the inactive time field, preset markers and spaces around the name', () => {
		expect(
			planFingerprint(' Alpha ', {
				...inputs,
				deadline: '2027-03-01T09:00',
				rewards: [{ ...inputs.rewards[0], presetId: undefined }]
			})
		).toBe(original);
	});
});

describe('uniquePlanCopyName', () => {
	it('numbers copies until the name is free, ignoring case', () => {
		expect(uniquePlanCopyName('Alpha', [{ name: 'Alpha' }])).toBe('Alpha copy');
		expect(
			uniquePlanCopyName('Alpha', [{ name: 'ALPHA COPY' }, { name: ' Alpha copy 2 ' }])
		).toBe('Alpha copy 3');
	});
});

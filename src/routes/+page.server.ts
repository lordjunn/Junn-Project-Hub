import { env } from 'cloudflare:workers';
import { fail, redirect } from '@sveltejs/kit';
import { and, desc, eq } from 'drizzle-orm';
import type { Actions, PageServerLoad } from './$types';
import {
	calculateChallengeLiveYields,
	calculateFreeLiveYields,
	EVENT_CHARACTER_REWARD_POINTS,
	EVENT_PT_TARGETS,
	MAX_ADS_PER_DAY,
	CHALLENGE_LIVES_PER_PLAY_OPTIONS,
	SCORE_RANKS
} from '#lib/calculator.ts';
import type { BadgeReward, ScoreRank, TimeMode } from '#lib/calculator.ts';
import { plan } from '#lib/server/db/schema.ts';
import { getDb } from '#lib/server/db/index.ts';
import { findCurrentHaneokaEvent } from '#lib/server/haneoka-event.ts';

function readInteger(
	formData: FormData,
	name: string,
	minimum: number,
	maximum = Number.MAX_SAFE_INTEGER
): number | null {
	const value = formData.get(name);
	if (typeof value !== 'string' || !/^\d+$/.test(value)) {
		return null;
	}

	const parsed = Number(value);
	return Number.isSafeInteger(parsed) && parsed >= minimum && parsed <= maximum ? parsed : null;
}

function readScoreRank(formData: FormData, name: string): ScoreRank | null {
	const value = formData.get(name);
	return typeof value === 'string' && (SCORE_RANKS as readonly string[]).includes(value)
		? (value as ScoreRank)
		: null;
}

function readBadgeRewards(formData: FormData): BadgeReward[] | null {
	const names = formData.getAll('rewardName');
	const costs = formData.getAll('badgesPerItem');
	const quantities = formData.getAll('rewardQuantity');
	if (names.length > 20 || names.length !== costs.length || names.length !== quantities.length) {
		return null;
	}

	const rewards: BadgeReward[] = [];
	let totalBadges = 0;

	for (let index = 0; index < names.length; index += 1) {
		const name = names[index];
		const cost = costs[index];
		const quantity = quantities[index];
		if (typeof name !== 'string' || typeof cost !== 'string' || typeof quantity !== 'string') {
			return null;
		}

		const trimmedName = name.trim();
		if (trimmedName.length === 0 && cost.length === 0 && quantity.length === 0) {
			continue;
		}

		const badgesPerItem = /^\d+$/.test(cost) ? Number(cost) : NaN;
		const rewardQuantity = /^\d+$/.test(quantity) ? Number(quantity) : NaN;
		if (
			trimmedName.length === 0 ||
			trimmedName.length > 80 ||
			!Number.isSafeInteger(badgesPerItem) ||
			badgesPerItem < 1 ||
			!Number.isSafeInteger(rewardQuantity) ||
			rewardQuantity < 1 ||
			!Number.isSafeInteger(badgesPerItem * rewardQuantity)
		) {
			return null;
		}

		totalBadges += badgesPerItem * rewardQuantity;
		if (!Number.isSafeInteger(totalBadges)) {
			return null;
		}

		rewards.push({ name: trimmedName, badgesPerItem, quantity: rewardQuantity });
	}

	return rewards;
}

async function hasPlanNameConflict(
	userId: string,
	name: string,
	exceptPlanId: string | null = null
): Promise<boolean> {
	const savedPlans = await getDb(env.DB)
		.select({ id: plan.id, name: plan.name })
		.from(plan)
		.where(eq(plan.userId, userId));
	const normalizedName = name.trim().toLowerCase();
	return savedPlans.some(
		(savedPlan) =>
			savedPlan.id !== exceptPlanId && savedPlan.name.trim().toLowerCase() === normalizedName
	);
}

export const load: PageServerLoad = async ({ locals, url, fetch }) => {
	let eventDeadline: Awaited<ReturnType<typeof findCurrentHaneokaEvent>> = null;
	let eventLookupError: string | null = null;
	try {
		eventDeadline = await findCurrentHaneokaEvent(fetch);
	} catch (error) {
		console.error('Failed to check Haneoka event dates.', error);
		eventLookupError =
			'Could not check the current event date on Haneoka.org. Set the event end date manually.';
	}

	const savedPlans = locals.user
		? await getDb(env.DB)
				.select({
					id: plan.id,
					name: plan.name,
					createdAt: plan.createdAt,
					updatedAt: plan.updatedAt,
					currentPoints: plan.currentPoints,
					targetPoints: plan.targetPoints,
					timeMode: plan.timeMode,
					deadlineAt: plan.deadlineAt,
					regularEventBonusPercent: plan.regularEventBonusPercent,
					regularCharacterBonusPercent: plan.regularCharacterBonusPercent,
					regularSnapshotBonusPercent: plan.regularSnapshotBonusPercent,
					regularScoreRank: plan.regularScoreRank,
					currentBadges: plan.currentBadges,
					targetBadges: plan.targetBadges,
					badgeRewards: plan.badgeRewards,
					challengeEventBonusPercent: plan.challengeEventBonusPercent,
					challengeCharacterBonusPercent: plan.challengeCharacterBonusPercent,
					challengeSnapshotBonusPercent: plan.challengeSnapshotBonusPercent,
					challengeScoreRank: plan.challengeScoreRank,
					daysRemaining: plan.daysRemaining,
					currentChallengePoints: plan.currentChallengePoints,
					challengeSpendThreshold: plan.challengeSpendThreshold,
					challengeLivesPerPlay: plan.challengeLivesPerPlay,
					currentFlames: plan.currentFlames,
					flamesGainedPerDay: plan.flamesGainedPerDay,
					adsPerDay: plan.adsPerDay,
					flamesPerPlay: plan.flamesPerPlay,
					skipFlamesPerDay: plan.skipFlamesPerDay
				})
				.from(plan)
				.where(eq(plan.userId, locals.user.id))
				.orderBy(desc(plan.createdAt))
		: [];

	return {
		user: locals.user ? { id: locals.user.id, name: locals.user.name } : null,
		plans: savedPlans,
		eventDeadline,
		eventLookupError,
		saved: url.searchParams.get('saved') === '1',
		updated: url.searchParams.get('updated') === '1',
		renamed: url.searchParams.get('renamed') === '1'
	};
};

export const actions: Actions = {
	save: async ({ locals, request }) => {
		if (!locals.user) {
			return redirect(303, '/account');
		}

		const formData = await request.formData();
		const name = formData.get('name');
		const planIdValue = formData.get('planId');
		if (
			planIdValue !== null &&
			(typeof planIdValue !== 'string' || planIdValue.length === 0 || planIdValue.length > 80)
		) {
			return fail(400, { saveError: 'Choose a valid saved plan to update.' });
		}
		const planId = typeof planIdValue === 'string' ? planIdValue : null;
		const currentPoints = readInteger(formData, 'currentPoints', 0);
		const targetPoints = readInteger(formData, 'targetPoints', 1);
		const timeModeValue = formData.get('timeMode');
		const timeMode: TimeMode | null =
			timeModeValue === 'days' || timeModeValue === 'deadline' ? timeModeValue : null;
		const submittedDaysRemaining = readInteger(formData, 'daysRemaining', 0);
		const deadlineAt =
			timeMode === 'deadline' ? readInteger(formData, 'deadlineAt', 1) : null;
		const regularCharacterBonusPercent = readInteger(
			formData,
			'regularCharacterBonusPercent',
			0
		);
		const regularSnapshotBonusPercent = readInteger(
			formData,
			'regularSnapshotBonusPercent',
			0
		);
		const regularScoreRank = readScoreRank(formData, 'regularScoreRank');
		const currentBadges = readInteger(formData, 'currentBadges', 0);
		const challengeCharacterBonusPercent = readInteger(
			formData,
			'challengeCharacterBonusPercent',
			0
		);
		const challengeSnapshotBonusPercent = readInteger(
			formData,
			'challengeSnapshotBonusPercent',
			0
		);
		const challengeScoreRank = readScoreRank(formData, 'challengeScoreRank');
		const currentChallengePoints = readInteger(formData, 'currentChallengePoints', 0);
		const challengeSpendThreshold = readInteger(formData, 'challengeSpendThreshold', 1);
		const challengeLivesPerPlay = readInteger(formData, 'challengeLivesPerPlay', 1, 8);
		const currentFlames = readInteger(formData, 'currentFlames', 0);
		const flamesGainedPerDay = readInteger(formData, 'flamesGainedPerDay', 0);
		const adsPerDay = readInteger(formData, 'adsPerDay', 0, MAX_ADS_PER_DAY);
		const flamesPerPlay = readInteger(formData, 'flamesPerPlay', 1);
		const skipFlamesPerDay = readInteger(formData, 'skipFlamesPerDay', 0, 16);
		const badgeRewards = readBadgeRewards(formData);
		const regularYields =
			regularScoreRank === null ||
			flamesPerPlay === null ||
			regularCharacterBonusPercent === null ||
			regularSnapshotBonusPercent === null
				? null
				: calculateFreeLiveYields({
						rank: regularScoreRank,
						characterBonusPercent: regularCharacterBonusPercent,
						snapshotBonusPercent: regularSnapshotBonusPercent,
						flamesPerPlay
					});
		const challengeYields =
			challengeScoreRank === null ||
			challengeCharacterBonusPercent === null ||
			challengeSnapshotBonusPercent === null
				? null
				: calculateChallengeLiveYields({
						rank: challengeScoreRank,
						characterBonusPercent: challengeCharacterBonusPercent,
						snapshotBonusPercent: challengeSnapshotBonusPercent
					});
		const targetBadges = badgeRewards?.reduce(
			(total, reward) => total + reward.badgesPerItem * reward.quantity,
			0
		);
		const targetIsKnown =
			targetPoints !== null &&
			(EVENT_PT_TARGETS as readonly number[]).includes(targetPoints);
		const deadlineIsValid =
			timeMode !== 'deadline' || (deadlineAt !== null && deadlineAt > Date.now());
		const daysRemaining =
			timeMode === 'deadline' && deadlineAt !== null
				? Math.ceil((deadlineAt - Date.now()) / 86400000)
				: submittedDaysRemaining;

		if (
			typeof name !== 'string' ||
			name.trim().length === 0 ||
			name.trim().length > 80 ||
			currentPoints === null ||
			targetPoints === null ||
			!targetIsKnown ||
			timeMode === null ||
			submittedDaysRemaining === null ||
			!deadlineIsValid ||
			daysRemaining === null ||
			regularCharacterBonusPercent === null ||
			regularSnapshotBonusPercent === null ||
			regularScoreRank === null ||
			currentBadges === null ||
			challengeCharacterBonusPercent === null ||
			challengeSnapshotBonusPercent === null ||
			challengeScoreRank === null ||
			currentChallengePoints === null ||
			challengeSpendThreshold === null ||
			challengeLivesPerPlay === null ||
			!CHALLENGE_LIVES_PER_PLAY_OPTIONS.includes(
				challengeLivesPerPlay as (typeof CHALLENGE_LIVES_PER_PLAY_OPTIONS)[number]
			) ||
			currentFlames === null ||
			flamesGainedPerDay === null ||
			adsPerDay === null ||
			flamesPerPlay === null ||
			skipFlamesPerDay === null ||
			badgeRewards === null ||
			regularYields?.ok !== true ||
			challengeYields?.ok !== true ||
			targetBadges === undefined ||
			!Number.isSafeInteger(targetBadges)
		) {
			return fail(400, {
				saveError: 'Enter a plan name and valid event, time, reward, flame, and bonus values.'
			});
		}

		if (await hasPlanNameConflict(locals.user.id, name.trim(), planId)) {
			return fail(409, { saveError: 'A saved plan already uses that name. Choose a unique name.' });
		}

		const eventPointCheckpoints = EVENT_CHARACTER_REWARD_POINTS.filter(
			(value) => value <= targetPoints
		);

		const values = {
			name: name.trim(),
			currentPoints,
			targetPoints,
			timeMode,
			deadlineAt,
			daysRemaining,
			pointsPerPlay: regularYields.yields.eventPointsPerPlay,
			regularEventBonusPercent: regularCharacterBonusPercent,
			regularCharacterBonusPercent,
			regularSnapshotBonusPercent,
			regularScoreRank,
			eventPointCheckpoints,
			currentBadges,
			targetBadges,
			badgesPerPlay: regularYields.yields.badgesPerPlay,
			badgeRewards,
			challengeEventBonusPercent: challengeCharacterBonusPercent,
			challengeCharacterBonusPercent,
			challengeSnapshotBonusPercent,
			challengeScoreRank,
			pointsPerChallengeLive: challengeYields.yields.eventPointsPerLive,
			badgesPerChallengeLive: challengeYields.yields.badgesPerLive,
			currentChallengePoints,
			challengeSpendThreshold,
			challengeLivesPerPlay,
			currentFlames,
			flamesGainedPerDay,
			adsPerDay,
			flamesPerPlay,
			skipFlamesPerDay
		};
		const database = getDb(env.DB);
		if (planId !== null) {
			const updated = await database
				.update(plan)
				.set({ ...values, updatedAt: new Date() })
				.where(and(eq(plan.id, planId), eq(plan.userId, locals.user.id)))
				.returning({ id: plan.id });
			if (updated.length === 0) {
				return fail(404, { saveError: 'That saved plan was not found.' });
			}
			return { updated: true };
		}

		const savedPlanId = crypto.randomUUID();
		await database.insert(plan).values({
			id: savedPlanId,
			userId: locals.user.id,
			...values
		});

		return { saved: true, savedPlanId };
	},

	rename: async ({ locals, request }) => {
		if (!locals.user) {
			return redirect(303, '/account');
		}

		const formData = await request.formData();
		const id = formData.get('id');
		const name = formData.get('name');
		if (
			typeof id !== 'string' ||
			id.length === 0 ||
			id.length > 80 ||
			typeof name !== 'string' ||
			name.trim().length === 0 ||
			name.trim().length > 80
		) {
			return fail(400, { renameError: 'Enter a plan name between 1 and 80 characters.' });
		}

		if (await hasPlanNameConflict(locals.user.id, name.trim(), id)) {
			return fail(409, { renameError: 'Another saved plan already uses that name.' });
		}

		const updated = await getDb(env.DB)
			.update(plan)
			.set({ name: name.trim(), updatedAt: new Date() })
			.where(and(eq(plan.id, id), eq(plan.userId, locals.user.id)))
			.returning({ id: plan.id });
		if (updated.length === 0) {
			return fail(404, { renameError: 'That saved plan was not found.' });
		}

		return redirect(303, '/?renamed=1');
	},

	delete: async ({ locals, request }) => {
		if (!locals.user) {
			return redirect(303, '/account');
		}

		const formData = await request.formData();
		const id = formData.get('id');
		if (typeof id !== 'string' || id.length === 0 || id.length > 80) {
			return fail(400, { saveError: 'Choose a saved plan to delete.' });
		}

		await getDb(env.DB)
			.delete(plan)
			.where(and(eq(plan.id, id), eq(plan.userId, locals.user.id)));

		return redirect(303, '/');
	}
};

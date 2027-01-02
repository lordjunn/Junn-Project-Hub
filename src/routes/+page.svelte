<script lang="ts">
	import { onMount, untrack } from 'svelte';
	import {
		calculateChallengeLiveYields,
		calculateEventPlan,
		calculateFreeLiveYields,
		EVENT_CHARACTER_REWARD_POINTS,
		ESTIMATED_LIVE_DURATION_MINUTES
	} from '#lib/calculator.ts';
	import type { CalculationResult } from '#lib/calculator.ts';
	import ChallengeLiveInputs from '#lib/planner/ChallengeLiveInputs.svelte';
	import EventTargetInputs from '#lib/planner/EventTargetInputs.svelte';
	import FlameInputs from '#lib/planner/FlameInputs.svelte';
	import FreeLiveInputs from '#lib/planner/FreeLiveInputs.svelte';
	import PlanResults from '#lib/planner/PlanResults.svelte';
	import RewardEditor from '#lib/planner/RewardEditor.svelte';
	import SavedPlans from '#lib/planner/SavedPlans.svelte';
	import SavePlanForm from '#lib/planner/SavePlanForm.svelte';
	import {
		DAY_MILLISECONDS,
		getAdResetDays,
		getNaturalFlameGainDays
	} from '#lib/planner/event-schedule.ts';
	import { replaceNumberDefaults } from '#lib/planner/number-inputs.ts';
	import { describeChallengeSpend, describeFlameAction } from '#lib/planner/plan-advice.ts';
	import {
		createPlanInputs,
		planFingerprint,
		planInputsFromSavedPlan,
		uniquePlanCopyName
	} from '#lib/planner/plan-settings.ts';
	import type { SavedPlan } from '#lib/planner/plan-settings.ts';
	import { readRewardSelection } from '#lib/planner/reward-shop.ts';
	import '#lib/planner/planner.css';
	import type { PageServerData } from './$types';

	let {
		data,
		form
	}: {
		data: PageServerData;
		form?: { saveError?: string; renameError?: string; saved?: boolean; updated?: boolean };
	} = $props();

	const currentEventEndAt = untrack(() =>
		data.eventDeadline?.isCurrent ? data.eventDeadline.endAt : null
	);

	let now = $state(Date.now());
	let inputs = $state(createPlanInputs(Date.now(), currentEventEndAt));
	let planName = $state('Event reward plan');
	let editingPlanId = $state<string | null>(null);
	let loadedPlanFingerprint = $state<string | null>(null);
	let hasPlanChanges = $derived(
		loadedPlanFingerprint !== null && planFingerprint(planName, inputs) !== loadedPlanFingerprint
	);
	let calculatorElement: HTMLElement | undefined;

	function markPlanUnchanged(): void {
		loadedPlanFingerprint = planFingerprint(planName, inputs);
	}

	function confirmDiscardPlanChanges(): boolean {
		return !hasPlanChanges || confirm('Discard your unsaved changes to the loaded plan?');
	}

	function populateSavedPlan(plan: SavedPlan, name: string): void {
		planName = name;
		inputs = planInputsFromSavedPlan(plan, inputs.deadline);
		markPlanUnchanged();
		calculatorElement?.scrollIntoView({ behavior: 'smooth', block: 'start' });
	}

	function loadSavedPlan(plan: SavedPlan): void {
		if (!confirmDiscardPlanChanges()) return;
		editingPlanId = null;
		populateSavedPlan(plan, uniquePlanCopyName(plan.name, data.plans));
	}

	function editSavedPlan(plan: SavedPlan): void {
		if (!confirmDiscardPlanChanges()) return;
		editingPlanId = plan.id;
		populateSavedPlan(plan, plan.name);
	}

	function stopEditingPlan(): void {
		const savedPlan = data.plans.find(({ id }) => id === editingPlanId);
		if (savedPlan) {
			loadSavedPlan(savedPlan);
		} else {
			editingPlanId = null;
			markPlanUnchanged();
		}
	}

	function handlePlanSaved(savedPlanId: string | null): void {
		if (savedPlanId !== null) editingPlanId = savedPlanId;
		markPlanUnchanged();
	}

	onMount(() => {
		const timer = setInterval(() => (now = Date.now()), 60000);
		return () => clearInterval(timer);
	});

	let endTimestamp = $derived(
		inputs.timeMode === 'deadline'
			? Date.parse(inputs.deadline)
			: now + (inputs.daysRemaining ?? NaN) * DAY_MILLISECONDS
	);
	let daysRemaining = $derived(
		inputs.timeMode === 'deadline'
			? (endTimestamp - now) / DAY_MILLISECONDS
			: (inputs.daysRemaining ?? NaN)
	);
	let adResetDays = $derived(getAdResetDays(now, endTimestamp));
	let naturalFlameGainDays = $derived(getNaturalFlameGainDays(now, endTimestamp));
	let regularYields = $derived(
		calculateFreeLiveYields({
			rank: inputs.regularScoreRank,
			characterBonusPercent: inputs.regularCharacterBonusPercent,
			snapshotBonusPercent: inputs.regularSnapshotBonusPercent,
			flamesPerPlay: inputs.flamesPerPlay
		})
	);
	let challengeYields = $derived(
		calculateChallengeLiveYields({
			rank: inputs.challengeScoreRank,
			characterBonusPercent: inputs.challengeCharacterBonusPercent,
			snapshotBonusPercent: inputs.challengeSnapshotBonusPercent
		})
	);

	let rewardSelection = $derived(readRewardSelection(inputs.rewards));
	let eventPointMilestones = $derived.by(() => {
		if (typeof inputs.targetPoints !== 'number') return [];
		const target = inputs.targetPoints;
		return EVENT_CHARACTER_REWARD_POINTS.filter((value) => value <= target).map(
			(value, index) => ({ value, label: `Event SR reward ${index + 1}` })
		);
	});
	let rewardMilestones = $derived.by(() => {
		if (!rewardSelection.ok) return [];
		const milestones: { value: number; label: string }[] = [];
		let cumulative = 0;
		for (const reward of rewardSelection.rewards) {
			cumulative += reward.badgesPerItem * reward.quantity;
			if (cumulative < rewardSelection.target && milestones.length < 5) {
				milestones.push({ value: cumulative, label: reward.name });
			}
		}

		return milestones;
	});

	let result: CalculationResult = $derived.by(() => {
		if (typeof inputs.targetPoints !== 'number' || !Number.isSafeInteger(inputs.targetPoints)) {
			return { ok: false, error: 'Select an Event Pts target from the list.' };
		}
		if (!rewardSelection.ok) return { ok: false, error: rewardSelection.error };
		if (!regularYields.ok) return { ok: false, error: regularYields.error };
		if (!challengeYields.ok) return { ok: false, error: challengeYields.error };
		if (!Number.isFinite(daysRemaining) || daysRemaining < 0) {
			return { ok: false, error: 'Enter a future event end date and time or a non-negative day count.' };
		}
		const eventPointTarget = inputs.targetPoints;

		return calculateEventPlan({
			daysRemaining,
			flameDays: naturalFlameGainDays.length,
			flameGainDays: naturalFlameGainDays,
			eventCurrency: {
				current: inputs.currentBadges,
				target: rewardSelection.target,
				pointsPerPlay: regularYields.yields.badgesPerPlay,
				pointsPerChallengeLive: challengeYields.yields.badgesPerLive,
				checkpoints: rewardMilestones.map(({ value }) => value)
			},
			eventPoints: {
				current: inputs.currentPoints,
				target: eventPointTarget,
				pointsPerPlay: regularYields.yields.eventPointsPerPlay,
				pointsPerChallengeLive: challengeYields.yields.eventPointsPerLive,
				checkpoints: eventPointMilestones
					.filter(({ value }) => value < eventPointTarget)
					.map(({ value }) => value)
			},
			challenge: {
				currentPoints: inputs.currentChallengePoints,
				spendThreshold: inputs.challengeSpendThreshold,
				livesPerPlay: inputs.challengeLivesPerPlay
			},
			flames: {
				current: inputs.currentFlames,
				gainedPerDay: inputs.flamesGainedPerDay,
				adsPerDay: inputs.adsPerDay,
				flamesPerPlay: inputs.flamesPerPlay,
				adResetDays
			},
			skips: {
				flamesPerDay: inputs.skipFlamesPerDay,
				eventPointsPerFlame:
					regularYields.yields.eventPointsPerPlay / inputs.flamesPerPlay,
				eventBadgesPerFlame:
					regularYields.yields.badgesPerPlay / inputs.flamesPerPlay,
				challengePointsPerFlame:
					regularYields.yields.challengePointsPerPlay / inputs.flamesPerPlay
			},
			challengePointsPerRegularPlay: regularYields.yields.challengePointsPerPlay
		});
	});

	let challengeAdvice = $derived(
		result.ok
			? describeChallengeSpend(
					result.challengeSpend,
					inputs.challengeSpendThreshold,
					inputs.challengeLivesPerPlay
				)
			: ''
	);
	let flameActionAdvice = $derived(
		result.ok && rewardSelection.ok
			? describeFlameAction({
					result,
					inputs,
					badgeTarget: rewardSelection.target,
					daysRemaining,
					naturalFlameGainDays,
					adResetDays,
					now
				})
			: null
	);
</script>

<svelte:head>
	<title>Project Hub — Event Pts Calculator</title>
	<meta
		name="description"
		content="A rank- and event-bonus-based BanG Dream! Event Pts, Event Badge, and challenge-point planner."
	/>
</svelte:head>

<main class="shell planner">
	<header class="topbar">
		<a class="brand" href="/">Junn's Workshop</a>
		<nav aria-label="Main navigation">
			<a href="/card-sync">Card sync</a>
			<a href="https://github.com/lordjunn/junn-project-hub">Source</a>
			{#if data.user}
				<a href="/account">{data.user.name}</a>
			{:else}
				<a href="/account">Sign in</a>
			{/if}
		</nav>
	</header>

	<section class="intro">
		<p class="eyebrow">PROJECT 01 · BANG DREAM!</p>
		<h1>Event reward planner</h1>
		<p>
			Compare Event Pts and Event Badge progress over time, estimate challenge point gains, and plan for
			your selected rewards.
		</p>
	</section>

	<section
		class="calculator"
		aria-labelledby="calculator-title"
		bind:this={calculatorElement}
		{@attach replaceNumberDefaults}
	>
		<div class="section-heading">
			<div>
				<p class="eyebrow">YOUR EVENT</p>
				<h2 id="calculator-title">Set your numbers</h2>
				<p class="field-note">
					First digit typed into a number field replaces its current value.
				</p>
			</div>
		</div>
		{#if editingPlanId}
			<p class="edit-notice" role="status">
				Editing “{planName}”. Update the inputs below, then save the changes in the plan summary.
				<button class="text-button" type="button" onclick={stopEditingPlan}>Cancel editing</button>
			</p>
		{/if}

		<EventTargetInputs bind:inputs />
		<FreeLiveInputs bind:inputs {regularYields} />
		<RewardEditor bind:inputs {rewardSelection} />
		<ChallengeLiveInputs bind:inputs {challengeYields} />
		<FlameInputs
			bind:inputs
			{now}
			eventDeadline={data.eventDeadline}
			eventLookupError={data.eventLookupError}
		/>

		<PlanResults
			{inputs}
			{result}
			{rewardSelection}
			{eventPointMilestones}
			{rewardMilestones}
			{daysRemaining}
			{now}
			{challengeAdvice}
			{flameActionAdvice}
		/>

		<p class="assumption">
			Event Pts use the character/point bonus and Event Badges use the snapshot/item bonus; each reward
			rounds down independently. Free Live CP uses the rank's base CP per flame and ignores both
			bonuses. Challenge Live bundles use 200, 400, 800, or 1,600 CP. The selected bundle is preferred;
			smaller bundles can be used to land on a checkpoint or goal. Event Pts and Event Badge rewards
			scale at the same rate per 200 CP. At most one daily skip is available per 3 a.m. MYT reset window;
			funded skips count Event Pts, Event Badges, and CP at the configured Free Live yield per flame.
			Natural flames are counted at 9 a.m. local
			time; ads reset on their schedule. Estimated live time assumes up to
			{ESTIMATED_LIVE_DURATION_MINUTES} minutes for each planned Free Live or Challenge Live.
		</p>

		<SavePlanForm
			signedIn={data.user !== null}
			bind:planName
			{inputs}
			rewards={result.ok && rewardSelection.ok ? rewardSelection.rewards : null}
			{daysRemaining}
			{endTimestamp}
			{editingPlanId}
			unsaved={loadedPlanFingerprint === null || hasPlanChanges}
			saveError={form?.saveError}
			onSaved={handlePlanSaved}
			onStopEditing={stopEditingPlan}
		/>
	</section>

	{#if data.user}
		<SavedPlans
			plans={data.plans}
			saved={data.saved || form?.saved === true}
			updated={data.updated || form?.updated === true}
			renamed={data.renamed}
			renameError={form?.renameError}
			onLoad={loadSavedPlan}
			onEdit={editSavedPlan}
		/>
	{/if}

	<footer>
		<p>Made for fun. Independent fan project; not affiliated with BanG Dream! or its publishers.</p>
		<p>
			References:
			<a href="https://jason122122.github.io/event-calculator/">通常演出預測計算器 by 巧克力</a>
			for calculator reference, and
			<a href="https://haneoka.org/intl/en/live-rewards/">Haneoka.org Live Rewards</a>
			for reward data.
		</p>
	</footer>
</main>

<style>
	:global(*) {
		box-sizing: border-box;
	}

	:global(body) {
		margin: 0;
		background: #f5f4f1;
		color: #211f26;
		font-family:
			Inter, ui-sans-serif, system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif;
	}

	:global(a) {
		color: inherit;
	}

	.shell {
		max-width: 1180px;
		margin: 0 auto;
		padding: 0 24px;
	}

	.topbar,
	nav {
		display: flex;
		align-items: center;
		justify-content: space-between;
		gap: 20px;
	}

	.topbar {
		min-height: 76px;
		border-bottom: 1px solid #dedbe2;
	}

	.brand {
		font-weight: 750;
		text-decoration: none;
		letter-spacing: -0.03em;
	}

	nav {
		justify-content: flex-end;
		font-size: 0.92rem;
	}

	nav a {
		text-decoration-color: #9c79d0;
		text-underline-offset: 3px;
	}

	.intro {
		padding: 64px 0 40px;
		max-width: 720px;
	}

	h1 {
		margin-bottom: 14px;
		font-size: clamp(2.4rem, 8vw, 4.4rem);
		line-height: 1;
		letter-spacing: -0.065em;
	}

	.intro > p:last-child {
		max-width: 650px;
		margin: 0;
		color: #5f5a66;
		font-size: 1.08rem;
		line-height: 1.6;
	}

	.assumption {
		margin: 18px 0 0;
		color: #68636d;
		font-size: 0.88rem;
		line-height: 1.55;
	}

	.edit-notice {
		margin: 0 0 18px;
		padding: 12px 14px;
		border-radius: 10px;
		background: #f0eafa;
		color: #46346a;
	}

	footer {
		padding: 24px 0 44px;
		color: #78737d;
		font-size: 0.8rem;
		line-height: 1.5;
	}

	footer p {
		margin: 0;
	}

	footer p + p {
		margin-top: 8px;
	}

	@media (max-width: 560px) {
		.shell {
			padding: 0 16px;
		}

		.intro {
			padding: 46px 0 30px;
		}

		.topbar {
			gap: 8px;
		}

		nav {
			gap: 12px;
			font-size: 0.82rem;
		}
	}
</style>

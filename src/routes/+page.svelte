<script lang="ts">
	import { onMount, untrack } from 'svelte';
	import {
		calculateChallengeLiveYields,
		calculateEventPlan,
		estimateGoalCompletionDays,
		calculateFreeLiveYields,
		getSkipFlamesUsed,
		getSkipCountFromFlamesUsed,
		recommendFlameUsage,
		CHALLENGE_POINTS_PER_LIVE,
		ESTIMATED_LIVE_DURATION_MINUTES,
		EVENT_CHARACTER_REWARD_POINTS,
		EVENT_PT_TARGETS,
		FLAMES_PER_AD,
		MAX_ADS_PER_DAY,
		SKIP_FLAME_COSTS,
		SCORE_RANKS
	} from '#lib/calculator.ts';
	import type { BadgeReward, CalculationResult, ScoreRank, TimeMode } from '#lib/calculator.ts';
	import ProgressTimeline from '#lib/ProgressTimeline.svelte';
	import type { PageServerData } from './$types';

	interface RewardDraft {
		name: string;
		badgesPerItem: number | undefined;
		quantity: number | undefined;
		presetId?: 'maxedCharacter' | 'character' | 'gachaTickets';
	}

	interface QuickRewardPreset {
		id: NonNullable<RewardDraft['presetId']>;
		label: string;
		reward: RewardDraft;
	}

	type SavedPlan = PageServerData['plans'][number];

	let {
		data,
		form
	}: { data: PageServerData; form?: { saveError?: string; renameError?: string } } = $props();
	const numberFormat = new Intl.NumberFormat('en-US');
	const dailyPointsFormat = new Intl.NumberFormat('en-US', { maximumFractionDigits: 1 });
	const dailyLivesFormat = new Intl.NumberFormat('en-US', { maximumFractionDigits: 1 });
	const dayMilliseconds = 86400000;
	const gameResetOffsetMilliseconds = 8 * 60 * 60 * 1000;
	const gameResetHour = 3;
	const eventSrTargets = new Set<number>(EVENT_CHARACTER_REWARD_POINTS);
	const quickTargetPoints = [75000, 525000, 900000] as const;
	const DEFAULT_SETTINGS = {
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
		currentFlames: 0,
		flamesGainedPerDay: 30,
		adsPerDay: 0,
		canUseSkips: false,
		skipFlamesUsed: 10,
		skipBonusPercent: 100,
		skipSnapshotBonusPercent: 100,
		skipScoreRank: 'B' as ScoreRank,
		defaultBadgeReward: {
			name: 'Max out character',
			badgesPerItem: 475000,
			quantity: 1,
			presetId: 'maxedCharacter' as const
		}
	};
	const quickRewardPresets: QuickRewardPreset[] = [
		{
			id: 'maxedCharacter',
			label: 'Max out character (475k)',
			reward: { name: 'Max out character (75k + 400k)', badgesPerItem: 475000, quantity: 1 }
		},
		{
			id: 'character',
			label: 'Character (75k)',
			reward: { name: 'Character', badgesPerItem: 75000, quantity: 1 }
		},
		{
			id: 'gachaTickets',
			label: 'Gacha tickets x3 (100k each)',
			reward: { name: 'Gacha ticket', badgesPerItem: 100000, quantity: 3 }
		}
	];

	function formatLocalDateTime(timestamp: number): string {
		const date = new Date(timestamp);
		return new Date(timestamp - date.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
	}

	function getNextAdResetTimestamp(timestamp: number): number {
		const gameDate = new Date(timestamp + gameResetOffsetMilliseconds);
		const resetToday =
			Date.UTC(
				gameDate.getUTCFullYear(),
				gameDate.getUTCMonth(),
				gameDate.getUTCDate(),
				gameResetHour
			) - gameResetOffsetMilliseconds;
		return resetToday > timestamp ? resetToday : resetToday + dayMilliseconds;
	}

	function getNumericInput(target: EventTarget | null): HTMLInputElement | null {
		return target instanceof HTMLInputElement && target.type === 'number' ? target : null;
	}

	function markNumberInputForReplacement(event: FocusEvent): void {
		const input = getNumericInput(event.target);
		if (input) input.dataset.replaceOnFirstDigit = 'true';
	}

	function replaceNumberWithNewEntry(input: HTMLInputElement): void {
		if (input.dataset.replaceOnFirstDigit !== 'true') return;
		input.dataset.replaceOnFirstDigit = 'false';
		input.value = '';
		input.dispatchEvent(new Event('input', { bubbles: true }));
	}

	function replaceOnFirstNumericKey(event: KeyboardEvent): void {
		if (!/^\d$/.test(event.key)) return;
		const input = getNumericInput(event.target);
		if (input) replaceNumberWithNewEntry(input);
	}

	function replaceOnFirstNumericInput(event: InputEvent): void {
		if (
			!['insertText', 'insertFromPaste', 'insertFromDrop'].includes(event.inputType) ||
			!event.data ||
			!/\d/.test(event.data)
		) {
			return;
		}

		const input = getNumericInput(event.target);
		if (input) replaceNumberWithNewEntry(input);
	}

	function finishNumericInput(event: Event): void {
		const input = getNumericInput(event.target);
		if (input) input.dataset.replaceOnFirstDigit = 'false';
	}

	function toggleChartExpansion(track: 'eventPoints' | 'eventBadges'): void {
		expandedChart = expandedChart === track ? null : track;
	}

	function replaceNumberDefaults(node: HTMLElement) {
		node.addEventListener('focusin', markNumberInputForReplacement);
		node.addEventListener('keydown', replaceOnFirstNumericKey);
		node.addEventListener('beforeinput', replaceOnFirstNumericInput);
		node.addEventListener('input', finishNumericInput);

		return () => {
			node.removeEventListener('focusin', markNumberInputForReplacement);
			node.removeEventListener('keydown', replaceOnFirstNumericKey);
			node.removeEventListener('beforeinput', replaceOnFirstNumericInput);
			node.removeEventListener('input', finishNumericInput);
		};
	}

	function addEmptyReward(): void {
		if (rewardDrafts.length < 20) {
			rewardDrafts.push({ name: '', badgesPerItem: undefined, quantity: undefined });
		}
	}

	function addQuickReward(preset: QuickRewardPreset): void {
		const selectedIndex = rewardDrafts.findIndex(({ presetId }) => presetId === preset.id);
		if (selectedIndex !== -1) {
			const remainingRewards = rewardDrafts.filter((_, index) => index !== selectedIndex);
			rewardDrafts =
				remainingRewards.length > 0
					? remainingRewards
					: [{ name: '', badgesPerItem: undefined, quantity: undefined }];
			return;
		}
		const conflictingPresetId =
			preset.id === 'character'
				? 'maxedCharacter'
				: preset.id === 'maxedCharacter'
					? 'character'
					: null;
		const nextRewards = conflictingPresetId
			? rewardDrafts.filter(({ presetId }) => presetId !== conflictingPresetId)
			: [...rewardDrafts];
		if (nextRewards.length >= 20) return;
		nextRewards.push({ ...preset.reward, presetId: preset.id });
		rewardDrafts = nextRewards;
	}

	function isQuickRewardDisabled(preset: QuickRewardPreset): boolean {
		if (rewardDrafts.some(({ presetId }) => presetId === preset.id)) return false;
		const conflictingPresetId =
			preset.id === 'character'
				? 'maxedCharacter'
				: preset.id === 'maxedCharacter'
					? 'character'
					: null;
		return (
			rewardDrafts.length >= 20 &&
			!rewardDrafts.some(({ presetId }) => presetId === conflictingPresetId)
		);
	}

	function removeAllRewards(): void {
		rewardDrafts = [{ name: '', badgesPerItem: undefined, quantity: undefined }];
	}

	function formatEstimatedPlayTime(regularPlays: number, challengeLives: number): string {
		const totalMinutes =
			(regularPlays + challengeLives) * ESTIMATED_LIVE_DURATION_MINUTES;
		const hours = Math.floor(totalMinutes / 60);
		const minutes = totalMinutes % 60;
		if (hours === 0) return `${minutes} min`;
		return minutes === 0 ? `${hours} hr` : `${hours} hr ${minutes} min`;
	}

	function formatDailyRegularPlayTime(
		flamesGained: number,
		flamesPerPlay: number,
		adsPerDay: number
	): string {
		const dailyFlames = flamesGained + adsPerDay * FLAMES_PER_AD;
		const regularLivesPerDay = dailyFlames / flamesPerPlay;
		const minutesPerDay = Math.round(
			regularLivesPerDay * ESTIMATED_LIVE_DURATION_MINUTES
		);
		return `${dailyLivesFormat.format(regularLivesPerDay)} regular lives · ${numberFormat.format(minutesPerDay)} min/day`;
	}

	function formatGoalCompletionTime(timeDays: number): string {
		return new Intl.DateTimeFormat(undefined, {
			weekday: 'short',
			month: 'short',
			day: 'numeric',
			hour: 'numeric',
			minute: '2-digit',
			timeZoneName: 'short'
		}).format(new Date(now + timeDays * dayMilliseconds));
	}

	let now = $state(Date.now());
	const initialEventDeadline = untrack(() => data.eventDeadline);
	let expandedChart = $state<'eventPoints' | 'eventBadges' | null>(null);
	let timeMode = $state<TimeMode>(
		initialEventDeadline?.isCurrent ? 'deadline' : DEFAULT_SETTINGS.timeMode
	);
	let daysInput = $state<number | undefined>(DEFAULT_SETTINGS.daysRemaining);
	let deadlineInput = $state(
		formatLocalDateTime(
			initialEventDeadline?.isCurrent
				? initialEventDeadline.endAt
				: Date.now() + DEFAULT_SETTINGS.daysRemaining * dayMilliseconds
		)
	);
	let currentPoints = $state(DEFAULT_SETTINGS.currentPoints);
	let targetPoints = $state<number | undefined>(DEFAULT_SETTINGS.targetPoints);
	let regularCharacterBonusPercent = $state(DEFAULT_SETTINGS.regularCharacterBonusPercent);
	let regularSnapshotBonusPercent = $state(DEFAULT_SETTINGS.regularSnapshotBonusPercent);
	let regularScoreRank = $state<ScoreRank>(DEFAULT_SETTINGS.regularScoreRank);
	let flamesPerPlay = $state(DEFAULT_SETTINGS.flamesPerPlay);
	let canUseSkips = $state(DEFAULT_SETTINGS.canUseSkips);
	let skipFlamesUsed = $state<number>(DEFAULT_SETTINGS.skipFlamesUsed);
	let skipBonusPercent = $state(DEFAULT_SETTINGS.skipBonusPercent);
	let skipSnapshotBonusPercent = $state(DEFAULT_SETTINGS.skipSnapshotBonusPercent);
	let skipScoreRank = $state<ScoreRank>(DEFAULT_SETTINGS.skipScoreRank);
	let selectedSkipFlamesUsed = $derived(canUseSkips ? skipFlamesUsed : 0);
	let selectedSkipCount = $derived(getSkipCountFromFlamesUsed(selectedSkipFlamesUsed) ?? 0);
	let currentBadges = $state(DEFAULT_SETTINGS.currentBadges);
	let rewardDrafts = $state<RewardDraft[]>([{ ...DEFAULT_SETTINGS.defaultBadgeReward }]);
	let hasRewardInput = $derived(
		rewardDrafts.some(
			({ name, badgesPerItem, quantity }) =>
				name.trim().length > 0 || badgesPerItem !== undefined || quantity !== undefined
		)
	);
	let challengeCharacterBonusPercent = $state(DEFAULT_SETTINGS.challengeCharacterBonusPercent);
	let challengeSnapshotBonusPercent = $state(DEFAULT_SETTINGS.challengeSnapshotBonusPercent);
	let challengeScoreRank = $state<ScoreRank>(DEFAULT_SETTINGS.challengeScoreRank);
	let currentChallengePoints = $state(DEFAULT_SETTINGS.currentChallengePoints);
	let challengeSpendThreshold = $state(DEFAULT_SETTINGS.challengeSpendThreshold);
	let currentFlames = $state(DEFAULT_SETTINGS.currentFlames);
	let flamesGainedPerDay = $state(DEFAULT_SETTINGS.flamesGainedPerDay);
	let adsPerDay = $state(DEFAULT_SETTINGS.adsPerDay);
	let planName = $state('Event reward plan');
	let editingPlanId = $state<string | null>(null);
	let calculatorElement: HTMLElement | undefined;

	function loadSavedPlan(plan: SavedPlan): void {
		editingPlanId = plan.id;
		planName = plan.name;
		currentPoints = plan.currentPoints;
		targetPoints = plan.targetPoints;
		timeMode = plan.timeMode;
		daysInput = plan.daysRemaining;
		if (plan.timeMode === 'deadline' && plan.deadlineAt !== null) {
			deadlineInput = formatLocalDateTime(plan.deadlineAt);
		}
		regularCharacterBonusPercent = plan.regularCharacterBonusPercent;
		regularSnapshotBonusPercent = plan.regularSnapshotBonusPercent;
		regularScoreRank = plan.regularScoreRank;
		flamesPerPlay = plan.flamesPerPlay;
		currentBadges = plan.currentBadges;
		rewardDrafts =
			plan.badgeRewards.length > 0
				? plan.badgeRewards.map((reward) => ({ ...reward }))
				: [{ name: '', badgesPerItem: undefined, quantity: undefined }];
		challengeCharacterBonusPercent = plan.challengeCharacterBonusPercent;
		challengeSnapshotBonusPercent = plan.challengeSnapshotBonusPercent;
		challengeScoreRank = plan.challengeScoreRank;
		currentChallengePoints = plan.currentChallengePoints;
		challengeSpendThreshold = plan.challengeSpendThreshold;
		currentFlames = plan.currentFlames;
		flamesGainedPerDay = plan.flamesGainedPerDay;
		adsPerDay = plan.adsPerDay;
		canUseSkips = plan.skipCount > 0;
		skipFlamesUsed =
			plan.skipCount > 0
				? getSkipFlamesUsed(plan.skipCount)
				: DEFAULT_SETTINGS.skipFlamesUsed;
		skipBonusPercent = plan.skipBonusPercent;
		skipSnapshotBonusPercent = plan.skipSnapshotBonusPercent;
		skipScoreRank = plan.skipScoreRank;
		calculatorElement?.scrollIntoView({ behavior: 'smooth', block: 'start' });
	}

	function stopEditingPlan(): void {
		editingPlanId = null;
		planName = 'Event reward plan';
	}

	onMount(() => {
		const timer = setInterval(() => (now = Date.now()), 60000);
		return () => clearInterval(timer);
	});

	let endTimestamp = $derived(
		timeMode === 'deadline' ? Date.parse(deadlineInput) : now + (daysInput ?? NaN) * dayMilliseconds
	);
	let adResetDays = $derived.by(() => {
		if (!Number.isFinite(endTimestamp) || endTimestamp <= now) return [];
		const resetDays: number[] = [];
		for (
			let resetAt = getNextAdResetTimestamp(now);
			resetAt <= endTimestamp;
			resetAt += dayMilliseconds
		) {
			resetDays.push((resetAt - now) / dayMilliseconds);
		}
		return resetDays;
	});
	let nextAdResetLabel = $derived(
		new Intl.DateTimeFormat(undefined, {
			weekday: 'short',
			month: 'short',
			day: 'numeric',
			hour: 'numeric',
			minute: '2-digit',
			timeZoneName: 'short'
		}).format(new Date(getNextAdResetTimestamp(now)))
	);
	let daysRemaining = $derived(
		timeMode === 'deadline'
			? (endTimestamp - now) / dayMilliseconds
			: (daysInput ?? NaN)
	);
	let fullFlameDays = $derived(
		Number.isFinite(daysRemaining) ? Math.floor(Math.max(0, daysRemaining)) : NaN
	);
	let regularYields = $derived(
		calculateFreeLiveYields({
			rank: regularScoreRank,
			characterBonusPercent: regularCharacterBonusPercent,
			snapshotBonusPercent: regularSnapshotBonusPercent,
			flamesPerPlay
		})
	);
	let skipYields = $derived(
		calculateFreeLiveYields({
			rank: skipScoreRank,
			characterBonusPercent: skipBonusPercent,
			snapshotBonusPercent: skipSnapshotBonusPercent,
			flamesPerPlay
		})
	);
	let challengeYields = $derived(
		calculateChallengeLiveYields({
			rank: challengeScoreRank,
			characterBonusPercent: challengeCharacterBonusPercent,
			snapshotBonusPercent: challengeSnapshotBonusPercent
		})
	);

	function readRewardSelection(
		drafts: RewardDraft[]
	): { ok: true; rewards: BadgeReward[]; target: number } | { ok: false; error: string } {
		if (drafts.length > 20) {
			return { ok: false, error: 'Choose no more than 20 reward types.' };
		}

		const rewards: BadgeReward[] = [];
		let target = 0;
		for (const draft of drafts) {
			const name = draft.name.trim();
			const hasAnyValue =
				name.length > 0 || draft.badgesPerItem !== undefined || draft.quantity !== undefined;
			if (!hasAnyValue) continue;

			if (
				name.length === 0 ||
				name.length > 80 ||
				!Number.isSafeInteger(draft.badgesPerItem) ||
				(draft.badgesPerItem ?? 0) < 1 ||
				!Number.isSafeInteger(draft.quantity) ||
				(draft.quantity ?? 0) < 1
			) {
				return {
					ok: false,
					error: 'Complete each reward with a name, badge cost, and positive quantity.'
				};
			}

			const rewardTotal = (draft.badgesPerItem ?? 0) * (draft.quantity ?? 0);
			if (!Number.isSafeInteger(rewardTotal) || !Number.isSafeInteger(target + rewardTotal)) {
				return { ok: false, error: 'The selected reward total is too large.' };
			}

			target += rewardTotal;
			rewards.push({
				name,
				badgesPerItem: draft.badgesPerItem ?? 0,
				quantity: draft.quantity ?? 0
			});
		}

		return { ok: true, rewards, target };
	}

	let rewardSelection = $derived(readRewardSelection(rewardDrafts));
	let eventPointMilestones = $derived.by(() => {
		if (typeof targetPoints !== 'number') return [];
		const target = targetPoints;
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
		if (typeof targetPoints !== 'number' || !Number.isSafeInteger(targetPoints)) {
			return { ok: false, error: 'Select an Event PT target from the list.' };
		}
		if (!rewardSelection.ok) return { ok: false, error: rewardSelection.error };
		if (!regularYields.ok) return { ok: false, error: regularYields.error };
		if (canUseSkips && !skipYields.ok) return { ok: false, error: skipYields.error };
		if (!challengeYields.ok) return { ok: false, error: challengeYields.error };
		if (!Number.isFinite(daysRemaining) || daysRemaining < 0) {
			return { ok: false, error: 'Enter a future event end date and time or a non-negative day count.' };
		}
		const eventPointTarget = targetPoints;

		return calculateEventPlan({
			daysRemaining,
			flameDays: fullFlameDays,
			eventCurrency: {
				current: currentBadges,
				target: rewardSelection.target,
				pointsPerPlay: regularYields.yields.badgesPerPlay,
				pointsPerChallengeLive: challengeYields.yields.badgesPerLive,
				checkpoints: rewardMilestones.map(({ value }) => value)
			},
			eventPoints: {
				current: currentPoints,
				target: eventPointTarget,
				pointsPerPlay: regularYields.yields.eventPointsPerPlay,
				pointsPerChallengeLive: challengeYields.yields.eventPointsPerLive,
				checkpoints: eventPointMilestones
					.filter(({ value }) => value < eventPointTarget)
					.map(({ value }) => value)
			},
			challenge: {
				currentPoints: currentChallengePoints,
				spendThreshold: challengeSpendThreshold
			},
			flames: {
				current: currentFlames,
				gainedPerDay: flamesGainedPerDay,
				adsPerDay,
				flamesPerPlay,
				adResetDays
			},
			skips: {
				flamesUsed: selectedSkipFlamesUsed,
				eventPointsPerSkip:
					canUseSkips && skipYields.ok ? skipYields.yields.eventPointsPerPlay : 0,
				badgesPerSkip:
					canUseSkips && skipYields.ok ? skipYields.yields.badgesPerPlay : 0,
				challengePointsPerSkip:
					canUseSkips && skipYields.ok ? skipYields.yields.challengePointsPerPlay : 0
			},
			challengePointsPerRegularPlay: regularYields.yields.challengePointsPerPlay
		});
	});

	let challengeAdvice = $derived.by(() => {
		if (!result.ok) return '';
		const spend = result.challengeSpend;
		if (spend.reason === 'complete') return 'The planned regular plays already cover both selected goals.';
		if (spend.reason === 'wait-for-checkpoint') {
			return `Hold your CP for now. ${numberFormat.format(spend.regularPlaysToCheckpoint ?? 0)} regular free lives can reach the next Event PT checkpoint at ${numberFormat.format(spend.checkpointTarget ?? 0)} PT today.`;
		}
		if (spend.reason === 'checkpoint-opportunity') {
			const regularPlays = spend.regularPlaysToCheckpoint ?? 0;
			const regularLivesLabel = regularPlays === 1 ? 'regular free live' : 'regular free lives';
			return `Checkpoint opportunity: use one challenge live with ${numberFormat.format(regularPlays)} ${regularLivesLabel} to reach ${numberFormat.format(spend.checkpointTarget ?? 0)} PT. Play the free lives first; the plan reserves one challenge live for this checkpoint.`;
		}
		if (spend.reason === 'goal') {
			return `Spend ${spend.runs} challenge live${spend.runs === 1 ? '' : 's'} to reach both goals, including CP earned from the planned regular plays.`;
		}
		if (spend.reason === 'threshold') {
			return `The projected CP balance reaches the ${numberFormat.format(challengeSpendThreshold)} CP threshold. Spend ${spend.runs} whole challenge live${spend.runs === 1 ? '' : 's'}.`;
		}
		if (spend.reason === 'checkpoint') {
			return `Below the CP threshold, but ${spend.runs} challenge live${spend.runs === 1 ? '' : 's'} reaches the next fixed or selected reward checkpoint.`;
		}
		if (spend.reason === 'insufficient') {
			return `The current and projected CP balance does not cover one ${numberFormat.format(CHALLENGE_POINTS_PER_LIVE)}-CP challenge live.`;
		}
		return `Save your CP for now. Consider spending at ${numberFormat.format(challengeSpendThreshold)} CP or when a challenge live reaches a checkpoint.`;
	});

	let flameActionAdvice = $derived.by(() => {
		if (!result.ok || !rewardSelection.ok || typeof targetPoints !== 'number') return null;
		const projection = result.flameProjection;
		if (!projection.canReachWithFlames) {
			const recommendation = recommendFlameUsage(
				projection.additionalFlamesNeeded,
				flamesGainedPerDay,
				adsPerDay,
				fullFlameDays,
				adResetDays.length
			);
			if (!recommendation) return null;

			const actions: string[] = [];
			if (recommendation.adsPerDay > adsPerDay) {
				const additionalAds = recommendation.adsPerDay - adsPerDay;
				actions.push(
					`watch ${additionalAds} more ad${additionalAds === 1 ? '' : 's'} per reset (for ${recommendation.adsPerDay} total)`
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
			(result.eventCurrency.projectedTotal < rewardSelection.target ||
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
			fullFlameDays,
			adResetDays,
			adsPerDay
		);
		if (completionDays === null || (!alreadyReached && completionDays >= daysRemaining)) {
			return null;
		}
		if (completionDays === 0) {
			return 'Both goals are already met. You can stop playing for these goals now.';
		}
		return `Both goals are estimated to be reached around ${formatGoalCompletionTime(completionDays)}. You can stop playing for these goals then.`;
	});
</script>

<svelte:head>
	<title>Project Hub — Event Points Calculator</title>
	<meta
		name="description"
		content="A rank- and event-bonus-based BanG Dream! event points, badge, and challenge-point planner."
	/>
</svelte:head>

<main class="shell">
	<header class="topbar">
		<a class="brand" href="/">Junn's Workshop</a>
		<nav aria-label="Main navigation">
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
			Compare Event PT and badge progress over time, estimate challenge point gains, and plan for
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

		<div class="input-section">
			<h3>Event PT target and current progress</h3>
			<div class="fields">
				<label>
					<span>Current Event PT</span>
					<input type="number" min="0" step="1" bind:value={currentPoints} />
				</label>
				<label>
					<span>Target Event PT</span>
					<select bind:value={targetPoints}>
						<option value="">-- Select Target PT --</option>
						{#each EVENT_PT_TARGETS as value}
							<option value={value}>
								{numberFormat.format(value)} pt{eventSrTargets.has(value)
									? ' (Event SR)'
									: ''}
							</option>
						{/each}
					</select>
				</label>
			</div>
			<div class="target-quick-select" role="group" aria-label="Quick-select Event PT target">
				<span>Quick select:</span>
				{#each quickTargetPoints as value}
					<button
						class="add-row"
						type="button"
						aria-pressed={targetPoints === value}
						onclick={() => (targetPoints = value)}
					>
						{numberFormat.format(value)} pt{eventSrTargets.has(value) ? ' (Event SR)' : ''}
					</button>
				{/each}
			</div>
			<p class="field-note">
				Event SR reward markers are fixed at 75,000, 125,000, 200,000, 300,000, and 525,000
				Event PT.
			</p>
		</div>

		<div class="input-section">
			<div class="subheading">
				<h3>Regular live setup</h3>
				<p>
					Character bonus scales Event PT; snapshot bonus scales badges. CP is not increased by either.
				</p>
			</div>
			<div class="fields">
				<label>
					<span>Character / point bonus (%)</span>
					<input type="number" min="0" step="1" bind:value={regularCharacterBonusPercent} />
				</label>
				<label>
					<span>Snapshot / item bonus (%)</span>
					<input type="number" min="0" step="1" bind:value={regularSnapshotBonusPercent} />
				</label>
				<label>
					<span>Regular live score rank</span>
					<select bind:value={regularScoreRank}>
						{#each SCORE_RANKS as rank}
							<option value={rank}>{rank}</option>
						{/each}
					</select>
				</label>
				<label>
					<span>Flames per play</span>
					<input type="number" min="1" step="1" bind:value={flamesPerPlay} />
				</label>
			</div>
			<p class="field-note">
				Character bonus affects Event PT; snapshot bonus affects badge items.
			</p>
			{#if regularYields.ok}
				<div class="yield-summary">
					<span>{numberFormat.format(regularYields.yields.eventPointsPerPlay)} Event PT / regular live</span>
					<span>{numberFormat.format(regularYields.yields.badgesPerPlay)} badges / regular live</span>
					<span>{numberFormat.format(regularYields.yields.challengePointsPerPlay)} CP / regular live</span>
				</div>
			{:else}
				<p class="validation-message" role="alert">{regularYields.error}</p>
			{/if}
			<div class="skip-subsection">
				<label class="skip-toggle">
					<input type="checkbox" bind:checked={canUseSkips} />
					<span>Able to use skips?</span>
				</label>
				{#if canUseSkips}
					<div class="fields">
						<label>
							<span>Skip character / point bonus (%)</span>
							<input type="number" min="0" step="1" bind:value={skipBonusPercent} />
						</label>
						<label>
							<span>Skip snapshot / item bonus (%)</span>
							<input
								type="number"
								min="0"
								step="1"
								bind:value={skipSnapshotBonusPercent}
							/>
						</label>
						<label>
							<span>Flames to spend on skips</span>
							<select bind:value={skipFlamesUsed}>
								{#each SKIP_FLAME_COSTS as flames}
									<option value={flames}>{numberFormat.format(flames)} flames</option>
								{/each}
							</select>
						</label>
						<label>
							<span>Skip score rank</span>
							<select bind:value={skipScoreRank}>
								{#each SCORE_RANKS as rank}
									<option value={rank}>{rank}</option>
								{/each}
							</select>
						</label>
					</div>
					<p class="field-note">
						{numberFormat.format(selectedSkipFlamesUsed)} existing flames are spent to model
						{numberFormat.format(selectedSkipCount)} skipped free
						{selectedSkipCount === 1 ? 'live' : 'lives'}; that amount is deducted before regular
						lives and skips do not generate flames. Skip yields use this rank and the separate bonuses.
						Challenge-live skips are not modeled separately.
					</p>
					{#if skipYields.ok}
						<div class="yield-summary">
							<span>{numberFormat.format(skipYields.yields.eventPointsPerPlay)} Event PT / skipped live</span>
							<span>{numberFormat.format(skipYields.yields.badgesPerPlay)} badges / skipped live</span>
							<span>{numberFormat.format(skipYields.yields.challengePointsPerPlay)} CP / skipped live</span>
						</div>
					{:else}
						<p class="validation-message" role="alert">{skipYields.error}</p>
					{/if}
				{/if}
			</div>
		</div>

		<div class="input-section">
			<div class="subheading reward-heading">
				<div>
					<h3>Event badge rewards</h3>
					<p>Choose the rewards you want. Their badge costs add up to your badge goal.</p>
				</div>
				<div class="reward-actions">
					<button class="add-row" type="button" disabled={rewardDrafts.length >= 20} onclick={addEmptyReward}>
						Add reward
					</button>
					<button
						class="add-row"
						type="button"
						disabled={!hasRewardInput}
						onclick={removeAllRewards}
					>
						Remove all
					</button>
				</div>
			</div>
			<div class="quick-add-controls" aria-label="Quick add common rewards">
				<span>Quick add:</span>
				{#each quickRewardPresets as preset}
					<button
						class={{
							'add-row': true,
							'quick-add-selected': rewardDrafts.some(
								({ presetId }) => presetId === preset.id
							)
						}}
						type="button"
						aria-pressed={rewardDrafts.some(({ presetId }) => presetId === preset.id)}
						disabled={isQuickRewardDisabled(preset)}
						onclick={() => addQuickReward(preset)}
					>
						{preset.label}
					</button>
				{/each}
			</div>
			<p class="field-note">
				Quick-added rewards remain editable. Click a selected preset to remove it; character and
				max-out presets replace one another.
			</p>

			<div class="reward-list">
				{#each rewardDrafts as reward, index}
					<div class="reward-row">
						<label>
							<span>Reward name</span>
							<input type="text" maxlength="80" bind:value={reward.name} />
						</label>
						<label>
							<span>Badges each</span>
							<input type="number" min="1" step="1" bind:value={reward.badgesPerItem} />
						</label>
						<label>
							<span>Quantity</span>
							<input type="number" min="1" step="1" bind:value={reward.quantity} />
						</label>
						<button
							class="remove-row"
							type="button"
							aria-label={`Remove reward ${index + 1}`}
							disabled={rewardDrafts.length === 1}
							onclick={() => (rewardDrafts = rewardDrafts.filter((_, row) => row !== index))}
						>
							Remove
						</button>
					</div>
				{/each}
			</div>

			<label class="single-field">
				<span>Current event badges</span>
				<input type="number" min="0" step="1" bind:value={currentBadges} />
			</label>
			{#if rewardSelection.ok}
				<p class="total-line">
					Selected badge goal: <strong>{numberFormat.format(rewardSelection.target)}</strong>
				</p>
			{:else}
				<p class="validation-message" role="alert">{rewardSelection.error}</p>
			{/if}
		</div>

		<div class="input-section challenge-section">
			<div class="subheading">
				<h3>Challenge live setup</h3>
				<p>
					One challenge live costs 200 CP. Character bonus scales Event PT; snapshot bonus scales
					badges.
				</p>
			</div>
			<div class="fields">
				<label>
					<span>Character / point bonus (%)</span>
					<input type="number" min="0" step="1" bind:value={challengeCharacterBonusPercent} />
				</label>
				<label>
					<span>Snapshot / item bonus (%)</span>
					<input type="number" min="0" step="1" bind:value={challengeSnapshotBonusPercent} />
				</label>
				<label>
					<span>Challenge live score rank</span>
					<select bind:value={challengeScoreRank}>
						{#each SCORE_RANKS as rank}
							<option value={rank}>{rank}</option>
						{/each}
					</select>
				</label>
				<label>
					<span>Current challenge points (CP)</span>
					<input type="number" min="0" step="1" bind:value={currentChallengePoints} />
				</label>
				<label>
					<span>Spend when projected CP reaches (CP)</span>
					<input type="number" min="1" step="1" bind:value={challengeSpendThreshold} />
				</label>
			</div>
			<p class="field-note">
				When no Event PT checkpoint is close, this is the projected CP balance that triggers
				spending. If free lives alone can reach the next checkpoint today, the plan holds CP; if
				one challenge live plus today's free lives can reach it, the plan suggests that instead.
			</p>
			{#if challengeYields.ok}
				<div class="yield-summary">
					<span>{numberFormat.format(challengeYields.yields.eventPointsPerLive)} Event PT / 200 CP</span>
					<span>{numberFormat.format(challengeYields.yields.badgesPerLive)} badges / 200 CP</span>
				</div>
			{:else}
				<p class="validation-message" role="alert">{challengeYields.error}</p>
			{/if}
		</div>

		<div class="input-section">
			<div class="subheading">
				<h3>Flames and event end</h3>
				<p>One ad adds 10 flames, at most two ads per reset. Flames multiply regular live yields.</p>
			</div>
			<div class="fields">
				<label>
					<span>Current flames</span>
					<input type="number" min="0" step="1" bind:value={currentFlames} />
				</label>
				<label>
					<span>Flames gained per day</span>
					<input type="number" min="0" step="1" bind:value={flamesGainedPerDay} />
				</label>
				<label>
					<span>Ads available per reset (0–{MAX_ADS_PER_DAY})</span>
					<input
						type="number"
						min="0"
						max={MAX_ADS_PER_DAY}
						step="1"
						bind:value={adsPerDay}
					/>
				</label>
				<label>
					<span>Time remaining input</span>
					<select bind:value={timeMode}>
						<option value="days">Days remaining</option>
						<option value="deadline">Event end date and time</option>
					</select>
				</label>
				{#if timeMode === 'days'}
					<label>
						<span>Days remaining</span>
						<input type="number" min="0" step="1" bind:value={daysInput} />
					</label>
				{:else}
					<label>
						<span>Event ends at</span>
						<input type="datetime-local" bind:value={deadlineInput} />
					</label>
				{/if}
			</div>
			<p class="field-note">
				Date/time mode uses your local time. Daily flame gains count for each complete 24 hours;
				ads reset at 03:00 UTC+8 (assumed). Your next reset is {nextAdResetLabel} in your browser's
				timezone.
			</p>
			{#if data.eventDeadline?.isCurrent}
				<p class="field-note" role="status">
					Auto-filled from <a href={`https://haneoka.org/intl/en/events/${data.eventDeadline.eventId}/`}>
						Haneoka.org event #{data.eventDeadline.eventId}
					</a>. Refresh this page to check for schedule updates; source times are interpreted as UTC
					and shown in your local timezone.
				</p>
			{:else if data.eventDeadline}
				<p class="field-note" role="status">
					The latest listed event,
					<a href={`https://haneoka.org/intl/en/events/${data.eventDeadline.eventId}/`}>
						#{data.eventDeadline.eventId}
					</a>,
					has ended and no next event page is available yet. Set the deadline manually for now.
				</p>
			{:else if data.eventLookupError}
				<p class="validation-message" role="status">{data.eventLookupError}</p>
			{/if}
		</div>

		{#if result.ok}
			<div class={{ 'chart-grid-expanded': expandedChart !== null, 'chart-grid': true }}>
				<div
					class={{
						'chart-panel': true,
						'chart-panel-expanded': expandedChart === 'eventPoints',
						'chart-panel-secondary': expandedChart === 'eventBadges'
					}}
				>
					<ProgressTimeline
						label="Event PT"
						track="eventPoints"
						current={currentPoints}
						target={targetPoints ?? 0}
						projected={result.eventPoints.projectedTotal}
						points={result.timeline}
						checkpoints={eventPointMilestones}
						durationDays={daysRemaining}
						timeMode={timeMode}
						startTimestamp={now}
						expanded={expandedChart === 'eventPoints'}
						onToggleExpand={() => toggleChartExpansion('eventPoints')}
					/>
				</div>
				<div
					class={{
						'chart-panel': true,
						'chart-panel-expanded': expandedChart === 'eventBadges',
						'chart-panel-secondary': expandedChart === 'eventPoints'
					}}
				>
					<ProgressTimeline
						label="Event badges"
						track="eventBadges"
						current={currentBadges}
						target={rewardSelection.ok ? rewardSelection.target : 0}
						projected={result.eventCurrency.projectedTotal}
						points={result.timeline}
						checkpoints={rewardMilestones}
						durationDays={daysRemaining}
						timeMode={timeMode}
						startTimestamp={now}
						expanded={expandedChart === 'eventBadges'}
						onToggleExpand={() => toggleChartExpansion('eventBadges')}
					/>
				</div>
			</div>

			<div class="results" aria-live="polite">
				<div class="section-heading">
					<div>
						<p class="eyebrow">PLAN SUMMARY</p>
						<h3>Progress and pace</h3>
					</div>
				</div>
				<div class="result-grid">
					<div class="result-card">
						<h4>Event badges</h4>
						<p class="result-primary">
							<strong>{numberFormat.format(result.eventCurrency.remaining)}</strong>
							<span>badges to go</span>
						</p>
						<div class="result-details">
							<div>
								<span>Badges per day</span>
								<strong>
									{result.eventCurrency.requiredPerDay === null
										? 'No time left'
										: numberFormat.format(result.eventCurrency.requiredPerDay)}
								</strong>
							</div>
							<div>
								<span>Regular lives without challenge lives</span>
								<strong>{numberFormat.format(result.eventCurrency.estimatedRegularPlays)}</strong>
							</div>
						</div>
					</div>
					<div class="result-card">
						<h4>Event points</h4>
						<p class="result-primary">
							<strong>{numberFormat.format(result.eventPoints.remaining)}</strong>
							<span>points to go</span>
						</p>
						<div class="result-details">
							<div>
								<span>Points per day</span>
								<strong>
									{result.eventPoints.requiredPerDay === null
										? 'No time left'
										: numberFormat.format(result.eventPoints.requiredPerDay)}
								</strong>
							</div>
							<div>
								<span>Regular lives without challenge lives</span>
								<strong>{numberFormat.format(result.eventPoints.estimatedRegularPlays)}</strong>
							</div>
						</div>
					</div>
				</div>

				<div class="challenge-advice">
					<div>
						<p class="eyebrow">CHALLENGE LIVE SUGGESTION</p>
						<p>{challengeAdvice}</p>
					</div>
					<div class="challenge-totals">
						<span>{result.challengeSpend.runs} lives · {numberFormat.format(result.challengeSpend.pointsSpent)} CP spent</span>
						<span>{dailyPointsFormat.format(result.flameProjection.challengePointsPerDay)} CP/day from daily flames and ads</span>
						<span>+{numberFormat.format(result.challengeSpend.pointsEarnedFromRegularPlays)} CP from regular lives</span>
						{#if result.challengeSpend.pointsEarnedFromSkips > 0}
							<span>+{numberFormat.format(result.challengeSpend.pointsEarnedFromSkips)} CP from skips</span>
						{/if}
						<span>{numberFormat.format(result.challengeSpend.pointsAvailable)} CP before spending</span>
						<span>{numberFormat.format(result.challengeSpend.pointsLeft)} CP left</span>
					</div>
				</div>

				<div class="flame-outlook">
					<div>
						<p class="eyebrow">FLAME OUTLOOK</p>
						<p>
							{#if result.flameProjection.canReachWithFlames}
								The plan schedules {numberFormat.format(result.flameProjection.plannedRegularPlays)}
								regular lives; your flame supply covers them.
							{:else}
								You need {numberFormat.format(result.flameProjection.requiredRegularPlays)} regular
								{result.flameProjection.requiredRegularPlays === 1 ? 'live' : 'lives'}
								to reach both goals, but are short
								<strong>{numberFormat.format(result.flameProjection.additionalFlamesNeeded)} flames</strong>
								at the selected daily gain and ad rate.
							{/if}
						</p>
					</div>
					<div class="flame-totals">
						<span>{numberFormat.format(result.flameProjection.baseFlamesAvailable)} total flames available before skips</span>
						<span>+{numberFormat.format(result.flameProjection.flamesFromAds)} from ads</span>
						{#if result.flameProjection.plannedSkipLives > 0}
							<span>
								−{numberFormat.format(result.flameProjection.flamesUsedForSkips)} existing flames for
								{numberFormat.format(result.flameProjection.plannedSkipLives)} skips
							</span>
						{:else if canUseSkips}
							<span>Selected skips cannot be funded by the projected flame supply.</span>
						{/if}
						<span>{numberFormat.format(result.flameProjection.totalAvailable)} flames left for regular lives</span>
						<span>
							{numberFormat.format(result.flameProjection.plannedRegularPlays)} regular lives +
							{numberFormat.format(result.flameProjection.plannedSkipLives)} skips =
							{numberFormat.format(
								result.flameProjection.plannedRegularPlays +
									result.flameProjection.plannedSkipLives
							)} total free lives planned ·
							{numberFormat.format(result.flameProjection.regularPlayCapacity)} regular lives flame-funded
						</span>
						<span>
							Estimated play time: {formatEstimatedPlayTime(
								result.flameProjection.plannedRegularPlays +
									result.flameProjection.plannedSkipLives,
								result.challengeSpend.runs
							)} (up to {ESTIMATED_LIVE_DURATION_MINUTES} min per live)
						</span>
						<span>
							Estimated regular-live time per day: {formatDailyRegularPlayTime(
								flamesGainedPerDay,
								flamesPerPlay,
								adsPerDay
							)} (daily flames including ads ÷ flames per play)
						</span>
					</div>
				</div>
				{#if flameActionAdvice}
					<p class="flame-recommendation">{flameActionAdvice}</p>
				{/if}
				{#if result.eventCurrency.requiredPerDay === null || result.eventPoints.requiredPerDay === null}
					<p class="result-note">
						At least one goal remains, but the event has ended. The projection uses current flames and CP only.
					</p>
				{/if}
			</div>
		{:else}
			<p class="validation-message" role="alert">{result.error}</p>
		{/if}

		<p class="assumption">
			Event PT uses the character/point bonus and badges use the snapshot/item bonus; each reward
			rounds down independently. Regular-live CP uses the rank's base CP per flame and ignores both
			bonuses. 						Challenge lives cost exactly 200 CP. Selected skips consume flames from the existing supply
			before regular-live capacity is calculated; they do not add flames. Each selected skip is
			simplified as a free live using its selected rank and separate point and snapshot bonuses.
			The plan counts only full-day flame gains and scheduled ad resets. Estimated play time assumes
			up to {ESTIMATED_LIVE_DURATION_MINUTES} minutes for each planned free, skipped, and challenge live.
		</p>

		{#if data.user && result.ok && rewardSelection.ok && regularYields.ok && challengeYields.ok}
			<form class="save-form" method="POST" action="?/save">
				{#if editingPlanId}
					<p class="field-note" role="status">Editing a saved plan. Save to apply your changes.</p>
				{/if}
				<label class="plan-name">
					<span>{editingPlanId ? 'Saved plan name' : 'Plan name'}</span>
					<input name="name" maxlength="80" required bind:value={planName} />
				</label>
				{#if editingPlanId}
					<input type="hidden" name="planId" value={editingPlanId} />
				{/if}
				<input type="hidden" name="currentPoints" value={currentPoints} />
				<input type="hidden" name="targetPoints" value={targetPoints} />
				<input
					type="hidden"
					name="daysRemaining"
					value={Math.ceil(Math.max(0, daysRemaining))}
				/>
				<input type="hidden" name="timeMode" value={timeMode} />
				{#if timeMode === 'deadline'}
					<input type="hidden" name="deadlineAt" value={endTimestamp} />
				{/if}
				<input
					type="hidden"
					name="regularCharacterBonusPercent"
					value={regularCharacterBonusPercent}
				/>
				<input
					type="hidden"
					name="regularSnapshotBonusPercent"
					value={regularSnapshotBonusPercent}
				/>
				<input type="hidden" name="regularScoreRank" value={regularScoreRank} />
				<input type="hidden" name="currentBadges" value={currentBadges} />
				<input
					type="hidden"
					name="challengeCharacterBonusPercent"
					value={challengeCharacterBonusPercent}
				/>
				<input
					type="hidden"
					name="challengeSnapshotBonusPercent"
					value={challengeSnapshotBonusPercent}
				/>
				<input type="hidden" name="challengeScoreRank" value={challengeScoreRank} />
				<input type="hidden" name="currentChallengePoints" value={currentChallengePoints} />
				<input type="hidden" name="challengeSpendThreshold" value={challengeSpendThreshold} />
				<input type="hidden" name="currentFlames" value={currentFlames} />
				<input type="hidden" name="flamesGainedPerDay" value={flamesGainedPerDay} />
				<input type="hidden" name="adsPerDay" value={adsPerDay} />
				<input type="hidden" name="flamesPerPlay" value={flamesPerPlay} />
				<input type="hidden" name="skipFlamesUsed" value={selectedSkipFlamesUsed} />
				<input type="hidden" name="skipScoreRank" value={skipScoreRank} />
				<input
					type="hidden"
					name="skipBonusPercent"
					value={canUseSkips ? skipBonusPercent : 0}
				/>
				<input
					type="hidden"
					name="skipSnapshotBonusPercent"
					value={canUseSkips ? skipSnapshotBonusPercent : 0}
				/>
				{#each rewardSelection.rewards as reward}
					<input type="hidden" name="rewardName" value={reward.name} />
					<input type="hidden" name="badgesPerItem" value={reward.badgesPerItem} />
					<input type="hidden" name="rewardQuantity" value={reward.quantity} />
				{/each}
				<button class="button" type="submit">
					{editingPlanId ? 'Update saved plan' : 'Save new plan'}
				</button>
				{#if editingPlanId}
					<button class="text-button" type="button" onclick={stopEditingPlan}>Stop editing</button>
				{/if}
			</form>
			{#if form?.saveError}
				<p class="error-message" role="alert">{form.saveError}</p>
			{/if}
		{:else if !data.user}
			<p class="save-prompt"><a href="/account">Sign in</a> to save this plan across devices.</p>
		{/if}
	</section>

	{#if data.user}
		<section class="saved-plans" aria-labelledby="saved-plans-title">
			<div class="section-heading">
				<div>
					<p class="eyebrow">YOUR ACCOUNT</p>
					<h2 id="saved-plans-title">Saved plans</h2>
				</div>
			</div>
			{#if data.saved}
				<p class="success-message" role="status">Plan saved.</p>
			{/if}
			{#if data.updated}
				<p class="success-message" role="status">Saved plan updated.</p>
			{/if}
			{#if data.renamed}
				<p class="success-message" role="status">Plan name updated.</p>
			{/if}
			{#if form?.renameError}
				<p class="error-message" role="alert">{form.renameError}</p>
			{/if}
			{#if data.plans.length === 0}
				<p class="empty-state">Your saved plans will appear here.</p>
			{:else}
				<ul class="plan-list">
					{#each data.plans as plan (plan.id)}
						<li>
							<div>
								<h3>{plan.name}</h3>
								<p>
									{numberFormat.format(plan.currentPoints)} / {numberFormat.format(plan.targetPoints)}
									Event PT · {numberFormat.format(plan.currentBadges)} /
									{numberFormat.format(plan.targetBadges)} badges · {plan.regularScoreRank}
									{plan.regularCharacterBonusPercent}% character +
									{plan.regularSnapshotBonusPercent}% snapshot regular · {plan.challengeScoreRank}
									{plan.challengeCharacterBonusPercent}% character +
									{plan.challengeSnapshotBonusPercent}% snapshot challenge · {plan.currentChallengePoints} CP
									· {plan.currentFlames} flames
									{#if plan.skipCount > 0}
										· {getSkipFlamesUsed(plan.skipCount)} skip flames, {plan.skipCount} skips,
										{plan.skipScoreRank} rank, {plan.skipBonusPercent}% character +
										{plan.skipSnapshotBonusPercent}% snapshot
									{/if}
									{#if plan.timeMode === 'deadline' && plan.deadlineAt}
										· ends {new Date(plan.deadlineAt).toLocaleString()}
									{:else}
										· {plan.daysRemaining} days
									{/if}
								</p>
							</div>
							<div class="saved-plan-controls">
								<button class="text-button" type="button" onclick={() => loadSavedPlan(plan)}>
									Edit plan
								</button>
								<form class="rename-plan-form" method="POST" action="?/rename">
									<input type="hidden" name="id" value={plan.id} />
									<label class="rename-plan-name">
										<span class="visually-hidden">Rename {plan.name}</span>
										<input name="name" maxlength="80" required value={plan.name} />
									</label>
									<button class="text-button" type="submit">Rename</button>
								</form>
								<form method="POST" action="?/delete">
									<input type="hidden" name="id" value={plan.id} />
									<button class="text-button" type="submit">Delete</button>
								</form>
							</div>
						</li>
					{/each}
				</ul>
			{/if}
		</section>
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
	nav,
	.section-heading,
	.save-form,
	.plan-list li {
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

	nav a,
	.save-prompt a {
		text-decoration-color: #9c79d0;
		text-underline-offset: 3px;
	}

	.intro {
		padding: 64px 0 40px;
		max-width: 720px;
	}

	.eyebrow {
		margin: 0 0 10px;
		color: #6b5b7f;
		font-size: 0.75rem;
		font-weight: 750;
		letter-spacing: 0.12em;
	}

	h1,
	h2,
	h3,
	h4,
	p {
		margin-top: 0;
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

	.calculator,
	.saved-plans {
		margin-bottom: 24px;
		padding: 30px;
		border: 1px solid #e0dce5;
		border-radius: 20px;
		background: #fff;
		box-shadow: 0 14px 40px rgb(46 32 68 / 5%);
	}

	.section-heading {
		margin-bottom: 24px;
	}

	.section-heading h2 {
		margin-bottom: 0;
		font-size: 1.5rem;
		letter-spacing: -0.035em;
	}

	.input-section {
		padding: 24px 0;
		border-top: 1px solid #eeeaf1;
	}

	.input-section > h3,
	.subheading h3 {
		margin-bottom: 16px;
		font-size: 1.1rem;
		letter-spacing: -0.02em;
	}

	.subheading {
		margin-bottom: 15px;
	}

	.subheading p,
	.field-note {
		margin-bottom: 0;
		color: #68636d;
		font-size: 0.84rem;
		line-height: 1.5;
	}

	.field-note {
		margin-top: 15px;
	}

	.fields {
		display: grid;
		grid-template-columns: repeat(2, minmax(0, 1fr));
		gap: 18px;
	}

	.skip-subsection {
		margin-top: 20px;
		padding-top: 18px;
		border-top: 1px solid #eeeaf1;
	}

	.skip-toggle {
		display: flex;
		align-items: center;
		gap: 10px;
	}

	.skip-toggle input[type='checkbox'] {
		width: 18px;
		min-height: 18px;
		margin: 0;
		padding: 0;
		accent-color: #6944a1;
	}

	.skip-subsection .fields {
		grid-template-columns: repeat(3, minmax(0, 1fr));
		margin-top: 16px;
	}

	label {
		display: grid;
		min-width: 0;
		gap: 8px;
		color: #504b58;
		font-size: 0.88rem;
		font-weight: 650;
	}

	input,
	select {
		width: 100%;
		min-height: 46px;
		padding: 10px 12px;
		border: 1px solid #d8d3df;
		border-radius: 10px;
		background: #fff;
		color: #211f26;
		font: inherit;
		font-size: 1rem;
	}

	input:focus-visible,
	select:focus-visible,
	button:focus-visible,
	a:focus-visible {
		outline: 3px solid #a87fe4;
		outline-offset: 3px;
	}

	.yield-summary {
		display: flex;
		flex-wrap: wrap;
		gap: 8px 18px;
		margin-top: 16px;
		color: #5f5965;
		font-size: 0.84rem;
	}

	.reward-heading {
		display: flex;
		align-items: flex-start;
		justify-content: space-between;
		gap: 16px;
	}

	.reward-heading h3 {
		margin-bottom: 6px;
	}

	.reward-actions,
	.quick-add-controls,
	.target-quick-select {
		display: flex;
		flex-wrap: wrap;
		align-items: center;
		gap: 8px;
	}

	.quick-add-controls {
		margin: 14px 0;
		color: #5f5965;
		font-size: 0.84rem;
	}

	.target-quick-select {
		margin-top: 14px;
		color: #5f5965;
		font-size: 0.84rem;
	}

	.reward-list {
		display: grid;
		gap: 12px;
	}

	.reward-row {
		display: grid;
		grid-template-columns: minmax(150px, 2fr) minmax(100px, 1fr) minmax(85px, 0.7fr) auto;
		align-items: end;
		gap: 12px;
	}

	.single-field {
		max-width: 360px;
		margin-top: 18px;
	}

	.add-row,
	.remove-row {
		min-height: 42px;
		padding: 0 12px;
		border: 1px solid #d8d3df;
		border-radius: 9px;
		background: #fff;
		color: #553484;
		font: inherit;
		font-size: 0.85rem;
		font-weight: 700;
		cursor: pointer;
	}

	.add-row.quick-add-selected {
		border-color: #8c65c5;
		background: #f0e9fa;
		color: #40236b;
	}

	.remove-row {
		color: #853446;
	}

	button:disabled {
		opacity: 0.45;
		cursor: not-allowed;
	}

	.total-line {
		margin: 18px 0 0;
		color: #5f5965;
		font-size: 0.92rem;
	}

	.challenge-section {
		border-bottom: 1px solid #eeeaf1;
	}

	.chart-grid {
		display: grid;
		grid-template-columns: repeat(2, minmax(0, 1fr));
		gap: 18px;
		padding: 24px 0;
	}

	.chart-panel {
		min-width: 0;
	}

	.chart-grid-expanded .chart-panel-expanded {
		grid-column: 1 / -1;
		order: -1;
	}

	.chart-grid-expanded .chart-panel-secondary {
		grid-column: 1;
		order: 0;
	}

	.results {
		margin-top: 8px;
		padding: 24px;
		border-radius: 14px;
		background: #f5f0fb;
	}

	.results .section-heading {
		margin-bottom: 16px;
	}

	.results .section-heading h3 {
		margin: 0;
		font-size: 1.28rem;
	}

	.result-grid {
		display: grid;
		grid-template-columns: repeat(2, minmax(0, 1fr));
		gap: 14px;
	}

	.result-card {
		padding: 18px;
		border: 1px solid #e8e0f0;
		border-radius: 12px;
		background: #fff;
	}

	.result-card h4 {
		margin-bottom: 8px;
		color: #5f5965;
		font-size: 0.9rem;
	}

	.result-primary {
		display: flex;
		align-items: baseline;
		gap: 9px;
		margin: 0 0 18px;
	}

	.result-primary strong {
		font-size: clamp(1.7rem, 4vw, 2.5rem);
		letter-spacing: -0.06em;
	}

	.result-primary span,
	.result-details span {
		color: #665c6e;
		font-size: 0.84rem;
	}

	.result-details {
		display: grid;
		grid-template-columns: 1fr 1fr;
		gap: 12px;
	}

	.result-details div {
		display: grid;
		gap: 5px;
	}

	.result-details strong {
		font-size: 1rem;
	}

	.challenge-advice,
	.flame-outlook {
		display: flex;
		align-items: center;
		justify-content: space-between;
		gap: 20px;
		margin-top: 16px;
		padding: 18px;
		border-radius: 12px;
	}

	.challenge-advice {
		background: #ebe3f5;
	}

	.flame-outlook {
		border: 1px solid #e8e0f0;
		background: #fff;
	}

	.challenge-advice .eyebrow,
	.flame-outlook .eyebrow {
		margin-bottom: 7px;
	}

	.challenge-advice p:last-child,
	.flame-outlook p:last-child {
		margin: 0;
		color: #51485b;
		font-size: 0.9rem;
		line-height: 1.5;
	}

	.challenge-totals,
	.flame-totals {
		display: grid;
		gap: 5px;
		flex: 0 0 auto;
		color: #51485b;
		font-size: 0.82rem;
		text-align: right;
	}

	.result-note,
	.flame-recommendation,
	.validation-message,
	.error-message {
		margin: 16px 0 0;
		font-size: 0.9rem;
		line-height: 1.5;
	}

	.result-note,
	.validation-message,
	.error-message {
		color: #8b2f3e;
	}

	.flame-recommendation {
		padding: 12px 14px;
		border-radius: 10px;
		background: #ebe3f5;
		color: #51485b;
	}

	.assumption {
		margin: 18px 0 0;
		color: #68636d;
		font-size: 0.88rem;
		line-height: 1.55;
	}

	.save-form {
		justify-content: flex-start;
		flex-wrap: wrap;
		margin-top: 22px;
	}

	.plan-name {
		flex: 1 1 220px;
	}

	.button {
		min-height: 46px;
		padding: 0 18px;
		border: 0;
		border-radius: 10px;
		background: #6944a1;
		color: #fff;
		font: inherit;
		font-weight: 700;
		cursor: pointer;
	}

	.button:hover {
		background: #553484;
	}

	.save-prompt {
		margin: 22px 0 0;
		color: #625c68;
		font-size: 0.92rem;
	}

	.saved-plans {
		padding-bottom: 16px;
	}

	.plan-list {
		margin: 0;
		padding: 0;
		list-style: none;
	}

	.plan-list li {
		padding: 17px 0;
		border-top: 1px solid #eeeaf1;
	}

	.saved-plan-controls,
	.rename-plan-form {
		display: flex;
		align-items: center;
		gap: 10px;
	}

	.saved-plan-controls {
		flex: 0 1 500px;
		justify-content: flex-end;
	}

	.rename-plan-name {
		flex: 1 1 180px;
	}

	.rename-plan-name input {
		min-height: 38px;
		padding: 8px 10px;
	}

	.visually-hidden {
		position: absolute;
		width: 1px;
		height: 1px;
		overflow: hidden;
		clip: rect(0, 0, 0, 0);
		white-space: nowrap;
		clip-path: inset(50%);
	}

	.plan-list h3 {
		margin: 0 0 5px;
		font-size: 1rem;
	}

	.plan-list p,
	.empty-state {
		margin: 0;
		color: #68636d;
		font-size: 0.88rem;
		line-height: 1.5;
	}

	.text-button {
		padding: 8px 0 8px 8px;
		border: 0;
		background: transparent;
		color: #853446;
		font: inherit;
		cursor: pointer;
	}

	.success-message {
		color: #2f704c;
		font-size: 0.92rem;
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

	@media (max-width: 850px) {
		.chart-grid {
			grid-template-columns: 1fr;
		}

		.chart-grid-expanded .chart-panel-secondary {
			grid-column: 1;
		}
	}

	@media (max-width: 760px) {
		.calculator,
		.saved-plans {
			padding: 22px 18px;
			border-radius: 16px;
		}

		.plan-list li {
			align-items: stretch;
			flex-direction: column;
			gap: 12px;
		}

		.saved-plan-controls {
			flex-wrap: wrap;
			justify-content: flex-start;
		}

		.challenge-advice,
		.flame-outlook {
			align-items: flex-start;
			flex-direction: column;
		}

		.challenge-totals,
		.flame-totals {
			text-align: left;
		}
	}

	@media (max-width: 560px) {
		.shell {
			padding: 0 16px;
		}

		.intro {
			padding: 46px 0 30px;
		}

		.fields,
		.result-grid {
			grid-template-columns: 1fr;
		}

		.skip-subsection .fields {
			grid-template-columns: 1fr;
		}

		.reward-row {
			grid-template-columns: 1fr 1fr;
		}

		.reward-row label:first-child {
			grid-column: 1 / -1;
		}

		.reward-row .remove-row {
			justify-self: start;
		}

		.reward-heading {
			flex-direction: column;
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

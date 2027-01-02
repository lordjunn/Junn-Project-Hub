<script lang="ts">
	import { enhance } from '$app/forms';
	import { onMount, untrack } from 'svelte';
	import {
		calculateChallengeLiveYields,
		calculateEventPlan,
		estimateGoalCompletionDays,
		calculateFreeLiveYields,
		recommendFlameUsage,
		CHALLENGE_LIVES_PER_PLAY_OPTIONS,
		CHALLENGE_POINTS_PER_LIVE,
		ESTIMATED_LIVE_DURATION_MINUTES,
		EVENT_CHARACTER_REWARD_POINTS,
		EVENT_PT_TARGETS,
		FLAMES_PER_AD,
		MAX_ADS_PER_DAY,
		SCORE_RANKS
	} from '#lib/calculator.ts';
	import type { BadgeReward, CalculationResult, ScoreRank, TimeMode } from '#lib/calculator.ts';
	import { hasDuplicateCharacterRewardNames } from '#lib/reward-validation.ts';
	import ProgressTimeline from '#lib/ProgressTimeline.svelte';
	import type { PageServerData } from './$types';

	interface RewardDraft {
		name: string;
		badgesPerItem: number | undefined;
		quantity: number | undefined;
		presetId?: 'maxedCharacter' | 'character' | 'gachaTickets' | 'wipeShop';
	}

	interface EventShopStockItem {
		name: string;
		selection: string;
		badgesPerExchange: number;
		maxExchanges: number | null;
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
	}: {
		data: PageServerData;
		form?: { saveError?: string; renameError?: string; saved?: boolean; updated?: boolean };
	} = $props();
	const numberFormat = new Intl.NumberFormat('en-US');
	const dailyPointsFormat = new Intl.NumberFormat('en-US', { maximumFractionDigits: 1 });
	const dailyLivesFormat = new Intl.NumberFormat('en-US', { maximumFractionDigits: 1 });
	const dayMilliseconds = 86400000;
	const gameResetOffsetMilliseconds = 8 * 60 * 60 * 1000;
	const gameResetHour = 3;
	const naturalFlameGainHour = 9;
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
		},
		{
			id: 'wipeShop',
			label: 'Wipe shop (2,924,500)',
			reward: {
				name: 'All limited-stock Event Shop items',
				badgesPerItem: 2924500,
				quantity: 1
			}
		}
	];
	const eventShopStockItems: EventShopStockItem[] = [
		{
			name: 'Event Snapshot (first copy)',
			selection: 'Event Snapshot — 75,000 badges/exchange · max 1',
			badgesPerExchange: 75000,
			maxExchanges: 1
		},
		{
			name: 'Event Snapshot (additional copy)',
			selection: 'Event Snapshot — 100,000 badges/exchange · max 4',
			badgesPerExchange: 100000,
			maxExchanges: 4
		},
		{
			name: 'Our Notes Gacha Ticket',
			selection: 'Our Notes Gacha Ticket — 100,000 badges/exchange · max 3',
			badgesPerExchange: 100000,
			maxExchanges: 3
		},
		{
			name: 'Song Ticket',
			selection: 'Song Ticket — 5,000 badges/exchange · max 10',
			badgesPerExchange: 5000,
			maxExchanges: 10
		},
		{
			name: 'Crystal of Miracle (5)',
			selection: 'Crystal of Miracle (5) — 13,500 badges/exchange · max 6',
			badgesPerExchange: 13500,
			maxExchanges: 6
		},
		{
			name: 'Crystal of Fortune (5)',
			selection: 'Crystal of Fortune (5) — 7,200 badges/exchange · max 10',
			badgesPerExchange: 7200,
			maxExchanges: 10
		},
		{
			name: 'SP Skill Upgrade Ticket (5)',
			selection: 'SP Skill Upgrade Ticket (5) — 13,500 badges/exchange · max 20',
			badgesPerExchange: 13500,
			maxExchanges: 20
		},
		{
			name: 'Skill Upgrade Ticket (5)',
			selection: 'Skill Upgrade Ticket (5) — 7,200 badges/exchange · max 20',
			badgesPerExchange: 7200,
			maxExchanges: 20
		},
		{
			name: 'LIVE Skill Upgrade Ticket (5)',
			selection: 'LIVE Skill Upgrade Ticket (5) — 2,100 badges/exchange · max 45',
			badgesPerExchange: 2100,
			maxExchanges: 45
		},
		{
			name: 'GEKISO Skill Upgrade Ticket (5)',
			selection: 'GEKISO Skill Upgrade Ticket (5) — 2,100 badges/exchange · max 45',
			badgesPerExchange: 2100,
			maxExchanges: 45
		},
		{
			name: 'Hope Prism (5)',
			selection: 'Hope Prism (5) — 13,500 badges/exchange · max 15',
			badgesPerExchange: 13500,
			maxExchanges: 15
		},
		{
			name: 'Band Prisms (5)',
			selection: 'Band Prisms (5) — 7,200 badges/exchange · max 30',
			badgesPerExchange: 7200,
			maxExchanges: 30
		},
		{
			name: 'Attribute Fragments (L, 120)',
			selection: 'Attribute Fragments (L, 120) — 5,500 badges/exchange · max 50',
			badgesPerExchange: 5500,
			maxExchanges: 50
		},
		{
			name: 'Attribute Fragments (M, 240)',
			selection: 'Attribute Fragments (M, 240) — 5,500 badges/exchange · max 50',
			badgesPerExchange: 5500,
			maxExchanges: 50
		},
		{
			name: 'Attribute Fragments (S, 400)',
			selection: 'Attribute Fragments (S, 400) — 5,500 badges/exchange · max 50',
			badgesPerExchange: 5500,
			maxExchanges: 50
		},
		{
			name: 'Member EXP (20,000)',
			selection: 'Member EXP (20,000) — 1,100 badges/exchange · max 20',
			badgesPerExchange: 1100,
			maxExchanges: 20
		},
		{
			name: 'Snapshot EXP (20,000)',
			selection: 'Snapshot EXP (20,000) — 1,100 badges/exchange · max 20',
			badgesPerExchange: 1100,
			maxExchanges: 20
		},
		{
			name: 'Coin (60,000)',
			selection: 'Coin (60,000) — 2,800 badges/exchange · max 20',
			badgesPerExchange: 2800,
			maxExchanges: 20
		},
		{
			name: 'Attribute Fragments (L, 3)',
			selection: 'Attribute Fragments (L, 3) — 1,800 badges/exchange · unlimited',
			badgesPerExchange: 1800,
			maxExchanges: null
		},
		{
			name: 'Attribute Fragments (M, 6)',
			selection: 'Attribute Fragments (M, 6) — 1,800 badges/exchange · unlimited',
			badgesPerExchange: 1800,
			maxExchanges: null
		},
		{
			name: 'Attribute Fragments (S, 10)',
			selection: 'Attribute Fragments (S, 10) — 1,800 badges/exchange · unlimited',
			badgesPerExchange: 1800,
			maxExchanges: null
		},
		{
			name: 'Member EXP (1)',
			selection: 'Member EXP (1) — 1 badge/exchange · unlimited',
			badgesPerExchange: 1,
			maxExchanges: null
		},
		{
			name: 'Snapshot EXP (1)',
			selection: 'Snapshot EXP (1) — 1 badge/exchange · unlimited',
			badgesPerExchange: 1,
			maxExchanges: null
		},
		{
			name: 'Coin (1)',
			selection: 'Coin (1) — 1 badge/exchange · unlimited',
			badgesPerExchange: 1,
			maxExchanges: null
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

	function getNextNaturalFlameGainTimestamp(timestamp: number): number {
		const nextGain = new Date(timestamp);
		nextGain.setHours(naturalFlameGainHour, 0, 0, 0);
		if (nextGain.getTime() <= timestamp) nextGain.setDate(nextGain.getDate() + 1);
		return nextGain.getTime();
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

	function adjustNumberInputOnWheel(event: WheelEvent): void {
		if (event.ctrlKey || event.deltaY === 0) return;
		const input = getNumericInput(event.target);
		if (!input || document.activeElement !== input) return;

		const previousValue = input.value;
		try {
			if (event.deltaY < 0) input.stepUp();
			else input.stepDown();
		} catch {
			return;
		}
		if (input.value === previousValue) return;

		event.preventDefault();
		input.dispatchEvent(new Event('input', { bubbles: true }));
	}

	function toggleChartExpansion(track: 'eventPoints' | 'eventBadges'): void {
		expandedChart = expandedChart === track ? null : track;
	}

	function replaceNumberDefaults(node: HTMLElement) {
		node.addEventListener('focusin', markNumberInputForReplacement);
		node.addEventListener('keydown', replaceOnFirstNumericKey);
		node.addEventListener('beforeinput', replaceOnFirstNumericInput);
		node.addEventListener('input', finishNumericInput);
		node.addEventListener('wheel', adjustNumberInputOnWheel, { passive: false });

		return () => {
			node.removeEventListener('focusin', markNumberInputForReplacement);
			node.removeEventListener('keydown', replaceOnFirstNumericKey);
			node.removeEventListener('beforeinput', replaceOnFirstNumericInput);
			node.removeEventListener('input', finishNumericInput);
			node.removeEventListener('wheel', adjustNumberInputOnWheel);
		};
	}

	function addEmptyReward(): void {
		closeShopDropdown();
		if (rewardDrafts.length < 20) {
			rewardDrafts.push({ name: '', badgesPerItem: undefined, quantity: undefined });
		}
	}

	function closeShopDropdown(): void {
		openShopDropdownIndex = null;
		activeShopOptionIndex = 0;
	}

	function openRewardShopDropdown(index: number): void {
		openShopDropdownIndex = index;
		activeShopOptionIndex = nextEnabledShopOption(0, 1);
	}

	function shopItemForName(name: string): EventShopStockItem | undefined {
		return eventShopStockItems.find((item) => item.name === name);
	}

	function selectedShopExchanges(itemName: string): number {
		return rewardDrafts.reduce(
			(total, reward) => (reward.name === itemName ? total + (reward.quantity ?? 0) : total),
			0
		);
	}

	function availableShopExchanges(item: EventShopStockItem, excludingIndex: number): number | null {
		if (item.maxExchanges === null) return null;
		const alreadySelected = rewardDrafts.reduce(
			(total, reward, index) =>
				index !== excludingIndex && reward.name === item.name
					? total + (reward.quantity ?? 0)
					: total,
			0
		);
		return Math.max(0, item.maxExchanges - alreadySelected);
	}

	function shopItemStockLabel(item: EventShopStockItem, excludingIndex: number): string {
		const available = availableShopExchanges(item, excludingIndex);
		if (available === null) return 'Unlimited stock';
		return `${numberFormat.format(selectedShopExchanges(item.name))} / ${item.maxExchanges} selected · up to ${numberFormat.format(available)} in this row`;
	}

	function maxExchangesForReward(index: number): number | undefined {
		const reward = rewardDrafts[index];
		if (!reward) return undefined;
		const item = shopItemForName(reward.name);
		if (!item || item.maxExchanges === null) return undefined;
		return availableShopExchanges(item, index) ?? undefined;
	}

	function nextEnabledShopOption(startIndex: number, direction: -1 | 1): number {
		if (filteredShopItems.length === 0) return -1;
		for (let offset = 0; offset < filteredShopItems.length; offset += 1) {
			const index =
				(startIndex + direction * offset + filteredShopItems.length) % filteredShopItems.length;
			const item = filteredShopItems[index];
			if (item && availableShopExchanges(item, openShopDropdownIndex ?? -1) !== 0) return index;
		}
		return -1;
	}

	function updateRewardName(index: number, event: Event): void {
		const input = event.currentTarget;
		if (!(input instanceof HTMLInputElement)) return;
		const updatedRewards = [...rewardDrafts];
		const currentReward = updatedRewards[index];
		if (!currentReward) return;
		updatedRewards[index] = { ...currentReward, name: input.value, presetId: undefined };
		rewardDrafts = updatedRewards;
		openShopDropdownIndex = index;
		activeShopOptionIndex = nextEnabledShopOption(0, 1);
	}

	function selectShopItem(index: number, item: EventShopStockItem): void {
		const available = availableShopExchanges(item, index);
		if (available === 0) return;
		const updatedRewards = [...rewardDrafts];
		const currentReward = updatedRewards[index];
		if (!currentReward) return;
		updatedRewards[index] = {
			...currentReward,
			name: item.name,
			badgesPerItem: item.badgesPerExchange,
			quantity: available ?? 1,
			presetId: undefined
		};
		rewardDrafts = updatedRewards;
		closeShopDropdown();
	}

	function updateRewardQuantity(index: number, event: Event): void {
		const input = event.currentTarget;
		if (!(input instanceof HTMLInputElement)) return;
		const currentReward = rewardDrafts[index];
		if (!currentReward) return;
		let quantity = input.value === '' ? undefined : Number(input.value);
		const maximum = maxExchangesForReward(index);
		if (quantity !== undefined && Number.isFinite(quantity) && maximum !== undefined && quantity > maximum) {
			quantity = maximum;
			input.value = String(maximum);
		}
		const updatedRewards = [...rewardDrafts];
		updatedRewards[index] = { ...currentReward, quantity };
		rewardDrafts = updatedRewards;
	}

	function handleRewardNameKeydown(index: number, event: KeyboardEvent): void {
		if (event.key === 'Escape' && openShopDropdownIndex === index) {
			event.preventDefault();
			closeShopDropdown();
			return;
		}
		if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
			event.preventDefault();
			if (openShopDropdownIndex !== index) {
				openRewardShopDropdown(index);
				return;
			}
			const direction = event.key === 'ArrowDown' ? 1 : -1;
			const startIndex =
				activeShopOptionIndex < 0
					? direction === 1 ? 0 : filteredShopItems.length - 1
					: activeShopOptionIndex + direction;
			activeShopOptionIndex = nextEnabledShopOption(startIndex, direction);
			return;
		}
		if (event.key === 'Enter' && openShopDropdownIndex === index) {
			const item = filteredShopItems[activeShopOptionIndex];
			if (item && availableShopExchanges(item, index) !== 0) {
				event.preventDefault();
				selectShopItem(index, item);
			}
		}
	}

	function removeReward(index: number): void {
		closeShopDropdown();
		rewardDrafts = rewardDrafts.filter((_, row) => row !== index);
	}

	function presetIdForReward(reward: Pick<RewardDraft, 'name' | 'badgesPerItem' | 'quantity'>) {
		const matchedPreset = quickRewardPresets.find(
			({ reward: presetReward }) =>
				reward.name === presetReward.name &&
				reward.badgesPerItem === presetReward.badgesPerItem &&
				reward.quantity === presetReward.quantity
		);
		if (matchedPreset) return matchedPreset.id;
		if (
			reward.name === 'Max out character' &&
			reward.badgesPerItem === 475000 &&
			reward.quantity === 1
		) {
			return 'maxedCharacter';
		}
		return undefined;
	}

	function addQuickReward(preset: QuickRewardPreset): void {
		closeShopDropdown();
		if (rewardDrafts.some(({ presetId }) => presetId === preset.id)) {
			const remainingRewards = rewardDrafts.filter(({ presetId }) => presetId !== preset.id);
			rewardDrafts =
				remainingRewards.length > 0
					? remainingRewards
					: [{ name: '', badgesPerItem: undefined, quantity: undefined }];
			return;
		}
		if (preset.id === 'wipeShop') {
			rewardDrafts = [{ ...preset.reward, presetId: preset.id }];
			return;
		}
		const conflictingPresetId =
			preset.id === 'character'
				? 'maxedCharacter'
				: preset.id === 'maxedCharacter'
					? 'character'
					: null;
		const nextRewards = rewardDrafts.filter(
			({ presetId }) => presetId !== 'wipeShop' && presetId !== conflictingPresetId
		);
		if (nextRewards.length >= 20) return;
		nextRewards.push({ ...preset.reward, presetId: preset.id });
		rewardDrafts = nextRewards;
	}

	function isQuickRewardDisabled(preset: QuickRewardPreset): boolean {
		if (preset.id === 'wipeShop' || rewardDrafts.some(({ presetId }) => presetId === preset.id)) {
			return false;
		}
		const conflictingPresetId =
			preset.id === 'character'
				? 'maxedCharacter'
				: preset.id === 'maxedCharacter'
					? 'character'
					: null;
		return (
			rewardDrafts.filter(({ presetId }) => presetId !== 'wipeShop').length >= 20 &&
			!rewardDrafts.some(({ presetId }) => presetId === conflictingPresetId)
		);
	}

	function removeAllRewards(): void {
		closeShopDropdown();
		rewardDrafts = [{ name: '', badgesPerItem: undefined, quantity: undefined }];
	}

	function formatEstimatedPlayTime(regularPlays: number, challengePlays: number): string {
		const totalMinutes =
			(regularPlays + challengePlays) * ESTIMATED_LIVE_DURATION_MINUTES;
		const hours = Math.floor(totalMinutes / 60);
		const minutes = totalMinutes % 60;
		if (hours === 0) return `${minutes} min`;
		return minutes === 0 ? `${hours} hr` : `${hours} hr ${minutes} min`;
	}

	function formatDailyRegularPlayTime(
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
		return `${dailyLivesFormat.format(regularLivesPerDay)} Free Lives · ${numberFormat.format(minutesPerDay)} min/day`;
	}

	function formatChallengeBundleSummary(bundleSizes: number[]): string {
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

	function addFirstCopyBadges(): void {
		if (!Number.isSafeInteger(currentBadges) || currentBadges < 0) {
			currentBadges = 75000;
		} else if (currentBadges <= Number.MAX_SAFE_INTEGER - 75000) {
			currentBadges += 75000;
		}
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
	let chartView = $state<'separate' | 'together'>('separate');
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
	let skipFlamesPerDay = $state<number>(DEFAULT_SETTINGS.skipFlamesPerDay);
	let currentBadges = $state(DEFAULT_SETTINGS.currentBadges);
	let rewardDrafts = $state<RewardDraft[]>([{ ...DEFAULT_SETTINGS.defaultBadgeReward }]);
	let openShopDropdownIndex = $state<number | null>(null);
	let activeShopOptionIndex = $state(0);
	let filteredShopItems = $derived.by(() => {
		if (openShopDropdownIndex === null) return [];
		const query = rewardDrafts[openShopDropdownIndex]?.name.trim().toLocaleLowerCase() ?? '';
		return query.length === 0
			? eventShopStockItems
			: eventShopStockItems.filter(
					(item) =>
						item.name.toLocaleLowerCase().includes(query) ||
						item.selection.toLocaleLowerCase().includes(query)
				);
	});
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
	let challengeLivesPerPlay = $state(DEFAULT_SETTINGS.challengeLivesPerPlay);
	let currentFlames = $state(DEFAULT_SETTINGS.currentFlames);
	let flamesGainedPerDay = $state(DEFAULT_SETTINGS.flamesGainedPerDay);
	let adsPerDay = $state(DEFAULT_SETTINGS.adsPerDay);
	let planName = $state('Event reward plan');
	let editingPlanId = $state<string | null>(null);
	let loadedPlanFingerprint = $state<string | null>(null);
	let hasPlanChanges = $derived(
		loadedPlanFingerprint !== null && currentPlanFingerprint() !== loadedPlanFingerprint
	);
	let renamingPlanId = $state<string | null>(null);
	let renameName = $state('');
	let renameNameInput = $state<HTMLInputElement | undefined>();
	let calculatorElement: HTMLElement | undefined;

	function startRenamingPlan(plan: SavedPlan): void {
		renamingPlanId = plan.id;
		renameName = plan.name;
		requestAnimationFrame(() => {
			renameNameInput?.focus();
			renameNameInput?.select();
		});
	}

	function cancelRenamingPlan(): void {
		renamingPlanId = null;
		renameName = '';
	}

	function handleRenameKeydown(event: KeyboardEvent): void {
		if (event.key === 'Escape') {
			event.preventDefault();
			cancelRenamingPlan();
		}
	}

	function currentPlanFingerprint(): string {
		return JSON.stringify({
			name: planName.trim(),
			currentPoints,
			targetPoints: targetPoints ?? null,
			timeMode,
			daysRemaining: timeMode === 'days' ? daysInput : null,
			deadline: timeMode === 'deadline' ? deadlineInput : null,
			regularCharacterBonusPercent,
			regularSnapshotBonusPercent,
			regularScoreRank,
			flamesPerPlay,
			currentBadges,
			badgeRewards: rewardDrafts.map(({ name, badgesPerItem, quantity }) => ({
				name,
				badgesPerItem: badgesPerItem ?? null,
				quantity: quantity ?? null
			})),
			challengeCharacterBonusPercent,
			challengeSnapshotBonusPercent,
			challengeScoreRank,
			currentChallengePoints,
			challengeSpendThreshold,
			challengeLivesPerPlay,
			currentFlames,
			flamesGainedPerDay,
			adsPerDay,
			skipFlamesPerDay
		});
	}

	function confirmDiscardPlanChanges(): boolean {
		return (
			!hasPlanChanges ||
			confirm('Discard your unsaved changes to the loaded plan?')
		);
	}

	function uniquePlanCopyName(name: string): string {
		const existingNames = new Set(data.plans.map((plan) => plan.name.trim().toLowerCase()));
		const baseName = `${name} copy`;
		let candidate = baseName;
		let suffix = 2;
		 while (existingNames.has(candidate.toLowerCase())) {
			candidate = `${baseName} ${suffix}`;
			suffix += 1;
		}
		return candidate;
	}

	function populateSavedPlan(plan: SavedPlan): void {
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
				? plan.badgeRewards.map((reward) => ({
						...reward,
						presetId: presetIdForReward(reward)
					}))
				: [{ name: '', badgesPerItem: undefined, quantity: undefined }];
		challengeCharacterBonusPercent = plan.challengeCharacterBonusPercent;
		challengeSnapshotBonusPercent = plan.challengeSnapshotBonusPercent;
		challengeScoreRank = plan.challengeScoreRank;
		currentChallengePoints = plan.currentChallengePoints;
		challengeSpendThreshold = plan.challengeSpendThreshold;
		challengeLivesPerPlay = plan.challengeLivesPerPlay;
		currentFlames = plan.currentFlames;
		flamesGainedPerDay = plan.flamesGainedPerDay;
		adsPerDay = plan.adsPerDay;
		skipFlamesPerDay = plan.skipFlamesPerDay;
		loadedPlanFingerprint = currentPlanFingerprint();
		calculatorElement?.scrollIntoView({ behavior: 'smooth', block: 'start' });
	}

	function loadSavedPlan(plan: SavedPlan): void {
		if (!confirmDiscardPlanChanges()) return;
		editingPlanId = null;
		populateSavedPlan(plan);
		planName = uniquePlanCopyName(plan.name);
		loadedPlanFingerprint = currentPlanFingerprint();
	}

	function editSavedPlan(plan: SavedPlan): void {
		if (!confirmDiscardPlanChanges()) return;
		editingPlanId = plan.id;
		populateSavedPlan(plan);
	}

	function stopEditingPlan(): void {
		const savedPlan = data.plans.find(({ id }) => id === editingPlanId);
		if (savedPlan) {
			loadSavedPlan(savedPlan);
		} else {
			editingPlanId = null;
			loadedPlanFingerprint = currentPlanFingerprint();
		}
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
	let naturalFlameGainDays = $derived.by(() => {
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
			gainDays.push((nextGain.getTime() - now) / dayMilliseconds);
			nextGain.setDate(nextGain.getDate() + 1);
		}
		return gainDays;
	});
	let naturalFlameGainCount = $derived(naturalFlameGainDays.length);
	let regularYields = $derived(
		calculateFreeLiveYields({
			rank: regularScoreRank,
			characterBonusPercent: regularCharacterBonusPercent,
			snapshotBonusPercent: regularSnapshotBonusPercent,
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

		if (hasDuplicateCharacterRewardNames(drafts.map(({ name }) => name))) {
			return {
				ok: false,
				error: 'Only one Character reward can be selected. Remove the duplicate Character or max-out reward.'
			};
		}

		const rewards: BadgeReward[] = [];
		const exchangesByStockItem = new Map<string, number>();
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
					error: 'Complete each reward with a name, Event Badge cost, and positive quantity.'
				};
			}

			const stockItem = shopItemForName(name);
			if (stockItem?.maxExchanges !== null && stockItem) {
				const totalExchanges =
					(exchangesByStockItem.get(stockItem.name) ?? 0) + (draft.quantity ?? 0);
				if (totalExchanges > stockItem.maxExchanges) {
					return {
						ok: false,
						error: `${stockItem.name} is limited to ${stockItem.maxExchanges} exchange${stockItem.maxExchanges === 1 ? '' : 's'} in the Event Shop.`
					};
				}
				exchangesByStockItem.set(stockItem.name, totalExchanges);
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
			return { ok: false, error: 'Select an Event Pts target from the list.' };
		}
		if (!rewardSelection.ok) return { ok: false, error: rewardSelection.error };
		if (!regularYields.ok) return { ok: false, error: regularYields.error };
		if (!challengeYields.ok) return { ok: false, error: challengeYields.error };
		if (!Number.isFinite(daysRemaining) || daysRemaining < 0) {
			return { ok: false, error: 'Enter a future event end date and time or a non-negative day count.' };
		}
		const eventPointTarget = targetPoints;

		return calculateEventPlan({
			daysRemaining,
			flameDays: naturalFlameGainCount,
			flameGainDays: naturalFlameGainDays,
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
				spendThreshold: challengeSpendThreshold,
				livesPerPlay: challengeLivesPerPlay
			},
			flames: {
				current: currentFlames,
				gainedPerDay: flamesGainedPerDay,
				adsPerDay,
				flamesPerPlay,
				adResetDays
			},
			skips: {
				flamesPerDay: skipFlamesPerDay,
				eventPointsPerFlame:
					regularYields.yields.eventPointsPerPlay / flamesPerPlay,
				eventBadgesPerFlame:
					regularYields.yields.badgesPerPlay / flamesPerPlay,
				challengePointsPerFlame:
					regularYields.yields.challengePointsPerPlay / flamesPerPlay
			},
			challengePointsPerRegularPlay: regularYields.yields.challengePointsPerPlay
		});
	});

	let challengeAdvice = $derived.by(() => {
		if (!result.ok) return '';
		const spend = result.challengeSpend;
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
	});

	let flameActionAdvice = $derived.by(() => {
		if (!result.ok || !rewardSelection.ok || typeof targetPoints !== 'number') return null;
		const projection = result.flameProjection;
		if (!projection.canReachWithFlames) {
			const recommendation = recommendFlameUsage(
				projection.additionalFlamesNeeded,
				flamesGainedPerDay,
				adsPerDay,
				naturalFlameGainCount,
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
			naturalFlameGainCount,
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
		return `Both goals are estimated to be reached around ${formatGoalCompletionTime(completionDays)}. You can stop playing for these goals then.`;
	});
</script>

<svelte:head>
	<title>Project Hub — Event Pts Calculator</title>
	<meta
		name="description"
		content="A rank- and event-bonus-based BanG Dream! Event Pts, Event Badge, and challenge-point planner."
	/>
</svelte:head>

<main class="shell">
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

		<div class="input-section">
			<h3>Event Pts target and current progress</h3>
			<div class="fields">
				<label>
					<span>Current Event Pts</span>
					<input type="number" min="0" step="1" bind:value={currentPoints} />
				</label>
				<label>
					<span>Target Event Pts</span>
					<select bind:value={targetPoints}>
						<option value="">-- Select Target Pts --</option>
						{#each EVENT_PT_TARGETS as value}
							<option value={value}>
								{numberFormat.format(value)} Pts{eventSrTargets.has(value)
									? ' (Event SR)'
									: ''}
							</option>
						{/each}
					</select>
				</label>
			</div>
			<div class="target-quick-select" role="group" aria-label="Quick-select Event Pts target">
				<span>Quick select:</span>
				{#each quickTargetPoints as value}
					<button
						class="add-row"
						type="button"
						aria-pressed={targetPoints === value}
						onclick={() => (targetPoints = value)}
					>
						{numberFormat.format(value)} Pts{eventSrTargets.has(value) ? ' (Event SR)' : ''}
					</button>
				{/each}
			</div>
			<p class="field-note">
				Event SR reward markers are fixed at 75,000, 125,000, 200,000, 300,000, and 525,000
				Event Pts.
			</p>
		</div>

		<div class="input-section">
			<div class="subheading">
				<h3>Free Live setup</h3>
				<p>
					Character bonus scales Event Pts; snapshot bonus scales Event Badges. CP is not increased by either.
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
					<span>Free Live score rank</span>
					<select bind:value={regularScoreRank}>
						{#each SCORE_RANKS as rank}
							<option value={rank}>{rank}</option>
						{/each}
					</select>
				</label>
				<label>
					<span>Flames per Free Live</span>
					<input type="number" min="1" step="1" bind:value={flamesPerPlay} />
				</label>
			</div>
			<p class="field-note">
				Character bonus affects Event Pts; snapshot bonus affects Event Badge items.
			</p>
			{#if regularYields.ok}
				<div class="yield-summary">
					<span>{numberFormat.format(regularYields.yields.eventPointsPerPlay)} Event Pts / Free Live</span>
					<span>{numberFormat.format(regularYields.yields.badgesPerPlay)} Event Badges / Free Live</span>
					<span>{numberFormat.format(regularYields.yields.challengePointsPerPlay)} CP / Free Live</span>
				</div>
			{:else}
				<p class="validation-message" role="alert">{regularYields.error}</p>
			{/if}

		</div>

		<div class="input-section">
			<div class="subheading reward-heading">
				<div>
					<h3>Event Badge rewards</h3>
					<p>Choose the rewards you want. Their Event Badge costs add up to your Event Badge goal.</p>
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
				max-out presets replace one another. Wipe shop replaces all rewards; manually adding a row
				keeps it, while choosing another quick preset replaces it. Limited shop stock is enforced
				across duplicate rows. Shop details are based on the
				<a href="https://haneoka.org/en/guides/event-shop/#stock" target="_blank" rel="noreferrer">Haneoka Event Shop guide</a>.
			</p>

			<div class="reward-list">
				{#each rewardDrafts as reward, index}
					<div class="reward-row">
						<div class="reward-name-field">
							<label for={`reward-name-${index}`}>Reward name</label>
							<input
								id={`reward-name-${index}`}
								type="text"
								maxlength="80"
								autocomplete="off"
								role="combobox"
								aria-autocomplete="list"
								aria-expanded={openShopDropdownIndex === index}
								aria-controls={`shop-options-${index}`}
								aria-activedescendant={
									openShopDropdownIndex === index && filteredShopItems[activeShopOptionIndex]
										? `shop-option-${index}-${activeShopOptionIndex}`
										: undefined
								}
								value={reward.name}
								onfocus={() => openRewardShopDropdown(index)}
								onblur={() => {
									if (openShopDropdownIndex === index) closeShopDropdown();
								}}
								oninput={(event) => updateRewardName(index, event)}
								onkeydown={(event) => handleRewardNameKeydown(index, event)}
							/>
							{#if openShopDropdownIndex === index}
								<div
									class="shop-item-dropdown"
									id={`shop-options-${index}`}
									role="listbox"
									aria-label="Event Shop items"
								>
									{#each filteredShopItems as item, optionIndex}
										<button
											id={`shop-option-${index}-${optionIndex}`}
											class={{ 'shop-item-option': true, 'shop-item-active': activeShopOptionIndex === optionIndex }}
											type="button"
											role="option"
											aria-selected={reward.name === item.name}
											tabindex="-1"
											disabled={availableShopExchanges(item, index) === 0}
											onpointerdown={(event) => event.preventDefault()}
											onpointermove={() => (activeShopOptionIndex = optionIndex)}
											onclick={() => selectShopItem(index, item)}
										>
											<span class="shop-item-name">{item.name}</span>
											<span class="shop-item-details">
												{numberFormat.format(item.badgesPerExchange)} badges / exchange · {shopItemStockLabel(item, index)}
											</span>
										</button>
									{:else}
										<p class="shop-item-empty">No matching shop items.</p>
									{/each}
								</div>
							{/if}
						</div>
						<label>
							<span>Event Badges per item</span>
							<input type="number" min="1" step="1" bind:value={reward.badgesPerItem} />
						</label>
						<label>
							<span>Quantity</span>
							<input
								type="number"
								min="1"
								max={maxExchangesForReward(index)}
								step="1"
								value={reward.quantity ?? ''}
								oninput={(event) => updateRewardQuantity(index, event)}
							/>
						</label>
						<button
							class="remove-row"
							type="button"
							aria-label={`Remove reward ${index + 1}`}
							disabled={rewardDrafts.length === 1}
							onclick={() => removeReward(index)}
						>
							Remove
						</button>
					</div>
				{/each}
			</div>

			<label class="single-field">
				<span>Current Event Badges</span>
				<input type="number" min="0" step="1" bind:value={currentBadges} />
			</label>
			<button class="add-row badge-shortcut" type="button" onclick={addFirstCopyBadges}>
				Add +75,000 Event Badges (first copy already bought)
			</button>
			{#if rewardSelection.ok}
				<p class="total-line">
					Selected Event Badge goal: <strong>{numberFormat.format(rewardSelection.target)}</strong>
				</p>
			{:else}
				<p class="validation-message" role="alert">{rewardSelection.error}</p>
			{/if}
		</div>

		<div class="input-section challenge-section">
			<div class="subheading">
				<h3>Challenge Live setup</h3>
				<p>
					Choose a preferred CP bundle for each Challenge Live. Smaller bundles may be used to reach a
					reward checkpoint or goal; Event Pts and Event Badge rewards scale at the same rate per 200 CP.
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
					<span>Challenge Live score rank</span>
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
				<label>
					<span>Preferred CP bundle per Challenge Live</span>
					<select bind:value={challengeLivesPerPlay}>
						{#each CHALLENGE_LIVES_PER_PLAY_OPTIONS as livesPerPlay}
							<option value={livesPerPlay}>
								{numberFormat.format(CHALLENGE_POINTS_PER_LIVE * livesPerPlay)} CP ·
								{livesPerPlay}× Event Pts and Event Badge rewards
							</option>
						{/each}
					</select>
				</label>
			</div>
			<p class="field-note">
				The selected bundle is preferred when spending CP. When a smaller bundle reaches a nearby Event Pts
				or Event Badge checkpoint, the plan may use it instead. This threshold guides spending when no checkpoint is close. If Free Lives alone can reach the next checkpoint today, the plan holds CP; if
				one Challenge Live plus today's Free Lives can reach it, the plan suggests that instead.
			</p>
			{#if challengeYields.ok}
				<div class="yield-summary">
					<span>
						{numberFormat.format(challengeYields.yields.eventPointsPerLive * challengeLivesPerPlay)}
						Event Pts / Challenge Live at {numberFormat.format(CHALLENGE_POINTS_PER_LIVE * challengeLivesPerPlay)} CP
					</span>
					<span>
						{numberFormat.format(challengeYields.yields.badgesPerLive * challengeLivesPerPlay)}
						Event Badges / Challenge Live at {numberFormat.format(CHALLENGE_POINTS_PER_LIVE * challengeLivesPerPlay)} CP
					</span>
				</div>
			{:else}
				<p class="validation-message" role="alert">{challengeYields.error}</p>
			{/if}
		</div>

		<div class="input-section">
			<div class="subheading">
				<h3>Flames and event end</h3>
				<p>One ad adds 10 flames, at most two ads per reset. Flames multiply Free Live yields.</p>
			</div>
			<div class="fields">
				<label>
					<span>Current flames</span>
					<input type="number" min="0" step="1" bind:value={currentFlames} />
				</label>
				<label>
					<span>Natural flames gained per day</span>
					<input type="number" min="0" step="1" bind:value={flamesGainedPerDay} />
				</label>
				<label>
					<span>Flames spent per skip (one per reset)</span>
					<input type="number" min="0" max="16" step="1" bind:value={skipFlamesPerDay} />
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
				Projection = (number of 9 a.m. gains × Natural flames gained per day) + (ads per reset × 10 ×
				number of ad resets). There is no separate overnight-rest bonus. After 9 p.m., wait for the next
				local 9 a.m.; at 11 p.m., tomorrow's 9 a.m. is day one. Natural gains at or after the event end
				are not counted, so a 9 a.m. deadline three days away gives 3 gains at 9 a.m. and 2 at 10 p.m.
				Ads reset at 3 a.m. Malaysia Time (MYT, UTC+8); the next reset is {nextAdResetLabel} in your
				browser's timezone. At most one daily skip is available per 3 a.m. MYT reset window, including the current
				window. Funded skips count Event Pts, Event Badges, and CP at the configured Free Live yield per flame.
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
			<div class="chart-view-controls" role="group" aria-label="Chart view">
				<span>Chart view</span>
				<button
					class={{ 'add-row': true, 'quick-add-selected': chartView === 'separate' }}
					type="button"
					aria-pressed={chartView === 'separate'}
					onclick={() => (chartView = 'separate')}
				>
					Separate
				</button>
				<button
					class={{ 'add-row': true, 'quick-add-selected': chartView === 'together' }}
					type="button"
					aria-pressed={chartView === 'together'}
					onclick={() => (chartView = 'together')}
				>
					Together
				</button>
				<span>In Together view, each line is shown as a percentage of its own goal.</span>
			</div>
			{#if chartView === 'together'}
				<div class="chart-grid chart-grid-combined">
					<div class="chart-panel">
						<ProgressTimeline
							label="Event Pts + Event Badges"
							track="eventPoints"
							current={currentPoints}
							target={targetPoints ?? 0}
							projected={result.eventPoints.projectedTotal}
							points={result.timeline}
							checkpoints={[]}
							durationDays={daysRemaining}
							timeMode={timeMode}
							startTimestamp={now}
							expanded={false}
							showChallengePoints={false}
							togetherMode={true}
							comparisonCurrent={currentBadges}
							comparisonTarget={rewardSelection.ok ? rewardSelection.target : 1}
							comparisonProjected={result.eventCurrency.projectedTotal}
							allowExpansion={false}
							onToggleExpand={() => {}}
						/>
					</div>
				</div>
			{:else}
			<div class={{ 'chart-grid-expanded': expandedChart !== null, 'chart-grid': true }}>
				<div
					class={{
						'chart-panel': true,
						'chart-panel-expanded': expandedChart === 'eventPoints',
						'chart-panel-secondary': expandedChart === 'eventBadges'
					}}
				>
					<ProgressTimeline
						label="Event Pts"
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
						showChallengePoints={true}
						togetherMode={false}
						comparisonCurrent={currentBadges}
						comparisonTarget={rewardSelection.ok ? rewardSelection.target : 1}
						comparisonProjected={result.eventCurrency.projectedTotal}
						allowExpansion={true}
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
						label="Event Badges"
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
						showChallengePoints={true}
						togetherMode={false}
						comparisonCurrent={currentPoints}
						comparisonTarget={targetPoints ?? 1}
						comparisonProjected={result.eventPoints.projectedTotal}
						allowExpansion={true}
						onToggleExpand={() => toggleChartExpansion('eventBadges')}
					/>
				</div>
			</div>
			{/if}

			<div class="results" aria-live="polite">
				<div class="section-heading">
					<div>
						<p class="eyebrow">PLAN SUMMARY</p>
						<h3>Progress and pace</h3>
					</div>
				</div>
				<div class="result-grid">
					<div class="result-card">
						<h4>Event Badges</h4>
						<p class="result-primary">
							<strong>{numberFormat.format(result.eventCurrency.remaining)}</strong>
							<span>Event Badges to go</span>
						</p>
						<div class="result-details">
							<div>
								<span>Event Badges per day</span>
								<strong>
									{result.eventCurrency.requiredPerDay === null
										? 'No time left'
										: numberFormat.format(result.eventCurrency.requiredPerDay)}
								</strong>
							</div>
							<div>
								<span>Free Live count (excluding Challenge Live)</span>
								<strong>{numberFormat.format(result.eventCurrency.estimatedRegularPlays)}</strong>
							</div>
						</div>
					</div>
					<div class="result-card">
						<h4>Event Pts</h4>
						<p class="result-primary">
							<strong>{numberFormat.format(result.eventPoints.remaining)}</strong>
							<span>Event Pts to go</span>
						</p>
						<div class="result-details">
							<div>
								<span>Event Pts per day</span>
								<strong>
									{result.eventPoints.requiredPerDay === null
										? 'No time left'
										: numberFormat.format(result.eventPoints.requiredPerDay)}
								</strong>
							</div>
							<div>
								<span>Free Live count (excluding Challenge Live)</span>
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
						<span>
							Challenge Live count: {numberFormat.format(result.challengeSpend.plays)}
							{#if result.challengeSpend.bundleSizes.length > 0}
								({formatChallengeBundleSummary(result.challengeSpend.bundleSizes)} Event Pts and Event Badge rewards)
							{/if}
							· {numberFormat.format(result.challengeSpend.pointsSpent)} CP spent
						</span>
						<span>{dailyPointsFormat.format(result.flameProjection.challengePointsPerDay)} CP/day from daily flame gains and ads</span>
						<span>+{numberFormat.format(result.challengeSpend.pointsEarnedFromRegularPlays)} CP from Free Lives</span>
						{#if result.challengeSpend.pointsEarnedFromSkips > 0}
							<span>+{numberFormat.format(result.challengeSpend.pointsEarnedFromSkips)} CP from daily skips</span>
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
								Free Lives; your flame supply covers them.
							{:else}
								You need {numberFormat.format(result.flameProjection.requiredRegularPlays)} Free
								{result.flameProjection.requiredRegularPlays === 1 ? 'Live' : 'Lives'}
								to reach both goals, but are short
								<strong>{numberFormat.format(result.flameProjection.additionalFlamesNeeded)} flames</strong>
								at the selected daily gain and ad rate.
							{/if}
						</p>
					</div>
					<div class="flame-totals">
						<span>{numberFormat.format(result.flameProjection.baseFlamesAvailable)} total flames available</span>
						<span>+{numberFormat.format(result.flameProjection.flamesFromAds)} from ads</span>
						{#if result.flameProjection.flamesUsedForSkips > 0}
							<span>
								{numberFormat.format(skipFlamesPerDay)}/reset window for skips · {numberFormat.format(result.flameProjection.flamesUsedForSkips)} total through the event
							</span>
						{/if}
						{#if result.flameProjection.fundedSkipFlames > 0}
							<span>
								{numberFormat.format(result.flameProjection.fundedSkipFlames)} skip flames funded · rewards included
							</span>
						{/if}
						{#if result.flameProjection.unfundedSkipFlames > 0}
							<span>
								{numberFormat.format(result.flameProjection.unfundedSkipFlames)} more flames needed
								to fund the selected skips across reset windows.
							</span>
						{/if}
						<span>{numberFormat.format(result.flameProjection.totalAvailable)} flames left for Free Lives</span>
						<span>
							{numberFormat.format(result.flameProjection.plannedRegularPlays)} Free Lives planned ·
							{numberFormat.format(result.flameProjection.regularPlayCapacity)} Free Lives flame-funded
						</span>
						<span>
							Estimated live time: {formatEstimatedPlayTime(
								result.flameProjection.plannedRegularPlays,
								result.challengeSpend.plays
							)} (up to {ESTIMATED_LIVE_DURATION_MINUTES} min per Free Live or Challenge Live)
						</span>
						<span>
							Estimated Free Live time per day: {formatDailyRegularPlayTime(
								flamesGainedPerDay,
								flamesPerPlay,
								adsPerDay,
								skipFlamesPerDay
							)} (daily flames + ads − skip spend, rounded up to a whole Free Live)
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

		{#if data.user && result.ok && rewardSelection.ok && regularYields.ok && challengeYields.ok}
			{#if loadedPlanFingerprint === null || hasPlanChanges}
				<form
					class="save-form"
					method="POST"
					action="?/save"
					{@attach enhance(() => async ({ result: actionResult, update }) => {
						await update({ reset: false });
						if (actionResult.type !== 'success' || !actionResult.data) return;
						const actionData = actionResult.data;
						if ('savedPlanId' in actionData && typeof actionData.savedPlanId === 'string') {
							editingPlanId = actionData.savedPlanId;
							loadedPlanFingerprint = currentPlanFingerprint();
						} else if ('updated' in actionData && actionData.updated === true) {
							loadedPlanFingerprint = currentPlanFingerprint();
						}
					})}
				>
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
				<input type="hidden" name="challengeLivesPerPlay" value={challengeLivesPerPlay} />
				<input type="hidden" name="currentFlames" value={currentFlames} />
				<input type="hidden" name="flamesGainedPerDay" value={flamesGainedPerDay} />
				<input type="hidden" name="adsPerDay" value={adsPerDay} />
				<input type="hidden" name="flamesPerPlay" value={flamesPerPlay} />
				<input type="hidden" name="skipFlamesPerDay" value={skipFlamesPerDay} />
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
			{:else}
				<p class="field-note" role="status">This saved plan has no unsaved changes.</p>
				{#if editingPlanId}
					<button class="text-button" type="button" onclick={stopEditingPlan}>Stop editing</button>
				{/if}
			{/if}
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
			{#if data.saved || form?.saved}
				<p class="success-message" role="status">Plan saved.</p>
			{/if}
			{#if data.updated || form?.updated}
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
							<div class="saved-plan-info">
								{#if renamingPlanId === plan.id}
									<form class="rename-plan-form" method="POST" action="?/rename">
										<input type="hidden" name="id" value={plan.id} />
										<label class="rename-plan-name">
											<span class="visually-hidden">Rename {plan.name}</span>
											<input
												bind:this={renameNameInput}
												bind:value={renameName}
												name="name"
												maxlength="80"
												required
												aria-describedby={`rename-hint-${plan.id}`}
												onkeydown={handleRenameKeydown}
											/>
										</label>
										<button class="visually-hidden" type="submit">Save plan name</button>
										<p class="rename-hint" id={`rename-hint-${plan.id}`}>
											Press Enter to save or Escape to cancel.
										</p>
									</form>
								{:else}
									<h3>
										<button
											class="plan-title-edit"
											type="button"
											aria-label={`Rename ${plan.name}`}
											onclick={() => startRenamingPlan(plan)}
										>
											{plan.name}
										</button>
									</h3>
								{/if}
								<p>
									{numberFormat.format(plan.currentPoints)} / {numberFormat.format(plan.targetPoints)}
									Event Pts · {numberFormat.format(plan.currentBadges)} /
									{numberFormat.format(plan.targetBadges)} Event Badges · {plan.regularScoreRank}
									{plan.regularCharacterBonusPercent}% character +
									{plan.regularSnapshotBonusPercent}% snapshot regular · {plan.challengeScoreRank}
									{plan.challengeCharacterBonusPercent}% character +
									{plan.challengeSnapshotBonusPercent}% snapshot challenge · {plan.currentChallengePoints} CP
									· preferred Challenge Live bundle: {plan.challengeLivesPerPlay}× rewards · {plan.currentFlames} flames
									{#if plan.skipFlamesPerDay > 0}
										· {plan.skipFlamesPerDay} flames/reset for skips
									{/if}
									· created {plan.createdAt.toLocaleString()}
									{#if plan.updatedAt}
										· updated {plan.updatedAt.toLocaleString()}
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
									Load plan
								</button>
								<button class="text-button" type="button" onclick={() => editSavedPlan(plan)}>
									Edit plan
								</button>
								<form
									method="POST"
									action="?/delete"
									onsubmit={(event) => {
										if (!confirm(`Delete “${plan.name}”? This cannot be undone.`)) {
											event.preventDefault();
										}
									}}
								>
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

	.reward-row:focus-within {
		position: relative;
		z-index: 2;
	}

	.reward-name-field {
		position: relative;
		min-width: 0;
	}

	.shop-item-dropdown {
		position: absolute;
		top: calc(100% + 5px);
		left: 0;
		z-index: 20;
		width: 100%;
		max-height: 260px;
		padding: 6px;
		overflow-y: auto;
		overscroll-behavior: contain;
		border: 1px solid #d8d0df;
		border-radius: 10px;
		background: #fff;
		box-shadow: 0 12px 28px rgb(34 22 48 / 18%);
	}

	.shop-item-option {
		display: grid;
		width: 100%;
		gap: 4px;
		padding: 10px;
		border: 0;
		border-radius: 7px;
		background: transparent;
		color: #211f26;
		font: inherit;
		text-align: left;
		cursor: pointer;
	}

	.shop-item-option.shop-item-active,
	.shop-item-option[aria-selected='true'],
	.shop-item-option:hover:not(:disabled) {
		background: #f0e9fa;
		color: #40236b;
	}

	.shop-item-option:disabled {
		color: #99939f;
		cursor: not-allowed;
	}

	.shop-item-name {
		font-size: 0.88rem;
		font-weight: 700;
	}

	.shop-item-details,
	.shop-item-empty {
		color: #6b6571;
		font-size: 0.76rem;
		font-weight: 450;
	}

	.shop-item-empty {
		margin: 8px 10px;
	}

	.shop-item-dropdown::-webkit-scrollbar {
		width: 8px;
	}

	.shop-item-dropdown::-webkit-scrollbar-thumb {
		border: 2px solid #fff;
		border-radius: 8px;
		background: #c8bdd6;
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

	.chart-view-controls {
		display: flex;
		flex-wrap: wrap;
		align-items: center;
		gap: 8px;
		margin-top: 18px;
		color: #5f5965;
		font-size: 0.88rem;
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

	.chart-grid-combined {
		grid-template-columns: minmax(0, 1fr);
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
		display: flex;
		align-items: center;
		justify-content: space-between;
		gap: 18px;
		padding: 17px 0;
		border-top: 1px solid #eeeaf1;
	}

	.saved-plan-info {
		flex: 1 1 auto;
		min-width: 0;
	}

	.saved-plan-controls,
	.rename-plan-form {
		display: flex;
		align-items: center;
		gap: 10px;
	}

	.saved-plan-controls {
		flex: 0 0 auto;
		justify-content: flex-end;
	}

	.rename-plan-name {
		flex: 1 1 180px;
		max-width: 320px;
	}

	.rename-plan-name input {
		width: 100%;
		min-height: 38px;
		padding: 8px 10px;
	}

	.rename-plan-form {
		flex-wrap: wrap;
		align-items: flex-start;
	}

	.rename-hint {
		flex-basis: 100%;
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

	.plan-title-edit {
		padding: 0;
		border: 0;
		border-bottom: 1px dotted transparent;
		background: transparent;
		color: inherit;
		font: inherit;
		font-weight: 700;
		text-align: left;
		cursor: text;
	}

	.plan-title-edit:hover,
	.plan-title-edit:focus-visible {
		border-bottom-color: currentColor;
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

		.reward-row {
			grid-template-columns: 1fr 1fr;
		}

		.reward-row .reward-name-field {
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

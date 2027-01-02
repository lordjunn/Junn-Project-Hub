import type { BadgeReward } from '#lib/calculator.ts';
import { hasDuplicateCharacterRewardNames } from '#lib/reward-validation.ts';
import { numberFormat } from './format.ts';

export const MAX_REWARDS = 20;

export interface RewardDraft {
	name: string;
	badgesPerItem: number | undefined;
	quantity: number | undefined;
	presetId?: 'maxedCharacter' | 'character' | 'gachaTickets' | 'wipeShop';
}

export interface EventShopStockItem {
	name: string;
	selection: string;
	badgesPerExchange: number;
	maxExchanges: number | null;
}

export interface QuickRewardPreset {
	id: NonNullable<RewardDraft['presetId']>;
	label: string;
	reward: RewardDraft;
}

export type RewardSelection =
	| { ok: true; rewards: BadgeReward[]; target: number }
	| { ok: false; error: string };

export const quickRewardPresets: QuickRewardPreset[] = [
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

export const eventShopStockItems: EventShopStockItem[] = [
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

export function createEmptyReward(): RewardDraft {
	return { name: '', badgesPerItem: undefined, quantity: undefined };
}

export function findShopItem(name: string): EventShopStockItem | undefined {
	return eventShopStockItems.find((item) => item.name === name);
}

/** Shop items matching what has been typed into a reward name field. */
export function filterShopItems(search: string): EventShopStockItem[] {
	const query = search.trim().toLocaleLowerCase();
	return query.length === 0
		? eventShopStockItems
		: eventShopStockItems.filter(
				(item) =>
					item.name.toLocaleLowerCase().includes(query) ||
					item.selection.toLocaleLowerCase().includes(query)
			);
}

function selectedShopExchanges(rewards: RewardDraft[], itemName: string): number {
	return rewards.reduce(
		(total, reward) => (reward.name === itemName ? total + (reward.quantity ?? 0) : total),
		0
	);
}

/** Exchanges left for one row after the other rows' selections, or `null` for unlimited stock. */
export function availableShopExchanges(
	rewards: RewardDraft[],
	item: EventShopStockItem,
	excludingIndex: number
): number | null {
	if (item.maxExchanges === null) return null;
	const alreadySelected = rewards.reduce(
		(total, reward, index) =>
			index !== excludingIndex && reward.name === item.name
				? total + (reward.quantity ?? 0)
				: total,
		0
	);
	return Math.max(0, item.maxExchanges - alreadySelected);
}

export function shopItemStockLabel(
	rewards: RewardDraft[],
	item: EventShopStockItem,
	excludingIndex: number
): string {
	const available = availableShopExchanges(rewards, item, excludingIndex);
	if (available === null) return 'Unlimited stock';
	return `${numberFormat.format(selectedShopExchanges(rewards, item.name))} / ${item.maxExchanges} selected · up to ${numberFormat.format(available)} in this row`;
}

export function maxExchangesForReward(rewards: RewardDraft[], index: number): number | undefined {
	const reward = rewards[index];
	if (!reward) return undefined;
	const item = findShopItem(reward.name);
	if (!item || item.maxExchanges === null) return undefined;
	return availableShopExchanges(rewards, item, index) ?? undefined;
}

export function presetIdForReward(
	reward: Pick<RewardDraft, 'name' | 'badgesPerItem' | 'quantity'>
): RewardDraft['presetId'] {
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

/** The character and max-out presets include the same first copy, so they replace one another. */
function conflictingPresetId(presetId: QuickRewardPreset['id']): RewardDraft['presetId'] | null {
	if (presetId === 'character') return 'maxedCharacter';
	if (presetId === 'maxedCharacter') return 'character';
	return null;
}

export function isPresetSelected(rewards: RewardDraft[], preset: QuickRewardPreset): boolean {
	return rewards.some(({ presetId }) => presetId === preset.id);
}

/** Adds a preset's reward, or removes it when it is already selected. */
export function toggleQuickReward(
	rewards: RewardDraft[],
	preset: QuickRewardPreset
): RewardDraft[] {
	if (isPresetSelected(rewards, preset)) {
		const remainingRewards = rewards.filter(({ presetId }) => presetId !== preset.id);
		return remainingRewards.length > 0 ? remainingRewards : [createEmptyReward()];
	}
	if (preset.id === 'wipeShop') return [{ ...preset.reward, presetId: preset.id }];

	const conflictingId = conflictingPresetId(preset.id);
	const nextRewards = rewards.filter(
		({ presetId }) => presetId !== 'wipeShop' && presetId !== conflictingId
	);
	if (nextRewards.length >= MAX_REWARDS) return rewards;
	return [...nextRewards, { ...preset.reward, presetId: preset.id }];
}

export function isQuickRewardDisabled(rewards: RewardDraft[], preset: QuickRewardPreset): boolean {
	if (preset.id === 'wipeShop' || isPresetSelected(rewards, preset)) return false;
	const conflictingId = conflictingPresetId(preset.id);
	return (
		rewards.filter(({ presetId }) => presetId !== 'wipeShop').length >= MAX_REWARDS &&
		!rewards.some(({ presetId }) => presetId === conflictingId)
	);
}

/** Validates the drafted rewards and totals their Event Badge cost. Blank rows are ignored. */
export function readRewardSelection(drafts: RewardDraft[]): RewardSelection {
	if (drafts.length > MAX_REWARDS) {
		return { ok: false, error: `Choose no more than ${MAX_REWARDS} reward types.` };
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

		const stockItem = findShopItem(name);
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

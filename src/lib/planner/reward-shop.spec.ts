import { describe, expect, it } from 'vitest';
import {
	MAX_REWARDS,
	availableShopExchanges,
	createEmptyReward,
	eventShopStockItems,
	filterShopItems,
	findShopItem,
	isQuickRewardDisabled,
	maxExchangesForReward,
	presetIdForReward,
	quickRewardPresets,
	readRewardSelection,
	toggleQuickReward
} from './reward-shop';
import type { QuickRewardPreset, RewardDraft } from './reward-shop';

function preset(id: QuickRewardPreset['id']): QuickRewardPreset {
	const match = quickRewardPresets.find((candidate) => candidate.id === id);
	if (!match) throw new Error(`Missing preset ${id}`);
	return match;
}

function draft(name: string, badgesPerItem = 100, quantity = 1): RewardDraft {
	return { name, badgesPerItem, quantity };
}

const presetIds = (rewards: RewardDraft[]) => rewards.map(({ presetId }) => presetId);

describe('event shop stock', () => {
	const snapshot = 'Event Snapshot (additional copy)';

	it('prices the wipe-shop preset at the full limited stock', () => {
		const total = eventShopStockItems.reduce(
			(sum, item) => sum + item.badgesPerExchange * (item.maxExchanges ?? 0),
			0
		);
		expect(preset('wipeShop').reward.badgesPerItem).toBe(total);
	});

	it('shares limited stock across duplicate rows', () => {
		const rewards = [draft(snapshot, 100000, 3), draft(snapshot, 100000, 1)];
		expect(maxExchangesForReward(rewards, 0)).toBe(3);
		expect(maxExchangesForReward(rewards, 1)).toBe(1);
	});

	it('does not limit unlimited or custom rewards', () => {
		const coin = findShopItem('Coin (1)');
		expect(coin && availableShopExchanges([draft('Coin (1)', 1, 500)], coin, 1)).toBeNull();
		expect(maxExchangesForReward([draft('Coin (1)'), draft('Mine')], 0)).toBeUndefined();
		expect(maxExchangesForReward([draft('Coin (1)'), draft('Mine')], 1)).toBeUndefined();
	});

	it('searches names case-insensitively and lists everything for a blank search', () => {
		expect(filterShopItems(' PRISM ').map(({ name }) => name)).toEqual([
			'Hope Prism (5)',
			'Band Prisms (5)'
		]);
		expect(filterShopItems('  ')).toHaveLength(eventShopStockItems.length);
	});
});

describe('toggleQuickReward', () => {
	it('replaces the conflicting character preset and keeps other rewards', () => {
		const rewards = toggleQuickReward([draft('Mine')], preset('character'));
		expect(presetIds(toggleQuickReward(rewards, preset('maxedCharacter')))).toEqual([
			undefined,
			'maxedCharacter'
		]);
	});

	it('swaps everything for wipe shop, and wipe shop for the next preset', () => {
		const wiped = toggleQuickReward([draft('Mine')], preset('wipeShop'));
		expect(presetIds(wiped)).toEqual(['wipeShop']);
		expect(presetIds(toggleQuickReward(wiped, preset('gachaTickets')))).toEqual(['gachaTickets']);
	});

	it('leaves one blank row when the last preset is removed', () => {
		const rewards = toggleQuickReward([draft('Mine')], preset('wipeShop'));
		expect(toggleQuickReward(rewards, preset('wipeShop'))).toEqual([createEmptyReward()]);
	});

	it('stops at the reward limit unless a conflicting preset frees a row', () => {
		const full = Array.from({ length: MAX_REWARDS }, (_, index) => draft(`Reward ${index}`));
		expect(isQuickRewardDisabled(full, preset('character'))).toBe(true);
		expect(toggleQuickReward(full, preset('character'))).toBe(full);

		const withCharacter = toggleQuickReward(full.slice(1), preset('character'));
		expect(isQuickRewardDisabled(withCharacter, preset('maxedCharacter'))).toBe(false);
		expect(toggleQuickReward(withCharacter, preset('maxedCharacter'))).toHaveLength(MAX_REWARDS);
	});
});

describe('presetIdForReward', () => {
	it('recognises presets, including the default max-out name', () => {
		expect(presetIdForReward(draft('Gacha ticket', 100000, 3))).toBe('gachaTickets');
		expect(presetIdForReward(draft('Max out character', 475000))).toBe('maxedCharacter');
		expect(presetIdForReward(draft('Gacha ticket', 100000, 2))).toBeUndefined();
	});
});

describe('readRewardSelection', () => {
	it('trims names, skips blank rows and totals the badges', () => {
		expect(
			readRewardSelection([draft(' Mine ', 100, 2), createEmptyReward(), draft('Other', 50)])
		).toEqual({
			ok: true,
			target: 250,
			rewards: [
				{ name: 'Mine', badgesPerItem: 100, quantity: 2 },
				{ name: 'Other', badgesPerItem: 50, quantity: 1 }
			]
		});
	});

	it.each([
		['an incomplete row', [draft('')], 'Complete each reward'],
		['a zero quantity', [draft('Mine', 100, 0)], 'Complete each reward'],
		['two character rewards', [draft('Character'), draft('Max out character')], 'Only one Character'],
		[
			'more than the shop stock across rows',
			[draft('Song Ticket', 5000, 6), draft('Song Ticket', 5000, 5)],
			'Song Ticket is limited to 10 exchanges'
		],
		['an unsafe total', [draft('Mine', Number.MAX_SAFE_INTEGER, 2)], 'too large'],
		[
			'too many rows',
			Array.from({ length: MAX_REWARDS + 1 }, () => createEmptyReward()),
			'no more than 20'
		]
	])('rejects %s', (_, drafts, message) => {
		const selection = readRewardSelection(drafts);
		expect(selection.ok ? '' : selection.error).toContain(message);
	});
});

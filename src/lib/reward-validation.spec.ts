import { describe, expect, it } from 'vitest';
import { hasDuplicateCharacterRewardNames } from './reward-validation';

describe('hasDuplicateCharacterRewardNames', () => {
	it('allows one Character reward', () => {
		expect(hasDuplicateCharacterRewardNames(['Character'])).toBe(false);
	});

	it('treats Character and max-out character presets as the same reward', () => {
		expect(
			hasDuplicateCharacterRewardNames([
				' Character ',
				'Max out character (75k + 400k)'
			])
		).toBe(true);
	});

	it('allows repeated names for other rewards', () => {
		expect(hasDuplicateCharacterRewardNames(['Gacha ticket', 'Gacha ticket'])).toBe(false);
	});
});

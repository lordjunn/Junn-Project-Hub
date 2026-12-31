const characterRewardNames = new Set([
	'character',
	'max out character',
	'max out character (75k + 400k)'
]);

export function hasDuplicateCharacterRewardNames(names: Iterable<string>): boolean {
	let hasCharacterReward = false;
	for (const name of names) {
		if (!characterRewardNames.has(name.trim().toLowerCase())) continue;
		if (hasCharacterReward) return true;
		hasCharacterReward = true;
	}
	return false;
}

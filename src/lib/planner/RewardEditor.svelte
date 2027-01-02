<script lang="ts">
	import { numberFormat } from './format.ts';
	import type { PlanInputs } from './plan-settings.ts';
	import {
		MAX_REWARDS,
		availableShopExchanges,
		createEmptyReward,
		filterShopItems,
		isPresetSelected,
		isQuickRewardDisabled,
		maxExchangesForReward,
		quickRewardPresets,
		shopItemStockLabel,
		toggleQuickReward
	} from './reward-shop.ts';
	import type { EventShopStockItem, QuickRewardPreset, RewardSelection } from './reward-shop.ts';

	interface Props {
		inputs: PlanInputs;
		rewardSelection: RewardSelection;
	}

	let { inputs = $bindable(), rewardSelection }: Props = $props();

	let openShopDropdownIndex = $state<number | null>(null);
	let activeShopOptionIndex = $state(0);
	let filteredShopItems = $derived(
		openShopDropdownIndex === null
			? []
			: filterShopItems(inputs.rewards[openShopDropdownIndex]?.name ?? '')
	);
	let hasRewardInput = $derived(
		inputs.rewards.some(
			({ name, badgesPerItem, quantity }) =>
				name.trim().length > 0 || badgesPerItem !== undefined || quantity !== undefined
		)
	);

	function addEmptyReward(): void {
		closeShopDropdown();
		if (inputs.rewards.length < MAX_REWARDS) {
			inputs.rewards.push(createEmptyReward());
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

	function nextEnabledShopOption(startIndex: number, direction: -1 | 1): number {
		if (filteredShopItems.length === 0) return -1;
		for (let offset = 0; offset < filteredShopItems.length; offset += 1) {
			const index =
				(startIndex + direction * offset + filteredShopItems.length) % filteredShopItems.length;
			const item = filteredShopItems[index];
			if (item && availableShopExchanges(inputs.rewards, item, openShopDropdownIndex ?? -1) !== 0) {
				return index;
			}
		}
		return -1;
	}

	function updateRewardName(index: number, event: Event): void {
		const input = event.currentTarget;
		if (!(input instanceof HTMLInputElement)) return;
		const updatedRewards = [...inputs.rewards];
		const currentReward = updatedRewards[index];
		if (!currentReward) return;
		updatedRewards[index] = { ...currentReward, name: input.value, presetId: undefined };
		inputs.rewards = updatedRewards;
		openShopDropdownIndex = index;
		activeShopOptionIndex = nextEnabledShopOption(0, 1);
	}

	function selectShopItem(index: number, item: EventShopStockItem): void {
		const available = availableShopExchanges(inputs.rewards, item, index);
		if (available === 0) return;
		const updatedRewards = [...inputs.rewards];
		const currentReward = updatedRewards[index];
		if (!currentReward) return;
		updatedRewards[index] = {
			...currentReward,
			name: item.name,
			badgesPerItem: item.badgesPerExchange,
			quantity: available ?? 1,
			presetId: undefined
		};
		inputs.rewards = updatedRewards;
		closeShopDropdown();
	}

	function updateRewardQuantity(index: number, event: Event): void {
		const input = event.currentTarget;
		if (!(input instanceof HTMLInputElement)) return;
		const currentReward = inputs.rewards[index];
		if (!currentReward) return;
		let quantity = input.value === '' ? undefined : Number(input.value);
		const maximum = maxExchangesForReward(inputs.rewards, index);
		if (quantity !== undefined && Number.isFinite(quantity) && maximum !== undefined && quantity > maximum) {
			quantity = maximum;
			input.value = String(maximum);
		}
		const updatedRewards = [...inputs.rewards];
		updatedRewards[index] = { ...currentReward, quantity };
		inputs.rewards = updatedRewards;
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
			if (item && availableShopExchanges(inputs.rewards, item, index) !== 0) {
				event.preventDefault();
				selectShopItem(index, item);
			}
		}
	}

	function removeReward(index: number): void {
		closeShopDropdown();
		inputs.rewards = inputs.rewards.filter((_, row) => row !== index);
	}

	function toggleReward(preset: QuickRewardPreset): void {
		closeShopDropdown();
		inputs.rewards = toggleQuickReward(inputs.rewards, preset);
	}

	function removeAllRewards(): void {
		closeShopDropdown();
		inputs.rewards = [createEmptyReward()];
	}

	function addFirstCopyBadges(): void {
		if (!Number.isSafeInteger(inputs.currentBadges) || inputs.currentBadges < 0) {
			inputs.currentBadges = 75000;
		} else if (inputs.currentBadges <= Number.MAX_SAFE_INTEGER - 75000) {
			inputs.currentBadges += 75000;
		}
	}
</script>

<div class="input-section">
	<div class="subheading reward-heading">
		<div>
			<h3>Event Badge rewards</h3>
			<p>Choose the rewards you want. Their Event Badge costs add up to your Event Badge goal.</p>
		</div>
		<div class="reward-actions">
			<button class="add-row" type="button" disabled={inputs.rewards.length >= MAX_REWARDS} onclick={addEmptyReward}>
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
					'quick-add-selected': isPresetSelected(inputs.rewards, preset)
				}}
				type="button"
				aria-pressed={isPresetSelected(inputs.rewards, preset)}
				disabled={isQuickRewardDisabled(inputs.rewards, preset)}
				onclick={() => toggleReward(preset)}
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
		{#each inputs.rewards as reward, index}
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
									disabled={availableShopExchanges(inputs.rewards, item, index) === 0}
									onpointerdown={(event) => event.preventDefault()}
									onpointermove={() => (activeShopOptionIndex = optionIndex)}
									onclick={() => selectShopItem(index, item)}
								>
									<span class="shop-item-name">{item.name}</span>
									<span class="shop-item-details">
										{numberFormat.format(item.badgesPerExchange)} badges / exchange · {shopItemStockLabel(inputs.rewards, item, index)}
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
						max={maxExchangesForReward(inputs.rewards, index)}
						step="1"
						value={reward.quantity ?? ''}
						oninput={(event) => updateRewardQuantity(index, event)}
					/>
				</label>
				<button
					class="remove-row"
					type="button"
					aria-label={`Remove reward ${index + 1}`}
					disabled={inputs.rewards.length === 1}
					onclick={() => removeReward(index)}
				>
					Remove
				</button>
			</div>
		{/each}
	</div>

	<label class="single-field">
		<span>Current Event Badges</span>
		<input type="number" min="0" step="1" bind:value={inputs.currentBadges} />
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

<style>
	.reward-actions,
	.quick-add-controls {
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

	.reward-heading {
		display: flex;
		align-items: flex-start;
		justify-content: space-between;
		gap: 16px;
	}

	.reward-heading h3 {
		margin-bottom: 6px;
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

	@media (max-width: 560px) {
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
	}
</style>

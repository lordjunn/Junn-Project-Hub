<script lang="ts">
	import { enhance } from '$app/forms';
	import type { BadgeReward } from '#lib/calculator.ts';
	import type { PlanInputs } from './plan-settings.ts';

	interface Props {
		signedIn: boolean;
		planName: string;
		inputs: PlanInputs;
		/** The selected rewards, or `null` while the plan cannot be calculated. */
		rewards: BadgeReward[] | null;
		daysRemaining: number;
		endTimestamp: number;
		editingPlanId: string | null;
		/** Whether the form differs from the loaded plan, or no plan is loaded. */
		unsaved: boolean;
		saveError: string | undefined;
		/** Called with the new plan's ID, or `null` when an existing plan was updated. */
		onSaved: (savedPlanId: string | null) => void;
		onStopEditing: () => void;
	}

	let {
		signedIn,
		planName = $bindable(),
		inputs,
		rewards,
		daysRemaining,
		endTimestamp,
		editingPlanId,
		unsaved,
		saveError,
		onSaved,
		onStopEditing
	}: Props = $props();
</script>

{#if signedIn && rewards}
	{#if unsaved}
		<form
			class="save-form"
			method="POST"
			action="?/save"
			{@attach enhance(() => async ({ result: actionResult, update }) => {
				await update({ reset: false });
				if (actionResult.type !== 'success' || !actionResult.data) return;
				const actionData = actionResult.data;
				if ('savedPlanId' in actionData && typeof actionData.savedPlanId === 'string') {
					onSaved(actionData.savedPlanId);
				} else if ('updated' in actionData && actionData.updated === true) {
					onSaved(null);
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
		<input type="hidden" name="currentPoints" value={inputs.currentPoints} />
		<input type="hidden" name="targetPoints" value={inputs.targetPoints} />
		<input
			type="hidden"
			name="daysRemaining"
			value={Math.ceil(Math.max(0, daysRemaining))}
		/>
		<input type="hidden" name="timeMode" value={inputs.timeMode} />
		{#if inputs.timeMode === 'deadline'}
			<input type="hidden" name="deadlineAt" value={endTimestamp} />
		{/if}
		<input
			type="hidden"
			name="regularCharacterBonusPercent"
			value={inputs.regularCharacterBonusPercent}
		/>
		<input
			type="hidden"
			name="regularSnapshotBonusPercent"
			value={inputs.regularSnapshotBonusPercent}
		/>
		<input type="hidden" name="regularScoreRank" value={inputs.regularScoreRank} />
		<input type="hidden" name="currentBadges" value={inputs.currentBadges} />
		<input
			type="hidden"
			name="challengeCharacterBonusPercent"
			value={inputs.challengeCharacterBonusPercent}
		/>
		<input
			type="hidden"
			name="challengeSnapshotBonusPercent"
			value={inputs.challengeSnapshotBonusPercent}
		/>
		<input type="hidden" name="challengeScoreRank" value={inputs.challengeScoreRank} />
		<input type="hidden" name="currentChallengePoints" value={inputs.currentChallengePoints} />
		<input type="hidden" name="challengeSpendThreshold" value={inputs.challengeSpendThreshold} />
		<input type="hidden" name="challengeLivesPerPlay" value={inputs.challengeLivesPerPlay} />
		<input type="hidden" name="currentFlames" value={inputs.currentFlames} />
		<input type="hidden" name="flamesGainedPerDay" value={inputs.flamesGainedPerDay} />
		<input type="hidden" name="adsPerDay" value={inputs.adsPerDay} />
		<input type="hidden" name="flamesPerPlay" value={inputs.flamesPerPlay} />
		<input type="hidden" name="skipFlamesPerDay" value={inputs.skipFlamesPerDay} />
		{#each rewards as reward}
			<input type="hidden" name="rewardName" value={reward.name} />
			<input type="hidden" name="badgesPerItem" value={reward.badgesPerItem} />
			<input type="hidden" name="rewardQuantity" value={reward.quantity} />
		{/each}
		<button class="button" type="submit">
			{editingPlanId ? 'Update saved plan' : 'Save new plan'}
		</button>
		{#if editingPlanId}
			<button class="text-button" type="button" onclick={onStopEditing}>Stop editing</button>
		{/if}
		</form>
	{:else}
		<p class="field-note" role="status">This saved plan has no unsaved changes.</p>
		{#if editingPlanId}
			<button class="text-button" type="button" onclick={onStopEditing}>Stop editing</button>
		{/if}
	{/if}
	{#if saveError}
		<p class="error-message" role="alert">{saveError}</p>
	{/if}
{:else if !signedIn}
	<p class="save-prompt"><a href="/account">Sign in</a> to save this plan across devices.</p>
{/if}

<style>
	.save-form {
		display: flex;
		align-items: center;
		justify-content: flex-start;
		flex-wrap: wrap;
		gap: 20px;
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

	.save-prompt a {
		text-decoration-color: #9c79d0;
		text-underline-offset: 3px;
	}
</style>

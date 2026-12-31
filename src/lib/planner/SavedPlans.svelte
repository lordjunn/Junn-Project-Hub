<script lang="ts">
	import { numberFormat } from './format.ts';
	import type { SavedPlan } from './plan-settings.ts';

	interface Props {
		plans: SavedPlan[];
		saved: boolean;
		updated: boolean;
		renamed: boolean;
		renameError: string | undefined;
		onLoad: (plan: SavedPlan) => void;
		onEdit: (plan: SavedPlan) => void;
	}

	let { plans, saved, updated, renamed, renameError, onLoad, onEdit }: Props = $props();

	let renamingPlanId = $state<string | null>(null);
	let renameName = $state('');
	let renameNameInput = $state<HTMLInputElement | undefined>();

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
</script>

<section class="saved-plans" aria-labelledby="saved-plans-title">
	<div class="section-heading">
		<div>
			<p class="eyebrow">YOUR ACCOUNT</p>
			<h2 id="saved-plans-title">Saved plans</h2>
		</div>
	</div>
	{#if saved}
		<p class="success-message" role="status">Plan saved.</p>
	{/if}
	{#if updated}
		<p class="success-message" role="status">Saved plan updated.</p>
	{/if}
	{#if renamed}
		<p class="success-message" role="status">Plan name updated.</p>
	{/if}
	{#if renameError}
		<p class="error-message" role="alert">{renameError}</p>
	{/if}
	{#if plans.length === 0}
		<p class="empty-state">Your saved plans will appear here.</p>
	{:else}
		<ul class="plan-list">
			{#each plans as plan (plan.id)}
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
						<button class="text-button" type="button" onclick={() => onLoad(plan)}>
							Load plan
						</button>
						<button class="text-button" type="button" onclick={() => onEdit(plan)}>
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

<style>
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

	.success-message {
		color: #2f704c;
		font-size: 0.92rem;
	}

	@media (max-width: 760px) {
		.plan-list li {
			align-items: stretch;
			flex-direction: column;
			gap: 12px;
		}

		.saved-plan-controls {
			flex-wrap: wrap;
			justify-content: flex-start;
		}
	}
</style>

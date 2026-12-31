<script lang="ts">
	import { EVENT_CHARACTER_REWARD_POINTS, EVENT_PT_TARGETS } from '#lib/calculator.ts';
	import { numberFormat } from './format.ts';
	import type { PlanInputs } from './plan-settings.ts';

	let { inputs = $bindable() }: { inputs: PlanInputs } = $props();

	const eventSrTargets = new Set<number>(EVENT_CHARACTER_REWARD_POINTS);
	const quickTargetPoints = [75000, 525000, 900000] as const;
</script>

<div class="input-section">
	<h3>Event Pts target and current progress</h3>
	<div class="fields">
		<label>
			<span>Current Event Pts</span>
			<input type="number" min="0" step="1" bind:value={inputs.currentPoints} />
		</label>
		<label>
			<span>Target Event Pts</span>
			<select bind:value={inputs.targetPoints}>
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
				aria-pressed={inputs.targetPoints === value}
				onclick={() => (inputs.targetPoints = value)}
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

<style>
	.target-quick-select {
		display: flex;
		flex-wrap: wrap;
		align-items: center;
		gap: 8px;
		margin-top: 14px;
		color: #5f5965;
		font-size: 0.84rem;
	}
</style>

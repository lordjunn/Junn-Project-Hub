<script lang="ts">
	import { SCORE_RANKS } from '#lib/calculator.ts';
	import type { calculateFreeLiveYields } from '#lib/calculator.ts';
	import { numberFormat } from './format.ts';
	import type { PlanInputs } from './plan-settings.ts';

	interface Props {
		inputs: PlanInputs;
		regularYields: ReturnType<typeof calculateFreeLiveYields>;
	}

	let { inputs = $bindable(), regularYields }: Props = $props();
</script>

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
			<input type="number" min="0" step="1" bind:value={inputs.regularCharacterBonusPercent} />
		</label>
		<label>
			<span>Snapshot / item bonus (%)</span>
			<input type="number" min="0" step="1" bind:value={inputs.regularSnapshotBonusPercent} />
		</label>
		<label>
			<span>Free Live score rank</span>
			<select bind:value={inputs.regularScoreRank}>
				{#each SCORE_RANKS as rank}
					<option value={rank}>{rank}</option>
				{/each}
			</select>
		</label>
		<label>
			<span>Flames per Free Live</span>
			<input type="number" min="1" step="1" bind:value={inputs.flamesPerPlay} />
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

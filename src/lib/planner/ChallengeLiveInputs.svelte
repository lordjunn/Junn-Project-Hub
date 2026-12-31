<script lang="ts">
	import {
		CHALLENGE_LIVES_PER_PLAY_OPTIONS,
		CHALLENGE_POINTS_PER_LIVE,
		SCORE_RANKS
	} from '#lib/calculator.ts';
	import type { calculateChallengeLiveYields } from '#lib/calculator.ts';
	import { numberFormat } from './format.ts';
	import type { PlanInputs } from './plan-settings.ts';

	interface Props {
		inputs: PlanInputs;
		challengeYields: ReturnType<typeof calculateChallengeLiveYields>;
	}

	let { inputs = $bindable(), challengeYields }: Props = $props();
</script>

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
			<input type="number" min="0" step="1" bind:value={inputs.challengeCharacterBonusPercent} />
		</label>
		<label>
			<span>Snapshot / item bonus (%)</span>
			<input type="number" min="0" step="1" bind:value={inputs.challengeSnapshotBonusPercent} />
		</label>
		<label>
			<span>Challenge Live score rank</span>
			<select bind:value={inputs.challengeScoreRank}>
				{#each SCORE_RANKS as rank}
					<option value={rank}>{rank}</option>
				{/each}
			</select>
		</label>
		<label>
			<span>Current challenge points (CP)</span>
			<input type="number" min="0" step="1" bind:value={inputs.currentChallengePoints} />
		</label>
		<label>
			<span>Spend when projected CP reaches (CP)</span>
			<input type="number" min="1" step="1" bind:value={inputs.challengeSpendThreshold} />
		</label>
		<label>
			<span>Preferred CP bundle per Challenge Live</span>
			<select bind:value={inputs.challengeLivesPerPlay}>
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
				{numberFormat.format(challengeYields.yields.eventPointsPerLive * inputs.challengeLivesPerPlay)}
				Event Pts / Challenge Live at {numberFormat.format(CHALLENGE_POINTS_PER_LIVE * inputs.challengeLivesPerPlay)} CP
			</span>
			<span>
				{numberFormat.format(challengeYields.yields.badgesPerLive * inputs.challengeLivesPerPlay)}
				Event Badges / Challenge Live at {numberFormat.format(CHALLENGE_POINTS_PER_LIVE * inputs.challengeLivesPerPlay)} CP
			</span>
		</div>
	{:else}
		<p class="validation-message" role="alert">{challengeYields.error}</p>
	{/if}
</div>

<style>
	.challenge-section {
		border-bottom: 1px solid #eeeaf1;
	}
</style>

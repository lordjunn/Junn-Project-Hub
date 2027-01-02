<script lang="ts">
	import { ESTIMATED_LIVE_DURATION_MINUTES } from '#lib/calculator.ts';
	import type { CalculationResult } from '#lib/calculator.ts';
	import ProgressTimeline from '#lib/ProgressTimeline.svelte';
	import {
		formatChallengeBundleSummary,
		formatDailyRegularPlayTime,
		formatEstimatedPlayTime,
		numberFormat,
		oneDecimalFormat
	} from './format.ts';
	import type { PlanInputs } from './plan-settings.ts';
	import type { RewardSelection } from './reward-shop.ts';

	interface Milestone {
		value: number;
		label: string;
	}

	interface Props {
		inputs: PlanInputs;
		result: CalculationResult;
		rewardSelection: RewardSelection;
		eventPointMilestones: Milestone[];
		rewardMilestones: Milestone[];
		daysRemaining: number;
		now: number;
		challengeAdvice: string;
		flameActionAdvice: string | null;
	}

	let {
		inputs,
		result,
		rewardSelection,
		eventPointMilestones,
		rewardMilestones,
		daysRemaining,
		now,
		challengeAdvice,
		flameActionAdvice
	}: Props = $props();

	// Keep this component mounted while inputs are invalid so the chosen chart view survives.
	let expandedChart = $state<'eventPoints' | 'eventBadges' | null>(null);
	let chartView = $state<'separate' | 'together'>('separate');

	function toggleChartExpansion(track: 'eventPoints' | 'eventBadges'): void {
		expandedChart = expandedChart === track ? null : track;
	}
</script>

{#if result.ok}
	<div class="chart-view-controls" role="group" aria-label="Chart view">
		<span>Chart view</span>
		<button
			class={{ 'add-row': true, 'quick-add-selected': chartView === 'separate' }}
			type="button"
			aria-pressed={chartView === 'separate'}
			onclick={() => (chartView = 'separate')}
		>
			Separate
		</button>
		<button
			class={{ 'add-row': true, 'quick-add-selected': chartView === 'together' }}
			type="button"
			aria-pressed={chartView === 'together'}
			onclick={() => (chartView = 'together')}
		>
			Together
		</button>
		<span>In Together view, each line is shown as a percentage of its own goal.</span>
	</div>
	{#if chartView === 'together'}
		<div class="chart-grid chart-grid-combined">
			<div class="chart-panel">
				<ProgressTimeline
					label="Event Pts + Event Badges"
					track="eventPoints"
					current={inputs.currentPoints}
					target={inputs.targetPoints ?? 0}
					projected={result.eventPoints.projectedTotal}
					points={result.timeline}
					checkpoints={[]}
					durationDays={daysRemaining}
					timeMode={inputs.timeMode}
					startTimestamp={now}
					expanded={false}
					showChallengePoints={false}
					togetherMode={true}
					comparisonCurrent={inputs.currentBadges}
					comparisonTarget={rewardSelection.ok ? rewardSelection.target : 1}
					comparisonProjected={result.eventCurrency.projectedTotal}
					allowExpansion={false}
					onToggleExpand={() => {}}
				/>
			</div>
		</div>
	{:else}
	<div class={{ 'chart-grid-expanded': expandedChart !== null, 'chart-grid': true }}>
		<div
			class={{
				'chart-panel': true,
				'chart-panel-expanded': expandedChart === 'eventPoints',
				'chart-panel-secondary': expandedChart === 'eventBadges'
			}}
		>
			<ProgressTimeline
				label="Event Pts"
				track="eventPoints"
				current={inputs.currentPoints}
				target={inputs.targetPoints ?? 0}
				projected={result.eventPoints.projectedTotal}
				points={result.timeline}
				checkpoints={eventPointMilestones}
				durationDays={daysRemaining}
				timeMode={inputs.timeMode}
				startTimestamp={now}
				expanded={expandedChart === 'eventPoints'}
				showChallengePoints={true}
				togetherMode={false}
				comparisonCurrent={inputs.currentBadges}
				comparisonTarget={rewardSelection.ok ? rewardSelection.target : 1}
				comparisonProjected={result.eventCurrency.projectedTotal}
				allowExpansion={true}
				onToggleExpand={() => toggleChartExpansion('eventPoints')}
			/>
		</div>
		<div
			class={{
				'chart-panel': true,
				'chart-panel-expanded': expandedChart === 'eventBadges',
				'chart-panel-secondary': expandedChart === 'eventPoints'
			}}
		>
			<ProgressTimeline
				label="Event Badges"
				track="eventBadges"
				current={inputs.currentBadges}
				target={rewardSelection.ok ? rewardSelection.target : 0}
				projected={result.eventCurrency.projectedTotal}
				points={result.timeline}
				checkpoints={rewardMilestones}
				durationDays={daysRemaining}
				timeMode={inputs.timeMode}
				startTimestamp={now}
				expanded={expandedChart === 'eventBadges'}
				showChallengePoints={true}
				togetherMode={false}
				comparisonCurrent={inputs.currentPoints}
				comparisonTarget={inputs.targetPoints ?? 1}
				comparisonProjected={result.eventPoints.projectedTotal}
				allowExpansion={true}
				onToggleExpand={() => toggleChartExpansion('eventBadges')}
			/>
		</div>
	</div>
	{/if}

	<div class="results" aria-live="polite">
		<div class="section-heading">
			<div>
				<p class="eyebrow">PLAN SUMMARY</p>
				<h3>Progress and pace</h3>
			</div>
		</div>
		<div class="result-grid">
			<div class="result-card">
				<h4>Event Badges</h4>
				<p class="result-primary">
					<strong>{numberFormat.format(result.eventCurrency.remaining)}</strong>
					<span>Event Badges to go</span>
				</p>
				<div class="result-details">
					<div>
						<span>Event Badges per day</span>
						<strong>
							{result.eventCurrency.requiredPerDay === null
								? 'No time left'
								: numberFormat.format(result.eventCurrency.requiredPerDay)}
						</strong>
					</div>
					<div>
						<span>Free Live count (excluding Challenge Live)</span>
						<strong>{numberFormat.format(result.eventCurrency.estimatedRegularPlays)}</strong>
					</div>
				</div>
			</div>
			<div class="result-card">
				<h4>Event Pts</h4>
				<p class="result-primary">
					<strong>{numberFormat.format(result.eventPoints.remaining)}</strong>
					<span>Event Pts to go</span>
				</p>
				<div class="result-details">
					<div>
						<span>Event Pts per day</span>
						<strong>
							{result.eventPoints.requiredPerDay === null
								? 'No time left'
								: numberFormat.format(result.eventPoints.requiredPerDay)}
						</strong>
					</div>
					<div>
						<span>Free Live count (excluding Challenge Live)</span>
						<strong>{numberFormat.format(result.eventPoints.estimatedRegularPlays)}</strong>
					</div>
				</div>
			</div>
		</div>

		<div class="challenge-advice">
			<div>
				<p class="eyebrow">CHALLENGE LIVE SUGGESTION</p>
				<p>{challengeAdvice}</p>
			</div>
			<div class="challenge-totals">
				<span>
					Challenge Live count: {numberFormat.format(result.challengeSpend.plays)}
					{#if result.challengeSpend.bundleSizes.length > 0}
						({formatChallengeBundleSummary(result.challengeSpend.bundleSizes)} Event Pts and Event Badge rewards)
					{/if}
					· {numberFormat.format(result.challengeSpend.pointsSpent)} CP spent
				</span>
				<span>{oneDecimalFormat.format(result.flameProjection.challengePointsPerDay)} CP/day from daily flame gains and ads</span>
				<span>+{numberFormat.format(result.challengeSpend.pointsEarnedFromRegularPlays)} CP from Free Lives</span>
				{#if result.challengeSpend.pointsEarnedFromSkips > 0}
					<span>+{numberFormat.format(result.challengeSpend.pointsEarnedFromSkips)} CP from daily skips</span>
				{/if}
				<span>{numberFormat.format(result.challengeSpend.pointsAvailable)} CP before spending</span>
				<span>{numberFormat.format(result.challengeSpend.pointsLeft)} CP left</span>
			</div>
		</div>

		<div class="flame-outlook">
			<div>
				<p class="eyebrow">FLAME OUTLOOK</p>
				<p>
					{#if result.flameProjection.canReachWithFlames}
						The plan schedules {numberFormat.format(result.flameProjection.plannedRegularPlays)}
						Free Lives; your flame supply covers them.
					{:else}
						You need {numberFormat.format(result.flameProjection.requiredRegularPlays)} Free
						{result.flameProjection.requiredRegularPlays === 1 ? 'Live' : 'Lives'}
						to reach both goals, but are short
						<strong>{numberFormat.format(result.flameProjection.additionalFlamesNeeded)} flames</strong>
						at the selected daily gain and ad rate.
					{/if}
				</p>
			</div>
			<div class="flame-totals">
				<span>{numberFormat.format(result.flameProjection.baseFlamesAvailable)} total flames available</span>
				<span>+{numberFormat.format(result.flameProjection.flamesFromAds)} from ads</span>
				{#if result.flameProjection.flamesUsedForSkips > 0}
					<span>
						{numberFormat.format(inputs.skipFlamesPerDay)}/reset window for skips · {numberFormat.format(result.flameProjection.flamesUsedForSkips)} total through the event
					</span>
				{/if}
				{#if result.flameProjection.fundedSkipFlames > 0}
					<span>
						{numberFormat.format(result.flameProjection.fundedSkipFlames)} skip flames funded · rewards included
					</span>
				{/if}
				{#if result.flameProjection.unfundedSkipFlames > 0}
					<span>
						{numberFormat.format(result.flameProjection.unfundedSkipFlames)} more flames needed
						to fund the selected skips across reset windows.
					</span>
				{/if}
				<span>{numberFormat.format(result.flameProjection.totalAvailable)} flames left for Free Lives</span>
				<span>
					{numberFormat.format(result.flameProjection.plannedRegularPlays)} Free Lives planned ·
					{numberFormat.format(result.flameProjection.regularPlayCapacity)} Free Lives flame-funded
				</span>
				<span>
					Estimated live time: {formatEstimatedPlayTime(
						result.flameProjection.plannedRegularPlays,
						result.challengeSpend.plays
					)} (up to {ESTIMATED_LIVE_DURATION_MINUTES} min per Free Live or Challenge Live)
				</span>
				<span>
					Estimated Free Live time per day: {formatDailyRegularPlayTime(
						inputs.flamesGainedPerDay,
						inputs.flamesPerPlay,
						inputs.adsPerDay,
						inputs.skipFlamesPerDay
					)} (daily flames + ads − skip spend, rounded up to a whole Free Live)
				</span>
			</div>
		</div>
		{#if flameActionAdvice}
			<p class="flame-recommendation">{flameActionAdvice}</p>
		{/if}
		{#if result.eventCurrency.requiredPerDay === null || result.eventPoints.requiredPerDay === null}
			<p class="result-note">
				At least one goal remains, but the event has ended. The projection uses current flames and CP only.
			</p>
		{/if}
	</div>
{:else}
	<p class="validation-message" role="alert">{result.error}</p>
{/if}

<style>
	.chart-view-controls {
		display: flex;
		flex-wrap: wrap;
		align-items: center;
		gap: 8px;
		margin-top: 18px;
		color: #5f5965;
		font-size: 0.88rem;
	}

	.chart-grid {
		display: grid;
		grid-template-columns: repeat(2, minmax(0, 1fr));
		gap: 18px;
		padding: 24px 0;
	}

	.chart-panel {
		min-width: 0;
	}

	.chart-grid-combined {
		grid-template-columns: minmax(0, 1fr);
	}

	.chart-grid-expanded .chart-panel-expanded {
		grid-column: 1 / -1;
		order: -1;
	}

	.chart-grid-expanded .chart-panel-secondary {
		grid-column: 1;
		order: 0;
	}

	.results {
		margin-top: 8px;
		padding: 24px;
		border-radius: 14px;
		background: #f5f0fb;
	}

	.results .section-heading {
		margin-bottom: 16px;
	}

	.results .section-heading h3 {
		margin: 0;
		font-size: 1.28rem;
	}

	.result-grid {
		display: grid;
		grid-template-columns: repeat(2, minmax(0, 1fr));
		gap: 14px;
	}

	.result-card {
		padding: 18px;
		border: 1px solid #e8e0f0;
		border-radius: 12px;
		background: #fff;
	}

	.result-card h4 {
		margin-bottom: 8px;
		color: #5f5965;
		font-size: 0.9rem;
	}

	.result-primary {
		display: flex;
		align-items: baseline;
		gap: 9px;
		margin: 0 0 18px;
	}

	.result-primary strong {
		font-size: clamp(1.7rem, 4vw, 2.5rem);
		letter-spacing: -0.06em;
	}

	.result-primary span,
	.result-details span {
		color: #665c6e;
		font-size: 0.84rem;
	}

	.result-details {
		display: grid;
		grid-template-columns: 1fr 1fr;
		gap: 12px;
	}

	.result-details div {
		display: grid;
		gap: 5px;
	}

	.result-details strong {
		font-size: 1rem;
	}

	.challenge-advice,
	.flame-outlook {
		display: flex;
		align-items: center;
		justify-content: space-between;
		gap: 20px;
		margin-top: 16px;
		padding: 18px;
		border-radius: 12px;
	}

	.challenge-advice {
		background: #ebe3f5;
	}

	.flame-outlook {
		border: 1px solid #e8e0f0;
		background: #fff;
	}

	.challenge-advice .eyebrow,
	.flame-outlook .eyebrow {
		margin-bottom: 7px;
	}

	.challenge-advice p:last-child,
	.flame-outlook p:last-child {
		margin: 0;
		color: #51485b;
		font-size: 0.9rem;
		line-height: 1.5;
	}

	.challenge-totals,
	.flame-totals {
		display: grid;
		gap: 5px;
		flex: 0 0 auto;
		color: #51485b;
		font-size: 0.82rem;
		text-align: right;
	}

	.result-note,
	.flame-recommendation {
		margin: 16px 0 0;
		font-size: 0.9rem;
		line-height: 1.5;
	}

	.result-note {
		color: #8b2f3e;
	}

	.flame-recommendation {
		padding: 12px 14px;
		border-radius: 10px;
		background: #ebe3f5;
		color: #51485b;
	}

	@media (max-width: 850px) {
		.chart-grid {
			grid-template-columns: 1fr;
		}

		.chart-grid-expanded .chart-panel-secondary {
			grid-column: 1;
		}
	}

	@media (max-width: 760px) {
		.challenge-advice,
		.flame-outlook {
			align-items: flex-start;
			flex-direction: column;
		}

		.challenge-totals,
		.flame-totals {
			text-align: left;
		}
	}

	@media (max-width: 560px) {
		.result-grid {
			grid-template-columns: 1fr;
		}
	}
</style>

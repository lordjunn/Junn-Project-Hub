<script lang="ts">
	import { MAX_ADS_PER_DAY } from '#lib/calculator.ts';
	import { getNextAdResetTimestamp } from './event-schedule.ts';
	import { formatDateTimeLabel } from './format.ts';
	import type { PlanInputs } from './plan-settings.ts';

	interface Props {
		inputs: PlanInputs;
		now: number;
		eventDeadline: { eventId: number; isCurrent: boolean } | null;
		eventLookupError: string | null;
	}

	let { inputs = $bindable(), now, eventDeadline, eventLookupError }: Props = $props();

	let nextAdResetLabel = $derived(formatDateTimeLabel(getNextAdResetTimestamp(now)));
</script>

<div class="input-section">
	<div class="subheading">
		<h3>Flames and event end</h3>
		<p>One ad adds 10 flames, at most two ads per reset. Flames multiply Free Live yields.</p>
	</div>
	<div class="fields">
		<label>
			<span>Current flames</span>
			<input type="number" min="0" step="1" bind:value={inputs.currentFlames} />
		</label>
		<label>
			<span>Natural flames gained per day</span>
			<input type="number" min="0" step="1" bind:value={inputs.flamesGainedPerDay} />
		</label>
		<label>
			<span>Flames spent per skip (one per reset)</span>
			<input type="number" min="0" max="16" step="1" bind:value={inputs.skipFlamesPerDay} />
		</label>
		<label>
			<span>Ads available per reset (0–{MAX_ADS_PER_DAY})</span>
			<input
				type="number"
				min="0"
				max={MAX_ADS_PER_DAY}
				step="1"
				bind:value={inputs.adsPerDay}
			/>
		</label>
		<label>
			<span>Time remaining input</span>
			<select bind:value={inputs.timeMode}>
				<option value="days">Days remaining</option>
				<option value="deadline">Event end date and time</option>
			</select>
		</label>
		{#if inputs.timeMode === 'days'}
			<label>
				<span>Days remaining</span>
				<input type="number" min="0" step="1" bind:value={inputs.daysRemaining} />
			</label>
		{:else}
			<label>
				<span>Event ends at</span>
				<input type="datetime-local" bind:value={inputs.deadline} />
			</label>
		{/if}
	</div>
	<p class="field-note">
		Projection = (number of 9 a.m. gains × Natural flames gained per day) + (ads per reset × 10 ×
		number of ad resets). There is no separate overnight-rest bonus. After 9 p.m., wait for the next
		local 9 a.m.; at 11 p.m., tomorrow's 9 a.m. is day one. Natural gains at or after the event end
		are not counted, so a 9 a.m. deadline three days away gives 3 gains at 9 a.m. and 2 at 10 p.m.
		Ads reset at 3 a.m. Malaysia Time (MYT, UTC+8); the next reset is {nextAdResetLabel} in your
		browser's timezone. At most one daily skip is available per 3 a.m. MYT reset window, including the current
		window. Funded skips count Event Pts, Event Badges, and CP at the configured Free Live yield per flame.
	</p>
	{#if eventDeadline?.isCurrent}
		<p class="field-note" role="status">
			Auto-filled from <a href={`https://haneoka.org/intl/en/events/${eventDeadline.eventId}/`}>
				Haneoka.org event #{eventDeadline.eventId}
			</a>. Refresh this page to check for schedule updates; source times are interpreted as UTC
			and shown in your local timezone.
		</p>
	{:else if eventDeadline}
		<p class="field-note" role="status">
			The latest listed event,
			<a href={`https://haneoka.org/intl/en/events/${eventDeadline.eventId}/`}>
				#{eventDeadline.eventId}
			</a>,
			has ended and no next event page is available yet. Set the deadline manually for now.
		</p>
	{:else if eventLookupError}
		<p class="validation-message" role="status">{eventLookupError}</p>
	{/if}
</div>

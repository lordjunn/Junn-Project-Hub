<script lang="ts">
	import type { TimelinePoint, TimeMode } from '#lib/calculator.ts';

	interface Milestone {
		value: number;
		label: string;
	}

	interface Props {
		label: string;
		track: 'eventPoints' | 'eventBadges';
		current: number;
		target: number;
		projected: number;
		points: TimelinePoint[];
		checkpoints: Milestone[];
		durationDays: number;
		timeMode: TimeMode;
		startTimestamp: number;
		expanded: boolean;
		showChallengePoints: boolean;
		togetherMode: boolean;
		comparisonCurrent: number;
		comparisonTarget: number;
		comparisonProjected: number;
		allowExpansion: boolean;
		onToggleExpand: () => void;
	}

	let {
		label,
		track,
		current,
		target,
		projected,
		points,
		checkpoints,
		durationDays,
		timeMode,
		startTimestamp,
		expanded,
		showChallengePoints,
		togetherMode,
		comparisonCurrent,
		comparisonTarget,
		comparisonProjected,
		allowExpansion,
		onToggleExpand
	}: Props = $props();

	const left = 78;
	let right = $derived(showChallengePoints ? 590 : 640);
	const top = 28;
	const bottom = 250;
	const viewBoxWidth = 680;
	const viewBoxHeight = 310;
	const numberFormat = new Intl.NumberFormat('en-US');
	const percentFormat = new Intl.NumberFormat('en-US', { maximumFractionDigits: 1 });
	const zoomTimeFormat = new Intl.DateTimeFormat(undefined, {
		month: 'short',
		day: 'numeric',
		hour: 'numeric',
		minute: '2-digit'
	});
	const minimumZoomDays = 1 / 4;
	let zoomStartFraction = $state(0);
	let zoomEndFraction = $state(1);
	let zoomDomainDays = $derived(Math.max(durationDays, 0.0001));
	let minimumZoomFraction = $derived(Math.min(1, minimumZoomDays / zoomDomainDays));
	let isZoomed = $derived(zoomStartFraction > 0 || zoomEndFraction < 1);
	let visibleStartDays = $derived(zoomStartFraction * zoomDomainDays);
	let visibleEndDays = $derived(zoomEndFraction * zoomDomainDays);
	let visibleDurationDays = $derived(Math.max(visibleEndDays - visibleStartDays, 0.0001));
	let visiblePoints = $derived(
		points.filter((point) => point.timeDays >= visibleStartDays && point.timeDays <= visibleEndDays)
	);
	let plotPoints = $derived.by(() => {
		let previousPoint: TimelinePoint | null = null;
		const inRange: TimelinePoint[] = [];
		for (const point of points) {
			if (point.timeDays < visibleStartDays) previousPoint = point;
			else if (point.timeDays <= visibleEndDays) inRange.push(point);
			else break;
		}

		const startPoint = previousPoint ?? inRange[0] ?? points[0];
		const startsAtEvent = inRange[0]?.timeDays === visibleStartDays;
		const plotted = startPoint && !startsAtEvent
			? [{ ...startPoint, timeDays: visibleStartDays }, ...inRange]
			: [...inRange];
		const lastPoint = plotted[plotted.length - 1] ?? startPoint;
		if (lastPoint && lastPoint.timeDays < visibleEndDays) {
			plotted.push({ ...lastPoint, timeDays: visibleEndDays });
		}
		return plotted;
	});
	const eventValue = (point: TimelinePoint) =>
		track === 'eventPoints' ? point.eventPoints : point.eventBadges;
	const percentOfGoal = (value: number, goal: number) => (value / Math.max(goal, 1)) * 100;
	let hoveredIndex = $state<number | null>(null);
	let lockedIndex = $state<number | null>(null);
	let hoveredPoint = $derived(
		hoveredIndex === null ? null : (visiblePoints[hoveredIndex] ?? null)
	);
	let maxEvent = $derived.by(() => {
		if (togetherMode) {
			return Math.max(
				100,
				percentOfGoal(projected, target),
				percentOfGoal(comparisonProjected, comparisonTarget),
				...points.map((point) => percentOfGoal(point.eventPoints, target)),
				...points.map((point) => percentOfGoal(point.eventBadges, comparisonTarget))
			);
		}
		return Math.max(0, target, projected, ...points.map(eventValue), ...checkpoints.map(({ value }) => value));
	});
	let maxChallenge = $derived(
		Math.max(200, ...points.map((point) => point.challengePoints))
	);
	const x = (timeDays: number) =>
		left + ((right - left) * (timeDays - visibleStartDays)) / Math.max(visibleDurationDays, 0.0001);
	const yEvent = (value: number) => {
		const plottedValue = togetherMode ? percentOfGoal(value, target) : value;
		return bottom - ((bottom - top) * plottedValue) / Math.max(maxEvent, 1);
	};
	const yComparison = (value: number) => {
		const plottedValue = percentOfGoal(value, comparisonTarget);
		return bottom - ((bottom - top) * plottedValue) / Math.max(maxEvent, 1);
	};
	const yChallenge = (value: number) => bottom - ((bottom - top) * value) / maxChallenge;
	let eventLine = $derived.by(() => {
		const coordinates: string[] = [];
		for (let index = 0; index < plotPoints.length; index += 1) {
			const point = plotPoints[index];
			if (!point) continue;
			const pointX = x(point.timeDays);
			const previous = plotPoints[index - 1];
			if (previous) coordinates.push(`${pointX},${yEvent(eventValue(previous))}`);
			coordinates.push(`${pointX},${yEvent(eventValue(point))}`);
		}

		return coordinates.join(' ');
	});
	let comparisonLine = $derived.by(() => {
		const coordinates: string[] = [];
		for (let index = 0; index < plotPoints.length; index += 1) {
			const point = plotPoints[index];
			if (!point) continue;
			const pointX = x(point.timeDays);
			const previous = plotPoints[index - 1];
			if (previous) coordinates.push(`${pointX},${yComparison(previous.eventBadges)}`);
			coordinates.push(`${pointX},${yComparison(point.eventBadges)}`);
		}

		return coordinates.join(' ');
	});
	let challengeLine = $derived.by(() => {
		const coordinates: string[] = [];
		for (let index = 0; index < plotPoints.length; index += 1) {
			const point = plotPoints[index];
			if (!point) continue;
			const pointX = x(point.timeDays);
			const previous = plotPoints[index - 1];
			if (previous) coordinates.push(`${pointX},${yChallenge(previous.challengePoints)}`);
			coordinates.push(`${pointX},${yChallenge(point.challengePoints)}`);
		}

		return coordinates.join(' ');
	});
	let xTicks = $derived.by(() => {
		const midpoint = (visibleStartDays + visibleEndDays) / 2;
		const zoomed = isZoomed;
		const formatTick = (timeDays: number) =>
			zoomed
				? zoomTimeFormat.format(new Date(startTimestamp + timeDays * 86400000))
				: timeMode === 'days'
					? `${numberFormat.format(Math.floor(timeDays))}d`
					: zoomTimeFormat.format(new Date(startTimestamp + timeDays * 86400000));
		return [
			{ timeDays: visibleStartDays, label: zoomed ? formatTick(visibleStartDays) : 'Now' },
			{ timeDays: midpoint, label: formatTick(midpoint) },
			{
				timeDays: visibleEndDays,
				label: zoomed ? formatTick(visibleEndDays) : timeMode === 'deadline' ? 'Event ends' : 'End'
			}
		];
	});

	function formatPointTime(point: TimelinePoint): string {
		if (isZoomed) {
			return zoomTimeFormat.format(new Date(startTimestamp + point.timeDays * 86400000));
		}
		if (point.action === 'start') return 'Now';
		if (point.action === 'end') return timeMode === 'deadline' ? 'Event ends' : 'End';
		if (timeMode === 'days') return `${numberFormat.format(Math.floor(point.timeDays))}d`;

		return new Intl.DateTimeFormat(undefined, {
			month: 'short',
			day: 'numeric',
			hour: 'numeric'
		}).format(new Date(startTimestamp + point.timeDays * 86400000));
	}

	function describePoint(point: TimelinePoint): string {
		if (point.action === 'start') return 'Current progress';
		if (point.action === 'end') return 'Projected at event end';
		if (point.action === 'regular-live') {
			return `Free Live #${numberFormat.format(point.playNumber ?? 0)}`;
		}
		if (point.action === 'daily-skip') {
			return `Daily Skip #${numberFormat.format(point.playNumber ?? 0)}`;
		}
		const rewardMultiplier = numberFormat.format(point.challengeLives);
		return `Challenge Live #${numberFormat.format(point.playNumber ?? 0)} (${numberFormat.format(point.challengePointsSpent)} CP spent; ${rewardMultiplier}× Event Pts and Event Badge rewards)`;
	}

	function findNearestPoint(pointerX: number, pointerY: number): {
		index: number;
		distance: number;
	} {
		let closestIndex = 0;
		let closestDistance = Number.POSITIVE_INFINITY;
		for (let index = 0; index < visiblePoints.length; index += 1) {
			const point = visiblePoints[index];
			if (!point) continue;
			const horizontalDistance = x(point.timeDays) - pointerX;
			const eventDistance =
				horizontalDistance ** 2 + (yEvent(eventValue(point)) - pointerY) ** 2;
			const comparisonDistance =
				horizontalDistance ** 2 + (yComparison(point.eventBadges) - pointerY) ** 2;
			const challengeDistance =
				horizontalDistance ** 2 + (yChallenge(point.challengePoints) - pointerY) ** 2;
			const plottedDistances = [eventDistance];
			if (togetherMode) plottedDistances.push(comparisonDistance);
			if (showChallengePoints) plottedDistances.push(challengeDistance);
			const distance = Math.min(...plottedDistances);
			if (distance < closestDistance) {
				closestDistance = distance;
				closestIndex = index;
			}
		}

		return { index: closestIndex, distance: closestDistance };
	}

	function handlePointerMove(event: PointerEvent, svg: SVGSVGElement): void {
		if (lockedIndex !== null) {
			hoveredIndex = lockedIndex;
			return;
		}
		if (visiblePoints.length === 0) return;
		const bounds = svg.getBoundingClientRect();
		if (bounds.width === 0 || bounds.height === 0) return;

		const pointerX = ((event.clientX - bounds.left) / bounds.width) * viewBoxWidth;
		const pointerY = ((event.clientY - bounds.top) / bounds.height) * viewBoxHeight;
		if (pointerX < left || pointerX > right || pointerY < top || pointerY > bottom) {
			hoveredIndex = null;
			return;
		}

		hoveredIndex = findNearestPoint(pointerX, pointerY).index;
	}

	function handleChartClick(event: MouseEvent, svg: SVGSVGElement): void {
		const bounds = svg.getBoundingClientRect();
		if (bounds.width === 0 || bounds.height === 0 || visiblePoints.length === 0) return;
		const pointerX = ((event.clientX - bounds.left) / bounds.width) * viewBoxWidth;
		const pointerY = ((event.clientY - bounds.top) / bounds.height) * viewBoxHeight;
		if (pointerX < left || pointerX > right || pointerY < top || pointerY > bottom) {
			lockedIndex = null;
			hoveredIndex = null;
			return;
		}

		const nearestPoint = findNearestPoint(pointerX, pointerY);
		const tolerance = (10 / bounds.width) * viewBoxWidth;
		if (nearestPoint.distance > tolerance ** 2) {
			lockedIndex = null;
			hoveredIndex = null;
			return;
		}
		lockedIndex = nearestPoint.index;
		hoveredIndex = lockedIndex;
	}

	function clearLockedPoint(): void {
		lockedIndex = null;
		hoveredIndex = null;
	}

	function handleChartKeydown(event: KeyboardEvent): void {
		if (visiblePoints.length === 0) return;
		const lastIndex = visiblePoints.length - 1;
		if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') {
			event.preventDefault();
			const currentIndex =
				hoveredIndex ?? (event.key === 'ArrowRight' ? -1 : visiblePoints.length);
			hoveredIndex = Math.max(
				0,
				Math.min(lastIndex, currentIndex + (event.key === 'ArrowRight' ? 1 : -1))
			);
			lockedIndex = null;
			return;
		}
		if (event.key === 'Home' || event.key === 'End') {
			event.preventDefault();
			hoveredIndex = event.key === 'Home' ? 0 : lastIndex;
			lockedIndex = null;
			return;
		}
		if (event.key === 'Enter' || event.key === ' ') {
			event.preventDefault();
			if (hoveredIndex === null) hoveredIndex = 0;
			else lockedIndex = lockedIndex === hoveredIndex ? null : hoveredIndex;
			return;
		}
		if (event.key === 'Escape') clearLockedPoint();
	}

	function changeZoom(direction: -1 | 1): void {
		const currentSpan = zoomEndFraction - zoomStartFraction;
		const nextSpan =
			direction === 1
				? Math.max(minimumZoomFraction, currentSpan / 2)
				: Math.min(1, currentSpan * 2);
		const center = (zoomStartFraction + zoomEndFraction) / 2;
		zoomStartFraction = Math.max(0, Math.min(1 - nextSpan, center - nextSpan / 2));
		zoomEndFraction = zoomStartFraction + nextSpan;
		clearLockedPoint();
	}

	function panZoomWindow(direction: -1 | 1): void {
		const span = zoomEndFraction - zoomStartFraction;
		const nextStart = Math.max(0, Math.min(1 - span, zoomStartFraction + direction * span * 0.8));
		zoomStartFraction = nextStart;
		zoomEndFraction = nextStart + span;
		clearLockedPoint();
	}

	function moveZoomStart(event: Event): void {
		if (!(event.currentTarget instanceof HTMLInputElement)) return;
		const requestedStart = Number(event.currentTarget.value) / 1000;
		zoomStartFraction = Math.max(
			0,
			Math.min(requestedStart, zoomEndFraction - minimumZoomFraction)
		);
		clearLockedPoint();
	}

	function moveZoomEnd(event: Event): void {
		if (!(event.currentTarget instanceof HTMLInputElement)) return;
		const requestedEnd = Number(event.currentTarget.value) / 1000;
		zoomEndFraction = Math.min(
			1,
			Math.max(requestedEnd, zoomStartFraction + minimumZoomFraction)
		);
		clearLockedPoint();
	}

	function resetZoom(): void {
		zoomStartFraction = 0;
		zoomEndFraction = 1;
		clearLockedPoint();
	}

	function attachChartHover(svg: SVGSVGElement) {
		const onPointerMove = (event: PointerEvent) => handlePointerMove(event, svg);
		const onPointerLeave = () => {
			if (lockedIndex === null) hoveredIndex = null;
		};
		const onClick = (event: MouseEvent) => handleChartClick(event, svg);
		svg.addEventListener('pointermove', onPointerMove);
		svg.addEventListener('pointerleave', onPointerLeave);
		svg.addEventListener('click', onClick);
		return () => {
			svg.removeEventListener('pointermove', onPointerMove);
			svg.removeEventListener('pointerleave', onPointerLeave);
			svg.removeEventListener('click', onClick);
		};
	}
</script>

<section
	class="chart-card"
	aria-label={`${label}${togetherMode ? ' comparison' : showChallengePoints ? ' and challenge points' : ''} over time`}
>
	<div class="chart-heading">
		<div>
			<p class="eyebrow">{label}</p>
			{#if togetherMode}
				<h3>Goal progress</h3>
				<p class="comparison-current">
					Event Pts: {percentFormat.format(percentOfGoal(current, target))}% ·
					Event Badges: {percentFormat.format(percentOfGoal(comparisonCurrent, comparisonTarget))}%
				</p>
			{:else}
				<h3>{numberFormat.format(current)} <span>/ {numberFormat.format(target)}</span></h3>
			{/if}
		</div>
	<div class="chart-actions">
		{#if togetherMode}
			<p class="projected">
				Projected: <strong>Pts {percentFormat.format(percentOfGoal(projected, target))}%</strong>
				· <strong>Badges {percentFormat.format(percentOfGoal(comparisonProjected, comparisonTarget))}%</strong>
			</p>
		{:else}
			<p class="projected">Projected: <strong>{numberFormat.format(projected)}</strong></p>
		{/if}
		{#if allowExpansion}
			<button
				class="chart-layout-button"
				type="button"
				aria-pressed={expanded}
				onclick={onToggleExpand}
			>
				{expanded ? 'Exit expanded view' : 'Expand chart'}
			</button>
		{/if}
	</div>
	</div>

	{#if expanded}
		<div class="zoom-controls" aria-label="Expanded chart time zoom">
			<span>
				Showing {zoomTimeFormat.format(new Date(startTimestamp + visibleStartDays * 86400000))}
				– {zoomTimeFormat.format(new Date(startTimestamp + visibleEndDays * 86400000))}
			</span>
			<div class="zoom-buttons">
				<button
					class="chart-layout-button"
					type="button"
					disabled={!isZoomed || visibleStartDays <= 0}
					onclick={() => panZoomWindow(-1)}
				>
					Earlier
				</button>
				<button
					class="chart-layout-button"
					type="button"
					disabled={!isZoomed}
					onclick={() => changeZoom(-1)}
				>
					Zoom out
				</button>
				<button
					class="chart-layout-button"
					type="button"
					disabled={visibleDurationDays <= minimumZoomDays}
					onclick={() => changeZoom(1)}
				>
					Zoom in
				</button>
				<button
					class="chart-layout-button"
					type="button"
					disabled={!isZoomed || zoomEndFraction >= 1}
					onclick={() => panZoomWindow(1)}
				>
					Later
				</button>
				<button
					class="chart-layout-button"
					type="button"
					disabled={!isZoomed}
					onclick={resetZoom}
				>
					Reset
				</button>
			</div>
		</div>
	{/if}

	<!-- svelte-ignore a11y_no_noninteractive_tabindex, a11y_no_noninteractive_element_interactions -->
	<div
		class="chart-keyboard-focus"
		role="application"
		aria-label={`${label}${togetherMode ? ' comparison' : showChallengePoints ? ' and challenge points' : ''} projected over ${numberFormat.format(durationDays)} days. Use arrow keys to inspect points, Home and End to jump, Enter to pin, and Escape to clear.`}
		tabindex="0"
		onkeydown={handleChartKeydown}
	>
		<svg
			class="chart"
			viewBox="0 0 680 310"
			role="img"
			aria-label={`${label}${togetherMode ? ' comparison' : showChallengePoints ? ' and challenge points' : ''} projected over ${numberFormat.format(durationDays)} days.`}
			{@attach attachChartHover}
		>
		{#each [0, 0.5, 1] as fraction}
			<line
				class="grid-line"
				x1={left}
				y1={bottom - (bottom - top) * fraction}
				x2={right}
				y2={bottom - (bottom - top) * fraction}
			/>
			<text class="axis-value left-value" x={left - 10} y={bottom - (bottom - top) * fraction + 4}>
				{togetherMode
					? `${percentFormat.format(maxEvent * fraction)}%`
					: numberFormat.format(Math.round(maxEvent * fraction))}
			</text>
			{#if showChallengePoints}
				<text class="axis-value right-value" x={right + 10} y={bottom - (bottom - top) * fraction + 4}>
					{numberFormat.format(Math.round(maxChallenge * fraction))}
				</text>
			{/if}
		{/each}

		<line class="goal-line" x1={left} y1={yEvent(target)} x2={right} y2={yEvent(target)} />
		{#if !togetherMode}
			{#each checkpoints as checkpoint}
				<line
					class="milestone-line"
					x1={left}
					y1={yEvent(checkpoint.value)}
					x2={right}
					y2={yEvent(checkpoint.value)}
				/>
			{/each}
		{/if}

		<polyline class="event-line" points={eventLine} />
		{#if togetherMode}
			<polyline class="comparison-line" points={comparisonLine} />
		{/if}
		{#if showChallengePoints}
			<polyline class="challenge-line" points={challengeLine} />
		{/if}
		{#if hoveredPoint}
			<line class="hover-line" x1={x(hoveredPoint.timeDays)} y1={top} x2={x(hoveredPoint.timeDays)} y2={bottom} />
			<circle class="hover-event-point" cx={x(hoveredPoint.timeDays)} cy={yEvent(eventValue(hoveredPoint))} r="5" />
			{#if togetherMode}
				<circle class="hover-comparison-point" cx={x(hoveredPoint.timeDays)} cy={yComparison(hoveredPoint.eventBadges)} r="5" />
			{/if}
			{#if showChallengePoints}
				<circle class="hover-challenge-point" cx={x(hoveredPoint.timeDays)} cy={yChallenge(hoveredPoint.challengePoints)} r="5" />
			{/if}
		{/if}

		{#each xTicks as tick}
			<line class="x-tick" x1={x(tick.timeDays)} y1={bottom} x2={x(tick.timeDays)} y2={bottom + 5} />
			<text class="time-label" x={x(tick.timeDays)} y={bottom + 23} text-anchor="middle">
				{tick.label}
			</text>
		{/each}

		<text class="axis-title left-title" x="14" y={(top + bottom) / 2} transform="rotate(-90 14 139)">
			{togetherMode ? 'Goal completion (%)' : track === 'eventPoints' ? 'Event Pts' : 'Event Badges'}
		</text>
		{#if showChallengePoints}
			<text
				class="axis-title right-title"
				x="665"
				y={(top + bottom) / 2}
				transform="rotate(90 665 139)"
			>
				Challenge points
			</text>
		{/if}
		</svg>
	</div>

	{#if expanded}
		<div class="zoom-range-control">
			<div class="zoom-range-caption">
				<span>Visible time window</span>
				<span>Drag the upper handle for start and lower handle for end</span>
			</div>
			<div
				class="zoom-range-track"
				style={`--range-start: ${zoomStartFraction * 100}%; --range-end: ${zoomEndFraction * 100}%`}
			>
				<div class="zoom-range-selected"></div>
				<input
					class="zoom-range-handle zoom-range-start"
					type="range"
					min="0"
					max={Math.floor((zoomEndFraction - minimumZoomFraction) * 1000)}
					step="1"
					value={Math.round(zoomStartFraction * 1000)}
					aria-label="Visible time range start"
					aria-valuetext={zoomTimeFormat.format(new Date(startTimestamp + visibleStartDays * 86400000))}
					oninput={moveZoomStart}
				/>
				<input
					class="zoom-range-handle zoom-range-end"
					type="range"
					min={Math.ceil((zoomStartFraction + minimumZoomFraction) * 1000)}
					max="1000"
					step="1"
					value={Math.round(zoomEndFraction * 1000)}
					aria-label="Visible time range end"
					aria-valuetext={zoomTimeFormat.format(new Date(startTimestamp + visibleEndDays * 86400000))}
					oninput={moveZoomEnd}
				/>
			</div>
			<div class="zoom-range-endpoints"><span>Now</span><span>Event ends</span></div>
		</div>
	{/if}

	<div class="chart-readout" role="status" aria-live="polite">
		<div class="chart-readout-values">
			{#if hoveredPoint}
				<strong>{describePoint(hoveredPoint)} · {formatPointTime(hoveredPoint)}</strong>
				<span>
					Event Pts: {numberFormat.format(hoveredPoint.eventPoints)}
					{#if togetherMode} ({percentFormat.format(percentOfGoal(hoveredPoint.eventPoints, target))}%){/if}
				</span>
				<span>
					Event Badges: {numberFormat.format(hoveredPoint.eventBadges)}
					{#if togetherMode} ({percentFormat.format(percentOfGoal(hoveredPoint.eventBadges, comparisonTarget))}%){/if}
				</span>
				{#if showChallengePoints}
								<span>Challenge points: {numberFormat.format(hoveredPoint.challengePoints)}</span>
					{/if}
				{#if hoveredPoint.challengeLives > 0}
					<span>Challenge Live reward multiplier: {numberFormat.format(hoveredPoint.challengeLives)}×</span>
				{/if}
			{:else}
				Hover to inspect estimates or use the arrow keys while the chart is focused. Click within 10px of a plotted point or press Enter to pin it; press Escape or click an empty chart area to clear it. Home and End jump to the first and last points.
			{/if}
		</div>
		{#if lockedIndex !== null}
			<button class="chart-clear-button" type="button" onclick={clearLockedPoint}>
				Clear selection
			</button>
		{/if}
	</div>

	<div class="legend">
		<span><i class="event-key"></i>{togetherMode ? 'Event Pts (% of goal)' : track === 'eventPoints' ? 'Event Pts' : 'Event Badges'}</span>
		{#if togetherMode}
			<span><i class="comparison-key"></i>Event Badges (% of goal)</span>
		{/if}
		{#if showChallengePoints}
			<span><i class="challenge-key"></i>Challenge points (right axis)</span>
		{/if}
	</div>

	{#if checkpoints.length > 0}
		<ul class="milestones">
			{#each checkpoints as checkpoint}
				<li>{checkpoint.label}: {numberFormat.format(checkpoint.value)}</li>
			{/each}
		</ul>
	{/if}
</section>

<style>
	.chart-card {
		min-width: 0;
		padding: 20px;
		border: 1px solid #e8e3ed;
		border-radius: 14px;
		background: #fff;
	}

	.chart-heading {
		display: flex;
		align-items: flex-start;
		justify-content: space-between;
		gap: 12px;
	}

	.chart-actions {
		display: grid;
		justify-items: end;
		gap: 8px;
	}

	.zoom-controls {
		display: flex;
		align-items: center;
		justify-content: space-between;
		flex-wrap: wrap;
		gap: 10px;
		margin-top: 12px;
		color: #625c68;
		font-size: 0.8rem;
	}

	.zoom-buttons {
		display: flex;
		flex-wrap: wrap;
		gap: 6px;
	}

	.zoom-range-control {
		margin: 8px 12px 0;
		color: #625c68;
		font-size: 0.78rem;
	}

	.zoom-range-caption,
	.zoom-range-endpoints {
		display: flex;
		justify-content: space-between;
		gap: 12px;
	}

	.zoom-range-caption span:last-child {
		text-align: right;
	}

	.zoom-range-track {
		position: relative;
		height: 28px;
		margin: 4px 9px 0;
	}

	.zoom-range-track::before,
	.zoom-range-selected {
		position: absolute;
		top: 11px;
		height: 6px;
		border-radius: 999px;
	}

	.zoom-range-track::before {
		content: '';
		inset-inline: 0;
		background: #e9e5ed;
	}

	.zoom-range-selected {
		left: var(--range-start);
		width: calc(var(--range-end) - var(--range-start));
		background: #6944a1;
	}

	.zoom-range-handle {
		position: absolute;
		top: 0;
		left: -9px;
		width: calc(100% + 18px);
		height: 28px;
		margin: 0;
		padding: 0;
		appearance: none;
		background: transparent;
		pointer-events: none;
	}

	.zoom-range-start {
		top: -5px;
		z-index: 2;
	}

	.zoom-range-end {
		top: 5px;
		z-index: 1;
	}

	.zoom-range-handle:focus-visible {
		z-index: 3;
	}

	.zoom-range-handle::-webkit-slider-runnable-track {
		height: 6px;
		background: transparent;
	}

	.zoom-range-handle::-moz-range-track {
		height: 6px;
		border: 0;
		background: transparent;
	}

	.zoom-range-handle::-webkit-slider-thumb {
		box-sizing: border-box;
		width: 18px;
		height: 18px;
		margin-top: -6px;
		appearance: none;
		border: 3px solid #6944a1;
		border-radius: 50%;
		background: #fff;
		cursor: ew-resize;
		pointer-events: auto;
	}

	.zoom-range-handle::-moz-range-thumb {
		box-sizing: border-box;
		width: 18px;
		height: 18px;
		border: 3px solid #6944a1;
		border-radius: 50%;
		background: #fff;
		cursor: ew-resize;
		pointer-events: auto;
	}

	.zoom-range-endpoints {
		font-size: 0.72rem;
	}

	.chart-layout-button,
	.chart-clear-button {
		padding: 6px 10px;
		border: 1px solid #d8d0e3;
		border-radius: 8px;
		background: #fff;
		color: #51377b;
		font: inherit;
		font-size: 0.75rem;
		font-weight: 650;
		cursor: pointer;
	}

	.chart-layout-button:disabled {
		cursor: not-allowed;
		opacity: 0.5;
	}

	.comparison-current {
		margin: 6px 0 0;
		color: #625c68;
		font-size: 0.82rem;
	}

	.eyebrow {
		margin: 0 0 7px;
		color: #6b5b7f;
		font-size: 0.72rem;
		font-weight: 750;
		letter-spacing: 0.1em;
		text-transform: uppercase;
	}

	h3 {
		margin: 0;
		font-size: 1.35rem;
		letter-spacing: -0.045em;
	}

	h3 span,
	.projected {
		color: #77717d;
		font-size: 0.85rem;
		font-weight: 500;
		letter-spacing: 0;
	}

	.projected {
		margin: 0;
		text-align: right;
	}

	.projected strong {
		color: #211f26;
	}

	.chart {
		display: block;
		width: 100%;
		height: auto;
		margin-top: 12px;
		overflow: visible;
		font-family: inherit;
	}

	.chart:hover {
		cursor: crosshair;
	}

	.chart-keyboard-focus:focus-visible {
		outline: 2px solid #6944a1;
		outline-offset: 3px;
	}

	.grid-line {
		stroke: #e9e5ed;
		stroke-width: 1;
	}

	.axis-value,
	.time-label,
	.axis-title {
		fill: #77717d;
		font-size: 11px;
	}

	.left-value {
		text-anchor: end;
	}

	.right-value {
		text-anchor: start;
	}

	.goal-line {
		stroke: #a4a0aa;
		stroke-dasharray: 4 4;
		stroke-width: 1.5;
	}

	.milestone-line {
		stroke: #d3c4e6;
		stroke-dasharray: 2 5;
		stroke-width: 1;
	}

	.event-line,
	.comparison-line,
	.challenge-line {
		fill: none;
		stroke-linecap: round;
		stroke-linejoin: round;
		stroke-width: 3;
	}

	.event-line {
		stroke: #6944a1;
	}

	.comparison-line {
		stroke: #16877a;
	}

	.challenge-line {
		stroke: #d56a24;
	}

	.hover-line {
		stroke: #837b8a;
		stroke-dasharray: 3 4;
		stroke-width: 1;
		pointer-events: none;
	}

	.hover-event-point,
	.hover-comparison-point,
	.hover-challenge-point {
		stroke: #fff;
		stroke-width: 2;
		pointer-events: none;
	}

	.hover-event-point {
		fill: #6944a1;
	}

	.hover-comparison-point {
		fill: #16877a;
	}

	.hover-challenge-point {
		fill: #d56a24;
	}

	.chart-readout {
		display: flex;
		flex-wrap: wrap;
		align-items: center;
		gap: 5px 14px;
		min-height: 1.25rem;
		margin: 4px 0 7px 36px;
		color: #625c68;
		font-size: 0.76rem;
	}

	.chart-readout-values {
		display: flex;
		flex-wrap: wrap;
		gap: 5px 14px;
	}

	.chart-readout strong {
		color: #211f26;
	}

	.x-tick {
		stroke: #9d98a4;
		stroke-width: 1;
	}

	.axis-title {
		font-size: 10px;
		font-weight: 700;
		text-anchor: middle;
	}

	.legend {
		display: flex;
		flex-wrap: wrap;
		gap: 14px 20px;
		margin: 4px 0 0 36px;
		color: #625c68;
		font-size: 0.76rem;
	}

	.legend span {
		display: inline-flex;
		align-items: center;
		gap: 7px;
	}

	.legend i {
		width: 15px;
		height: 3px;
		border-radius: 2px;
	}

	.event-key {
		background: #6944a1;
	}

	.comparison-key {
		background: #16877a;
	}

	.challenge-key {
		background: #d56a24;
	}

	.milestones {
		display: flex;
		flex-wrap: wrap;
		gap: 6px 16px;
		margin: 13px 0 0 36px;
		padding: 0;
		color: #68636d;
		font-size: 0.75rem;
		list-style: none;
	}

	@media (max-width: 560px) {
		.chart-card {
			padding: 14px;
		}

		.legend,
		.chart-readout,
		.milestones {
			margin-left: 0;
		}

		.chart-heading {
			flex-direction: column;
		}

		.chart-actions {
			justify-items: start;
		}

		.projected {
			text-align: left;
		}
	}
</style>

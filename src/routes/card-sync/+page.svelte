<svelte:head>
	<title>Our Notes Card Sync · Junn's Workshop</title>
	<meta
		name="description"
		content="A screen-only Windows app that reads your BanG Dream! Our Notes cards and ranks into a JSON file for Haneoka."
	/>
</svelte:head>

<main class="shell">
	<header class="topbar">
		<a class="brand" href="/">Junn's Workshop</a>
		<nav aria-label="Main navigation">
			<a href="/">Event planner</a>
			<a href="https://github.com/lordjunn/junn-project-hub">Source</a>
		</nav>
	</header>

	<section class="intro">
		<p class="eyebrow">PROJECT 02 · BANG DREAM! OUR NOTES</p>
		<h1>Card library sync</h1>
		<p>
			A Windows app that goes through your cards on your Android phone or tablet, reads their stats from the screen, and
			writes a file you can import into Haneoka. It never reads the game's private files.
		</p>
	</section>

	<section class="status" aria-labelledby="status-title">
		<div class="status-mark" aria-hidden="true">02</div>
		<div>
			<p class="eyebrow">CURRENT STATUS</p>
			<h2 id="status-title">Built, not released yet</h2>
			<p>
				GitHub Actions will compile a portable Windows ZIP with Google's official ADB included. No release
				has been published yet.
			</p>
			<a class="release-link" href="https://github.com/lordjunn/junn-project-hub/releases">
				Check releases
			</a>
		</div>
	</section>

	<section class="panel" aria-labelledby="risk-title">
		<p class="eyebrow">READ THIS FIRST</p>
		<h2 id="risk-title">Use it at your own risk</h2>
		<p>
			This is an unofficial fan project. Nobody official has checked or approved it, and you accept the risk,
			including anything the game decides to do to your account.
		</p>
		<ul class="notes">
			<li>
				There is an <a href="https://haneoka.org/en/download/">official warning</a> against third-party tools
				that read the game's files and logs, some of them through ADB. Card Sync does not read those. It still
				uses ADB and taps through the game for you, so the general advice not to use such tools covers it too.
				Nobody has checked what the game's terms say about automatic tapping.
			</li>
			<li>
				If a character has a reward waiting, the game claims it by itself when the page opens, which can raise
				the character's rank.
			</li>
			<li>
				When you are done, turn USB debugging off, and wireless debugging too if you used it. Do not share the
				Captures folder. It has your player ID in it.
			</li>
			<li>
				Do not just take my word for it.
				<a href="https://github.com/lordjunn/junn-project-hub/tree/main/tools/card-sync">The source code is right there</a>.
			</li>
		</ul>
	</section>

	<section class="panel" aria-labelledby="flow-title">
		<p class="eyebrow">HOW IT WORKS</p>
		<h2 id="flow-title">From your phone to Haneoka</h2>
		<ol class="steps">
			<li>
				<strong>Connect your Android phone</strong>
				<span>Turn on USB debugging, approve your PC, and set the game's text to English. The app runs on a page in your browser, on your own PC. It finds the phone and opens the game and its screens for you.</span>
			</li>
			<li>
				<strong>Let it go through your cards</strong>
				<span>
					It reads level, training, awakening and skill levels for members, and level and limit break for
					snapshots. Tick what you want, including T.G.W card level, band items, character ranks and bond
					ranks, and watch it work. You can stop at any time and keep what was read. If it needs you, the whole page turns yellow. It also lists cards the game marks as ready to upgrade.
				</span>
			</li>
			<li>
				<strong>Fix anything it misread</strong>
				<span>The same page shows each screenshot beside its values and marks the ones to check.</span>
			</li>
			<li>
				<strong>Paste the result into Haneoka</strong>
				<span>
					Copy the JSON from that page. In the Team Builder, choose Import, then "Paste JSON, a code or a card
					list". It can also save videos, but
					Haneoka's own importer reads only part of them, so use the JSON.
				</span>
			</li>
		</ol>
	</section>

	<section class="panel boundary" aria-labelledby="privacy-title">
		<p class="eyebrow">SCREEN-ONLY BY DESIGN</p>
		<h2 id="privacy-title">No game-file access</h2>
		<p>
			The app uses ADB to check the device and the app in front, start the game, take screenshots, and tap or swipe
			between the game's screens. If you ask for video it also records the screen, and deletes the temporary file
			from the device after copying it. It installs nothing and changes no settings. It never presses upgrade,
			claim, use, gacha or purchase buttons, reads game files, logs or databases, or uses root. Everything it
			captures stays on your computer; Junn Project Hub will not receive it.
		</p>
		<p class="fine-print">
			It only downloads Haneoka's public card lists and pictures, and those requests carry no account data.
		</p>
	</section>
</main>

<style>
	.shell {
		--surface: #17151d;
		--surface-raised: #211e2a;
		--line: #393442;
		--text: #f4f0fb;
		--muted: #c3bdce;
		--accent: #b8a8ff;
		min-height: 100vh;
		padding: clamp(1rem, 4vw, 3rem);
		background: radial-gradient(ellipse at top, #29233b 0, #17151d 48rem);
		color: var(--text);
		font-family: system-ui, sans-serif;
	}

	.topbar,
	.topbar nav,
	.status {
		display: flex;
		align-items: center;
	}

	.topbar {
		justify-content: space-between;
		gap: 1rem;
		max-width: 72rem;
		margin: 0 auto 5rem;
	}

	.topbar nav {
		gap: 1.25rem;
	}

	.topbar a {
		color: var(--muted);
		text-decoration: none;
	}

	.topbar a:hover,
	.topbar a:focus-visible {
		color: var(--text);
		text-decoration: underline;
	}

	.brand {
		font-weight: 750;
		color: var(--text) !important;
	}

	.intro,
	.panel,
	.status {
		max-width: 58rem;
		margin-right: auto;
		margin-left: auto;
	}

	.intro {
		margin-bottom: 2rem;
	}

	.eyebrow {
		margin: 0 0 0.65rem;
		color: var(--accent);
		font-size: 0.76rem;
		font-weight: 750;
		letter-spacing: 0.12em;
	}

	h1,
	h2,
	p {
		margin-top: 0;
	}

	h1 {
		margin-bottom: 0.8rem;
		font-size: clamp(2.4rem, 7vw, 4.5rem);
		line-height: 1.03;
		letter-spacing: -0.045em;
	}

	.intro > p:last-child {
		max-width: 48rem;
		color: var(--muted);
		font-size: clamp(1.05rem, 2vw, 1.3rem);
		line-height: 1.6;
	}

	.status,
	.panel {
		box-sizing: border-box;
		padding: clamp(1.2rem, 3vw, 2rem);
		border: 1px solid var(--line);
		border-radius: 1.25rem;
		background: color-mix(in srgb, var(--surface-raised) 94%, transparent);
	}

	.status {
		gap: 1.2rem;
		margin-bottom: 1rem;
	}

	.status-mark {
		display: grid;
		width: 3rem;
		height: 3rem;
		flex: 0 0 auto;
		place-items: center;
		border-radius: 50%;
		background: #3f3567;
		color: var(--accent);
		font-weight: 800;
	}

	h2 {
		margin-bottom: 0.7rem;
		font-size: clamp(1.35rem, 3vw, 1.8rem);
	}

	.status p:last-child,
	.panel > p:not(.eyebrow) {
		margin-bottom: 0;
		color: var(--muted);
		line-height: 1.65;
	}

	.panel {
		margin-top: 1rem;
	}

	.steps {
		display: grid;
		gap: 0.85rem;
		margin: 1.4rem 0 0;
		padding: 0;
		list-style: none;
		counter-reset: flow;
	}

	.steps li {
		position: relative;
		padding: 0.2rem 0 0.2rem 2.8rem;
		counter-increment: flow;
	}

	.steps li::before {
		position: absolute;
		left: 0;
		width: 1.8rem;
		height: 1.8rem;
		border: 1px solid #665b87;
		border-radius: 50%;
		color: var(--accent);
		content: counter(flow);
		font-size: 0.85rem;
		font-weight: 700;
		line-height: 1.8rem;
		text-align: center;
	}

	.notes {
		display: grid;
		gap: 0.7rem;
		margin: 1rem 0 0;
		padding-left: 1.2rem;
		color: var(--muted);
		line-height: 1.6;
	}

	.notes a {
		color: var(--accent);
	}

	.steps strong,
	.steps span {
		display: block;
	}

	.steps span {
		margin-top: 0.3rem;
		color: var(--muted);
		line-height: 1.55;
	}

	.boundary {
		margin-bottom: 3rem;
	}

	.release-link {
		display: inline-flex;
		margin-top: 1rem;
		padding: 0.65rem 0.9rem;
		border: 1px solid #665b87;
		border-radius: 999px;
		color: var(--text);
		font-weight: 650;
		text-decoration: none;
	}

	.release-link:hover,
	.release-link:focus-visible {
		background: #3f3567;
	}

	.fine-print {
		margin-top: 1rem;
		font-size: 0.9rem;
	}

	@media (max-width: 36rem) {
		.topbar {
			align-items: flex-start;
			margin-bottom: 3.5rem;
		}

		.topbar nav {
			flex-direction: column;
			align-items: flex-end;
			gap: 0.5rem;
		}
	}
</style>

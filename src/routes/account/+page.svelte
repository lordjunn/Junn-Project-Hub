<script lang="ts">
	import type { ActionData, PageServerData } from './$types';

	let { data, form }: { data: PageServerData; form?: ActionData } = $props();
</script>

<svelte:head>
	<title>Account — Junn's Workshop</title>
</svelte:head>

<main>
	<a class="back-link" href="/">← Back to the calculator</a>
	<section class="account-card">
		<p class="eyebrow">JUNN'S WORKSHOP</p>
		{#if data.user}
			<h1>You're signed in</h1>
			<p class="account-info">{data.user.name} · {data.user.email}</p>
			<p>Your saved plans are private to your account and available from the calculator.</p>
			<form method="POST" action="?/signOut">
				<button class="button secondary" type="submit">Sign out</button>
			</form>
		{:else}
			<h1>Your plans, on your devices</h1>
			<p>Use the calculator without an account, or sign in to keep your plans in D1.</p>
			{#if form?.authError}
				<p class="error-message" role="alert">{form.authError}</p>
			{/if}
			<div class="forms">
				<form method="POST" action="?/signIn">
					<h2>Sign in</h2>
					<label>
						Email
						<input type="email" name="email" autocomplete="email" required maxlength="254" />
					</label>
					<label>
						Password
						<input
							type="password"
							name="password"
							autocomplete="current-password"
							required
							maxlength="128"
						/>
					</label>
					<button class="button" type="submit">Sign in</button>
				</form>
				<form method="POST" action="?/signUp">
					<h2>Create account</h2>
					<label>
						Name
						<input name="name" autocomplete="name" required maxlength="80" />
					</label>
					<label>
						Email
						<input type="email" name="email" autocomplete="email" required maxlength="254" />
					</label>
					<label>
						Password (8–128 characters)
						<input
							type="password"
							name="password"
							autocomplete="new-password"
							required
							minlength="8"
							maxlength="128"
						/>
					</label>
					<button class="button" type="submit">Create account</button>
				</form>
			</div>
		{/if}
	</section>
</main>

<style>
	:global(*) {
		box-sizing: border-box;
	}

	:global(body) {
		margin: 0;
		background: #f5f4f1;
		color: #211f26;
		font-family:
			Inter, ui-sans-serif, system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif;
	}

	main {
		max-width: 900px;
		margin: 0 auto;
		padding: 42px 24px;
	}

	.back-link {
		display: inline-block;
		margin-bottom: 22px;
		color: #604187;
		font-weight: 650;
		text-decoration-color: #a783d5;
		text-underline-offset: 3px;
	}

	.account-card {
		padding: clamp(24px, 5vw, 44px);
		border: 1px solid #e0dce5;
		border-radius: 20px;
		background: #fff;
		box-shadow: 0 14px 40px rgb(46 32 68 / 5%);
	}

	.eyebrow {
		margin: 0 0 10px;
		color: #6b5b7f;
		font-size: 0.75rem;
		font-weight: 750;
		letter-spacing: 0.12em;
	}

	h1 {
		margin: 0 0 12px;
		font-size: clamp(2rem, 6vw, 3.2rem);
		letter-spacing: -0.06em;
	}

	.account-card > p:not(.eyebrow, .error-message) {
		max-width: 620px;
		color: #625c68;
		line-height: 1.6;
	}

	.account-info {
		font-weight: 650;
	}

	.forms {
		display: grid;
		grid-template-columns: repeat(2, minmax(0, 1fr));
		gap: 22px;
		margin-top: 28px;
	}

	form {
		display: grid;
		align-content: start;
		gap: 15px;
	}

	.forms form {
		padding: 20px;
		border: 1px solid #eeeaf1;
		border-radius: 14px;
	}

	h2 {
		margin: 0;
		font-size: 1.2rem;
		letter-spacing: -0.03em;
	}

	label {
		display: grid;
		gap: 7px;
		color: #504b58;
		font-size: 0.88rem;
		font-weight: 650;
	}

	input {
		width: 100%;
		min-height: 44px;
		padding: 10px 12px;
		border: 1px solid #d8d3df;
		border-radius: 9px;
		background: #fff;
		color: #211f26;
		font: inherit;
		font-weight: 400;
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

	.button.secondary {
		background: #efe9f6;
		color: #4a2d70;
	}

	.error-message {
		margin: 16px 0;
		color: #8b2f3e;
		line-height: 1.5;
	}

	a:focus-visible,
	button:focus-visible,
	input:focus-visible {
		outline: 3px solid #a87fe4;
		outline-offset: 3px;
	}

	@media (max-width: 640px) {
		main {
			padding: 26px 16px;
		}

		.forms {
			grid-template-columns: 1fr;
		}
	}
</style>

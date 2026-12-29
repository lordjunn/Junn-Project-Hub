import { APIError } from 'better-auth/api';
import { fail, redirect } from '@sveltejs/kit';
import type { Actions, PageServerLoad } from './$types';

function readText(formData: FormData, name: string): string {
	const value = formData.get(name);
	return typeof value === 'string' ? value : '';
}

function validEmail(email: string): boolean {
	return email.length <= 254 && /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email);
}

function authFailure(error: unknown, fallback: string) {
	if (error instanceof APIError) {
		return fail(400, { authError: error.message || fallback });
	}

	throw error;
}

export const load: PageServerLoad = ({ locals }) => ({
	user: locals.user ? { name: locals.user.name, email: locals.user.email } : null
});

export const actions: Actions = {
	signUp: async ({ locals, request }) => {
		const formData = await request.formData();
		const name = readText(formData, 'name').trim();
		const email = readText(formData, 'email').trim().toLowerCase();
		const password = readText(formData, 'password');

		if (
			name.length === 0 ||
			name.length > 80 ||
			!validEmail(email) ||
			password.length < 8 ||
			password.length > 128
		) {
			return fail(400, {
				authError: 'Enter a name, valid email, and password between 8 and 128 characters.'
			});
		}

		try {
			await locals.auth.api.signUpEmail({
				body: { name, email, password },
				headers: request.headers
			});
		} catch (error) {
			return authFailure(error, 'Could not create your account.');
		}

		return redirect(303, '/');
	},

	signIn: async ({ locals, request }) => {
		const formData = await request.formData();
		const email = readText(formData, 'email').trim().toLowerCase();
		const password = readText(formData, 'password');

		if (!validEmail(email) || password.length === 0 || password.length > 128) {
			return fail(400, { authError: 'Enter a valid email and password.' });
		}

		try {
			await locals.auth.api.signInEmail({
				body: { email, password },
				headers: request.headers
			});
		} catch (error) {
			return authFailure(error, 'Could not sign in.');
		}

		return redirect(303, '/');
	},

	signOut: async ({ locals, request }) => {
		await locals.auth.api.signOut({ headers: request.headers });
		return redirect(303, '/account');
	}
};

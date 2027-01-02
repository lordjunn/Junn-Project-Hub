function getNumericInput(target: EventTarget | null): HTMLInputElement | null {
	return target instanceof HTMLInputElement && target.type === 'number' ? target : null;
}

function markNumberInputForReplacement(event: FocusEvent): void {
	const input = getNumericInput(event.target);
	if (input) input.dataset.replaceOnFirstDigit = 'true';
}

function replaceNumberWithNewEntry(input: HTMLInputElement): void {
	if (input.dataset.replaceOnFirstDigit !== 'true') return;
	input.dataset.replaceOnFirstDigit = 'false';
	input.value = '';
	input.dispatchEvent(new Event('input', { bubbles: true }));
}

function replaceOnFirstNumericKey(event: KeyboardEvent): void {
	if (!/^\d$/.test(event.key)) return;
	const input = getNumericInput(event.target);
	if (input) replaceNumberWithNewEntry(input);
}

function replaceOnFirstNumericInput(event: InputEvent): void {
	if (
		!['insertText', 'insertFromPaste', 'insertFromDrop'].includes(event.inputType) ||
		!event.data ||
		!/\d/.test(event.data)
	) {
		return;
	}

	const input = getNumericInput(event.target);
	if (input) replaceNumberWithNewEntry(input);
}

function finishNumericInput(event: Event): void {
	const input = getNumericInput(event.target);
	if (input) input.dataset.replaceOnFirstDigit = 'false';
}

function adjustNumberInputOnWheel(event: WheelEvent): void {
	if (event.ctrlKey || event.deltaY === 0) return;
	const input = getNumericInput(event.target);
	if (!input || document.activeElement !== input) return;

	const previousValue = input.value;
	try {
		if (event.deltaY < 0) input.stepUp();
		else input.stepDown();
	} catch {
		return;
	}
	if (input.value === previousValue) return;

	event.preventDefault();
	input.dispatchEvent(new Event('input', { bubbles: true }));
}

/**
 * Attachment for a form container. The first digit typed into a focused number field replaces its
 * current value, and the wheel steps the focused field.
 */
export function replaceNumberDefaults(node: HTMLElement) {
	node.addEventListener('focusin', markNumberInputForReplacement);
	node.addEventListener('keydown', replaceOnFirstNumericKey);
	node.addEventListener('beforeinput', replaceOnFirstNumericInput);
	node.addEventListener('input', finishNumericInput);
	node.addEventListener('wheel', adjustNumberInputOnWheel, { passive: false });

	return () => {
		node.removeEventListener('focusin', markNumberInputForReplacement);
		node.removeEventListener('keydown', replaceOnFirstNumericKey);
		node.removeEventListener('beforeinput', replaceOnFirstNumericInput);
		node.removeEventListener('input', finishNumericInput);
		node.removeEventListener('wheel', adjustNumberInputOnWheel);
	};
}

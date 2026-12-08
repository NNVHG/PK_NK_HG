import { ref } from 'vue';

export function formatVndAmountInput(value: number | string): string {
  if (value === '' || value === null || value === undefined) return '';
  const digits = String(value).replace(/\D/g, '');
  return digits ? digits.replace(/\B(?=(\d{3})+(?!\d))/g, ',') : '';
}

export function useVndAmountInput(initialValue: number | string = '') {
  const amount = ref<number | string>(initialValue);
  const display = ref(formatVndAmountInput(initialValue));
  const composing = ref(false);

  function setValue(value: number | string) {
    amount.value = value;
    display.value = formatVndAmountInput(value);
  }

  function clear() {
    amount.value = '';
    display.value = '';
  }

  function resetComposing() {
    composing.value = false;
  }

  function handleInput(event: Event, restoreSelection = true) {
    const el = event.target as HTMLInputElement | null;
    if (!el) return;
    const rawVal = el.value;
    const caret = el.selectionStart ?? rawVal.length;
    const digitsBeforeCaret = rawVal.slice(0, caret).replace(/\D/g, '').length;
    const rawDigits = rawVal.replace(/\D/g, '');
    const normalizedDigits = rawDigits.replace(/^0+/, '');
    if (!normalizedDigits) {
      amount.value = '';
      display.value = '';
      if (el.value !== '') el.value = '';
      return;
    }
    const parsed = Number(normalizedDigits);
    amount.value = Number.isSafeInteger(parsed) ? parsed : normalizedDigits;
    const formatted = normalizedDigits.replace(/\B(?=(\d{3})+(?!\d))/g, ',');
    display.value = formatted;
    if (el.value !== formatted) {
      el.value = formatted;
      if (restoreSelection && typeof el.setSelectionRange === 'function') {
        const leadingZerosRemoved = rawDigits.length - normalizedDigits.length;
        const adjustedDigits = Math.max(0, digitsBeforeCaret - leadingZerosRemoved);
        let nextPos = 0;
        let counted = 0;
        while (nextPos < formatted.length && counted < adjustedDigits) {
          if (/\d/.test(formatted[nextPos])) counted++;
          nextPos++;
        }
        el.setSelectionRange(nextPos, nextPos);
      }
    }
  }

  function onCompositionStart() {
    composing.value = true;
  }

  function onCompositionEnd(event: Event) {
    composing.value = false;
    handleInput(event, true);
  }

  function onInput(event: Event) {
    if (composing.value || (event as InputEvent)?.isComposing) return;
    handleInput(event, true);
  }

  function onKeydown(event: KeyboardEvent) {
    if (composing.value || event.isComposing || event.keyCode === 229) return;
    if (event.key !== 'Backspace') return;
    const el = event.target as HTMLInputElement | null;
    if (!el) return;
    const pos = el.selectionStart;
    const end = el.selectionEnd;
    if (pos === null || end === null || pos !== end || pos <= 1 || el.value[pos - 1] !== ',') return;
    event.preventDefault();
    el.value = el.value.slice(0, pos - 2) + el.value.slice(pos);
    if (typeof el.setSelectionRange === 'function') {
      el.setSelectionRange(pos - 2, pos - 2);
    } else {
      el.selectionStart = pos - 2;
      el.selectionEnd = pos - 2;
    }
    handleInput({ target: el } as unknown as Event, true);
  }

  function onBlur(event: Event) {
    composing.value = false;
    handleInput(event, false);
  }

  return {
    amount,
    display,
    composing,
    setValue,
    clear,
    resetComposing,
    onInput,
    onCompositionStart,
    onCompositionEnd,
    onKeydown,
    onBlur
  };
}

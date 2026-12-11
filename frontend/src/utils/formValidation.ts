type Field = HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement;

function isField(target: EventTarget | null): target is Field {
  return target instanceof HTMLInputElement ||
    target instanceof HTMLTextAreaElement || target instanceof HTMLSelectElement;
}

function validationMessage(field: Field): string {
  const validity = field.validity;
  if (validity.customError) return field.validationMessage;
  if (validity.valueMissing) {
    switch (field.type) {
      case 'checkbox': return 'Vui lòng đánh dấu ô này để tiếp tục.';
      case 'radio': return 'Vui lòng chọn một phương án.';
      case 'select-one':
      case 'select-multiple': return 'Vui lòng chọn một mục.';
      case 'file': return 'Vui lòng chọn tệp.';
      default: return 'Vui lòng điền thông tin vào ô này.';
    }
  }
  if (validity.typeMismatch) return field.type === 'email'
    ? 'Vui lòng nhập địa chỉ email hợp lệ.'
    : 'Vui lòng nhập địa chỉ liên kết hợp lệ.';
  if (validity.tooShort && 'minLength' in field) return `Vui lòng nhập ít nhất ${field.minLength} ký tự.`;
  if (validity.tooLong && 'maxLength' in field) return `Vui lòng nhập tối đa ${field.maxLength} ký tự.`;
  if (validity.rangeUnderflow && field.type === 'number') return `Vui lòng nhập số từ ${(field as HTMLInputElement).min} trở lên.`;
  if (validity.rangeOverflow && field.type === 'number') return `Vui lòng nhập số không vượt quá ${(field as HTMLInputElement).max}.`;
  if (validity.rangeUnderflow || validity.rangeOverflow) return 'Vui lòng chọn giá trị trong khoảng cho phép.';
  if (validity.badInput || validity.stepMismatch) return 'Vui lòng nhập giá trị hợp lệ.';
  return 'Vui lòng nhập đúng định dạng yêu cầu.';
}

export function installVietnameseFormValidation(root: Document) {
  const id = 'app-form-validation-message';
  const view = root.defaultView;
  const visibleViewport = view?.visualViewport;
  let pending: Field | null = null;
  let active: { field: Field; message: HTMLElement; originalInvalid: string | null } | null = null;

  function descriptions(field: Field): string[] {
    return (field.getAttribute('aria-describedby') ?? '').split(/\s+/).filter(value => value && value !== id);
  }

  function clear() {
    pending = null;
    if (!active) return;
    const { field, message, originalInvalid } = active;
    active = null;
    const ids = descriptions(field);
    if (ids.length) field.setAttribute('aria-describedby', ids.join(' '));
    else field.removeAttribute('aria-describedby');
    if (originalInvalid === null) field.removeAttribute('aria-invalid');
    else field.setAttribute('aria-invalid', originalInvalid);
    message.remove();
  }

  function position() {
    if (!active) return;
    const { field, message } = active;
    const bounds = field.getBoundingClientRect();
    const viewport = root.documentElement;
    const topEdge = visibleViewport?.offsetTop ?? 0;
    const leftEdge = visibleViewport?.offsetLeft ?? 0;
    const bottomEdge = topEdge + (visibleViewport?.height ?? viewport.clientHeight);
    const rightEdge = leftEdge + (visibleViewport?.width ?? viewport.clientWidth);
    if (!field.isConnected || !message.isConnected || bounds.bottom < topEdge || bounds.top > bottomEdge) {
      clear();
      return;
    }
    const spacing = 8;
    const left = Math.max(leftEdge + spacing, Math.min(bounds.left, rightEdge - message.offsetWidth - spacing));
    const below = bounds.bottom + spacing;
    const top = below + message.offsetHeight <= bottomEdge - spacing
      ? below
      : Math.max(topEdge + spacing, bounds.top - message.offsetHeight - spacing);
    message.style.left = `${left}px`;
    message.style.top = `${top}px`;
  }

  function display(field: Field) {
    clear();
    const message = root.createElement('div');
    message.id = id;
    message.className = 'app-form-validation-message';
    message.textContent = validationMessage(field);
    message.setAttribute('role', 'alert');
    if (typeof message.showPopover === 'function') message.setAttribute('popover', 'manual');
    (field.closest('dialog') ?? field.form ?? root.body).append(message);
    active = { field, message, originalInvalid: field.getAttribute('aria-invalid') };
    field.setAttribute('aria-invalid', 'true');
    field.setAttribute('aria-describedby', [...descriptions(field), id].join(' '));
    message.showPopover?.();
    field.focus();
    position();
  }

  root.addEventListener('invalid', event => {
    const field = event.target;
    if (!isField(field) || !field.willValidate) return;
    event.preventDefault();
    if (pending || !field.getClientRects().length) return;
    pending = field;
    // Coalesce the invalid events emitted for a single submission.
    view?.setTimeout(() => {
      if (pending !== field) return;
      pending = null;
      if (field.isConnected && !field.validity.valid) display(field);
    }, 0);
  }, true);

  function clearOnEdit(event: Event) {
    if (active && (event.target === active.field || active.field.validity.valid)) clear();
  }

  root.addEventListener('input', clearOnEdit, true);
  root.addEventListener('change', clearOnEdit, true);
  root.addEventListener('focusout', event => {
    if (event.target === active?.field) clear();
  }, true);
  root.addEventListener('reset', clear, true);
  root.addEventListener('submit', clear, true);
  root.addEventListener('close', event => {
    if (active && event.target instanceof HTMLDialogElement && event.target.contains(active.field)) clear();
  }, true);
  root.addEventListener('scroll', position, true);
  view?.addEventListener('resize', position);
  visibleViewport?.addEventListener('resize', position);

  return clear;
}

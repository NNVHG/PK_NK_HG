const CLINICAL_VISIT_STATUS_LABELS: Record<string, string> = {
  Created: 'Chưa bắt đầu',
  InProgress: 'Đang khám',
  Completed: 'Đã kết thúc',
  Cancelled: 'Đã hủy',
  Correcting: 'Đang đính chính'
};

const VISIT_STATUS_LABELS: Record<string, string> = {
  Created: 'Đã tạo',
  InProgress: 'Đang khám',
  Completed: 'Hoàn thành',
  Cancelled: 'Đã hủy',
  Correcting: 'Đang đính chính'
};

export function formatClinicalVisitStatus(status: string | null | undefined): string {
  if (!status) return '';
  return CLINICAL_VISIT_STATUS_LABELS[status] ?? status;
}

export function formatVisitStatus(
  status: string | null | undefined,
  fallback = ''
): string {
  if (!status) return fallback;
  return VISIT_STATUS_LABELS[status] ?? status;
}

export function formatQueueNumber(value: number): string {
  return `A-${String(value).padStart(3, '0')}`;
}

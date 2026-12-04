export function groupInvoiceItems<T extends { itemType?: string; totalAmount: number }>(items: readonly T[]) {
  return [
    { type: 'Service', title: 'Dịch vụ và thủ thuật' },
    { type: 'Medicine', title: 'Thuốc' },
    { type: 'Other', title: 'Khoản khác' },
  ].map(group => {
    const lines = items.filter(item => group.type === 'Other'
      ? item.itemType !== 'Service' && item.itemType !== 'Medicine'
      : item.itemType === group.type);
    return { ...group, items: lines, subtotal: lines.reduce((sum, item) => sum + Number(item.totalAmount), 0) };
  });
}

import dayjs from 'dayjs';
import type { InquiryLine } from '../../api/procurement-workflow';

export function createQuoteLineDraft(line: InquiryLine) {
    const prior = line.invitations[0]?.quote;
    const previous = prior?.isWithdrawn ? null : prior;
    return {
        unit: previous?.unit ?? line.unit,
        scope: previous?.scope ?? '包工包料',
        netPrice: previous?.netPrice ?? 0,
        tax: previous?.taxRate ?? 13,
        freight: previous?.freight ?? 0,
        delivery: previous?.deliveryDate?.slice(0, 10) ?? '',
        validUntil: previous?.validUntil ? dayjs(previous.validUntil).format('YYYY-MM-DD') : '',
        notes: previous?.notes ?? '',
    };
}
export type QuoteLineDraft = ReturnType<typeof createQuoteLineDraft>;

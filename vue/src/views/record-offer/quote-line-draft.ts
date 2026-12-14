import dayjs from 'dayjs';
import type { InquiryLine } from '../../api/procurement-workflow';
import type { BusinessDefaults } from '../../store/business-preferences';

type QuoteDefaults = Pick<BusinessDefaults, 'quoteScope' | 'taxRate' | 'freight' | 'validityDays' | 'quoteNotes'>;

export function createQuoteLineDraft(line: InquiryLine, defaults?: QuoteDefaults) {
    const prior = line.invitations[0]?.quote;
    const previous = prior?.isWithdrawn ? null : prior;
    const initial = previous ? undefined : defaults;
    const validity = initial?.validityDays ? dayjs().add(initial.validityDays, 'day').format('YYYY-MM-DD') : '';
    return {
        unit: previous?.unit ?? line.unit,
        scope: previous?.scope ?? initial?.quoteScope ?? '包工包料',
        netPrice: previous?.netPrice ?? 0,
        tax: previous?.taxRate ?? initial?.taxRate ?? 13,
        freight: previous?.freight ?? initial?.freight ?? 0,
        delivery: previous?.deliveryDate?.slice(0, 10) ?? '',
        validUntil: previous?.validUntil ? dayjs(previous.validUntil).format('YYYY-MM-DD') : validity,
        notes: previous?.notes ?? initial?.quoteNotes ?? '',
    };
}
export type QuoteLineDraft = ReturnType<typeof createQuoteLineDraft>;

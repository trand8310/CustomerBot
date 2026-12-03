import { service } from './index';
import type { Unit } from './procurement';

export interface Page<T> {
    items: T[];
    totalCount: number;
}
export interface InquiryQuery extends Record<string, unknown> {
    SkipCount: number;
    MaxResultCount: number;
    Keyword?: string;
    Open?: boolean;
    LineId?: number;
    SupplierId?: number;
}
export interface Attachment {
    id: number;
    fileName: string;
}
export interface AttachmentUpload {
    fileName: string;
    contentBase64: string;
}
export interface InquiryDraft {
    title: string;
    closesAt: string;
    sealedBids: boolean;
    requiresInvoice: boolean;
    deliveryAddress: string;
    notes: string;
    supplierIds: number[];
    lines: { productId: number; quantity: number; requiredDeliveryDate?: string; supplierIds?: number[] }[];
    attachments: AttachmentUpload[];
}
export interface InquiryUpdate extends InquiryDraft {
    id: number;
    version: string;
    retainAttachmentIds: number[];
}
export interface InquiryChange {
    id: number;
    action: string;
    actorName: string;
    at: string;
    snapshotJson: string;
}
export interface Inquiry {
    revision: number;
    pendingAcceptanceCount?: number | null;
    invitedLineCount?: number | null;
    quotedLineCount?: number | null;
    id: number;
    number: string;
    title: string;
    issuedAt: string;
    closesAt: string;
    closedAt: string | null;
    voidedAt: string | null;
    voidReason: string | null;
    version: string | null;
    canEdit: boolean;
    canDelete: boolean;
    canClose: boolean;
    canVoid: boolean;
    sealedBids: boolean;
    requiresInvoice: boolean;
    deliveryAddress: string | null;
    notes: string | null;
    attachments: Attachment[];
    lines: InquiryLine[];
}
export interface InquiryLine {
    id: number;
    productId: number;
    productName: string;
    material: string;
    specification: string;
    drawing: string | null;
    unit: Unit;
    quantity: number;
    kgPerPiece: number | null;
    requiredDeliveryDate: string | null;
    awarded: boolean;
    award: Award | null;
    invitations: { supplierId: number; supplierName: string; declinedAt: string | null; quote: Quote | null }[];
}
export interface Quote {
    quoteNumber: string;
    id: number;
    inquiryId: number;
    inquiryNumber: string;
    lineId: number;
    productName: string;
    supplierId: number;
    supplierName: string;
    version: number;
    isLowest: boolean;
    isWithdrawn: boolean;
    submittedByName: string;
    submittedAt: string;
    unit: Unit | null;
    netPrice: number;
    taxRate: number;
    freight: number;
    scope: string | null;
    deliveryDate: string | null;
    validUntil: string | null;
    deliveredTotal: number | null;
    notes: string | null;
    attachments: Attachment[];
}
export interface QuoteDraft {
    lineId: number;
    expectedVersion: number;
    unit: Unit;
    netPrice: number;
    taxRate: number;
    freight: number;
    scope: string;
    deliveryDate: string;
    validUntil: string;
    notes: string;
    attachments: AttachmentUpload[];
}
export interface Award {
    id: number;
    lineId: number;
    quoteRevisionId: number;
    reason: string;
    awardedAt: string;
    awardedByUserId: number;
    acceptedAt: string | null;
}
export interface AwardArchive {
    inquiryId: number;
    inquiryNumber: string;
    productName: string;
    supplierName: string;
    awardedByName: string | null;
    version: number;
    scope: string;
    deliveredTotal: number | null;
    decision: Award;
}
export interface ProcurementDashboard {
    waiting: number;
    quoted: number;
    awarded: number;
    closed: number;
    pending: {
        inquiryId: number;
        number: string;
        title: string;
        productName: string;
        issuedAt: string;
        requiredDeliveryDate: string | null;
        closesAt: string;
        quoted: boolean;
    }[];
    trend: { date: string; inquiries: number; offers: number }[];
}

export const purchaseInquiries = {
    sheet: (id: number): Promise<Quote[]> => service('PurchaseInquiry', 'GetQuoteSheet', { params: { Id: id } }),
    list: (params: InquiryQuery): Promise<Page<Inquiry>> => service('PurchaseInquiry', 'GetAll', { params }),
    get: (id: number): Promise<Inquiry> => service('PurchaseInquiry', 'Get', { params: { Id: id } }),
    changes: (id: number): Promise<InquiryChange[]> => service('PurchaseInquiry', 'GetChanges', { params: { Id: id } }),
    create: (data: InquiryDraft): Promise<Inquiry> => service('PurchaseInquiry', 'Create', { method: 'POST', data }),
    update: (data: InquiryUpdate): Promise<Inquiry> => service('PurchaseInquiry', 'Update', { method: 'PUT', data }),
    delete: (id: number) => service('PurchaseInquiry', 'Delete', { method: 'DELETE', params: { Id: id } }),
    close: (id: number): Promise<Inquiry> => service('PurchaseInquiry', 'Close', { method: 'POST', data: { id } }),
    void: (id: number, reason: string): Promise<Inquiry> =>
        service('PurchaseInquiry', 'Void', { method: 'POST', data: { id, reason } }),
    compare: (id: number): Promise<Quote[]> => service('PurchaseInquiry', 'GetComparison', { params: { Id: id } }),
    quotes: (params: InquiryQuery): Promise<Page<Quote>> => service('PurchaseInquiry', 'GetQuotes', { params }),
    versions: (id: number): Promise<Quote[]> => service('PurchaseInquiry', 'GetQuoteVersions', { params: { Id: id } }),
    awards: (params: InquiryQuery): Promise<Page<AwardArchive>> => service('PurchaseInquiry', 'GetAwards', { params }),
    award: (quoteRevisionId: number, reason: string): Promise<Award> =>
        service('PurchaseInquiry', 'Award', { method: 'POST', data: { quoteRevisionId, reason } }),
    dashboard: (): Promise<ProcurementDashboard> => service('PurchaseInquiry', 'GetDashboard'),
};
export const supplierQuotes = {
    sheet: (id: number): Promise<Quote[]> => service('SupplierQuote', 'GetQuoteSheet', { params: { Id: id } }),
    list: (params: InquiryQuery): Promise<Page<Inquiry>> => service('SupplierQuote', 'GetInvitations', { params }),
    get: (id: number): Promise<Inquiry> => service('SupplierQuote', 'GetInquiry', { params: { Id: id } }),
    history: (params: InquiryQuery): Promise<Page<Quote>> => service('SupplierQuote', 'GetHistory', { params }),
    versions: (id: number): Promise<Quote[]> => service('SupplierQuote', 'GetVersions', { params: { Id: id } }),
    submitSheet: (lines: QuoteDraft[]): Promise<Quote[]> =>
        service('SupplierQuote', 'SubmitSheet', { method: 'POST', data: { lines } }),
    submit: (data: QuoteDraft): Promise<Quote> => service('SupplierQuote', 'Submit', { method: 'POST', data }),
    withdraw: (lineId: number, expectedVersion: number): Promise<Quote> =>
        service('SupplierQuote', 'Withdraw', { method: 'POST', data: { lineId, expectedVersion } }),
    decline: (id: number) => service('SupplierQuote', 'Decline', { method: 'POST', data: { id } }),
    confirmAward: (id: number): Promise<Award> =>
        service('SupplierQuote', 'ConfirmAward', { method: 'POST', data: { id } }),
    dashboard: (): Promise<ProcurementDashboard> => service('SupplierQuote', 'GetDashboard'),
};
export function getProcurementAttachment(
    id: number,
    supplier: boolean
): Promise<Attachment & { contentBase64: string }> {
    return service(supplier ? 'SupplierQuote' : 'PurchaseInquiry', 'GetAttachment', { params: { Id: id } });
}

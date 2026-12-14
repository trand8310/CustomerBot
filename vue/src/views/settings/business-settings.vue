<script setup lang="ts">
import { t } from '../../api';
import { scopes, units } from '../../api/procurement';
import { businessLimits, useBusinessPreferencesStore } from '../../store/business-preferences';

const business = useBusinessPreferencesStore();
</script>

<template>
    <section v-if="business.canInquire" class="settings-group">
        <header>
            <h2>{{ t('NewInquiryDefaults') }}</h2>
            <small>{{ t('DeviceSettingsHint') }}</small>
        </header>
        <div class="setting">
            <div>
                {{ t('BiddingMethod') }}
                <small>{{ t('NewFormDefaultsHint') }}</small>
            </div>
            <el-select
                :model-value="business.defaults.sealedBids"
                @update:model-value="business.update({ sealedBids: $event })"
                :aria-label="t('BiddingMethod')">
                <el-option :value="false" :label="t('OpenBid')" />
                <el-option :value="true" :label="t('SealedBid')" />
            </el-select>
        </div>
        <div class="setting">
            <div>{{ t('RequireSupplierInvoice') }}</div>
            <el-switch
                :model-value="business.defaults.requiresInvoice"
                @update:model-value="business.update({ requiresInvoice: $event })"
                :aria-label="t('RequireSupplierInvoice')" />
        </div>
        <div class="setting">
            <div>
                {{ t('QuoteDeadlineDays') }}
                <small>{{ t('PrefillDaysHint') }}</small>
            </div>
            <el-input-number
                :model-value="business.defaults.deadlineDays"
                @update:model-value="business.update({ deadlineDays: $event })"
                :aria-label="t('QuoteDeadlineDays')"
                :min="0"
                :max="businessLimits.days"
                :precision="0"
                :value-on-clear="0" />
        </div>
        <div class="setting">
            <div>{{ t('DeliveryAddress') }}</div>
            <el-input
                :model-value="business.defaults.deliveryAddress"
                @update:model-value="business.update({ deliveryAddress: $event })"
                class="wide-control"
                clearable
                :aria-label="t('DeliveryAddress')"
                :maxlength="businessLimits.address" />
        </div>
        <div class="setting">
            <div>{{ t('InquiryNotes') }}</div>
            <el-input
                :model-value="business.defaults.inquiryNotes"
                @update:model-value="business.update({ inquiryNotes: $event })"
                type="textarea"
                class="wide-control"
                :rows="3"
                :aria-label="t('InquiryNotes')"
                :maxlength="businessLimits.inquiryNotes" />
        </div>
    </section>
    <section v-if="business.canCreateProducts || business.canCreateSuppliers" class="settings-group">
        <header>
            <h2>{{ t('NewCatalogDefaults') }}</h2>
            <small v-if="!business.canInquire">{{ t('DeviceSettingsHint') }}</small>
        </header>
        <div v-if="business.canCreateProducts" class="setting">
            <div>{{ t('DefaultProductUnit') }}</div>
            <el-select
                :model-value="business.defaults.productUnit"
                @update:model-value="business.update({ productUnit: $event })"
                :aria-label="t('DefaultProductUnit')">
                <el-option
                    v-for="unit in units"
                    :key="unit"
                    :value="unit"
                    :label="unit === 'kg' ? unit : t(unit === '件' ? 'UnitPiece' : 'UnitTon')" />
            </el-select>
        </div>
        <div v-if="business.canCreateSuppliers" class="setting">
            <div>{{ t('DefaultSupplierTerms') }}</div>
            <el-input
                :model-value="business.defaults.paymentTerms"
                @update:model-value="business.update({ paymentTerms: $event })"
                class="wide-control"
                clearable
                :aria-label="t('DefaultSupplierTerms')"
                :maxlength="businessLimits.terms" />
        </div>
    </section>
    <section v-if="business.canQuote" class="settings-group">
        <header>
            <h2>{{ t('NewQuoteDefaults') }}</h2>
            <small>{{ t('DeviceSettingsHint') }}</small>
        </header>
        <div class="setting">
            <div>
                {{ t('ProcessingScope') }}
                <small>{{ t('NewFormDefaultsHint') }}</small>
            </div>
            <el-select
                :model-value="business.defaults.quoteScope"
                @update:model-value="business.update({ quoteScope: $event })"
                :aria-label="t('ProcessingScope')">
                <el-option
                    v-for="scope in scopes"
                    :key="scope"
                    :value="scope"
                    :label="t(scope === '包工包料' ? 'ScopeWithMaterials' : 'ScopeLaborOnly')" />
            </el-select>
        </div>
        <div class="setting">
            <div>{{ t('TaxRatePercent') }}</div>
            <el-input-number
                :model-value="business.defaults.taxRate"
                @update:model-value="business.update({ taxRate: $event })"
                :aria-label="t('TaxRatePercent')"
                :min="0"
                :max="100"
                :precision="2"
                :value-on-clear="13" />
        </div>
        <div class="setting">
            <div>{{ t('DefaultLineFreight') }}</div>
            <el-input-number
                :model-value="business.defaults.freight"
                @update:model-value="business.update({ freight: $event })"
                :aria-label="t('DefaultLineFreight')"
                :min="0"
                :max="businessLimits.freight"
                :precision="2"
                :value-on-clear="0" />
        </div>
        <div class="setting">
            <div>
                {{ t('QuoteValidityDays') }}
                <small>{{ t('PrefillDaysHint') }}</small>
            </div>
            <el-input-number
                :model-value="business.defaults.validityDays"
                @update:model-value="business.update({ validityDays: $event })"
                :aria-label="t('QuoteValidityDays')"
                :min="0"
                :max="businessLimits.days"
                :precision="0"
                :value-on-clear="0" />
        </div>
        <div class="setting">
            <div>{{ t('DefaultQuoteNotes') }}</div>
            <el-input
                :model-value="business.defaults.quoteNotes"
                @update:model-value="business.update({ quoteNotes: $event })"
                type="textarea"
                class="wide-control"
                :rows="3"
                :aria-label="t('DefaultQuoteNotes')"
                :maxlength="businessLimits.quoteNotes" />
        </div>
    </section>
</template>

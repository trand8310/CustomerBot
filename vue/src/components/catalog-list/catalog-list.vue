<script setup lang="ts">
import { ref, computed } from 'vue';
import { t } from '../../api';
import { VxeTable, VxeColumn } from '../../plugins/vxe-table';
import ListWorkspace from '../list-workspace/list-workspace.vue';
import RowNumber from '../procurement-panel/row-number.vue';
import CatalogEditor from './catalog-editor.vue';
import { catalogApi, type ProductArchive, type SupplierArchive } from '../../api/catalog';
import { useManagement } from '../../composables/management';

const props = defineProps<{ kind: 'products' | 'suppliers' }>();
const editor = ref<InstanceType<typeof CatalogEditor>>();
const product = computed(() => props.kind === 'products');
const { busy, rows, total, pageNum, pageSize, keyword, list, search, clearFilters, remove } = useManagement<
    ProductArchive | SupplierArchive
>({
    kind: product.value ? 'Product' : 'Supplier',
    api: catalogApi[props.kind],
    warningKey: 'CatalogDeleteWarning',
});
async function deleteArchive(row: ProductArchive | SupplierArchive) {
    await remove(row);
    if (!rows.value.length && pageNum.value > 1) {
        pageNum.value = Math.max(1, Math.ceil(total.value / pageSize.value));
        await list();
    }
}
</script>
<template>
    <ListWorkspace
        :title="t(product ? 'ProductList' : 'SupplierList')"
        :busy="busy"
        @create="editor?.open()"
        @refresh="list"
        @search="search"
        @clear="clearFilters">
        <template #filters>
            <el-input v-model="keyword" clearable :placeholder="t('SearchCatalog')" />
        </template>
        <VxeTable
            border
            size="small"
            :data="rows"
            v-loading="busy"
            :seq-config="{ startIndex: (pageNum - 1) * pageSize }"
            :row-config="{ keyField: 'id', isHover: true }">
            <RowNumber />
            <VxeColumn field="name" :title="t(product ? 'ProductName' : 'SupplierName')" min-width="180" />
            <template v-if="product">
                <VxeColumn field="material" :title="t('Material')" min-width="95" />
                <VxeColumn field="specification" :title="t('Specification')" min-width="150" />
                <VxeColumn field="unit" :title="t('Unit')" width="70" />
                <VxeColumn field="drawing" :title="t('DrawingAndVersion')" min-width="130" />
                <VxeColumn field="kgPerPiece" :title="t('WeightPerPiece')" min-width="120" />
            </template>
            <template v-else>
                <VxeColumn field="contact" :title="t('ContactPerson')" min-width="100" />
                <VxeColumn field="phone" :title="t('ContactInformation')" min-width="140" />
                <VxeColumn field="capabilities" :title="t('SupplyCapabilities')" min-width="160" />
                <VxeColumn field="terms" :title="t('PaymentTerms')" min-width="120" />
            </template>
            <VxeColumn :title="t('Actions')" width="120">
                <template #default="{ row }">
                    <el-button link type="primary" @click="editor?.open(row)">{{ t('Edit') }}</el-button>
                    <el-button link type="danger" @click="deleteArchive(row)">{{ t('Delete') }}</el-button>
                </template>
            </VxeColumn>
        </VxeTable>
        <template #pager>
            <el-pagination
                v-if="total"
                v-model:current-page="pageNum"
                v-model:page-size="pageSize"
                :total="total"
                :page-sizes="[10, 20, 50]"
                layout="total, sizes, prev, pager, next"
                @current-change="list"
                @size-change="search" />
        </template>
        <CatalogEditor ref="editor" :kind="kind" @saved="list" />
    </ListWorkspace>
</template>

<script setup lang="ts">
import { ref, computed } from 'vue';
import { VxeTable, VxeColumn } from 'vxe-table';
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
        :title="product ? '产品列表' : '厂商列表'"
        :busy="busy"
        @create="editor?.open()"
        @refresh="list"
        @search="search"
        @clear="clearFilters">
        <template #filters>
            <el-input v-model="keyword" clearable placeholder="搜索档案" />
        </template>
        <VxeTable
            border
            size="small"
            :data="rows"
            v-loading="busy"
            :seq-config="{ startIndex: (pageNum - 1) * pageSize }"
            :row-config="{ keyField: 'id', isHover: true }">
            <RowNumber />
            <VxeColumn field="name" :title="product ? '产品名称' : '厂商名称'" min-width="180" />
            <template v-if="product">
                <VxeColumn field="material" title="材质" min-width="95" />
                <VxeColumn field="specification" title="规格" min-width="150" />
                <VxeColumn field="unit" title="单位" width="70" />
                <VxeColumn field="drawing" title="图号 / 版本" min-width="130" />
                <VxeColumn field="kgPerPiece" title="单重 (kg/件)" min-width="120" />
            </template>
            <template v-else>
                <VxeColumn field="contact" title="联系人" min-width="100" />
                <VxeColumn field="phone" title="联系方式" min-width="140" />
                <VxeColumn field="capabilities" title="供应 / 加工能力" min-width="160" />
                <VxeColumn field="terms" title="结算条件" min-width="120" />
            </template>
            <VxeColumn title="操作" width="120">
                <template #default="{ row }">
                    <el-button link type="primary" @click="editor?.open(row)">编辑</el-button>
                    <el-button link type="danger" @click="deleteArchive(row)">删除</el-button>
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

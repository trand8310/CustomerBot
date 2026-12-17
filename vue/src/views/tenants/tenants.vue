<script setup lang="ts">
import ListWorkspace from '../../components/list-workspace/list-workspace.vue';
import { VxeColumn, VxeTable } from '../../plugins/vxe-table';
import { ref } from 'vue';
import { tenantApi } from '../../api/tenants';
import { useManagement } from '../../composables/management';
import TenantEditorDialog from './tenant-editor-dialog.vue';

const editorDialog = ref<InstanceType<typeof TenantEditorDialog>>();
const {
    busy,
    rows,
    total,
    pageNum,
    pageSize,
    keyword,
    active,
    list,
    search,
    defaultSort,
    sorting,
    clearFilters,
    remove,
    t,
} = useManagement({
    kind: 'Tenant',
    api: tenantApi,
    warningKey: 'TenantDeleteWarningMessage',
});
</script>
<template>
    <div>
        <ListWorkspace
            :title="t('Tenants', '租户')"
            :busy="busy"
            @search="search"
            @clear="clearFilters"
            @create="editorDialog?.open()"
            @refresh="list">
            <template #filters>
                <el-input v-model="keyword" :placeholder="t('SearchWithThreeDot', '搜索')" clearable />
                <el-select v-model="active" :placeholder="t('IsActive', '状态')" clearable style="width: 140px">
                    <el-option :label="t('Yes', '是')" :value="true" />
                    <el-option :label="t('No', '否')" :value="false" />
                </el-select>
            </template>
            <VxeTable
                border
                size="small"
                show-overflow="title"
                :row-config="{ keyField: 'id', isHover: true }"
                :empty-text="t('NoData', '暂无数据')"
                :sort-config="{ remote: true, trigger: 'cell', defaultSort }"
                :seq-config="{ startIndex: (pageNum - 1) * pageSize }"
                :data="rows"
                v-loading="busy"
                @sort-change="sorting">
                <VxeColumn
                    type="seq"
                    title="#"
                    width="46"
                    align="center"
                    class-name="row-gutter"
                    header-class-name="row-gutter" />
                <VxeColumn field="tenancyName" min-width="124" :title="t('TenancyName', '租户名称')" sortable />
                <VxeColumn field="name" min-width="124" :title="t('Name', '名称')" sortable />
                <VxeColumn width="86" :title="t('IsActive', '状态')">
                    <template #default="{ row }">
                        <el-tag :type="row.isActive ? 'success' : 'info'">
                            {{ row.isActive ? t('Yes', '是') : t('No', '否') }}
                        </el-tag>
                    </template>
                </VxeColumn>
                <VxeColumn :title="t('Actions', '操作')" width="150">
                    <template #default="{ row }">
                        <el-button link type="primary" @click="editorDialog?.open(row.id)">
                            {{ t('Edit', '编辑') }}
                        </el-button>
                        <el-button link type="danger" @click="remove(row)">{{ t('Delete', '删除') }}</el-button>
                    </template>
                </VxeColumn>
            </VxeTable>
            <template #pager>
                <el-pagination
                    v-if="total > 0 || !busy"
                    v-model:current-page="pageNum"
                    v-model:page-size="pageSize"
                    :total="total"
                    :page-sizes="[10, 20, 50]"
                    layout="total, sizes, prev, pager, next"
                    @current-change="list"
                    @size-change="search" />
            </template>
        </ListWorkspace>
        <TenantEditorDialog ref="editorDialog" @saved="list" />
    </div>
</template>

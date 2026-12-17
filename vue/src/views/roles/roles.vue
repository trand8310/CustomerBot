<script setup lang="ts">
import ListWorkspace from '../../components/list-workspace/list-workspace.vue';
import { VxeColumn, VxeTable } from '../../plugins/vxe-table';
import { ref } from 'vue';
import { roleApi } from '../../api/roles';
import { useManagement } from '../../composables/management';
import RoleEditorDialog from './role-editor-dialog.vue';

const editorDialog = ref<InstanceType<typeof RoleEditorDialog>>();
const { busy, rows, total, pageNum, pageSize, keyword, list, search, defaultSort, sorting, clearFilters, remove, t } =
    useManagement({
        kind: 'Role',
        api: roleApi,
        warningKey: 'RoleDeleteWarningMessage',
    });
</script>
<template>
    <div>
        <ListWorkspace
            :title="t('Roles', '角色')"
            :busy="busy"
            @search="search"
            @clear="clearFilters"
            @create="editorDialog?.open()"
            @refresh="list">
            <template #filters>
                <el-input v-model="keyword" :placeholder="t('SearchWithThreeDot', '搜索')" clearable />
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
                <VxeColumn field="name" min-width="124" :title="t('RoleName', '角色名称')" sortable />
                <VxeColumn field="displayName" min-width="124" :title="t('DisplayName', '显示名称')" sortable />
                <VxeColumn field="description" min-width="124" :title="t('RoleDescription', '描述')" />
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
        <RoleEditorDialog ref="editorDialog" @saved="list" />
    </div>
</template>

<script setup lang="ts">
import ListWorkspace from '../../components/list-workspace/list-workspace.vue';
import { VxeColumn, VxeTable } from '../../plugins/vxe-table';
import { computed, ref } from 'vue';
import { userApi } from '../../api/users';
import { useManagement } from '../../composables/management';
import UserEditorDialog from './user-editor-dialog.vue';
import ResetPasswordDialog from './reset-password-dialog.vue';

const editorDialog = ref<InstanceType<typeof UserEditorDialog>>();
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
    kind: 'User',
    api: userApi,
    warningKey: 'UserDeleteWarningMessage',
});
const rowHeight = computed(() =>
    rows.value.some((row) => row.supplierAccount && !row.supplierAccount.isPrimary) ? 54 : undefined
);
const passwordDialog = ref<InstanceType<typeof ResetPasswordDialog>>();
</script>
<template>
    <div>
        <ListWorkspace
            :title="t('Users', '用户')"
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
                :row-config="{ keyField: 'id', isHover: true, height: rowHeight }"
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
                <VxeColumn field="userName" min-width="124" :title="t('UserName', '用户名')" sortable />
                <VxeColumn field="name" min-width="124" :title="t('FullName', '名称')" sortable>
                    <template #default="{ row }">{{ row.fullName }}</template>
                </VxeColumn>
                <VxeColumn field="emailAddress" min-width="180" :title="t('EmailAddress', '邮箱')" sortable />
                <VxeColumn title="账号归属" min-width="200">
                    <template #default="{ row }">
                        <div v-if="row.supplierAccount" class="supplier-affiliation">
                            <div>
                                <el-tag :type="row.supplierAccount.isPrimary ? 'primary' : 'info'" size="small">
                                    {{ row.supplierAccount.isPrimary ? '主账号' : '子账号' }}
                                </el-tag>
                                <span>{{ row.supplierAccount.supplierName }}</span>
                            </div>
                            <small v-if="!row.supplierAccount.isPrimary">
                                主账号 {{ row.supplierAccount.primaryUserName || '未绑定' }}
                            </small>
                        </div>
                        <span v-else class="unassigned">—</span>
                    </template>
                </VxeColumn>
                <VxeColumn width="86" :title="t('IsActive', '状态')">
                    <template #default="{ row }">
                        <el-tag :type="row.isActive ? 'success' : 'info'">
                            {{ row.isActive ? t('Yes', '是') : t('No', '否') }}
                        </el-tag>
                    </template>
                </VxeColumn>
                <VxeColumn :title="t('Actions', '操作')" width="228">
                    <template #default="{ row }">
                        <el-button link type="primary" @click="editorDialog?.open(row.id)">
                            {{ t('Edit', '编辑') }}
                        </el-button>
                        <el-button link type="primary" @click="passwordDialog?.open(row.id)">
                            {{ t('ResetPassword', '重置密码') }}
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
        <UserEditorDialog ref="editorDialog" @saved="list" />
        <ResetPasswordDialog ref="passwordDialog" />
    </div>
</template>
<style scoped>
.supplier-affiliation {
    display: grid;
    gap: 3px;
    padding-block: 4px;
    line-height: 1.4;
}

.supplier-affiliation > div {
    display: flex;
    align-items: center;
    gap: 7px;
}

.supplier-affiliation small,
.unassigned {
    color: var(--app-muted);
}
</style>

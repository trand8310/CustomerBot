<script setup lang="ts">
import { onDeactivated, ref } from 'vue';
import { useRouter } from 'vue-router';
import { ElMessage } from 'element-plus';
import { t } from '../../api';
import { userApi } from '../../api/users';
import { useValidation } from '../../composables/validation';

const props = defineProps<{ embedded?: boolean }>();
const router = useRouter(),
    formRef = ref<any>(),
    form = ref<any>({}),
    busy = ref(false);

const { rules } = useValidation(form);

onDeactivated(() => formRef.value?.resetFields());

async function changePassword() {
    if (busy.value) return;
    if (!(await formRef.value.validate().catch(() => false))) return;
    busy.value = true;
    try {
        const result = await userApi.changePassword({
            currentPassword: form.value.currentPassword,
            newPassword: form.value.newPassword,
        });
        if (result === false) {
            ElMessage.error(t('PasswordChangeFailed'));
            return;
        }
        ElMessage.success(t('PasswordChangedSuccessfully'));
        formRef.value?.resetFields();
        if (!props.embedded) router.push(router.hasRoute('home') ? { name: 'home' } : { name: 'app' });
    } catch {
        // The API already displays the error.
    } finally {
        busy.value = false;
    }
}
</script>
<template>
    <div>
        <div v-if="!embedded" class="heading">
            <h1>{{ t('UpdatePassword', '修改密码') }}</h1>
        </div>
        <div :class="{ panel: !embedded }">
            <el-form
                ref="formRef"
                :model="form"
                :rules="rules"
                label-position="top"
                style="max-width: 500px"
                @submit.prevent="changePassword">
                <el-form-item :label="t('CurrentPassword', '当前密码')" prop="currentPassword">
                    <el-input
                        v-model="form.currentPassword"
                        type="password"
                        autocomplete="current-password"
                        show-password />
                </el-form-item>
                <el-form-item :label="t('NewPassword', '新密码')" prop="newPassword">
                    <el-input v-model="form.newPassword" type="password" autocomplete="new-password" show-password />
                </el-form-item>
                <el-form-item :label="t('ConfirmNewPassword', '确认新密码')" prop="confirm">
                    <el-input v-model="form.confirm" type="password" autocomplete="new-password" show-password />
                </el-form-item>
                <el-button type="primary" native-type="submit" :loading="busy">{{ t('Save', '保存') }}</el-button>
            </el-form>
        </div>
    </div>
</template>

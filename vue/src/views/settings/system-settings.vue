<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useRoute } from 'vue-router';
import { ElMessage, type FormInstance } from 'element-plus';
import { service, state, t } from '../../api';
import { captchaSetting, settingsScope } from '../../api/account';

interface Mail {
    defaultFromAddress: string;
    defaultFromDisplayName: string;
    smtpHost: string;
    smtpPort: number;
    smtpEnableSsl: boolean;
    smtpUseAuthentication: boolean;
    smtpUserName: string;
    smtpDomain: string;
    smtpPassword: string;
    hasPassword: boolean;
}
const route = useRoute();
const scope = settingsScope();
const settingsService = scope + 'Settings';
const modes = ['disabled', 'enabled', 'auto'] as const;
const mode = ref('auto');
const savedMode = ref('');
const loading = ref(false);
const saving = ref(false);
const testAddress = ref(state.session?.user?.emailAddress || '');
const mail = ref<Mail>();
const savedMail = ref('');
const testEnabled = ref(false);
const mailForm = ref<FormInstance>();
const emailTab = computed(() => !!mail.value && route.query.section === 'email');
const dirty = computed(() => JSON.stringify(mail.value) !== savedMail.value);
const required = { required: true, message: t('ThisFieldIsRequired'), trigger: 'blur' };

async function load() {
    loading.value = true;
    try {
        const data = await service(settingsService, 'GetLoginAndEmailSettings');
        mode.value = savedMode.value = data.loginCaptchaMode;
        mail.value = data.email ? { ...data.email, smtpPassword: '' } : undefined;
        savedMail.value = JSON.stringify(mail.value);
        testEnabled.value = data.canSendTest;
    } catch {
        // The API shows the error. The Retry control remains available.
    } finally {
        loading.value = false;
    }
}

async function save(action: 'ChangeLoginCaptcha' | 'SaveEmail' | 'SendTestEmail') {
    if (saving.value) return;
    if (action === 'SaveEmail' && !(await mailForm.value?.validate().catch(() => false))) return;
    saving.value = true;
    try {
        const data =
            action === 'SaveEmail'
                ? mail.value
                : action === 'SendTestEmail'
                  ? { emailAddress: testAddress.value }
                  : { mode: mode.value };
        await service(settingsService, action, { method: 'POST', data });
        if (action === 'ChangeLoginCaptcha') {
            savedMode.value = mode.value;
            const values = state.config?.setting?.values;
            if (values) values[captchaSetting] = mode.value;
        } else if (action === 'SaveEmail' && mail.value) {
            mail.value.smtpPassword = '';
            await load();
        }
        ElMessage.success(t(action === 'SendTestEmail' ? 'TestMailSent' : 'SavedSuccessfully'));
    } catch {
        // Keep the edited fields for correction.
    } finally {
        saving.value = false;
    }
}
onMounted(load);
</script>

<template>
    <div class="settings system-settings">
        <header class="heading">
            <h1>{{ t('SystemSettings') }}</h1>
            <span class="save-status">
                {{ state.session?.tenant?.name || state.session?.tenant?.tenancyName || t('HostSettingsScope') }}
            </span>
        </header>
        <div v-loading="loading" class="settings-sheet panel">
            <nav class="settings-nav" :aria-label="t('SettingsNavigation')">
                <router-link :to="{ name: 'system-settings' }" :class="{ selected: !emailTab }">
                    <i class="fa-solid fa-shield-halved" aria-hidden="true"></i>
                    {{ t('LoginSecurity') }}
                </router-link>
                <router-link
                    v-if="mail"
                    :to="{ name: 'system-settings', query: { section: 'email' } }"
                    :class="{ selected: emailTab }">
                    <i class="fa-regular fa-envelope" aria-hidden="true"></i>
                    {{ t('MailService') }}
                </router-link>
            </nav>
            <div class="settings-content">
                <el-button v-if="!savedMode && !loading" @click="load">{{ t('Retry') }}</el-button>
                <template v-if="emailTab && mail">
                    <section class="settings-group">
                        <h2>{{ t('MailService') }}</h2>
                        <el-form
                            ref="mailForm"
                            :model="mail"
                            :disabled="saving || loading"
                            label-position="top"
                            class="mail-grid"
                            @submit.prevent="save('SaveEmail')">
                            <el-form-item
                                prop="defaultFromAddress"
                                :label="t('SenderAddress')"
                                :rules="[required, { type: 'email', message: t('SenderAddress'), trigger: 'blur' }]">
                                <el-input v-model.trim="mail.defaultFromAddress" type="email" maxlength="254" />
                            </el-form-item>
                            <el-form-item prop="defaultFromDisplayName" :label="t('SenderName')" :rules="[required]">
                                <el-input v-model.trim="mail.defaultFromDisplayName" maxlength="128" />
                            </el-form-item>
                            <el-form-item prop="smtpHost" :label="t('SmtpServer')" :rules="[required]">
                                <el-input v-model.trim="mail.smtpHost" placeholder="smtp.example.com" maxlength="253" />
                            </el-form-item>
                            <el-form-item prop="smtpPort" :label="t('SmtpPort')" :rules="[required]">
                                <el-input-number
                                    v-model="mail.smtpPort"
                                    :min="1"
                                    :max="65535"
                                    :precision="0"
                                    controls-position="right" />
                            </el-form-item>
                            <el-form-item :label="t('SmtpSsl')">
                                <el-switch v-model="mail.smtpEnableSsl" />
                            </el-form-item>
                            <el-form-item :label="t('SmtpAuth')">
                                <el-switch v-model="mail.smtpUseAuthentication" />
                            </el-form-item>
                            <template v-if="mail.smtpUseAuthentication">
                                <el-form-item prop="smtpUserName" :label="t('SmtpAccount')" :rules="[required]">
                                    <el-input v-model.trim="mail.smtpUserName" autocomplete="off" maxlength="254" />
                                </el-form-item>
                                <el-form-item
                                    prop="smtpPassword"
                                    :label="t('SmtpSecret')"
                                    :rules="mail.hasPassword ? [] : [required]">
                                    <el-input
                                        v-model="mail.smtpPassword"
                                        type="password"
                                        show-password
                                        autocomplete="new-password"
                                        :placeholder="mail.hasPassword ? t('KeepMailSecret') : ''" />
                                </el-form-item>
                                <el-form-item :label="t('SmtpDomain')">
                                    <el-input v-model.trim="mail.smtpDomain" maxlength="253" />
                                </el-form-item>
                            </template>
                            <div class="save-row">
                                <el-button native-type="submit" type="primary" :loading="saving" :disabled="!dirty">
                                    {{ t('Save') }}
                                </el-button>
                            </div>
                        </el-form>
                    </section>
                    <section class="settings-group">
                        <h2>{{ t('TestMail') }}</h2>
                        <small v-if="!testEnabled">{{ t('TestMailOff') }}</small>
                        <form v-else class="mail-test" @submit.prevent="save('SendTestEmail')">
                            <el-input
                                v-model.trim="testAddress"
                                type="email"
                                required
                                :aria-label="t('TestRecipient')"
                                :placeholder="t('TestRecipient')" />
                            <el-button native-type="submit" :loading="saving" :disabled="dirty || !testAddress">
                                {{ t('TestMail') }}
                            </el-button>
                        </form>
                    </section>
                </template>
                <section v-else-if="savedMode" class="settings-group">
                    <h2>{{ t('ImageCaptcha') }}</h2>
                    <el-radio-group v-model="mode" :aria-label="t('ImageCaptcha')" :disabled="saving">
                        <el-radio v-for="item in modes" :key="item" :value="item">
                            <strong>{{ t('CaptchaMode_' + item) }}</strong>
                            <small>{{ t('CaptchaInfo_' + item) }}</small>
                        </el-radio>
                    </el-radio-group>
                    <div class="save-row">
                        <el-button
                            type="primary"
                            :loading="saving"
                            :disabled="mode === savedMode"
                            @click="save('ChangeLoginCaptcha')">
                            {{ t('Save') }}
                        </el-button>
                    </div>
                </section>
            </div>
        </div>
    </div>
</template>

<style src="./settings.css"></style>
<style scoped>
.settings-sheet {
    min-height: 240px;
}
.el-radio-group {
    display: grid;
    max-width: 760px;
}
.el-radio {
    border-top: 1px solid var(--app-border);
    margin: 0;
    height: auto;
    padding: 18px 0;
    white-space: normal;
}
.el-radio :deep(.el-radio__label) {
    padding-inline-start: 12px;
}
.el-radio small {
    display: block;
    margin-top: 6px;
    line-height: 1.6;
}
.mail-grid {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 4px 24px;
    max-width: 760px;
}
.mail-test {
    display: flex;
    gap: 12px;
    max-width: 500px;
    padding-bottom: 16px;
}
.save-row {
    grid-column: 1/-1;
    padding-block: 12px;
}
@container (max-width: 570px) {
    .mail-grid {
        grid-template-columns: minmax(0, 1fr);
    }
    .mail-test {
        flex-wrap: wrap;
    }
}
</style>

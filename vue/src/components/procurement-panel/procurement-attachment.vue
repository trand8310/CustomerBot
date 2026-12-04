<script setup lang="ts">
import { computed, onDeactivated, onScopeDispose, ref } from 'vue';
import { t } from '../../api';
import type { Attachment } from '../../api/procurement-workflow';
import { readProcurementFile } from '../../composables/procurement-files';

const props = defineProps<{ file: Attachment | File; supplier?: boolean; showAction?: boolean }>();
const name = computed(() => ('fileName' in props.file ? props.file.fileName : props.file.name));
const types: Record<string, string> = {
    pdf: 'application/pdf',
    png: 'image/png',
    jpg: 'image/jpeg',
    jpeg: 'image/jpeg',
    gif: 'image/gif',
    webp: 'image/webp',
};
const mime = computed(() => {
    const extension = /\.([a-z0-9]+)$/i.exec(name.value)?.[1].toLowerCase() || '';
    return Object.hasOwn(types, extension) ? types[extension] : '';
});
const loading = ref(false);
const visible = ref(false);
const url = ref('');
const imageFailed = ref(false);
let request = 0;

function close() {
    ++request;
    visible.value = false;
    loading.value = false;
    URL.revokeObjectURL(url.value);
    url.value = '';
}
onScopeDispose(close);
onDeactivated(close);

async function open() {
    if (loading.value) return;
    const current = ++request;
    loading.value = true;
    try {
        const file = 'id' in props.file ? await readProcurementFile(props.file.id, props.supplier) : props.file;
        if (current !== request) return;
        const blob = file.slice(0, file.size, mime.value || 'application/octet-stream');
        if (mime.value) {
            url.value = URL.createObjectURL(blob);
            imageFailed.value = false;
            visible.value = true;
        } else {
            const href = URL.createObjectURL(blob);
            const link = document.createElement('a');
            link.href = href;
            link.download = file.name;
            link.click();
            window.setTimeout(() => URL.revokeObjectURL(href), 1000);
        }
    } catch {
        // The API client displays request errors.
    } finally {
        if (current === request) loading.value = false;
    }
}
</script>
<template>
    <div v-if="showAction" class="attachment-file">
        <i class="fa-regular fa-file-lines" aria-hidden="true"></i>
        <span>{{ name }}</span>
        <button type="button" :disabled="loading" :aria-label="t(mime ? 'PreviewFile' : 'DownloadFile', undefined, name)" @click="open">
            {{ loading ? t('ReadingFile') : mime ? t('Preview') : t('Download') }}
        </button>
    </div>
    <el-button
        v-else
        class="attachment-link"
        link
        type="primary"
        :loading="loading"
        :title="t(mime ? 'PreviewFile' : 'DownloadFile', undefined, name)"
        @click="open">
        <span>{{ name }}</span>
        <i v-if="!loading" :class="mime ? 'fa-regular fa-eye' : 'fa-solid fa-download'" aria-hidden="true"></i>
    </el-button>
    <el-dialog
        v-if="visible"
        v-model="visible"
        :title="name"
        width="min(920px, 94vw)"
        top="5vh"
        append-to-body
        @close="close">
        <iframe v-if="mime === 'application/pdf'" :src="url" :title="name" class="pdf-preview"></iframe>
        <el-empty v-else-if="imageFailed" :description="t('ImagePreviewFailed')" />
        <img v-else :src="url" :alt="name" class="image-preview" @error="imageFailed = true" />
        <template #footer>
            <a :href="url" :download="name">{{ t('DownloadOriginal') }}</a>
            <el-button @click="close">{{ t('Close') }}</el-button>
        </template>
    </el-dialog>
</template>
<style scoped>
.attachment-link {
    max-width: 100%;
}
.attachment-link span {
    overflow: hidden;
    text-overflow: ellipsis;
}
.attachment-link i {
    margin-inline-start: 6px;
    font-size: 12px;
}
.attachment-file {
    display: flex;
    align-items: center;
    gap: 8px;
    padding: 4px 10px;
    border: 1px solid var(--app-border);
    border-radius: 6px;
    background: var(--app-surface);
    font-size: 13px;
}
.attachment-file i {
    color: var(--app-muted);
}
.attachment-file span {
    min-width: 0;
    overflow-wrap: anywhere;
}
.attachment-file button {
    flex: none;
    min-height: 30px;
    border: 0;
    padding: 0 4px;
    background: transparent;
    color: var(--app-accent);
    font: inherit;
    cursor: pointer;
}
.attachment-file button:hover {
    text-decoration: underline;
}
.pdf-preview {
    width: 100%;
    height: 65vh;
    border: 0;
}
.image-preview {
    display: block;
    max-width: 100%;
    max-height: 65vh;
    margin: auto;
    object-fit: contain;
}
a {
    margin-inline-end: 16px;
}
</style>

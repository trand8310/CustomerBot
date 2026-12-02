import { ElMessage } from 'element-plus';
import { getProcurementAttachment } from '../api/procurement-workflow';

export function selectProcurementFiles(event: Event) {
    const input = event.target as HTMLInputElement;
    const files = Array.from(input.files ?? []);
    if (files.length > 3 || files.some((file) => !file.size || file.size > 1024 * 1024)) {
        input.value = '';
        ElMessage.warning('每次最多上传 3 个附件，每个附件大小须在 1 MB 以内。');
        return [];
    }
    return files;
}

export function encodeProcurementFiles(files: File[]) {
    return Promise.all(
        files.map(
            (file) =>
                new Promise<{ fileName: string; contentBase64: string }>((resolve, reject) => {
                    const reader = new FileReader();
                    reader.onload = () =>
                        resolve({ fileName: file.name, contentBase64: String(reader.result).split(',')[1] });
                    reader.onerror = () => reject(new Error('读取附件失败'));
                    reader.readAsDataURL(file);
                })
        )
    );
}

export async function downloadProcurementAttachment(id: number, supplier = false) {
    let file;
    try {
        file = await getProcurementAttachment(id, supplier);
    } catch {
        return; // The API client reports the error.
    }
    const bytes = Uint8Array.from(atob(file.contentBase64), (char) => char.charCodeAt(0));
    const url = URL.createObjectURL(new Blob([bytes], { type: 'application/octet-stream' }));
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = file.fileName;
    anchor.click();
    window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}

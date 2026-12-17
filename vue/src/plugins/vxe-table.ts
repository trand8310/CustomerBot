import { watch } from 'vue';
import { VxeUI } from 'vxe-table/es/ui';
import zhCN from 'vxe-table/es/locale/lang/zh-CN';
import 'vxe-table/es/table/style.css';
import { pinia } from '../store';
import { useThemeStore } from '../store/theme';

// This module is loaded once, with the first page that renders a VXE table.
VxeUI.setI18n('zh-CN', zhCN);
VxeUI.setLanguage('zh-CN');
VxeUI.setConfig({ table: { rowConfig: { isCurrent: true }, columnConfig: { resizable: true } } });
const theme = useThemeStore(pinia);
watch(
    () => theme.current,
    (name) => VxeUI.setTheme(name === 'black' ? 'dark' : 'light'),
    { immediate: true }
);

export { VxeTable } from 'vxe-table/es/table';
export { VxeColumn } from 'vxe-table/es/column';

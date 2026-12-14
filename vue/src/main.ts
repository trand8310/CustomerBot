import { createApp } from 'vue';

// Self-hosted Chinese UI font (Noto Sans SC Variable, weights 100–900).
import '@fontsource-variable/noto-sans-sc';
import router from './router';
import ElementPlus from 'element-plus';
import { VxeUI } from 'vxe-table';
import '@fortawesome/fontawesome-free/css/all.min.css';
import 'element-plus/dist/index.css';
import 'element-plus/theme-chalk/dark/css-vars.css';
import 'vxe-table/lib/style.css';
import './styles/palettes.css';

import App from './app.vue';
import { pinia } from './store';
import { i18n } from './locales';
VxeUI.setConfig({ table: { rowConfig: { isCurrent: true }, columnConfig: { resizable: true } } });

const app = createApp(App).use(pinia).use(i18n).use(router).use(ElementPlus);
router.isReady().then(() => app.mount('#app'));

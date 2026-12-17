import { createApp } from 'vue';

// Self-hosted Chinese UI font (Noto Sans SC Variable, weights 100–900).
import '@fontsource-variable/noto-sans-sc';
import router from './router';
// Template components and directives are imported by ElementPlusResolver.
import 'element-plus/es/components/base/style/css';
import 'element-plus/es/components/message/style/css';
import 'element-plus/es/components/notification/style/css';
import 'element-plus/theme-chalk/dark/css-vars.css';
import './styles/palettes.css';

import App from './app.vue';
import { pinia } from './store';
import { i18n } from './locales';

const app = createApp(App).use(pinia).use(i18n).use(router);
router.isReady().then(() => app.mount('#app'));

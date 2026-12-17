import { defineConfig } from 'vite';
import vue from '@vitejs/plugin-vue';
import Components from 'unplugin-vue-components/vite';
import { ElementPlusResolver } from 'unplugin-vue-components/resolvers';

const formControls = new Set([
    'input',
    'form',
    'form-item',
    'checkbox',
    'dialog',
    'dropdown',
    'dropdown-item',
    'dropdown-menu',
    'scrollbar',
    'overlay',
    'popper',
]);

export default defineConfig({
    plugins: [vue(), Components({ dirs: [], dts: false, resolvers: [ElementPlusResolver()] })],
    server: { port: 8081 },
    build: {
        rollupOptions: {
            onwarn(warning, warn) {
                // These dependencies put PURE markers on declarations or in documentation.
                // Rollup drops those comments without changing the generated JavaScript.
                if (
                    warning.code === 'INVALID_ANNOTATION' &&
                    /\/node_modules\/(?:@microsoft\/signalr\/dist\/esm\/Utils|zod\/v4\/core\/(?:regexes|util))\.js$/.test(
                        warning.id ?? ''
                    )
                )
                    return;
                warn(warning);
            },
            output: {
                manualChunks(id) {
                    if (id.includes('/node_modules/zrender/')) return 'zrender';
                    if (/\/node_modules\/(?:@vxe-ui\/core|xe-utils)\//.test(id)) return 'vxe-core';
                    if (/\/node_modules\/(?:@vue|vue|vue-router|pinia|vue-i18n|@intlify)\//.test(id)) return 'vue';
                    // Group controls shared by login and business forms, leaving tables and date pickers lazy.
                    const control = id.match(
                        /\/node_modules\/element-plus\/(?:es\/components\/|theme-chalk\/el-)([\w-]+)/
                    );
                    if (control && formControls.has(control[1])) return 'form-controls';
                },
            },
        },
    },
});

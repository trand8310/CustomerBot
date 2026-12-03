<script setup lang="ts">
import { t } from '../../api';
</script>

<template>
    <section class="panel">
        <h1>404</h1>
        <p>{{ t('PageNotFound', '找不到页面') }}</p>
        <router-link :to="{ name: 'app' }">{{ t('Workbench', '工作台') }}</router-link>
    </section>
</template>

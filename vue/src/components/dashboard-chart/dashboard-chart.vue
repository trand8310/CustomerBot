<script setup lang="ts">
import { ref, onBeforeUnmount, watch } from 'vue';
import { useResizeObserver } from '@vueuse/core';
import { useI18n } from 'vue-i18n';
import * as echarts from 'echarts/core';
import { LineChart, PieChart } from 'echarts/charts';
import { GridComponent, TooltipComponent, LegendComponent } from 'echarts/components';
import { CanvasRenderer } from 'echarts/renderers';
echarts.use([LineChart, PieChart, GridComponent, TooltipComponent, LegendComponent, CanvasRenderer]);
const { t, locale } = useI18n();
const props = defineProps<{
    title: string;
    trend?: { date: string; inquiries: number; offers: number }[];
    distribution?: { name: string; value: number }[];
}>();
const container = ref<HTMLElement>();
let chart: echarts.ECharts | undefined;
function render() {
    if (!container.value?.clientWidth) return;
    chart ??= echarts.init(container.value);
    const trend = props.trend;
    const seriesNames = [t('InquiryCount'), t('QuoteSubmissions')];
    const option = trend
        ? {
              color: ['#3268b8', '#168578'],
              legend: { bottom: 0 },
              grid: { left: 44, right: 22, top: 18, bottom: 56 },
              tooltip: { trigger: 'axis' },
              xAxis: { type: 'category', data: trend.map((x) => x.date) },
              yAxis: { type: 'value', minInterval: 1, splitLine: { lineStyle: { color: '#e4eaf1' } } },
              series: seriesNames.map((name, i) => ({
                  name,
                  type: 'line',
                  symbolSize: 6,
                  data: trend.map((x) => (i === 0 ? x.inquiries : x.offers)),
              })),
          }
        : {
              color: ['#bc7a24', '#4377bd', '#288578', '#8896a7'],
              tooltip: {
                  trigger: 'item',
                  formatter: (params: { name: string; value: number; percent: number }) =>
                      `${params.name}: ${params.value} ${t('Items')} (${params.percent}%)`,
              },
              legend: { bottom: 0 },
              series: [
                  {
                      type: 'pie',
                      radius: ['43%', '65%'],
                      center: ['50%', '39%'],
                      label: { show: false },
                      stillShowZeroSum: false,
                      data: props.distribution,
                  },
              ],
          };
    chart.setOption({ ...option, textStyle: { fontFamily: getComputedStyle(container.value).fontFamily } }, true);
}
watch(() => [locale.value, props.trend, props.distribution], render, { flush: 'post' });
useResizeObserver(container, () => {
    if (container.value?.clientWidth) {
        chart?.resize();
        render();
    }
});
onBeforeUnmount(() => chart?.dispose());
</script>
<template>
    <section class="panel chart-panel">
        <h2 class="card-heading">{{ title }}</h2>
        <div v-if="distribution && !distribution.some((item) => item.value)" class="empty">{{ t('NoInquiryDetails') }}</div>
        <div
            v-show="!distribution || distribution.some((item) => item.value)"
            ref="container"
            class="chart"
            role="img"
            :aria-label="title"></div>
    </section>
</template>
<style scoped>
.chart-panel {
    min-width: 0;
}
.chart-panel h2 {
    margin: 0;
    font-size: 16px;
}
.chart,
.empty {
    width: 100%;
    height: 228px;
}
.empty {
    display: grid;
    place-items: center;
    color: var(--app-muted);
}
</style>

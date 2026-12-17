import { computed, ref, watch, type Ref } from 'vue';
import { StorageSerializers, useElementSize, useMediaQuery, useStorage, useWindowSize } from '@vueuse/core';
import { preferenceKey } from '../../store/preferences';

type Point = { x: number; y: number };
const margin = 8;
const gap = 12;

function clamp(value: number, space: number) {
    return Math.max(0, Math.min(space - margin, Math.max(margin, value)));
}

export function useChatLauncher(toggle: () => void) {
    const launcher = ref<HTMLButtonElement>();
    const panel = ref<HTMLElement>();
    const viewport = useWindowSize({ includeScrollbar: false });
    const fullscreen = useMediaQuery('(max-width: 600px)');
    const button = useDragPosition(launcher, 'chatPosition', viewport, toggle);
    const dialog = useDragPosition(panel, 'chatPanelPosition', viewport);
    // The header can disappear before the pointer is released.
    watch([panel, fullscreen], dialog.cancel);
    const widgetStyle = computed(() => {
        const point = button.position.value;
        if (point) return { left: `${point.x}px`, top: `${point.y}px` };
    });
    const panelStyle = computed(() => {
        if (fullscreen.value) return;
        const moved = dialog.position.value;
        if (moved) {
            return {
                position: 'fixed' as const,
                left: `${moved.x}px`,
                top: `${moved.y}px`,
                right: 'auto',
                bottom: 'auto',
            };
        }
        // Keep the initial panel next to the launcher until its header is dragged.
        const point = button.position.value;
        if (!point) return;
        const width = dialog.width.value;
        const height = dialog.height.value;
        const right = point.x + button.width.value;
        const bottom = point.y + button.height.value;
        const above = point.y - gap - height;
        const below = bottom + gap;
        let x = right - width;
        const y = above >= margin ? above : below;
        // Prefer opening alongside the launcher if neither vertical direction fits.
        if (above < margin && below + height > viewport.height.value - margin) {
            if (right + gap + width <= viewport.width.value - margin) x = right + gap;
            else if (point.x - gap - width >= margin) x = point.x - gap - width;
        }
        return {
            left: `${clamp(x, viewport.width.value - width) - point.x}px`,
            top: `${clamp(y, viewport.height.value - height) - point.y}px`,
            right: 'auto',
            bottom: 'auto',
        };
    });

    return {
        launcher,
        panel,
        widgetStyle,
        panelStyle,
        headerEvents: computed(() => (fullscreen.value ? {} : dialog.events)),
        launcherEvents: {
            ...button.events,
            click(event: MouseEvent) {
                // Pointer activation is handled on release. Keep keyboard and assistive clicks.
                if (event.detail === 0) toggle();
            },
        },
    };
}

function useDragPosition(
    target: Ref<HTMLElement | undefined>,
    key: string,
    viewport: ReturnType<typeof useWindowSize>,
    onTap?: () => void
) {
    const { width, height } = useElementSize(target, undefined, { box: 'border-box' });
    const saved = useStorage<Point | null>(() => preferenceKey(key), null, undefined, {
        serializer: StorageSerializers.object,
        writeDefaults: false,
    });
    const preview = ref<Point>();
    const position = computed(() => {
        const point = preview.value ?? saved.value;
        if (!point || !Number.isFinite(point.x) || !Number.isFinite(point.y)) return;
        return {
            x: clamp(point.x, viewport.width.value - width.value),
            y: clamp(point.y, viewport.height.value - height.value),
        };
    });
    let start: { id: number; x: number; y: number; left: number; top: number } | undefined;
    let dragged = false;
    function pointerDown(event: PointerEvent) {
        if (!event.isPrimary || event.button !== 0 || start) return;
        // Don't let the browser start dragging a link uncovered during the drag.
        event.preventDefault();
        const { left, top } = target.value.getBoundingClientRect();
        start = { id: event.pointerId, x: event.clientX, y: event.clientY, left, top };
        dragged = false;
        (event.currentTarget as HTMLElement).setPointerCapture(event.pointerId);
    }
    function pointerMove(event: PointerEvent) {
        if (event.pointerId !== start?.id) return;
        const dx = event.clientX - start.x;
        const dy = event.clientY - start.y;
        if (!dragged && Math.hypot(dx, dy) < 5) return;
        dragged = true;
        preview.value = { x: start.left + dx, y: start.top + dy };
    }
    function finish(event: PointerEvent) {
        if (event.pointerId !== start?.id) return;
        if (event.type === 'pointerup') {
            if (dragged) saved.value = position.value;
            else onTap?.();
        }
        cancel();
    }
    function cancel() {
        start = undefined;
        preview.value = undefined;
    }
    return {
        width,
        height,
        position,
        cancel,
        events: {
            pointerdown: pointerDown,
            pointermove: pointerMove,
            pointerup: finish,
            pointercancel: finish,
            lostpointercapture: finish,
        },
    };
}

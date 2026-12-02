import { defineStore } from 'pinia';
import { z } from 'zod';

const listState = z.object({
    pageNum: z.number().int().positive(),
    pageSize: z.number().int().positive(),
    keyword: z.string(),
    active: z.union([z.boolean(), z.literal('')]),
    sort: z.string(),
});
const tabSchema = z.object({ name: z.string(), fullPath: z.string(), list: listState.optional() });
type WorkspaceTab = z.infer<typeof tabSchema> & { revision?: number };

export const useWorkspaceTabs = defineStore('workspace-tabs', {
    state: () => ({ tabs: [] as WorkspaceTab[] }),
    actions: {
        restore(key: string, allowed: (tab: WorkspaceTab) => boolean) {
            try {
                const saved = z.array(tabSchema).parse(JSON.parse(sessionStorage.getItem(key) ?? '[]'));
                for (const tab of saved) {
                    if (allowed(tab)) Object.assign(this.visit(tab.name, tab.fullPath), tab);
                }
            } catch {
                // Storage may be unavailable or contain an older snapshot.
            }
        },
        visit(name: string, fullPath: string) {
            const existing = this.tabs.find((tab) => tab.name === name);
            if (existing) {
                existing.fullPath = fullPath;
                return existing;
            }
            this.tabs.push({ name, fullPath });
            return this.tabs[this.tabs.length - 1];
        },
        close(name: string) {
            this.closeMany([name]);
        },
        closeMany(names: string[]) {
            this.tabs = this.tabs.filter((tab) => tab.name === 'home' || !names.includes(tab.name));
        },
    },
});

<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref } from 'vue';
import dayjs from 'dayjs';
import { ElMessage } from 'element-plus';
import { t } from '../../api';
import {
    getChatFriends, getChatMessages, markChatMessagesRead, sendChatMessage,
    findNonFriends, createFriendshipRequest,
    startChat, subscribeChat, type ChatEvent, type ChatFriend, type ChatMessage, type FriendCandidate,
} from '../../services/chat';

const visible = ref(false);
const friends = ref<ChatFriend[]>([]);
const activeFriend = ref<ChatFriend | null>(null);
const messages = ref<ChatMessage[]>([]);
const draft = ref('');
const search = ref('');
const loadingFriends = ref(false);
const loadingMessages = ref(false);
const loadingOlder = ref(false);
const sending = ref(false);
const connectionState = ref('connecting');
const messageList = ref<HTMLElement | null>(null);
const showAddFriend = ref(false);
const candidateSearch = ref('');
const candidates = ref<FriendCandidate[]>([]);
const loadingCandidates = ref(false);
const addingUserKey = ref('');
const candidateTotal = ref(0);
const candidatePageSize = 20;
let candidateSkipCount = 0;
let candidateRequestVersion = 0;
let unsubscribe: (() => void) | undefined;
let requestVersion = 0;

const unreadTotal = computed(() => friends.value.reduce((sum, friend) => sum + (friend.unreadMessageCount || 0), 0));
const filteredFriends = computed(() => {
    const keyword = search.value.trim().toLowerCase();
    return [...friends.value]
        .filter(friend => !keyword || `${friend.friendUserName} ${friend.friendTenancyName || ''}`.toLowerCase().includes(keyword))
        .sort((a, b) => Number(b.unreadMessageCount > 0) - Number(a.unreadMessageCount > 0) || Number(b.isOnline) - Number(a.isOnline));
});
const sortedCandidates = computed(() => [...candidates.value].sort(
    (a, b) => Number(b.isOnline) - Number(a.isOnline) ||
        (a.displayName || a.userName).localeCompare(b.displayName || b.userName),
));
const isBlocked = computed(() => activeFriend.value?.state === 2);

function key(friend: ChatFriend) {
    return `${friend.friendTenantId ?? 'host'}:${friend.friendUserId}`;
}
function sameUser(a: any, b: any) {
    return Number(a?.userId) === Number(b?.userId) && (a?.tenantId ?? null) === (b?.tenantId ?? null);
}
function isCurrentConversation(message: ChatMessage) {
    // Both sender and receiver copies store the conversation partner in TargetUserId.
    return !!activeFriend.value && sameUser(
        { userId: message.targetUserId, tenantId: message.targetTenantId },
        { userId: activeFriend.value.friendUserId, tenantId: activeFriend.value.friendTenantId },
    );
}
async function scrollBottom() {
    await nextTick();
    if (messageList.value) messageList.value.scrollTop = messageList.value.scrollHeight;
}
function appendMessage(message: ChatMessage) {
    if (messages.value.some(item => item.id === message.id || (!!message.sharedMessageId && item.sharedMessageId === message.sharedMessageId))) return;
    messages.value.push(message);
    messages.value.sort((a, b) => dayjs(a.creationTime).valueOf() - dayjs(b.creationTime).valueOf() || a.id - b.id);
    void scrollBottom();
}
async function loadFriends() {
    loadingFriends.value = true;
    try {
        const result = await getChatFriends();
        friends.value = result;
        if (activeFriend.value) activeFriend.value = result.find(item => key(item) === key(activeFriend.value!)) || activeFriend.value;
    } catch {
        ElMessage.error(t('ChatLoadFriendsFailed', '无法加载聊天联系人'));
    } finally {
        loadingFriends.value = false;
    }
}
async function openAddFriend() {
    candidateRequestVersion++;
    showAddFriend.value = true;
    candidateSearch.value = '';
    candidates.value = [];
    candidateTotal.value = 0;
    candidateSkipCount = 0;
    await loadCandidates(false);
}

function closeAddFriend() {
    showAddFriend.value = false;
    candidateRequestVersion++;
    loadingCandidates.value = false;
}

function closeChat() {
    visible.value = false;
    closeAddFriend();
}

async function loadCandidates(append = false) {
    const version = ++candidateRequestVersion;
    loadingCandidates.value = true;
    const skipCount = append ? candidateSkipCount : 0;
    try {
        const result = await findNonFriends(candidateSearch.value.trim(), skipCount, candidatePageSize);
        if (version !== candidateRequestVersion) return;
        candidates.value = append ? [...candidates.value, ...result.items] : result.items;
        candidateTotal.value = result.totalCount;
        candidateSkipCount = candidates.value.length;
    } catch (error) {
        // api() already displays the detailed ABP/HTTP error for this foreground request.
        console.error('[Chat] FindNonFriends request failed:', error);
    } finally {
        if (version === candidateRequestVersion) loadingCandidates.value = false;
    }
}

async function addFriend(candidate: FriendCandidate) {
    const candidateKey = `${candidate.tenantId ?? 'host'}:${candidate.userId}`;
    if (addingUserKey.value) return;
    addingUserKey.value = candidateKey;
    try {
        await createFriendshipRequest(candidate.tenantId, candidate.userId);
        // Invalidate any search started before the friendship was created.
        candidateRequestVersion++;
        loadingCandidates.value = false;
        await loadFriends();
        ElMessage.success(t('ChatAddFriendSuccess', '已添加好友'));
    } catch {
        // The API layer displays the server-side error.
    } finally {
        addingUserKey.value = '';
        // Refresh after the SignalR friendship event has had a chance to arrive.
        if (showAddFriend.value) void loadCandidates(false);
    }
}

async function markRead(friend: ChatFriend) {
    try {
        await markChatMessagesRead(friend.friendTenantId, friend.friendUserId);
        const item = friends.value.find(value => key(value) === key(friend));
        if (item) item.unreadMessageCount = 0;
        for (const message of messages.value) if (message.side === 2) message.readState = 2;
    } catch (error) {
        console.warn('Mark chat messages as read failed:', error);
    }
}
async function selectFriend(friend: ChatFriend) {
    activeFriend.value = friend;
    messages.value = [];
    draft.value = '';
    const version = ++requestVersion;
    loadingMessages.value = true;
    try {
        const result = await getChatMessages(friend.friendTenantId, friend.friendUserId, 50);
        if (version !== requestVersion) return;
        messages.value = result;
        await scrollBottom();
        if (visible.value) await markRead(friend);
    } catch {
        if (version === requestVersion) ElMessage.error(t('ChatLoadMessagesFailed', '无法加载聊天记录'));
    } finally {
        if (version === requestVersion) loadingMessages.value = false;
    }
}
async function loadOlder() {
    if (!activeFriend.value || !messages.value.length || loadingOlder.value) return;
    const firstId = Math.min(...messages.value.map(message => message.id));
    if (!firstId) return;
    const friend = activeFriend.value;
    const version = requestVersion;
    loadingOlder.value = true;
    try {
        const older = await getChatMessages(friend.friendTenantId, friend.friendUserId, 50, firstId);
        if (version !== requestVersion || !older.length) return;
        const oldHeight = messageList.value?.scrollHeight || 0;
        const oldTop = messageList.value?.scrollTop || 0;
        const ids = new Set(messages.value.map(message => message.id));
        messages.value = [...older.filter(message => !ids.has(message.id)), ...messages.value];
        await nextTick();
        if (messageList.value) messageList.value.scrollTop = oldTop + messageList.value.scrollHeight - oldHeight;
    } catch {
        ElMessage.error(t('ChatLoadOlderFailed', '无法加载更早的消息'));
    } finally {
        loadingOlder.value = false;
    }
}
async function send() {
    const content = draft.value.trim();
    const friend = activeFriend.value;
    if (!content || !friend || sending.value || isBlocked.value) return;
    sending.value = true;
    try {
        await startChat();
        await sendChatMessage(friend.friendTenantId, friend.friendUserId, content);
        draft.value = '';
    } catch (error: any) {
        ElMessage.error(error?.message || t('ChatSendFailed', '消息发送失败'));
    } finally {
        sending.value = false;
    }
}
function handleEvent(event: ChatEvent) {
    const user = event.payload;
    switch (event.name) {
        case 'message': {
            const message = user as ChatMessage;
            if (isCurrentConversation(message)) {
                appendMessage(message);
                if (message.side === 2 && activeFriend.value) {
                    if (visible.value) void markRead(activeFriend.value);
                    else {
                        const friend = friends.value.find(item => key(item) === key(activeFriend.value!));
                        if (friend) friend.unreadMessageCount++;
                    }
                }
            } else if (message.side === 2) {
                const friend = friends.value.find(item => sameUser(
                    { userId: message.targetUserId, tenantId: message.targetTenantId },
                    { userId: item.friendUserId, tenantId: item.friendTenantId },
                ));
                if (friend) friend.unreadMessageCount++;
                else void loadFriends();
            }
            break;
        }
        case 'friendship': {
            const friend = user as ChatFriend;
            const existing = friends.value.find(item => key(item) === key(friend));
            if (existing) Object.assign(existing, friend);
            else friends.value.unshift(friend);
            // A user added us from another session: remove them from the candidates immediately.
            const candidateIndex = candidates.value.findIndex(item => sameUser(
                { userId: item.userId, tenantId: item.tenantId },
                { userId: friend.friendUserId, tenantId: friend.friendTenantId },
            ));
            if (candidateIndex >= 0) {
                candidates.value.splice(candidateIndex, 1);
                candidateTotal.value = Math.max(0, candidateTotal.value - 1);
                candidateSkipCount = candidates.value.length;
                // Refresh the current page unless our own add operation will do it.
                if (showAddFriend.value && !addingUserKey.value) void loadCandidates(false);
            }
            break;
        }
        case 'connection': {
            const friend = friends.value.find(item => sameUser(user, { userId: item.friendUserId, tenantId: item.friendTenantId }));
            if (friend) friend.isOnline = !!event.extra;
            const candidate = candidates.value.find(item => sameUser(user, { userId: item.userId, tenantId: item.tenantId }));
            if (candidate) candidate.isOnline = !!event.extra;
            break;
        }
        case 'state': {
            const friend = friends.value.find(item => sameUser(user, { userId: item.friendUserId, tenantId: item.friendTenantId }));
            if (friend) friend.state = Number(event.extra);
            break;
        }
        case 'allRead':
            if (activeFriend.value && sameUser(user, { userId: activeFriend.value.friendUserId, tenantId: activeFriend.value.friendTenantId })) {
                for (const message of messages.value) if (message.side === 2) message.readState = 2;
                const friend = friends.value.find(item => key(item) === key(activeFriend.value!));
                if (friend) friend.unreadMessageCount = 0;
            }
            break;
        case 'read':
            if (activeFriend.value && sameUser(user, { userId: activeFriend.value.friendUserId, tenantId: activeFriend.value.friendTenantId })) {
                for (const message of messages.value) if (message.side === 1) message.receiverReadState = 2;
            }
            break;
        case 'deleted':
            friends.value = friends.value.filter(item => !sameUser(user, { userId: item.friendUserId, tenantId: item.friendTenantId }));
            if (activeFriend.value && sameUser(user, { userId: activeFriend.value.friendUserId, tenantId: activeFriend.value.friendTenantId })) {
                activeFriend.value = null;
                messages.value = [];
            }
            break;
        case 'connectionState':
            connectionState.value = String(user);
            if (user === 'connected') {
                void loadFriends();
                if (visible.value && activeFriend.value) void selectFriend(activeFriend.value);
            }
            break;
    }
}
async function openChat() {
    visible.value = true;
    await Promise.all([
        loadFriends(),
        startChat().catch(error => {
            connectionState.value = 'disconnected';
            console.warn('Chat connection unavailable:', error);
        }),
    ]);
    if (activeFriend.value) await markRead(activeFriend.value);
}
function formatTime(value: string) {
    const date = dayjs(value);
    return date.isValid() ? date.format('MM-DD HH:mm') : '';
}
onMounted(() => {
    unsubscribe = subscribeChat(handleEvent);
    void loadFriends();
    void startChat().catch(error => {
        connectionState.value = 'disconnected';
        console.warn('Chat connection unavailable:', error);
    });
});
onBeforeUnmount(() => unsubscribe?.());
</script>

<template>
    <div class="chat-widget">
        <button class="chat-launcher" type="button" @click="visible ? closeChat() : openChat()">
            <i class="fa-solid fa-comments" aria-hidden="true"></i>
            <span>{{ t('Chat', '聊天') }}</span>
            <span v-if="unreadTotal" class="launcher-badge">{{ unreadTotal > 99 ? '99+' : unreadTotal }}</span>
        </button>
        <section v-if="visible" class="chat-panel" role="dialog" aria-label="CustomerBot chat">
            <header class="chat-header">
                <div class="chat-heading">
                    <strong>{{ t('Chat', '消息中心') }}</strong>
                    <small :class="connectionState">{{ connectionState === 'connected' ? t('Connected', '已连接') : connectionState === 'reconnecting' ? t('Reconnecting', '正在重连') : t('Disconnected', '未连接') }}</small>
                </div>
                <div class="chat-header-actions">
                    <button type="button" :title="t('Refresh', '刷新')" @click="loadFriends(); startChat().catch(() => { connectionState = 'disconnected'; })"><i class="fa-solid fa-rotate"></i></button>
                    <button type="button" :title="t('Close', '关闭')" @click="closeChat"><i class="fa-solid fa-xmark"></i></button>
                </div>
            </header>
            <div class="chat-body">
                <aside class="chat-friends">
                    <button class="add-friend-button" type="button" @click="openAddFriend"><i class="fa-solid fa-user-plus"></i>{{ t('AddFriend', '添加好友') }}</button>
                    <div class="friend-search"><i class="fa-solid fa-magnifying-glass"></i><input v-model="search" :placeholder="t('SearchContacts', '搜索联系人')" /></div>
                    <div v-loading="loadingFriends" class="friend-list">
                        <button v-for="friend in filteredFriends" :key="key(friend)" type="button" class="friend-item" :class="{ active: activeFriend && key(activeFriend) === key(friend) }" @click="selectFriend(friend)">
                            <span class="friend-avatar">{{ (friend.friendUserName || '?').slice(0, 1).toUpperCase() }}<i :class="{ online: friend.isOnline }"></i></span>
                            <span class="friend-info"><strong>{{ friend.friendUserName }}</strong><small>{{ friend.friendTenancyName || t('PersonalAccount', '个人账户') }}</small></span>
                            <span v-if="friend.unreadMessageCount" class="friend-unread">{{ friend.unreadMessageCount > 99 ? '99+' : friend.unreadMessageCount }}</span>
                        </button>
                        <div v-if="!loadingFriends && !filteredFriends.length" class="chat-empty-friends"><i class="fa-regular fa-comments"></i><span>{{ search ? t('NoMatchingContacts', '没有匹配的联系人') : t('NoChatFriends', '暂无聊天联系人') }}</span></div>
                    </div>
                </aside>
                <main class="chat-conversation">
                    <template v-if="activeFriend">
                        <div class="conversation-header">
                            <span class="friend-avatar large">{{ (activeFriend.friendUserName || '?').slice(0, 1).toUpperCase() }}<i :class="{ online: activeFriend.isOnline }"></i></span>
                            <div><strong>{{ activeFriend.friendUserName }}</strong><small>{{ activeFriend.isOnline ? t('Online', '在线') : t('Offline', '离线') }}</small></div>
                        </div>
                        <div ref="messageList" class="message-list">
                            <button v-if="messages.length >= 50" class="load-older" type="button" :disabled="loadingOlder" @click="loadOlder">{{ loadingOlder ? t('Loading', '加载中…') : t('LoadEarlierMessages', '加载更早消息') }}</button>
                            <div v-if="loadingMessages" class="chat-loading">{{ t('LoadingMessages', '正在加载消息…') }}</div>
                            <div v-else-if="!messages.length" class="chat-empty-messages"><i class="fa-regular fa-message"></i><span>{{ t('NoMessagesYet', '还没有消息，发送第一条消息吧') }}</span></div>
                            <div v-for="message in messages" :key="message.id" class="message-row" :class="message.side === 1 ? 'outgoing' : 'incoming'">
                                <div class="message-bubble"><p>{{ message.message }}</p><footer><time>{{ formatTime(message.creationTime) }}</time><span v-if="message.side === 1" class="read-status">{{ message.receiverReadState === 2 ? t('Read', '已读') : t('Sent', '已发送') }}</span></footer></div>
                            </div>
                        </div>
                        <div v-if="isBlocked" class="blocked-notice">{{ t('UserIsBlocked', '该联系人已被屏蔽，无法发送消息') }}</div>
                        <form v-else class="message-composer" @submit.prevent="send">
                            <textarea v-model="draft" maxlength="4096" rows="2" :placeholder="t('TypeMessage', '输入消息…（Enter 发送，Shift+Enter 换行）')" @keydown.enter.exact.prevent="send"></textarea>
                            <div class="composer-footer"><small>{{ draft.length }}/4096</small><button type="submit" :disabled="!draft.trim() || sending || connectionState !== 'connected'">{{ sending ? t('Sending', '发送中…') : t('Send', '发送') }} <i class="fa-solid fa-paper-plane"></i></button></div>
                        </form>
                    </template>
                    <div v-else class="select-conversation"><i class="fa-regular fa-comments"></i><strong>{{ t('SelectChatFriend', '选择联系人开始聊天') }}</strong><span>{{ t('ChatRealtimeHint', '消息和在线状态会实时同步') }}</span></div>
                </main>
            </div>
            <div v-if="showAddFriend" class="add-friend-overlay" @click.self="closeAddFriend">
                <section class="add-friend-dialog" role="dialog" aria-modal="true" :aria-label="t('AddFriend', '添加好友')">
                    <header class="add-friend-header">
                        <div><strong>{{ t('AddFriend', '添加好友') }}</strong><small>{{ t('FindUsersToChat', '搜索用户并添加为聊天好友') }}</small></div>
                        <button type="button" :title="t('Close', '关闭')" @click="closeAddFriend"><i class="fa-solid fa-xmark"></i></button>
                    </header>
                    <form class="candidate-search" @submit.prevent="loadCandidates(false)">
                        <i class="fa-solid fa-magnifying-glass"></i>
                        <input v-model="candidateSearch" :disabled="!!addingUserKey" :placeholder="t('SearchUsersHint', '输入姓名、用户名或邮箱搜索')" />
                        <button type="submit" :disabled="loadingCandidates || !!addingUserKey">{{ t('Search', '搜索') }}</button>
                    </form>
                    <div v-loading="loadingCandidates" class="candidate-list">
                        <div v-for="candidate in sortedCandidates" :key="`${candidate.tenantId ?? 'host'}:${candidate.userId}`" class="candidate-item">
                            <span class="friend-avatar">{{ (candidate.displayName || candidate.userName || '?').slice(0, 1).toUpperCase() }}<i :class="{ online: candidate.isOnline }"></i></span>
                            <span class="candidate-info"><strong>{{ candidate.displayName || candidate.userName }}</strong><small>{{ candidate.userName }} · {{ candidate.tenantName || t('PersonalAccount', '个人账户') }} · {{ candidate.isOnline ? t('Online', '在线') : t('Offline', '离线') }}</small></span>
                            <button type="button" class="candidate-add" :disabled="!!addingUserKey" @click="addFriend(candidate)">{{ addingUserKey === `${candidate.tenantId ?? 'host'}:${candidate.userId}` ? t('Adding', '添加中…') : t('Add', '添加') }}</button>
                        </div>
                        <div v-if="!loadingCandidates && !candidates.length" class="candidate-empty">{{ candidateSearch ? t('NoMatchingUsers', '没有找到匹配的用户') : t('NoAvailableUsers', '暂无可添加的用户') }}</div>
                    </div>
                    <footer class="candidate-footer">
                        <span>{{ t('TotalUsers', '共 {0} 位用户', candidateTotal) }}</span>
                        <button v-if="candidates.length < candidateTotal" type="button" :disabled="loadingCandidates" @click="loadCandidates(true)">{{ loadingCandidates ? t('Loading', '加载中…') : t('LoadMore', '加载更多') }}</button>
                    </footer>
                </section>
            </div>
        </section>
    </div>
</template>

<style scoped>
.chat-widget{position:fixed;right:24px;bottom:22px;z-index:80;font-family:inherit}.chat-launcher{position:relative;display:flex;align-items:center;gap:9px;padding:12px 18px;border:0;border-radius:24px;background:var(--app-accent,#2867bd);color:#fff;box-shadow:0 5px 22px #102b4b35;cursor:pointer;font:inherit;font-weight:600}.chat-launcher:hover{filter:brightness(1.06)}.launcher-badge,.friend-unread{display:inline-flex;min-width:19px;height:19px;align-items:center;justify-content:center;padding:0 5px;border-radius:12px;background:#d83b4b;color:white;font-size:11px;font-weight:700}.chat-panel{position:absolute;right:0;bottom:58px;display:flex;flex-direction:column;width:min(780px,calc(100vw - 32px));height:min(590px,calc(100dvh - 115px));overflow:hidden;border:1px solid var(--app-border,#e5eaf0);border-radius:13px;background:var(--app-surface,#fff);color:var(--app-text,#253348);box-shadow:0 12px 42px #142d4930}.chat-header{display:flex;flex:0 0 54px;align-items:center;justify-content:space-between;padding:0 17px;border-bottom:1px solid var(--app-border,#e5eaf0)}.chat-heading{display:flex;align-items:center;gap:12px}.chat-heading strong{font-size:15px}.chat-heading small,.conversation-header small{color:var(--app-muted,#8491a3);font-size:11px}.chat-heading small.connected{color:#249764}.chat-heading small.reconnecting{color:#c58b29}.chat-header-actions{display:flex;gap:5px}.chat-header-actions button{width:30px;height:30px;border:0;border-radius:6px;background:transparent;color:var(--app-muted,#8491a3);cursor:pointer}.chat-header-actions button:hover{background:var(--app-canvas,#f4f6f9);color:var(--app-text,#253348)}.chat-body{display:flex;flex:1;min-height:0}.chat-friends{display:flex;flex:0 0 245px;flex-direction:column;min-width:0;border-right:1px solid var(--app-border,#e5eaf0);background:var(--app-canvas,#f8fafc)}.friend-search{display:flex;align-items:center;gap:8px;margin:12px;padding:8px 10px;border:1px solid var(--app-border,#e5eaf0);border-radius:7px;background:var(--app-surface,#fff);color:var(--app-muted,#8491a3)}.friend-search input{width:100%;min-width:0;border:0;outline:0;background:transparent;color:var(--app-text,#253348);font:inherit;font-size:12px}.friend-list{flex:1;min-height:0;overflow-y:auto}.friend-item{display:flex;width:100%;align-items:center;gap:10px;padding:11px 12px;border:0;background:transparent;color:inherit;text-align:left;cursor:pointer}.friend-item:hover,.friend-item.active{background:var(--app-surface,#fff)}.friend-item.active{box-shadow:inset 3px 0 var(--app-accent,#2867bd)}.friend-avatar{position:relative;display:inline-flex;flex:0 0 36px;width:36px;height:36px;align-items:center;justify-content:center;border-radius:50%;background:#e8eff9;color:#315d92;font-size:14px;font-weight:700}.friend-avatar i{position:absolute;right:0;bottom:0;width:9px;height:9px;border:2px solid var(--app-surface,#fff);border-radius:50%;background:#aab3bf}.friend-avatar i.online{background:#24a36a}.friend-info{display:flex;flex:1;min-width:0;flex-direction:column;gap:4px}.friend-info strong{overflow:hidden;font-size:12px;font-weight:600;text-overflow:ellipsis;white-space:nowrap}.friend-info small{overflow:hidden;color:var(--app-muted,#8491a3);font-size:10px;text-overflow:ellipsis;white-space:nowrap}.chat-empty-friends{display:flex;flex-direction:column;align-items:center;gap:10px;padding:45px 12px;color:var(--app-muted,#8491a3);font-size:12px;text-align:center}.chat-empty-friends i{font-size:25px}.chat-conversation{display:flex;flex:1;min-width:0;flex-direction:column}.conversation-header{display:flex;flex:0 0 59px;align-items:center;gap:11px;padding:0 17px;border-bottom:1px solid var(--app-border,#e5eaf0)}.friend-avatar.large{flex-basis:34px;width:34px;height:34px}.conversation-header>div{display:flex;flex-direction:column;gap:4px}.conversation-header strong{font-size:13px}.message-list{display:flex;flex:1;min-height:0;flex-direction:column;gap:12px;overflow-y:auto;padding:15px 17px;background:var(--app-canvas,#f8fafc)}.load-older{align-self:center;padding:5px 10px;border:0;background:transparent;color:var(--app-accent,#2867bd);cursor:pointer;font:inherit;font-size:11px}.message-row{display:flex;width:100%}.message-row.outgoing{justify-content:flex-end}.message-row.incoming{justify-content:flex-start}.message-bubble{max-width:min(78%,470px);padding:9px 12px 6px;border-radius:10px;background:var(--app-surface,#fff);box-shadow:0 1px 3px #18355312;overflow-wrap:anywhere}.outgoing .message-bubble{border-bottom-right-radius:3px;background:#e4efff;color:#203d60}.incoming .message-bubble{border-bottom-left-radius:3px}.message-bubble p{margin:0;white-space:pre-wrap;font-size:12px;line-height:1.6}.message-bubble footer{display:flex;justify-content:flex-end;gap:7px;margin-top:4px;color:#8a98a9;font-size:9px}.read-status{color:#537eaf}.chat-loading,.chat-empty-messages{margin:auto;color:var(--app-muted,#8491a3);font-size:12px}.chat-empty-messages{display:flex;flex-direction:column;align-items:center;gap:10px}.chat-empty-messages i,.select-conversation>i{font-size:32px;opacity:.55}.message-composer{flex:0 0 auto;padding:10px 13px;border-top:1px solid var(--app-border,#e5eaf0)}.message-composer textarea{display:block;width:100%;resize:vertical;min-height:43px;max-height:110px;box-sizing:border-box;padding:7px 9px;border:1px solid var(--app-border,#e5eaf0);border-radius:7px;outline:0;background:var(--app-surface,#fff);color:var(--app-text,#253348);font:inherit;font-size:12px}.message-composer textarea:focus{border-color:var(--app-accent,#2867bd)}.composer-footer{display:flex;align-items:center;justify-content:space-between;margin-top:7px}.composer-footer small{color:var(--app-muted,#8491a3);font-size:10px}.composer-footer button{display:inline-flex;align-items:center;gap:8px;padding:7px 13px;border:0;border-radius:6px;background:var(--app-accent,#2867bd);color:white;cursor:pointer;font:inherit;font-size:11px}.composer-footer button:disabled{opacity:.45;cursor:not-allowed}.blocked-notice{padding:14px;background:var(--app-canvas,#f8fafc);color:#b45c5c;text-align:center;font-size:12px}.select-conversation{display:flex;flex:1;flex-direction:column;align-items:center;justify-content:center;gap:12px;color:var(--app-muted,#8491a3)}.select-conversation strong{color:var(--app-text,#253348);font-size:14px}.select-conversation span{font-size:11px}@media(max-width:600px){.chat-widget{right:12px;bottom:12px}.chat-panel{position:fixed;inset:8px;width:auto;height:auto;max-height:none}.chat-friends{flex-basis:112px}.friend-item{position:relative;flex-wrap:wrap;justify-content:center;gap:4px;padding:9px 4px}.friend-info{flex:0 0 100%;align-items:center}.friend-info small{display:none}.friend-unread{position:absolute;top:5px;right:9px}.message-bubble{max-width:88%}}
.add-friend-button{display:flex;width:calc(100% - 24px);align-items:center;justify-content:center;gap:8px;margin:12px 12px 0;padding:9px;border:1px solid var(--app-accent,#2867bd);border-radius:7px;background:var(--app-surface,#fff);color:var(--app-accent,#2867bd);cursor:pointer;font:inherit;font-size:12px;font-weight:600}.add-friend-button:hover{background:#edf4ff}.add-friend-overlay{position:absolute;inset:0;z-index:100;display:flex;align-items:center;justify-content:center;padding:16px;background:#10203380;backdrop-filter:blur(2px)}.add-friend-dialog{display:flex;width:min(480px,100%);max-height:min(590px,85dvh);flex-direction:column;overflow:hidden;border:1px solid var(--app-border,#e5eaf0);border-radius:12px;background:var(--app-surface,#fff);color:var(--app-text,#253348);box-shadow:0 16px 50px #10203340}.add-friend-header{display:flex;flex:0 0 62px;align-items:center;justify-content:space-between;padding:0 17px;border-bottom:1px solid var(--app-border,#e5eaf0)}.add-friend-header>div{display:flex;flex-direction:column;gap:5px}.add-friend-header strong{font-size:15px}.add-friend-header small{color:var(--app-muted,#8491a3);font-size:11px}.add-friend-header>button{width:30px;height:30px;border:0;border-radius:6px;background:transparent;color:var(--app-muted,#8491a3);cursor:pointer}.add-friend-header>button:hover{background:var(--app-canvas,#f4f6f9)}.candidate-search{display:flex;align-items:center;gap:9px;margin:13px;padding:8px 10px;border:1px solid var(--app-border,#e5eaf0);border-radius:7px;color:var(--app-muted,#8491a3)}.candidate-search input{flex:1;min-width:0;border:0;outline:0;background:transparent;color:var(--app-text,#253348);font:inherit;font-size:12px}.candidate-search>button,.candidate-add{padding:7px 12px;border:0;border-radius:6px;background:var(--app-accent,#2867bd);color:#fff;cursor:pointer;font:inherit;font-size:11px}.candidate-search>button:disabled,.candidate-add:disabled{opacity:.5;cursor:not-allowed}.candidate-list{flex:1;min-height:120px;overflow-y:auto;padding:0 13px}.candidate-item{display:flex;align-items:center;gap:11px;padding:11px 4px;border-bottom:1px solid var(--app-border,#edf0f4)}.candidate-info{display:flex;flex:1;min-width:0;flex-direction:column;gap:5px}.candidate-info strong{overflow:hidden;font-size:12px;text-overflow:ellipsis;white-space:nowrap}.candidate-info small{overflow:hidden;color:var(--app-muted,#8491a3);font-size:10px;text-overflow:ellipsis;white-space:nowrap}.candidate-add{min-width:58px}.candidate-empty{padding:45px 10px;color:var(--app-muted,#8491a3);font-size:12px;text-align:center}.candidate-footer{display:flex;flex:0 0 45px;align-items:center;justify-content:space-between;padding:0 16px;border-top:1px solid var(--app-border,#e5eaf0);color:var(--app-muted,#8491a3);font-size:11px}.candidate-footer button{border:0;background:transparent;color:var(--app-accent,#2867bd);cursor:pointer;font:inherit}.candidate-footer button:disabled{opacity:.5;cursor:not-allowed}@media(max-width:600px){.add-friend-overlay{padding:10px}.add-friend-dialog{max-height:85dvh}.candidate-info small{max-width:190px}}
</style>

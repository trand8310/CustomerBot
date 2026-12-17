<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue';
import dayjs from 'dayjs';
import { ElMessage, ElMessageBox, type DropdownInstance } from 'element-plus';
import { state, t } from '../../api';
import { usePreferencesStore } from '../../store/preferences';
import { useChatLauncher } from './use-chat-launcher';
import {
    getChatFriends, getChatMessages, markChatMessagesRead, sendChatMessage,
    findNonFriends, createFriendshipRequest, acceptFriendshipRequest, rejectFriendshipRequest, cancelFriendshipRequest, removeFriend,
    createChatImage, createChatFileInvitation, getChatAttachment,
    acceptChatAttachment, rejectChatAttachment, cancelChatAttachment,
    uploadChatAttachment, downloadChatAttachment, downloadChatAttachmentBlob,
    startChat, subscribeChat,
    type ChatEvent, type ChatFriend, type ChatMessage, type FriendCandidate,
    type ChatAttachment, type ChatAttachmentNotification,
} from '../../services/chat';

const preferences = usePreferencesStore();
const visible = ref(false);
const { launcher, panel, widgetStyle, panelStyle, launcherEvents, headerEvents } = useChatLauncher(() =>
    visible.value ? closeChat() : openChat()
);
const friends = ref<ChatFriend[]>([]);
const currentUserProfilePictureContent = ref<string | null>(null);
const activeFriend = ref<ChatFriend | null>(null);
const messages = ref<ChatMessage[]>([]);
const draft = ref('');
const messageInput = ref<HTMLTextAreaElement | null>(null);
const attachmentInput = ref<HTMLInputElement | null>(null);
const attachmentInputMode = ref<'image' | 'file' | 'upload' | null>(null);
const uploadTargetAttachmentId = ref<string | null>(null);
const attachments = ref<Record<string, ChatAttachment>>({});
const attachmentImageUrls = ref<Record<string, string>>({});
const attachmentProgress = ref<Record<string, number>>({});
const uploadingAttachments = ref<Record<string, boolean>>({});
const pendingAttachmentFiles = new Map<string, File>();
const attachmentPreview = ref<{ url: string; name: string } | null>(null);
const attachmentBusy = ref<Record<string, boolean>>({});
const screenshotDraft = ref<{ url: string; file: File } | null>(null);
const screenshotCropStyle = computed(() => {
    const crop = screenshotCrop.value;
    const image = screenshotImage.value;
    if (!crop || !image?.naturalWidth || !image?.naturalHeight) return {};
    return {
        left: `${crop.x / image.naturalWidth * 100}%`,
        top: `${crop.y / image.naturalHeight * 100}%`,
        width: `${crop.width / image.naturalWidth * 100}%`,
        height: `${crop.height / image.naturalHeight * 100}%`,
    };
});
const screenshotImage = ref<HTMLImageElement | null>(null);
const screenshotCrop = ref<{ x: number; y: number; width: number; height: number } | null>(null);
const screenshotDragStart = ref<{ x: number; y: number } | null>(null);
const screenshotDragging = ref(false);
const loadingAttachmentImages = new Set<string>();
const attachmentInputAccept = computed(() => attachmentInputMode.value === 'image'
    ? 'image/png,image/jpeg,image/gif,image/webp' : undefined);
const showEmojiPicker = ref(false);
const showStickerPicker = ref(false);
const emojis = ['😀','😃','😄','😁','😆','😅','😂','🤣','😊','😍','🥰','😘','😎','🤔','😭','😡','👍','👎','👏','🙏','❤️','💕','💖','💗','🎉','🎊','🔥','✨','🌹','🌷','☀️','🌈','💯','👌','🤝','💪','🥳','🤗','😴','🙄','😋','🤩','💐','🎁','☕','🍻','🐱','🐶','❤️🔥','💔'];
const stickers = [
    { id: 'happy', emoji: '😄', label: '开心' },
    { id: 'laugh', emoji: '😂', label: '笑死了' },
    { id: 'love', emoji: '🥰', label: '喜欢你' },
    { id: 'kiss', emoji: '😘', label: '么么哒' },
    { id: 'cry', emoji: '😭', label: '大哭' },
    { id: 'angry', emoji: '😤', label: '生气' },
    { id: 'think', emoji: '🤔', label: '思考' },
    { id: 'shock', emoji: '😱', label: '震惊' },
    { id: 'cool', emoji: '😎', label: '酷' },
    { id: 'like', emoji: '👍', label: '赞' },
    { id: 'thanks', emoji: '🙏', label: '感谢' },
    { id: 'party', emoji: '🥳', label: '庆祝' },
];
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
let friendsRequestVersion = 0;
let unsubscribe: (() => void) | undefined;
let requestVersion = 0;

const incomingRequests = computed(() => friends.value.filter(friend => friend.state === 4));
const friendshipBusy = ref('');
const friendMenu = ref<DropdownInstance>();
const menuTarget = shallowRef<{ key: string; getBoundingClientRect: () => DOMRect }>();
const menuVersion = ref(0);

function canRemove(friend: ChatFriend) {
    // Pending requests have their own cancel / decline flow.
    return friend.state === 1 || friend.state === 2 || friend.state === 5;
}

async function openFriendMenu(event: MouseEvent | KeyboardEvent, friend: ChatFriend) {
    if (friendshipBusy.value || !canRemove(friend)) {
        friendMenu.value?.handleClose();
        return;
    }
    const rect = event instanceof MouseEvent && event.type === 'contextmenu' && (event.clientX || event.clientY)
        ? new DOMRect(event.clientX, event.clientY, 0, 0)
        : (event.currentTarget as HTMLElement).getBoundingClientRect();
    menuTarget.value = { key: key(friend), getBoundingClientRect: () => rect };
    menuVersion.value++;
    await nextTick();
    friendMenu.value?.handleOpen();
}

function removeContact(friend: ChatFriend) {
    const id = key(friend);
    friends.value = friends.value.filter(item => key(item) !== id);
    if (menuTarget.value?.key === id) menuTarget.value = undefined;
    if (!activeFriend.value || key(activeFriend.value) !== id) return;
    requestVersion++;
    activeFriend.value = null;
    messages.value = [];
    loadingMessages.value = false;
    draft.value = '';
    showEmojiPicker.value = false;
    showStickerPicker.value = false;
    discardScreenshot();
    closeAttachmentPreview();
}

async function confirmRemoveFriend() {
    const id = menuTarget.value?.key;
    const friend = friends.value.find(item => key(item) === id);
    if (!friend || friendshipBusy.value || !canRemove(friend)) return;
    const name = friend.friendTenancyName ? `${friend.friendUserName} (${friend.friendTenancyName})` : friend.friendUserName;
    friendshipBusy.value = key(friend);
    try {
        await ElMessageBox.confirm(t('ChatRemoveFriendConfirm', undefined, name), t('ChatRemoveFriend'), {
            type: 'warning',
            confirmButtonText: t('Delete'),
            confirmButtonType: 'danger',
            cancelButtonText: t('Cancel'),
        });
        if (!friends.value.some(item => key(item) === id && canRemove(item))) return;
        await removeFriend(friend.friendTenantId, friend.friendUserId);
        removeContact(friend);
        ElMessage.success(t('ChatFriendRemoved'));
        if (showAddFriend.value) void loadCandidates(false);
        await loadFriends();
    } catch {
        // Cancellation and rejected requests leave the contact intact. The API displays failures.
    } finally {
        friendshipBusy.value = '';
    }
}
const unreadTotal = computed(() => friends.value.reduce((sum, friend) => sum + (friend.state === 1 ? (friend.unreadMessageCount || 0) : 0), incomingRequests.value.length));
function friendshipStatus(friend: ChatFriend) {
    switch (friend.state) {
        case 2: return t('ChatFriendBlocked', '已屏蔽');
        case 3: return t('ChatFriendPendingOutgoing', '等待对方同意');
        case 4: return t('ChatFriendPendingIncoming', '请求添加你为好友');
        case 5: return t('ChatFriendRejected', '好友申请已拒绝');
        default: return friend.friendTenancyName || t('PersonalAccount', '个人账户');
    }
}
async function respondToFriendship(friend: ChatFriend, action: 'accept' | 'reject' | 'cancel') {
    if (friendshipBusy.value) return;
    if (action === 'cancel' ? friend.state !== 3 : friend.state !== 4) return;
    friendshipBusy.value = key(friend);
    try {
        const operation = action === 'accept' ? acceptFriendshipRequest : action === 'reject' ? rejectFriendshipRequest : cancelFriendshipRequest;
        await operation(friend.friendTenantId, friend.friendUserId);
        if (action === 'cancel') {
            removeContact(friend);
        } else {
            const state = action === 'accept' ? 1 : 5;
            const current = friends.value.find(item => key(item) === key(friend));
            if (current) current.state = state;
            if (activeFriend.value && key(activeFriend.value) === key(friend)) activeFriend.value.state = state;
        }
        await loadFriends();
        if (showAddFriend.value) void loadCandidates(false);
        ElMessage.success(action === 'accept' ? t('ChatFriendRequestAccepted', '已同意好友申请') : action === 'reject' ? t('ChatFriendRequestRejected', '已拒绝好友申请') : t('ChatFriendRequestCancelled', '已取消好友申请'));
        if (action === 'accept' && activeFriend.value && key(activeFriend.value) === key(friend) && activeFriend.value.state === 1) await selectFriend(activeFriend.value);
    } catch (error) {
        console.warn('[Chat] Friendship request operation failed:', error);
    } finally {
        friendshipBusy.value = '';
    }
}
const filteredFriends = computed(() => {
    const keyword = search.value.trim().toLowerCase();
    return [...friends.value]
        .filter(friend => !keyword || `${friend.friendUserName} ${friend.friendTenancyName || ''}`.toLowerCase().includes(keyword))
        .sort((a, b) => {
            const requests = Number(b.state === 4) - Number(a.state === 4);
            if (requests) return requests;
            if (preferences.chatSort === 'name') return a.friendUserName.localeCompare(b.friendUserName);
            const unread = Number(b.unreadMessageCount > 0) - Number(a.unreadMessageCount > 0);
            const online = Number(b.isOnline) - Number(a.isOnline);
            return preferences.chatSort === 'online' ? online || unread : unread || online;
        });
});
const sortedCandidates = computed(() => [...candidates.value].sort(
    (a, b) => Number(b.isOnline) - Number(a.isOnline) ||
        (a.displayName || a.userName).localeCompare(b.displayName || b.userName),
));
const isBlocked = computed(() => activeFriend.value?.state !== 1);

function key(friend: ChatFriend) {
    return `${friend.friendTenantId ?? 'host'}:${friend.friendUserId}`;
}
function avatarSrc(content?: string | null): string {
    if (!content) return '';
    const value = content.trim();
    if (/^(https?:\/\/|data:|blob:)/i.test(value)) return value;
    if (value.startsWith('iVBOR')) return `data:image/png;base64,${value}`;
    if (value.startsWith('/9j/')) return `data:image/jpeg;base64,${value}`;
    if (value.startsWith('R0lGOD')) return `data:image/gif;base64,${value}`;
    if (value.startsWith('UklGR')) return `data:image/webp;base64,${value}`;
    return `data:image/jpeg;base64,${value}`;
}
function getSticker(message: string) {
    const match = /^\[\[CB_STICKER:([a-z0-9_-]+)\]\]$/.exec(message || '');
    return match ? stickers.find(sticker => sticker.id === match[1]) ?? null : null;
}
async function sendSticker(sticker: typeof stickers[number]) {
    const friend = activeFriend.value;
    if (!friend || sending.value || isBlocked.value || connectionState.value !== 'connected') return;
    sending.value = true;
    try {
        await startChat();
        await sendChatMessage(friend.friendTenantId, friend.friendUserId, `[[CB_STICKER:${sticker.id}]]`);
        showStickerPicker.value = false;
        showEmojiPicker.value = false;
    } catch (error: any) {
        ElMessage.error(error?.message || t('ChatSendFailed', '消息发送失败'));
    } finally {
        sending.value = false;
    }
}
function insertEmoji(emoji: string) {
    const input = messageInput.value;
    const start = input?.selectionStart ?? draft.value.length;
    const end = input?.selectionEnd ?? start;
    const next = draft.value.slice(0, start) + emoji + draft.value.slice(end);
    if (next.length > 4096) return;
    draft.value = next;
    void nextTick(() => {
        messageInput.value?.focus();
        messageInput.value?.setSelectionRange(start + emoji.length, start + emoji.length);
    });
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
    const version = ++friendsRequestVersion;
    loadingFriends.value = true;
    try {
        const result = await getChatFriends();
        if (version !== friendsRequestVersion) return;
        friends.value = result.friends;
        currentUserProfilePictureContent.value = result.currentUserProfilePictureContent || null;
        if (activeFriend.value) {
            const current = result.friends.find(item => key(item) === key(activeFriend.value!));
            if (!current || current.state !== 1) {
                requestVersion++;
                messages.value = [];
                draft.value = '';
                loadingMessages.value = false;
                discardScreenshot();
            }
            activeFriend.value = current || null;
        }
    } catch {
        if (version === friendsRequestVersion) ElMessage.error(t('ChatLoadFriendsFailed', '无法加载聊天联系人'));
    } finally {
        if (version === friendsRequestVersion) loadingFriends.value = false;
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
    menuTarget.value = undefined;
    visible.value = false;
    showEmojiPicker.value = false;
    showStickerPicker.value = false;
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
        const request = await createFriendshipRequest(candidate.tenantId, candidate.userId);
        const existing = friends.value.find(item => key(item) === key(request));
        if (existing) Object.assign(existing, request);
        else friends.value.unshift(request);
        // Invalidate any search started before the friendship was created.
        candidateRequestVersion++;
        loadingCandidates.value = false;
        await loadFriends();
        ElMessage.success(t('ChatFriendRequestSent', '好友申请已发送，等待对方同意'));
    } catch {
        // The API layer displays the server-side error.
    } finally {
        addingUserKey.value = '';
        // Refresh after the SignalR friendship event has had a chance to arrive.
        if (showAddFriend.value) void loadCandidates(false);
    }
}

async function markRead(friend: ChatFriend) {
    if (friend.state !== 1) return;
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
    showEmojiPicker.value = false;
    showStickerPicker.value = false;
    const version = ++requestVersion;
    if (friend.state !== 1) {
        loadingMessages.value = false;
        return;
    }
    loadingMessages.value = true;
    try {
        const result = await getChatMessages(friend.friendTenantId, friend.friendUserId, 50);
        if (version !== requestVersion) return;
        messages.value = result;
        await loadAttachmentsForMessages(result);
        await scrollBottom();
        if (visible.value) await markRead(friend);
    } catch {
        if (version === requestVersion) ElMessage.error(t('ChatLoadMessagesFailed', '无法加载聊天记录'));
    } finally {
        if (version === requestVersion) loadingMessages.value = false;
    }
}
async function loadOlder() {
    if (!activeFriend.value || activeFriend.value.state !== 1 || !messages.value.length || loadingOlder.value) return;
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
        const newOlder = older.filter(message => !ids.has(message.id));
        messages.value = [...newOlder, ...messages.value];
        await loadAttachmentsForMessages(newOlder);
        await nextTick();
        if (messageList.value) messageList.value.scrollTop = oldTop + messageList.value.scrollHeight - oldHeight;
    } catch {
        ElMessage.error(t('ChatLoadOlderFailed', '无法加载更早的消息'));
    } finally {
        loadingOlder.value = false;
    }
}
function onComposerEnter(event: KeyboardEvent) {
    if (event.isComposing || event.keyCode === 229 || event.shiftKey || event.altKey) return;
    if ((event.ctrlKey || event.metaKey) !== (preferences.chatShortcut === 'ctrl-enter')) return;
    event.preventDefault();
    if (!event.repeat) void send();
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
        showEmojiPicker.value = false;
        showStickerPicker.value = false;
    } catch (error: any) {
        ElMessage.error(error?.message || t('ChatSendFailed', '消息发送失败'));
    } finally {
        sending.value = false;
    }
}

function isAttachmentMessage(message: ChatMessage) {
    return !!message.sharedMessageId && (message.message === '[Image]' || message.message === '[File]');
}
function attachmentFor(message: ChatMessage): ChatAttachment | null {
    return isAttachmentMessage(message) ? attachments.value[message.sharedMessageId!] || null : null;
}
function setAttachment(value: ChatAttachment) {
    attachments.value = { ...attachments.value, [value.id]: value };
}
async function loadAttachmentImage(attachment: ChatAttachment) {
    if (attachment.kind !== 1 || (attachment.status !== 5 && attachment.status !== 6) ||
        attachmentImageUrls.value[attachment.id] || loadingAttachmentImages.has(attachment.id)) return;
    loadingAttachmentImages.add(attachment.id);
    try {
        const blob = await downloadChatAttachmentBlob(attachment.id, true);
        const url = URL.createObjectURL(blob);
        const previous = attachmentImageUrls.value[attachment.id];
        if (previous) URL.revokeObjectURL(previous);
        attachmentImageUrls.value = { ...attachmentImageUrls.value, [attachment.id]: url };
    } catch (error) {
        console.warn('[Chat] Unable to load inline attachment image:', attachment.id, error);
    } finally {
        loadingAttachmentImages.delete(attachment.id);
    }
}
async function refreshAttachment(id: string): Promise<ChatAttachment | null> {
    try {
        const value = await getChatAttachment(id);
        setAttachment(value);
        if (preferences.chatImages && value.kind === 1 && (value.status === 5 || value.status === 6))
            void loadAttachmentImage(value);
        return value;
    } catch (error) {
        console.warn('[Chat] Unable to load attachment:', id, error);
        return null;
    }
}
async function loadAttachmentsForMessages(items: ChatMessage[]) {
    const ids = [...new Set(items.filter(isAttachmentMessage).map(item => item.sharedMessageId!).filter(Boolean))];
    await Promise.all(ids.map(async id => {
        const value = await refreshAttachment(id);
        const relatedMessage = items.find(message => message.sharedMessageId === id);
        if (value?.status === 2 && relatedMessage?.side === 1) {
            const pendingFile = pendingAttachmentFiles.get(id);
            if (pendingFile) void uploadAttachment(id, pendingFile);
        }
    }));
}
function formatAttachmentSize(size: number) {
    if (size < 1024) return `${size} B`;
    if (size < 1024 * 1024) return `${(size / 1024).toFixed(1)} KB`;
    if (size < 1024 * 1024 * 1024) return `${(size / 1024 / 1024).toFixed(1)} MB`;
    return `${(size / 1024 / 1024 / 1024).toFixed(2)} GB`;
}
function attachmentStatusLabel(status: number) {
    const labels: Record<number, string> = {
        1: '等待接收方接受', 2: '已接受，等待上传', 3: '已拒绝', 4: '正在上传',
        5: '上传完成', 6: '已完成', 7: '已过期', 8: '已取消', 9: '上传失败',
    };
    return labels[status] || '未知状态';
}
function openAttachmentPicker(mode: 'image' | 'file' | 'upload', id?: string) {
    if (!activeFriend.value || isBlocked.value || connectionState.value !== 'connected') return;
    attachmentInputMode.value = mode;
    uploadTargetAttachmentId.value = id || null;
    void nextTick(() => attachmentInput.value?.click());
}
async function uploadAttachment(id: string, file: File): Promise<boolean> {
    if (attachmentBusy.value[id]) return false;
    const attachment = attachments.value[id];
    if (!attachment) return false;
    attachmentBusy.value = { ...attachmentBusy.value, [id]: true };
    attachmentProgress.value = { ...attachmentProgress.value, [id]: attachment.uploadedBytes || 0 };
    try {
        const result = await uploadChatAttachment(file, attachment, (bytes) => {
            attachmentProgress.value = { ...attachmentProgress.value, [id]: bytes };
        });
        if (result.status !== 5 && result.status !== 6) {
            setAttachment(result);
            throw new Error(result.status === 9 ? '服务器文件校验失败，请重新发送附件。' : '附件尚未完成，请检查上传状态。');
        }
        setAttachment(result);
        pendingAttachmentFiles.delete(id);
        ElMessage.success('附件上传完成');
        return true;
    } catch (error: any) {
        const latest = await refreshAttachment(id);
        if (latest && (latest.status === 5 || latest.status === 6)) {
            pendingAttachmentFiles.delete(id);
            ElMessage.success('附件已上传完成');
            return true;
        }
        ElMessage.error(error?.message || '附件上传失败，可以重新选择文件重试');
        return false;
    } finally {
        const next = { ...attachmentBusy.value };
        delete next[id];
        attachmentBusy.value = next;
    }
}
async function sendImageFile(file: File): Promise<boolean> {
    const friend = activeFriend.value;
    if (!friend || isBlocked.value) return false;
    if (file.size <= 0 || file.size > 20 * 1024 * 1024) {
        ElMessage.warning('图片大小不能超过 20 MB');
        return false;
    }
    if (!/^image\/(png|jpeg|gif|webp)$/i.test(file.type)) {
        ElMessage.warning('仅支持 PNG、JPEG、GIF 或 WebP 图片');
        return false;
    }
    const attachment = await createChatImage({
        fileName: file.name || `image-${Date.now()}.png`,
        contentType: file.type,
        fileSize: file.size,
        kind: 1,
        userId: friend.friendUserId,
        tenantId: friend.friendTenantId,
    });
    setAttachment(attachment);
    pendingAttachmentFiles.set(attachment.id, file);
    return await uploadAttachment(attachment.id, file);
}
async function sendFileInvitation(file: File) {
    const friend = activeFriend.value;
    if (!friend || isBlocked.value) return;
    if (file.size <= 0 || file.size > 500 * 1024 * 1024) {
        ElMessage.warning('文件大小不能超过 500 MB');
        return;
    }
    const attachment = await createChatFileInvitation({
        fileName: file.name,
        contentType: 'application/octet-stream',
        fileSize: file.size,
        kind: 2,
        userId: friend.friendUserId,
        tenantId: friend.friendTenantId,
    });
    setAttachment(attachment);
    pendingAttachmentFiles.set(attachment.id, file);
    ElMessage.success('文件邀请已发送，等待对方接受');
}
async function handleAttachmentFileSelected(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    const mode = attachmentInputMode.value;
    const targetId = uploadTargetAttachmentId.value;
    input.value = '';
    attachmentInputMode.value = null;
    uploadTargetAttachmentId.value = null;
    if (!file || !mode || !activeFriend.value || isBlocked.value) return;
    try {
        if (mode === 'upload') {
            if (!targetId) return;
            const attachment = attachments.value[targetId] || await getChatAttachment(targetId);
            setAttachment(attachment);
            pendingAttachmentFiles.set(targetId, file);
            await uploadAttachment(targetId, file);
            return;
        }
        if (mode === 'image') await sendImageFile(file);
        else await sendFileInvitation(file);
    } catch (error: any) {
        ElMessage.error(error?.message || '创建附件失败');
    }
}
async function handleChatPaste(event: ClipboardEvent) {
    if (!activeFriend.value || isBlocked.value || connectionState.value !== 'connected') return;
    const items = Array.from(event.clipboardData?.items || []);
    const imageItem = items.find(item => item.kind === 'file' && item.type.startsWith('image/'));
    if (!imageItem) return;
    const blob = imageItem.getAsFile();
    if (!blob) return;
    event.preventDefault();
    const extension = blob.type.split('/')[1]?.replace('jpeg', 'jpg') || 'png';
    const file = new File([blob], `pasted-image-${Date.now()}.${extension}`, { type: blob.type || 'image/png' });
    try { await sendImageFile(file); }
    catch (error: any) { ElMessage.error(error?.message || '粘贴图片发送失败'); }
}
async function handleChatDrop(event: DragEvent) {
    if (!activeFriend.value || isBlocked.value || connectionState.value !== 'connected') return;
    const files = Array.from(event.dataTransfer?.files || []);
    if (!files.length) return;
    event.preventDefault();
    for (const file of files) {
        try {
            if (file.type.startsWith('image/')) await sendImageFile(file);
            else await sendFileInvitation(file);
        } catch (error: any) {
            ElMessage.error(error?.message || `发送 ${file.name} 失败`);
        }
    }
}
async function acceptAttachment(id: string) {
    try {
        setAttachment(await acceptChatAttachment(id));
        ElMessage.success('已接受文件邀请');
    } catch (error: any) {
        ElMessage.error(error?.message || '接受文件失败');
    }
}
async function rejectAttachment(id: string) {
    try {
        setAttachment(await rejectChatAttachment(id));
    } catch (error: any) {
        ElMessage.error(error?.message || '拒绝文件失败');
    }
}
async function cancelAttachment(id: string) {
    try {
        setAttachment(await cancelChatAttachment(id));
        pendingAttachmentFiles.delete(id);
    } catch (error: any) {
        ElMessage.error(error?.message || '取消附件失败');
    }
}
async function retryAttachment(id: string) {
    const file = pendingAttachmentFiles.get(id);
    const attachment = attachments.value[id];
    if (file && attachment && attachment.status === 4) {
        await uploadAttachment(id, file);
        return;
    }
    openAttachmentPicker('upload', id);
}
async function resendAttachment(id: string) {
    const previous = attachments.value[id];
    if (!previous) return;
    const file = pendingAttachmentFiles.get(id);
    try {
        if (!file) {
            openAttachmentPicker(previous.kind === 1 ? 'image' : 'file');
            return;
        }
        if (previous.kind === 1) await sendImageFile(file);
        else await sendFileInvitation(file);
        pendingAttachmentFiles.delete(id);
    } catch (error: any) {
        ElMessage.error(error?.message || '重新发送附件失败');
    }
}
async function downloadAttachmentFile(attachment: ChatAttachment) {
    try {
        await downloadChatAttachment(attachment.id, attachment.fileName);
    } catch (error: any) {
        ElMessage.error(error?.message || '附件下载失败');
    }
}
async function previewAttachment(attachment: ChatAttachment) {
    if (attachment.kind !== 1 || (attachment.status !== 5 && attachment.status !== 6)) return;
    try {
        const blob = await downloadChatAttachmentBlob(attachment.id, true);
        if (attachmentPreview.value) URL.revokeObjectURL(attachmentPreview.value.url);
        attachmentPreview.value = { url: URL.createObjectURL(blob), name: attachment.fileName };
    } catch (error: any) {
        ElMessage.error(error?.message || '图片预览失败');
    }
}
function closeAttachmentPreview() {
    if (attachmentPreview.value) URL.revokeObjectURL(attachmentPreview.value.url);
    attachmentPreview.value = null;
}
async function captureScreen() {
    if (!activeFriend.value || isBlocked.value || connectionState.value !== 'connected') return;
    if (!navigator.mediaDevices?.getDisplayMedia) {
        ElMessage.warning('当前浏览器不支持屏幕截图，请使用 HTTPS 或 localhost 打开页面');
        return;
    }
    let stream: MediaStream | null = null;
    try {
        stream = await navigator.mediaDevices.getDisplayMedia({ video: { frameRate: 15 }, audio: false });
        const video = document.createElement('video');
        video.muted = true;
        video.playsInline = true;
        video.srcObject = stream;
        await video.play();
        if (!video.videoWidth || !video.videoHeight)
            await new Promise<void>((resolve, reject) => {
                video.onloadedmetadata = () => resolve();
                video.onerror = () => reject(new Error('无法读取屏幕画面'));
            });
        const canvas = document.createElement('canvas');
        canvas.width = video.videoWidth;
        canvas.height = video.videoHeight;
        const context = canvas.getContext('2d');
        if (!context) throw new Error('无法创建截图画布');
        context.drawImage(video, 0, 0, canvas.width, canvas.height);
        const blob = await new Promise<Blob>((resolve, reject) => canvas.toBlob(value => value ? resolve(value) : reject(new Error('截图生成失败')), 'image/png'));
        if (screenshotDraft.value) URL.revokeObjectURL(screenshotDraft.value.url);
        const file = new File([blob], `screenshot-${Date.now()}.png`, { type: 'image/png' });
        screenshotDraft.value = { url: URL.createObjectURL(blob), file };
        screenshotCrop.value = null;
        ElMessage.success('截图已生成，可以框选裁剪区域');
    } catch (error: any) {
        if (error?.name !== 'NotAllowedError' && error?.name !== 'AbortError')
            ElMessage.error(error?.message || '屏幕截图失败');
    } finally {
        stream?.getTracks().forEach(track => track.stop());
    }
}
function screenshotPoint(event: PointerEvent) {
    const image = screenshotImage.value;
    if (!image) return null;
    const rect = image.getBoundingClientRect();
    if (!rect.width || !rect.height) return null;
    return {
        x: Math.max(0, Math.min(image.naturalWidth, (event.clientX - rect.left) * image.naturalWidth / rect.width)),
        y: Math.max(0, Math.min(image.naturalHeight, (event.clientY - rect.top) * image.naturalHeight / rect.height)),
    };
}
function beginScreenshotCrop(event: PointerEvent) {
    const point = screenshotPoint(event);
    if (!point) return;
    (event.currentTarget as HTMLElement).setPointerCapture(event.pointerId);
    screenshotDragStart.value = point;
    screenshotCrop.value = { x: point.x, y: point.y, width: 0, height: 0 };
    screenshotDragging.value = true;
}
function moveScreenshotCrop(event: PointerEvent) {
    if (!screenshotDragging.value || !screenshotDragStart.value) return;
    const point = screenshotPoint(event);
    if (!point) return;
    const start = screenshotDragStart.value;
    screenshotCrop.value = {
        x: Math.min(start.x, point.x), y: Math.min(start.y, point.y),
        width: Math.abs(point.x - start.x), height: Math.abs(point.y - start.y),
    };
}
function endScreenshotCrop(event: PointerEvent) {
    moveScreenshotCrop(event);
    screenshotDragging.value = false;
    screenshotDragStart.value = null;
    if (!screenshotCrop.value || screenshotCrop.value.width < 8 || screenshotCrop.value.height < 8)
        screenshotCrop.value = null;
}
async function applyScreenshotCrop() {
    const image = screenshotImage.value;
    const crop = screenshotCrop.value;
    if (!image || !crop || crop.width < 8 || crop.height < 8) {
        ElMessage.warning('请先在截图上拖动鼠标框选裁剪区域');
        return;
    }
    const canvas = document.createElement('canvas');
    canvas.width = Math.round(crop.width);
    canvas.height = Math.round(crop.height);
    const context = canvas.getContext('2d');
    if (!context) return;
    context.drawImage(image, crop.x, crop.y, crop.width, crop.height, 0, 0, canvas.width, canvas.height);
    try {
        const blob = await new Promise<Blob>((resolve, reject) => canvas.toBlob(value => value ? resolve(value) : reject(new Error('裁剪失败')), 'image/png'));
        const file = new File([blob], `screenshot-crop-${Date.now()}.png`, { type: 'image/png' });
        if (screenshotDraft.value) URL.revokeObjectURL(screenshotDraft.value.url);
        screenshotDraft.value = { url: URL.createObjectURL(blob), file };
        screenshotCrop.value = null;
    } catch (error: any) { ElMessage.error(error?.message || '图片裁剪失败'); }
}
async function sendScreenshot() {
    const file = screenshotDraft.value?.file;
    if (!file) return;
    try {
        const uploaded = await sendImageFile(file);
        if (!uploaded) return;
        if (screenshotDraft.value) URL.revokeObjectURL(screenshotDraft.value.url);
        screenshotDraft.value = null;
        screenshotCrop.value = null;
    } catch (error: any) { ElMessage.error(error?.message || '截图发送失败'); }
}
function discardScreenshot() {
    if (screenshotDraft.value) URL.revokeObjectURL(screenshotDraft.value.url);
    screenshotDraft.value = null;
    screenshotCrop.value = null;
}
function handleEvent(event: ChatEvent) {
    const user = event.payload;
    switch (event.name) {
        case 'message': {
            const message = user as ChatMessage;
            if (isCurrentConversation(message)) {
                appendMessage(message);
                if (isAttachmentMessage(message)) void refreshAttachment(message.sharedMessageId!);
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
            if (activeFriend.value && key(activeFriend.value) === key(friend)) {
                activeFriend.value.state = friend.state;
                if (friend.state !== 1) {
                    requestVersion++;
                    messages.value = [];
                    draft.value = '';
                    loadingMessages.value = false;
                    discardScreenshot();
                }
            }
            if (friend.state === 4 && !event.extra) ElMessage.info(`${friend.friendUserName}: ${t('ChatFriendPendingIncoming', '请求添加你为好友')}`);
            // Refresh the authoritative contact data after the server transaction commits.
            void loadFriends();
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
            const state = Number(event.extra);
            if (friend) friend.state = state;
            if (activeFriend.value && sameUser(user, { userId: activeFriend.value.friendUserId, tenantId: activeFriend.value.friendTenantId })) {
                activeFriend.value.state = state;
                if (state === 1) void selectFriend(activeFriend.value);
                else {
                    requestVersion++;
                    messages.value = [];
                    draft.value = '';
                    loadingMessages.value = false;
                    discardScreenshot();
                }
            }
            void loadFriends();
            if (showAddFriend.value) void loadCandidates(false);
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
        case 'deleted': {
            const friend = friends.value.find(item => sameUser(user, { userId: item.friendUserId, tenantId: item.friendTenantId }));
            if (friend) removeContact(friend);
            if (showAddFriend.value) void loadCandidates(false);
            break;
        }
        case 'attachment': {
            const notification = user as ChatAttachmentNotification;
            if (messages.value.some(message => message.sharedMessageId === notification.id)) {
                void refreshAttachment(notification.id).then(value => {
                    const relatedMessage = messages.value.find(message => message.sharedMessageId === notification.id);
                    if (value?.status === 2 && relatedMessage?.side === 1) {
                        const pendingFile = pendingAttachmentFiles.get(notification.id);
                        if (pendingFile) void uploadAttachment(notification.id, pendingFile);
                    }
                });
            }
            break;
        }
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
function messageTimeLabel(message: ChatMessage, index: number): string {
    const current = dayjs(message.creationTime);
    if (!current.isValid()) return '';

    const previous = index > 0 ? dayjs(messages.value[index - 1].creationTime) : null;
    const now = dayjs();

    // First message or a new calendar day: show date and time.
    if (!previous || !previous.isValid() || !current.isSame(previous, 'day')) {
        const dayLabel = current.isSame(now, 'day')
            ? '今天'
            : current.isSame(now.subtract(1, 'day'), 'day')
                ? '昨天'
                : current.format('MM月DD日');
        return `${dayLabel} ${current.format('HH:mm')}`;
    }

    // Within a conversation, show time only after a gap of at least five minutes.
    return current.diff(previous, 'minute', true) >= 5
        ? current.format('HH:mm')
        : '';
}
watch(() => state.session?.user?.useGravatar, () => {
    currentUserProfilePictureContent.value = null;
    if (visible.value) void loadFriends();
});
watch(() => preferences.chatImages, (enabled) => {
    if (enabled) for (const message of messages.value) {
        const attachment = attachmentFor(message);
        if (attachment) void loadAttachmentImage(attachment);
    }
});
onMounted(() => {
    unsubscribe = subscribeChat(handleEvent);
    void loadFriends();
    void startChat().catch(error => {
        connectionState.value = 'disconnected';
        console.warn('Chat connection unavailable:', error);
    });
});
onBeforeUnmount(() => {
    unsubscribe?.();
    closeAttachmentPreview();
    discardScreenshot();
    for (const url of Object.values(attachmentImageUrls.value)) URL.revokeObjectURL(url);
});
</script>

<template>
    <div class="chat-widget" :class="{ positioned: widgetStyle }" :style="widgetStyle">
        <button ref="launcher" class="chat-launcher" type="button" v-on="launcherEvents">
            <i class="fa-solid fa-comments" aria-hidden="true"></i>
            <span>{{ t('ChatPreferences') }}</span>
            <span v-if="preferences.chatBadge && unreadTotal" class="launcher-badge">{{ unreadTotal > 99 ? '99+' : unreadTotal }}</span>
        </button>
        <section v-if="visible" ref="panel" :style="panelStyle" class="chat-panel" role="dialog" aria-label="CustomerBot chat" @paste="handleChatPaste" @dragover.prevent @drop.prevent="handleChatDrop">
            <header class="chat-header" v-on="headerEvents">
                <div class="chat-heading">
                    <strong>{{ t('Chat', '消息中心') }}</strong>
                    <small :class="connectionState">{{ connectionState === 'connected' ? t('Connected', '已连接') : connectionState === 'reconnecting' ? t('Reconnecting', '正在重连') : t('Disconnected', '未连接') }}</small>
                </div>
                <div class="chat-header-actions" @pointerdown.stop>
                    <button type="button" :title="t('Refresh', '刷新')" @click="loadFriends(); startChat().catch(() => { connectionState = 'disconnected'; })"><i class="fa-solid fa-rotate"></i></button>
                    <button type="button" :title="t('Close', '关闭')" @click="closeChat"><i class="fa-solid fa-xmark"></i></button>
                </div>
            </header>
            <div class="chat-body">
                <aside class="chat-friends">
                    <button class="add-friend-button" type="button" @click="openAddFriend"><i class="fa-solid fa-user-plus"></i>{{ t('AddFriend', '添加好友') }}</button>
                    <div class="friend-search"><i class="fa-solid fa-magnifying-glass"></i><input v-model="search" :placeholder="t('SearchContacts', '搜索联系人')" /></div>
                    <div v-loading="loadingFriends" class="friend-list" @scroll="friendMenu?.handleClose()">
                        <button
                            v-for="friend in filteredFriends"
                            :key="key(friend)"
                            type="button"
                            class="friend-item"
                            :class="{ active: activeFriend && key(activeFriend) === key(friend) }"
                            @click="selectFriend(friend)"
                            @contextmenu.prevent="openFriendMenu($event, friend)"
                            @keydown.shift.f10.prevent="openFriendMenu($event, friend)">
                            <span class="friend-avatar"><img v-if="avatarSrc(friend.profilePictureContent)" :src="avatarSrc(friend.profilePictureContent)" :alt="friend.friendUserName" /><span v-else>{{ (friend.friendUserName || '?').slice(0, 1).toUpperCase() }}</span><i :class="{ online: friend.isOnline }"></i></span>
                            <span class="friend-info"><strong>{{ friend.friendUserName }}</strong><small :class="{ 'friend-request-status': friend.state !== 1 }">{{ friendshipStatus(friend) }}</small></span>
                            <span v-if="friend.state === 4" class="friend-unread">!</span>
                            <span v-else-if="friend.state === 1 && friend.unreadMessageCount" class="friend-unread">{{ friend.unreadMessageCount > 99 ? '99+' : friend.unreadMessageCount }}</span>
                        </button>
                        <div v-if="!loadingFriends && !filteredFriends.length" class="chat-empty-friends"><i class="fa-regular fa-comments"></i><span>{{ search ? t('NoMatchingContacts', '没有匹配的联系人') : t('NoChatFriends', '暂无聊天联系人') }}</span></div>
                    </div>
                    <el-dropdown
                        v-if="menuTarget"
                        :key="menuVersion"
                        ref="friendMenu"
                        virtual-triggering
                        :virtual-ref="menuTarget"
                        trigger="contextmenu"
                        placement="bottom-start"
                        :show-arrow="false"
                        @command="confirmRemoveFriend">
                        <template #dropdown>
                            <el-dropdown-menu class="friend-menu">
                                <el-dropdown-item command="remove" class="remove-friend" :disabled="!!friendshipBusy">
                                    <i class="fa-solid fa-user-minus" aria-hidden="true"></i>
                                    {{ t('ChatRemoveFriend') }}
                                </el-dropdown-item>
                            </el-dropdown-menu>
                        </template>
                    </el-dropdown>
                </aside>
                <main class="chat-conversation">
                    <template v-if="activeFriend">
                        <div class="conversation-header">
                            <span class="friend-avatar large"><img v-if="avatarSrc(activeFriend.profilePictureContent)" :src="avatarSrc(activeFriend.profilePictureContent)" :alt="activeFriend.friendUserName" /><span v-else>{{ (activeFriend.friendUserName || '?').slice(0, 1).toUpperCase() }}</span><i :class="{ online: activeFriend.isOnline }"></i></span>
                            <div><strong>{{ activeFriend.friendUserName }}</strong><small>{{ activeFriend.isOnline ? t('Online', '在线') : t('Offline', '离线') }}</small></div>
                            <button v-if="canRemove(activeFriend)" type="button" class="friend-actions"
                                :aria-label="t('Actions')" aria-haspopup="menu" :disabled="!!friendshipBusy"
                                @click="openFriendMenu($event, activeFriend)">
                                <i class="fa-solid fa-ellipsis" aria-hidden="true"></i>
                            </button>
                        </div>
                        <div v-if="activeFriend.state !== 1" class="friendship-request-panel">
                            <i :class="activeFriend.state === 2 ? 'fa-solid fa-ban' : 'fa-solid fa-user-clock'"></i>
                            <strong>{{ friendshipStatus(activeFriend) }}</strong>
                            <p v-if="activeFriend.state === 4">{{ t('ChatFriendApprovalHint', '同意后，你们才可以互相发送消息、图片和文件。') }}</p>
                            <p v-else-if="activeFriend.state === 3">{{ t('ChatFriendWaitingHint', '好友申请已发送，对方同意后即可开始聊天。') }}</p>
                            <p v-else-if="activeFriend.state === 5">{{ t('ChatFriendRejectedHint', '本次好友申请未通过，可以通过添加好友重新发起申请。') }}</p>
                            <div v-if="activeFriend.state === 4" class="friendship-request-actions">
                                <button type="button" :disabled="!!friendshipBusy" @click="respondToFriendship(activeFriend!, 'accept')">{{ t('ChatFriendAccept', '同意') }}</button>
                                <button type="button" class="secondary" :disabled="!!friendshipBusy" @click="respondToFriendship(activeFriend!, 'reject')">{{ t('ChatFriendReject', '拒绝') }}</button>
                            </div>
                            <div v-else-if="activeFriend.state === 3" class="friendship-request-actions">
                                <button type="button" class="secondary" :disabled="!!friendshipBusy" @click="respondToFriendship(activeFriend!, 'cancel')">{{ t('ChatFriendCancel', '取消申请') }}</button>
                            </div>
                        </div>
                        <div v-else ref="messageList" class="message-list">
                            <button v-if="messages.length >= 50" class="load-older" type="button" :disabled="loadingOlder" @click="loadOlder">{{ loadingOlder ? t('Loading', '加载中…') : t('LoadEarlierMessages', '加载更早消息') }}</button>
                            <div v-if="loadingMessages" class="chat-loading">{{ t('LoadingMessages', '正在加载消息…') }}</div>
                            <div v-else-if="!messages.length" class="chat-empty-messages"><i class="fa-regular fa-message"></i><span>{{ t('NoMessagesYet', '还没有消息，发送第一条消息吧') }}</span></div>
                            <template v-for="(message, index) in messages" :key="message.id">
                                <div v-if="preferences.chatTime && messageTimeLabel(message, index)" class="message-time-divider">{{ messageTimeLabel(message, index) }}</div>
                                <div class="message-row" :class="message.side === 1 ? 'outgoing' : 'incoming'">
                                    <span class="message-avatar"><img v-if="message.side === 1 ? avatarSrc(currentUserProfilePictureContent) : avatarSrc(activeFriend.profilePictureContent)" :src="message.side === 1 ? avatarSrc(currentUserProfilePictureContent) : avatarSrc(activeFriend.profilePictureContent)" alt="" /><span v-else>{{ message.side === 1 ? '我' : (activeFriend.friendUserName || '?').slice(0, 1).toUpperCase() }}</span></span>
                                    <div class="message-bubble" :class="{ 'sticker-bubble': !!getSticker(message.message) }">
                                        <div v-if="getSticker(message.message)" class="message-sticker"><span>{{ getSticker(message.message)?.emoji }}</span><small>{{ getSticker(message.message)?.label }}</small></div>
                                        <p v-else-if="!attachmentFor(message)">{{ message.message }}</p>
                                        <div v-if="attachmentFor(message)" class="attachment-card">
                                            <div class="attachment-card-main">
                                                <img v-if="preferences.chatImages && attachmentFor(message)?.kind === 1 && attachmentImageUrls[attachmentFor(message)!.id]" class="attachment-inline-image" :src="attachmentImageUrls[attachmentFor(message)!.id]" :alt="attachmentFor(message)?.fileName" @click="previewAttachment(attachmentFor(message)!)" />
                                                <i v-else :class="attachmentFor(message)?.kind === 1 ? 'fa-regular fa-image' : 'fa-solid fa-file-lines'"></i>
                                                <div class="attachment-card-info">
                                                    <strong>{{ attachmentFor(message)?.fileName }}</strong>
                                                    <small>{{ formatAttachmentSize(attachmentFor(message)?.fileSize || 0) }} · {{ attachmentStatusLabel(attachmentFor(message)?.status || 0) }}</small>
                                                </div>
                                            </div>
                                            <div v-if="attachmentFor(message)?.status === 4" class="attachment-progress">
                                                <div><span :style="{ width: `${Math.min(100, Math.round(((attachmentProgress[attachmentFor(message)!.id] ?? attachmentFor(message)!.uploadedBytes) / attachmentFor(message)!.fileSize) * 100))}%` }"></span></div>
                                                <small>{{ Math.min(100, Math.round(((attachmentProgress[attachmentFor(message)!.id] ?? attachmentFor(message)!.uploadedBytes) / attachmentFor(message)!.fileSize) * 100)) }}%</small>
                                            </div>
                                            <div class="attachment-actions">
                                                <template v-if="message.side === 2 && attachmentFor(message)?.status === 1">
                                                    <button type="button" @click="acceptAttachment(attachmentFor(message)!.id)">接受</button>
                                                    <button type="button" class="secondary" @click="rejectAttachment(attachmentFor(message)!.id)">拒绝</button>
                                                </template>
                                                <template v-if="message.side === 1 && attachmentFor(message)?.status === 1">
                                                    <button type="button" class="secondary" @click="cancelAttachment(attachmentFor(message)!.id)">取消邀请</button>
                                                </template>
                                                <template v-if="message.side === 1 && attachmentFor(message)?.status === 2">
                                                    <button type="button" :disabled="!!attachmentBusy[attachmentFor(message)!.id]" @click="openAttachmentPicker('upload', attachmentFor(message)!.id)">选择文件并上传</button>
                                                </template>
                                                <template v-if="message.side === 1 && attachmentFor(message)?.status === 4">
                                                    <button type="button" :disabled="!!attachmentBusy[attachmentFor(message)!.id]" @click="retryAttachment(attachmentFor(message)!.id)">{{ attachmentBusy[attachmentFor(message)!.id] ? '上传中…' : '继续上传' }}</button>
                                                    <button type="button" class="secondary" @click="cancelAttachment(attachmentFor(message)!.id)">取消</button>
                                                </template>
                                                <template v-if="message.side === 1 && (attachmentFor(message)?.status === 7 || attachmentFor(message)?.status === 9)">
                                                    <button type="button" :disabled="!!attachmentBusy[attachmentFor(message)!.id]" @click="resendAttachment(attachmentFor(message)!.id)">重新发送</button>
                                                </template>
                                                <template v-if="attachmentFor(message)?.status === 5 || attachmentFor(message)?.status === 6">
                                                    <button v-if="attachmentFor(message)?.kind === 1" type="button" @click="previewAttachment(attachmentFor(message)!)">预览图片</button>
                                                    <button type="button" @click="downloadAttachmentFile(attachmentFor(message)!)">下载</button>
                                                </template>
                                                <span v-if="attachmentFor(message)?.status === 2 && message.side === 2" class="attachment-waiting">等待发送方上传</span>
                                            </div>
                                        </div>
                                        <footer v-if="message.side === 1"><span class="read-status">{{ message.receiverReadState === 2 ? t('Read', '已读') : t('Sent', '已发送') }}</span></footer>
                                    </div>
                                </div>
                            </template>
                        </div>
                        <form v-if="activeFriend.state === 1" class="message-composer" @submit.prevent="send">
                            <input ref="attachmentInput" class="attachment-input-hidden" type="file" :accept="attachmentInputAccept" @change="handleAttachmentFileSelected" />
                            <div class="composer-toolbar">
                                <button type="button" class="emoji-toggle" :disabled="connectionState !== 'connected'" @click="openAttachmentPicker('image')"><i class="fa-regular fa-image"></i> 图片</button>
                                <button type="button" class="emoji-toggle" :disabled="connectionState !== 'connected'" @click="openAttachmentPicker('file')"><i class="fa-solid fa-paperclip"></i> 文件</button>
                                <button type="button" class="emoji-toggle" :disabled="connectionState !== 'connected'" @click="captureScreen"><i class="fa-solid fa-camera"></i> 截图</button>
                                <button type="button" class="emoji-toggle" :class="{ active: showEmojiPicker }" @click="showEmojiPicker = !showEmojiPicker; showStickerPicker = false"><i class="fa-regular fa-face-smile"></i> {{ t('Emoji', '表情') }}</button>
                                <button type="button" class="emoji-toggle" :class="{ active: showStickerPicker }" @click="showStickerPicker = !showStickerPicker; showEmojiPicker = false"><i class="fa-regular fa-images"></i> 表情包</button>
                            </div>
                            <div v-if="showEmojiPicker" class="emoji-picker"><button v-for="emoji in emojis" :key="emoji" type="button" @click="insertEmoji(emoji)">{{ emoji }}</button></div>
                            <div v-if="showStickerPicker" class="sticker-picker"><button v-for="sticker in stickers" :key="sticker.id" type="button" :disabled="sending || connectionState !== 'connected'" @click="sendSticker(sticker)"><span>{{ sticker.emoji }}</span><small>{{ sticker.label }}</small></button></div>
                            <textarea ref="messageInput" v-model="draft" maxlength="4096" rows="2" :placeholder="t(preferences.chatShortcut === 'enter' ? 'ChatEnterHint' : 'ChatCtrlEnterHint')" @keydown.enter="onComposerEnter"></textarea>
                            <div class="composer-footer"><small>{{ draft.length }}/4096</small><button type="submit" :disabled="!draft.trim() || sending || connectionState !== 'connected'">{{ sending ? t('Sending', '发送中…') : t('Send', '发送') }} <i class="fa-solid fa-paper-plane"></i></button></div>
                        </form>
                    </template>
                    <div v-else class="select-conversation"><i class="fa-regular fa-comments"></i><strong>{{ t('SelectChatFriend', '选择联系人开始聊天') }}</strong><span>{{ t('ChatRealtimeHint', '消息和在线状态会实时同步') }}</span></div>
                </main>
            </div>
            <div v-if="screenshotDraft" class="attachment-preview-overlay screenshot-editor-overlay" @click.self="discardScreenshot">
                <section class="screenshot-editor" role="dialog" aria-modal="true" aria-label="截图裁剪与发送">
                    <header><strong>截图预览与裁剪</strong><button type="button" aria-label="关闭截图编辑" @click="discardScreenshot"><i class="fa-solid fa-xmark"></i></button></header>
                    <div class="screenshot-canvas-wrap">
                        <div class="screenshot-image-stage">
                            <img ref="screenshotImage" :src="screenshotDraft.url" alt="待发送截图" draggable="false" @pointerdown="beginScreenshotCrop" @pointermove="moveScreenshotCrop" @pointerup="endScreenshotCrop" @pointercancel="endScreenshotCrop" />
                            <div v-if="screenshotCrop && screenshotCrop.width > 0 && screenshotCrop.height > 0" class="screenshot-selection" :style="screenshotCropStyle"></div>
                        </div>
                    </div>
                    <footer><span>拖动鼠标框选区域进行裁剪；不裁剪则发送完整截图</span><div><button type="button" class="secondary" :disabled="!screenshotCrop" @click="applyScreenshotCrop">应用裁剪</button><button type="button" @click="sendScreenshot">发送截图</button></div></footer>
                </section>
            </div>
            <div v-if="attachmentPreview" class="attachment-preview-overlay" @click.self="closeAttachmentPreview">
                <section class="attachment-preview-dialog" role="dialog" aria-modal="true" :aria-label="attachmentPreview.name">
                    <header><strong>{{ attachmentPreview.name }}</strong><button type="button" aria-label="关闭预览" @click="closeAttachmentPreview"><i class="fa-solid fa-xmark"></i></button></header>
                    <img :src="attachmentPreview.url" :alt="attachmentPreview.name" />
                </section>
            </div>
            <div v-if="showAddFriend" class="add-friend-overlay" @click.self="closeAddFriend">
                <section class="add-friend-dialog" role="dialog" aria-modal="true" :aria-label="t('AddFriend', '添加好友')">
                    <header class="add-friend-header">
                        <div><strong>{{ t('AddFriend', '添加好友') }}</strong><small>{{ t('ChatFindUsersToRequest', '搜索用户并发送好友申请') }}</small></div>
                        <button type="button" :title="t('Close', '关闭')" @click="closeAddFriend"><i class="fa-solid fa-xmark"></i></button>
                    </header>
                    <form class="candidate-search" @submit.prevent="loadCandidates(false)">
                        <i class="fa-solid fa-magnifying-glass"></i>
                        <input v-model="candidateSearch" :disabled="!!addingUserKey" :placeholder="t('SearchUsersHint', '输入姓名、用户名或邮箱搜索')" />
                        <button type="submit" :disabled="loadingCandidates || !!addingUserKey">{{ t('Search', '搜索') }}</button>
                    </form>
                    <div v-loading="loadingCandidates" class="candidate-list">
                        <div v-for="candidate in sortedCandidates" :key="`${candidate.tenantId ?? 'host'}:${candidate.userId}`" class="candidate-item">
                            <span class="friend-avatar"><img v-if="avatarSrc(candidate.profilePictureContent)" :src="avatarSrc(candidate.profilePictureContent)" :alt="candidate.displayName || candidate.userName" /><span v-else>{{ (candidate.displayName || candidate.userName || '?').slice(0, 1).toUpperCase() }}</span><i :class="{ online: candidate.isOnline }"></i></span>
                            <span class="candidate-info"><strong>{{ candidate.displayName || candidate.userName }}</strong><small>{{ candidate.userName }} · {{ candidate.tenantName || t('PersonalAccount', '个人账户') }} · {{ candidate.isOnline ? t('Online', '在线') : t('Offline', '离线') }}</small></span>
                            <button type="button" class="candidate-add" :disabled="!!addingUserKey" @click="addFriend(candidate)">{{ addingUserKey === `${candidate.tenantId ?? 'host'}:${candidate.userId}` ? t('ChatFriendRequestSending', '申请中…') : t('ChatFriendRequestSend', '申请添加') }}</button>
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
.chat-widget.positioned {
    inset: auto;
    width: max-content;
}
.chat-launcher {
    touch-action: none;
    user-select: none;
}
.chat-widget .chat-launcher:active {
    cursor: grabbing;
}
@media (width > 600px) {
    .chat-header {
        cursor: grab;
        touch-action: none;
        user-select: none;
    }
    .chat-header:active {
        cursor: grabbing;
    }
}
.friend-actions {
    margin-inline-start: auto;
    flex: none;
    width: 34px;
    height: 34px;
    border: none;
    border-radius: 6px;
    background: transparent;
    color: var(--app-muted);
    cursor: pointer;
}
.friend-actions:hover {
    background: var(--el-color-primary-light-9);
    color: var(--app-accent);
}
.friend-menu :deep(.remove-friend) {
    color: var(--el-color-danger);
    min-width: 136px;
}
.friend-menu :deep(.remove-friend:focus) {
    background: var(--el-color-danger-light-9);
}
.chat-widget{position:fixed;right:24px;bottom:22px;z-index:80;font-family:inherit}.chat-launcher{position:relative;display:flex;align-items:center;gap:9px;padding:12px 18px;border:0;border-radius:24px;background:var(--app-accent);color:var(--app-on-accent);box-shadow:0 5px 22px #102b4b35;cursor:pointer;font:inherit;font-weight:600}.chat-launcher:hover{filter:brightness(1.06)}.launcher-badge,.friend-unread{display:inline-flex;min-width:19px;height:19px;align-items:center;justify-content:center;padding:0 5px;border-radius:12px;background:#d83b4b;color:white;font-size:11px;font-weight:700}.chat-panel{position:absolute;right:0;bottom:58px;display:flex;flex-direction:column;width:min(780px,calc(100vw - 32px));height:min(590px,calc(100dvh - 115px));overflow:hidden;border:1px solid var(--app-border,#e5eaf0);border-radius:13px;background:var(--app-surface,#fff);color:var(--app-text,#253348);box-shadow:0 12px 42px #142d4930}.chat-header{display:flex;flex:0 0 54px;align-items:center;justify-content:space-between;padding:0 17px;border-bottom:1px solid var(--app-border,#e5eaf0)}.chat-heading{display:flex;align-items:center;gap:12px}.chat-heading strong{font-size:15px}.chat-heading small,.conversation-header small{color:var(--app-muted,#8491a3);font-size:11px}.chat-heading small.connected{color:color-mix(in srgb,var(--el-color-success) 60%,var(--app-text))}.chat-heading small.reconnecting{color:color-mix(in srgb,var(--el-color-warning) 60%,var(--app-text))}.chat-header-actions{display:flex;gap:5px}.chat-header-actions button{width:30px;height:30px;border:0;border-radius:6px;background:transparent;color:var(--app-muted,#8491a3);cursor:pointer}.chat-header-actions button:hover{background:var(--app-canvas,#f4f6f9);color:var(--app-text,#253348)}.chat-body{display:flex;flex:1;min-height:0}.chat-friends{display:flex;flex:0 0 245px;flex-direction:column;min-width:0;border-right:1px solid var(--app-border,#e5eaf0);background:var(--app-canvas,#f8fafc)}.friend-search{display:flex;align-items:center;gap:8px;margin:12px;padding:8px 10px;border:1px solid var(--app-border,#e5eaf0);border-radius:7px;background:var(--app-surface,#fff);color:var(--app-muted,#8491a3)}.friend-search input{width:100%;min-width:0;border:0;outline:0;background:transparent;color:var(--app-text,#253348);font:inherit;font-size:12px}.friend-list{flex:1;min-height:0;overflow-y:auto}.friend-item{display:flex;width:100%;align-items:center;gap:10px;padding:11px 12px;border:0;background:transparent;color:inherit;text-align:left;cursor:pointer}.friend-item:hover,.friend-item.active{background:var(--app-surface,#fff)}.friend-item.active{box-shadow:inset 3px 0 var(--app-accent,#2867bd)}.friend-avatar{position:relative;display:inline-flex;flex:0 0 36px;width:36px;height:36px;align-items:center;justify-content:center;border-radius:50%;background:var(--el-color-primary-light-9);color:var(--app-accent);font-size:14px;font-weight:700}.friend-avatar img{width:100%;height:100%;border-radius:50%;object-fit:cover}.friend-avatar i{position:absolute;right:0;bottom:0;width:9px;height:9px;border:2px solid var(--app-surface,#fff);border-radius:50%;background:var(--el-text-color-placeholder)}.friend-avatar i.online{background:var(--el-color-success)}.friend-info{display:flex;flex:1;min-width:0;flex-direction:column;gap:4px}.friend-info strong{overflow:hidden;font-size:12px;font-weight:600;text-overflow:ellipsis;white-space:nowrap}.friend-info small{overflow:hidden;color:var(--app-muted,#8491a3);font-size:10px;text-overflow:ellipsis;white-space:nowrap}.chat-empty-friends{display:flex;flex-direction:column;align-items:center;gap:10px;padding:45px 12px;color:var(--app-muted,#8491a3);font-size:12px;text-align:center}.chat-empty-friends i{font-size:25px}.chat-conversation{display:flex;flex:1;min-width:0;flex-direction:column}.conversation-header{display:flex;flex:0 0 59px;align-items:center;gap:11px;padding:0 17px;border-bottom:1px solid var(--app-border,#e5eaf0)}.friend-avatar.large{flex-basis:34px;width:34px;height:34px}.conversation-header>div{display:flex;flex-direction:column;gap:4px}.conversation-header strong{font-size:13px}.message-list{display:flex;flex:1;min-height:0;flex-direction:column;gap:12px;overflow-y:auto;padding:15px 17px;background:var(--app-canvas,#f8fafc)}.load-older{align-self:center;padding:5px 10px;border:0;background:transparent;color:var(--app-accent,#2867bd);cursor:pointer;font:inherit;font-size:11px}.message-row{display:flex;width:100%;align-items:flex-end;gap:8px}.message-row.outgoing{justify-content:flex-end}.message-row.incoming{justify-content:flex-start}.message-avatar{display:flex;flex:0 0 28px;width:28px;height:28px;align-items:center;justify-content:center;overflow:hidden;border-radius:50%;background:var(--el-color-primary-light-9);color:var(--app-accent);font-size:11px;font-weight:700}.message-avatar img{width:100%;height:100%;object-fit:cover}.message-row.outgoing .message-avatar{order:2}.message-row.outgoing .message-bubble{order:1}.message-bubble{max-width:min(78%,470px);padding:9px 12px 6px;border-radius:10px;background:var(--app-surface,#fff);box-shadow:0 1px 3px #18355312;overflow-wrap:anywhere}.outgoing .message-bubble{border-bottom-right-radius:3px;background:var(--el-color-primary-light-9);color:var(--app-text)}.incoming .message-bubble{border-bottom-left-radius:3px}.message-bubble p{margin:0;white-space:pre-wrap;font-size:12px;line-height:1.6}.message-bubble footer{display:flex;justify-content:flex-end;gap:7px;margin-top:4px;color:var(--app-muted);font-size:9px}.read-status{color:var(--app-accent)}.chat-loading,.chat-empty-messages{margin:auto;color:var(--app-muted,#8491a3);font-size:12px}.chat-empty-messages{display:flex;flex-direction:column;align-items:center;gap:10px}.chat-empty-messages i,.select-conversation>i{font-size:32px;opacity:.55}.message-composer{position:relative;flex:0 0 auto;padding:10px 13px;border-top:1px solid var(--app-border,#e5eaf0)}.composer-toolbar{display:flex;align-items:center;margin-bottom:6px}.emoji-toggle{display:inline-flex;align-items:center;gap:6px;padding:5px 8px;border:0;border-radius:5px;background:transparent;color:var(--app-muted,#8491a3);cursor:pointer;font:inherit;font-size:11px}.emoji-toggle:hover,.emoji-toggle.active{background:var(--app-canvas,#f4f6f9);color:var(--app-accent,#2867bd)}.emoji-picker{position:absolute;bottom:100%;left:12px;z-index:5;display:grid;width:min(300px,calc(100% - 24px));grid-template-columns:repeat(8,1fr);gap:3px;padding:9px;border:1px solid var(--app-border,#e5eaf0);border-radius:9px;background:var(--app-surface,#fff);box-shadow:0 6px 24px #142d4925}.emoji-picker button{display:flex;align-items:center;justify-content:center;min-width:0;height:32px;border:0;border-radius:5px;background:transparent;font-size:20px;cursor:pointer}.emoji-picker button:hover{background:var(--app-canvas,#f0f3f8)}.sticker-picker{position:absolute;bottom:100%;left:12px;z-index:5;display:grid;width:min(340px,calc(100% - 24px));grid-template-columns:repeat(4,1fr);gap:7px;padding:10px;border:1px solid var(--app-border,#e5eaf0);border-radius:10px;background:var(--app-surface,#fff);box-shadow:0 6px 24px #142d4925}.sticker-picker button{display:flex;min-width:0;min-height:76px;flex-direction:column;align-items:center;justify-content:center;gap:3px;border:1px solid transparent;border-radius:8px;background:var(--app-canvas,#f8fafc);cursor:pointer}.sticker-picker button:hover{border-color:var(--app-accent,#2867bd);background:var(--el-color-primary-light-9)}.sticker-picker button:disabled{opacity:.5;cursor:not-allowed}.sticker-picker button span{font-size:38px;line-height:1.2}.sticker-picker button small{color:var(--app-muted,#8491a3);font-size:10px}.message-bubble.sticker-bubble{padding:3px 7px;background:transparent!important;box-shadow:none}.message-sticker{display:flex;min-width:76px;flex-direction:column;align-items:center;gap:1px}.message-sticker span{font-size:64px;line-height:1.15;filter:drop-shadow(0 2px 2px #142d4920)}.message-sticker small{color:var(--app-muted,#8491a3);font-size:10px}.message-composer textarea{display:block;width:100%;resize:vertical;min-height:43px;max-height:110px;box-sizing:border-box;padding:7px 9px;border:1px solid var(--app-border,#e5eaf0);border-radius:7px;outline:0;background:var(--app-surface,#fff);color:var(--app-text,#253348);font:inherit;font-size:12px}.message-composer textarea:focus{border-color:var(--app-accent,#2867bd)}.composer-footer{display:flex;align-items:center;justify-content:space-between;margin-top:7px}.composer-footer small{color:var(--app-muted,#8491a3);font-size:10px}.composer-footer button{display:inline-flex;align-items:center;gap:8px;padding:7px 13px;border:0;border-radius:6px;background:var(--app-accent);color:var(--app-on-accent);cursor:pointer;font:inherit;font-size:11px}.composer-footer button:disabled{opacity:.45;cursor:not-allowed}.blocked-notice{padding:14px;background:var(--app-canvas,#f8fafc);color:color-mix(in srgb,var(--el-color-danger) 65%,var(--app-text));text-align:center;font-size:12px}.select-conversation{display:flex;flex:1;flex-direction:column;align-items:center;justify-content:center;gap:12px;color:var(--app-muted,#8491a3)}.select-conversation strong{color:var(--app-text,#253348);font-size:14px}.select-conversation span{font-size:11px}@media(max-width:600px){.chat-widget{right:12px;bottom:12px}.chat-panel{position:fixed;inset:8px;width:auto;height:auto;max-height:none}.chat-friends{flex-basis:112px}.friend-item{position:relative;flex-wrap:wrap;justify-content:center;gap:4px;padding:9px 4px}.friend-info{flex:0 0 100%;align-items:center}.friend-info small{display:none}.friend-unread{position:absolute;top:5px;right:9px}.message-bubble{max-width:88%}}
.add-friend-button{display:flex;width:calc(100% - 24px);align-items:center;justify-content:center;gap:8px;margin:12px 12px 0;padding:9px;border:1px solid var(--app-accent,#2867bd);border-radius:7px;background:var(--app-surface,#fff);color:var(--app-accent,#2867bd);cursor:pointer;font:inherit;font-size:12px;font-weight:600}.add-friend-button:hover{background:var(--el-color-primary-light-9)}.add-friend-overlay{position:absolute;inset:0;z-index:100;display:flex;align-items:center;justify-content:center;padding:16px;background:#10203380;backdrop-filter:blur(2px)}.add-friend-dialog{display:flex;width:min(480px,100%);max-height:min(590px,85dvh);flex-direction:column;overflow:hidden;border:1px solid var(--app-border,#e5eaf0);border-radius:12px;background:var(--app-surface,#fff);color:var(--app-text,#253348);box-shadow:0 16px 50px #10203340}.add-friend-header{display:flex;flex:0 0 62px;align-items:center;justify-content:space-between;padding:0 17px;border-bottom:1px solid var(--app-border,#e5eaf0)}.add-friend-header>div{display:flex;flex-direction:column;gap:5px}.add-friend-header strong{font-size:15px}.add-friend-header small{color:var(--app-muted,#8491a3);font-size:11px}.add-friend-header>button{width:30px;height:30px;border:0;border-radius:6px;background:transparent;color:var(--app-muted,#8491a3);cursor:pointer}.add-friend-header>button:hover{background:var(--app-canvas,#f4f6f9)}.candidate-search{display:flex;align-items:center;gap:9px;margin:13px;padding:8px 10px;border:1px solid var(--app-border,#e5eaf0);border-radius:7px;color:var(--app-muted,#8491a3)}.candidate-search input{flex:1;min-width:0;border:0;outline:0;background:transparent;color:var(--app-text,#253348);font:inherit;font-size:12px}.candidate-search>button,.candidate-add{padding:7px 12px;border:0;border-radius:6px;background:var(--app-accent);color:var(--app-on-accent);cursor:pointer;font:inherit;font-size:11px}.candidate-search>button:disabled,.candidate-add:disabled{opacity:.5;cursor:not-allowed}.candidate-list{flex:1;min-height:120px;overflow-y:auto;padding:0 13px}.candidate-item{display:flex;align-items:center;gap:11px;padding:11px 4px;border-bottom:1px solid var(--app-border,#edf0f4)}.candidate-info{display:flex;flex:1;min-width:0;flex-direction:column;gap:5px}.candidate-info strong{overflow:hidden;font-size:12px;text-overflow:ellipsis;white-space:nowrap}.candidate-info small{overflow:hidden;color:var(--app-muted,#8491a3);font-size:10px;text-overflow:ellipsis;white-space:nowrap}.candidate-add{min-width:58px}.candidate-empty{padding:45px 10px;color:var(--app-muted,#8491a3);font-size:12px;text-align:center}.candidate-footer{display:flex;flex:0 0 45px;align-items:center;justify-content:space-between;padding:0 16px;border-top:1px solid var(--app-border,#e5eaf0);color:var(--app-muted,#8491a3);font-size:11px}.candidate-footer button{border:0;background:transparent;color:var(--app-accent,#2867bd);cursor:pointer;font:inherit}.candidate-footer button:disabled{opacity:.5;cursor:not-allowed}@media(max-width:600px){.add-friend-overlay{padding:10px}.add-friend-dialog{max-height:85dvh}.candidate-info small{max-width:190px}}
.message-time-divider{align-self:center;margin:5px 0 2px;padding:4px 11px;border-radius:12px;background:var(--app-surface);color:var(--app-muted);font-size:10px;line-height:1.4;text-align:center;}
.attachment-input-hidden{display:none}.attachment-card{min-width:190px;max-width:340px}.attachment-inline-image{display:block;max-width:min(260px,100%);max-height:220px;margin:0 0 7px;border-radius:7px;object-fit:contain;cursor:zoom-in}.screenshot-editor{display:flex;width:min(1000px,100%);max-height:92%;flex-direction:column;overflow:hidden;border-radius:10px;background:var(--app-surface,#fff);color:var(--app-text,#253348)}.screenshot-editor header{display:flex;align-items:center;justify-content:space-between;padding:11px 15px;border-bottom:1px solid var(--app-border,#e5eaf0)}.screenshot-editor header button{width:30px;height:30px;border:0;border-radius:5px;background:transparent;color:inherit;cursor:pointer}.screenshot-canvas-wrap{position:relative;display:flex;min-height:100px;flex:1;align-items:center;justify-content:center;overflow:auto;padding:10px;background:#202833;touch-action:none}.screenshot-image-stage{position:relative;display:inline-block;max-width:100%;max-height:65dvh;line-height:0}.screenshot-image-stage img{display:block;max-width:100%;max-height:65dvh;object-fit:contain;user-select:none;touch-action:none;cursor:crosshair}.screenshot-selection{position:absolute;border:2px solid #fff;background:#ffffff20;box-shadow:0 0 0 9999px #0007;pointer-events:none}.screenshot-editor footer{display:flex;align-items:center;justify-content:space-between;gap:12px;padding:12px 15px;font-size:11px;color:var(--app-muted,#8491a3)}.screenshot-editor footer>div{display:flex;gap:8px}.screenshot-editor footer button{padding:7px 12px;border:0;border-radius:6px;background:var(--app-accent);color:var(--app-on-accent);cursor:pointer}.screenshot-editor footer button.secondary{border:1px solid var(--app-border,#dce3ed);background:transparent;color:var(--app-text,#253348)}.screenshot-editor footer button:disabled{opacity:.45;cursor:not-allowed}@media(max-width:600px){.screenshot-editor footer{align-items:flex-start;flex-direction:column}.screenshot-editor footer>div{width:100%;justify-content:flex-end}}.attachment-card-main{display:flex;align-items:center;gap:10px}.attachment-card-main>i{font-size:25px;color:var(--app-accent,#2867bd)}.attachment-card-info{display:flex;min-width:0;flex-direction:column;gap:4px}.attachment-card-info strong{overflow-wrap:anywhere;font-size:12px}.attachment-card-info small,.attachment-progress small,.attachment-waiting{color:var(--app-muted,#8491a3);font-size:10px}.attachment-progress{display:flex;align-items:center;gap:8px;margin-top:9px}.attachment-progress>div{height:5px;flex:1;overflow:hidden;border-radius:4px;background:var(--app-border)}.attachment-progress>div span{display:block;height:100%;border-radius:4px;background:var(--app-accent,#2867bd)}.attachment-actions{display:flex;flex-wrap:wrap;align-items:center;gap:6px;margin-top:9px}.attachment-actions button{padding:5px 9px;border:0;border-radius:5px;background:var(--app-accent);color:var(--app-on-accent);cursor:pointer;font:inherit;font-size:10px}.attachment-actions button.secondary{border:1px solid var(--app-border,#dce3ed);background:transparent;color:var(--app-text,#253348)}.attachment-actions button:disabled{opacity:.5;cursor:not-allowed}.attachment-preview-overlay{position:absolute;inset:0;z-index:120;display:flex;align-items:center;justify-content:center;padding:20px;background:#101b2bd9}.attachment-preview-dialog{display:flex;width:min(850px,100%);max-height:90%;flex-direction:column;overflow:hidden;border-radius:10px;background:var(--app-surface,#fff)}.attachment-preview-dialog header{display:flex;align-items:center;justify-content:space-between;gap:12px;padding:10px 14px;border-bottom:1px solid var(--app-border,#e5eaf0)}.attachment-preview-dialog header strong{overflow:hidden;font-size:12px;text-overflow:ellipsis;white-space:nowrap}.attachment-preview-dialog header button{width:30px;height:30px;border:0;border-radius:5px;background:transparent;color:inherit;cursor:pointer}.attachment-preview-dialog img{display:block;max-width:100%;max-height:calc(90dvh - 65px);margin:auto;object-fit:contain}
.friend-info small.friend-request-status{color:var(--app-accent,#2867bd);font-weight:600}.friendship-request-panel{display:flex;flex:1;min-height:0;flex-direction:column;align-items:center;justify-content:center;gap:14px;padding:24px;text-align:center;background:var(--app-canvas,#f8fafc)}.friendship-request-panel>i{font-size:34px;color:var(--app-accent,#2867bd);opacity:.75}.friendship-request-panel>strong{font-size:15px}.friendship-request-panel>p{margin:0;max-width:280px;color:var(--app-muted,#8491a3);font-size:12px;line-height:1.7}.friendship-request-actions{display:flex;flex-wrap:wrap;justify-content:center;gap:10px;margin-top:4px}.friendship-request-actions button{padding:8px 20px;border:1px solid var(--app-accent,#2867bd);border-radius:6px;background:var(--app-accent);color:var(--app-on-accent);font:inherit;font-size:12px;cursor:pointer}.friendship-request-actions button.secondary{border-color:var(--app-border,#dce3ed);background:var(--app-surface,#fff);color:var(--app-text,#253348)}.friendship-request-actions button:disabled{opacity:.5;cursor:not-allowed}@media(max-width:600px){.friend-info small.friend-request-status{display:block;text-align:center;white-space:normal}}
</style>

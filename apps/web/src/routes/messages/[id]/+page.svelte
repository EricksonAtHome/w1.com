<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import ChatThread from '$components/chat/ChatThread.svelte';

  export let data;

  $: c = data.conversation;
</script>

<SeoHead title="{c.other.displayName} — Chats" description="Private conversation on Arabic Diraco." />

<!-- a fresh thread per conversation, so nothing carries over when switching chats -->
{#key c.id}
  <ChatThread conversationId={c.id} other={c.other} initial={data.messages} initialReadAt={c.otherReadAt} initialHasOlder={data.hasOlder} />
{/key}

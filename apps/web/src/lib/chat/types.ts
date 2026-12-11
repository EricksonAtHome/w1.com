/** Shapes shared by the chat API and the chat screens. */

export interface ChatPerson {
  username: string;
  displayName: string;
  avatarUrl: string | null;
  location?: string | null;
}

export interface ChatMessage {
  id: string;
  conversationId: string;
  mine: boolean;
  body: string;
  createdAt: string;
}

export interface ChatSummary {
  id: string;
  other: ChatPerson;
  lastMessage: { body: string; mine: boolean; createdAt: string } | null;
  unread: number;
  updatedAt: string;
}

export const MESSAGE_MAX = 2000;

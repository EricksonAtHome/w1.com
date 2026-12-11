import * as signalR from '@microsoft/signalr';
import { browser } from '$app/environment';

export interface RadioNowPlayingEvent {
  stationId: string;
  trackTitle: string;
  artistName?: string;
  albumArtUrl?: string;
}

export interface NotificationEvent {
  id: string;
  title: string;
  message: string;
  type: string;
  targetUrl?: string;
  createdAtUtc: string;
}

function getBaseApiUrl(): string {
  if (typeof window !== 'undefined') {
    return (window as any).__ARABICDIRACO_API_URL__ || 'http://localhost:5000';
  }
  return 'http://localhost:5000';
}

export function createRadioHub(callbacks: {
  onNowPlaying?: (event: RadioNowPlayingEvent) => void;
  onListenerCount?: (stationId: string, count: number) => void;
}) {
  if (!browser) return null;

  const url = `${getBaseApiUrl()}/hubs/radio`;
  const connection = new signalR.HubConnectionBuilder()
    .withUrl(url)
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(signalR.LogLevel.None)
    .build();

  if (callbacks.onNowPlaying) {
    connection.on('ReceiveNowPlaying', (event: RadioNowPlayingEvent) => {
      callbacks.onNowPlaying?.(event);
    });
  }

  if (callbacks.onListenerCount) {
    connection.on('ReceiveListenerCount', (stationId: string, count: number) => {
      callbacks.onListenerCount?.(stationId, count);
    });
  }

  connection.start().catch(() => {
    // Non-fatal if offline
  });

  return {
    connection,
    joinStation: async (stationId: string) => {
      if (connection.state === signalR.HubConnectionState.Connected) {
        await connection.invoke('JoinStationGroup', stationId).catch(() => {});
      }
    },
    leaveStation: async (stationId: string) => {
      if (connection.state === signalR.HubConnectionState.Connected) {
        await connection.invoke('LeaveStationGroup', stationId).catch(() => {});
      }
    },
    disconnect: () => {
      connection.stop().catch(() => {});
    }
  };
}

export function createContentHub(onChange: (event: ContentChangedEvent) => void) {
  if (!browser) return null;

  const url = `${getBaseApiUrl()}/hubs/content`;
  const connection = new signalR.HubConnectionBuilder()
    .withUrl(url)
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(signalR.LogLevel.None)
    .build();

  connection.on('ContentChanged', (event: ContentChangedEvent) => {
    onChange(event);
  });

  connection.start().catch(() => {
    // Non-fatal if the API is offline
  });

  return {
    connection,
    disconnect: () => {
      connection.stop().catch(() => {});
    }
  };
}

export interface ContentChangedEvent {
  contentType: string;
  id: string;
  action: string;
  slug?: string;
  title?: string;
}

export function createNotificationHub(accessToken?: string, onNotification?: (event: NotificationEvent) => void) {
  if (!browser || !accessToken) return null;

  const url = `${getBaseApiUrl()}/hubs/notifications`;
  const connection = new signalR.HubConnectionBuilder()
    .withUrl(url, {
      accessTokenFactory: () => accessToken
    })
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(signalR.LogLevel.None)
    .build();

  if (onNotification) {
    connection.on('ReceiveNotification', (event: NotificationEvent) => {
      onNotification(event);
    });
  }

  connection.start().catch(() => {});

  return {
    connection,
    disconnect: () => {
      connection.stop().catch(() => {});
    }
  };
}

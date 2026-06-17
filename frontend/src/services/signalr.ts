import * as signalR from '@microsoft/signalr';

let connection: signalR.HubConnection | null = null;

export function getSignalRConnection(): signalR.HubConnection | null {
  return connection;
}

export async function startSignalRConnection(
  token: string,
  onConnected?: () => void,
  onDisconnected?: () => void
): Promise<signalR.HubConnection> {
  if (connection?.state === signalR.HubConnectionState.Connected) {
    return connection;
  }

  const hubUrl = import.meta.env.VITE_API_URL
    ? import.meta.env.VITE_API_URL.replace('/api/v1', '') + '/hubs/notifications'
    : 'http://localhost:5050/hubs/notifications';

  connection = new signalR.HubConnectionBuilder()
    .withUrl(hubUrl, {
      accessTokenFactory: () => token,
      transport: signalR.HttpTransportType.WebSockets | signalR.HttpTransportType.ServerSentEvents,
    })
    .withAutomaticReconnect([0, 2000, 10000, 30000])
    .configureLogging(signalR.LogLevel.Warning)
    .build();

  connection.onreconnecting(() => {
    console.warn('[SignalR] Reconnecting...');
  });

  connection.onreconnected(() => {
    onConnected?.();
  });

  connection.onclose(() => {
    console.warn('[SignalR] Connection closed');
    onDisconnected?.();
  });

  await connection.start();
  onConnected?.();
  return connection;
}

export async function stopSignalRConnection(): Promise<void> {
  if (connection) {
    await connection.stop();
    connection = null;
  }
}

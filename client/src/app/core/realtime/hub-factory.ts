import { InjectionToken } from '@angular/core';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';

/** The slice of HubConnection the service needs; tests replace it so no socket is ever opened. */
export interface RealtimeHub {
  start(): Promise<void>;
  stop(): Promise<void>;
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  on(method: string, handler: (...args: any[]) => void): void;
  onreconnecting(callback: (error?: Error) => void): void;
  onreconnected(callback: (connectionId?: string) => void): void;
  onclose(callback: (error?: Error) => void): void;
}

export interface HubOptions {
  url: string;
  accessTokenFactory: () => Promise<string>;
  /** Wait before the next automatic reconnect attempt, in ms. */
  retryDelayMs: (previousRetryCount: number) => number;
}

export type HubFactory = (options: HubOptions) => RealtimeHub;

export const defaultHubFactory: HubFactory = (options) =>
  new HubConnectionBuilder()
    .withUrl(options.url, { accessTokenFactory: options.accessTokenFactory })
    .withAutomaticReconnect({
      nextRetryDelayInMilliseconds: (context) => options.retryDelayMs(context.previousRetryCount),
    })
    .configureLogging(LogLevel.Warning)
    .build();

export const HUB_FACTORY = new InjectionToken<HubFactory>('HUB_FACTORY', {
  providedIn: 'root',
  factory: () => defaultHubFactory,
});

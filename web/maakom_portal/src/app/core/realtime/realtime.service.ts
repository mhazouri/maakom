import { Injectable, inject, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { Subject } from 'rxjs';
import { ApiUrl } from '../api/api-url';
import { AuthService } from '../auth/auth.service';

export interface CaseChangedEvent {
  caseId: string;
  referenceNumber: string;
  changeType: string;
  isNew: boolean;
  status: string;
  priority: string;
  countryCode: string;
  occurredAt: string;
}
export interface MessagePostedEvent {
  caseId: string;
  conversationId: string;
  conversationType: string;
  messageId: string;
  senderName: string;
}
export interface MessageStatusEvent {
  caseId: string;
  conversationId: string;
  messageIds: string[];
  status: string;
}
export interface NotificationEvent {
  id: string;
  titleEn: string;
  titleAr: string;
  bodyEn: string;
  bodyAr: string;
  severity: string;
  caseId: string | null;
  link: string | null;
}
export interface SlaChangedEvent {
  caseId: string;
  referenceNumber: string;
  policyCode: string;
  status: string;
}
export interface CoverageChangedEvent {
  coverageId: string;
  status: string;
}
export interface CrashDetectedEvent {
  crashEventId: string;
  confirmationDeadline: string;
}

export type RealtimeEvent =
  | { type: 'caseChanged'; payload: CaseChangedEvent }
  | { type: 'messagePosted'; payload: MessagePostedEvent }
  | { type: 'messageStatus'; payload: MessageStatusEvent }
  | { type: 'notification'; payload: NotificationEvent }
  | { type: 'slaChanged'; payload: SlaChangedEvent }
  | { type: 'coverageChanged'; payload: CoverageChangedEvent }
  | { type: 'crashDetected'; payload: CrashDetectedEvent };

export const REALTIME_EVENTS = ['caseChanged', 'messagePosted', 'messageStatus', 'notification', 'slaChanged', 'coverageChanged', 'crashDetected'] as const;
export type RealtimeEventName = (typeof REALTIME_EVENTS)[number];

type Raw = Record<string, unknown>;
const str = (o: Raw, k: string): string => {
  const v = o[k] ?? o[k.charAt(0).toUpperCase() + k.slice(1)];
  return v === null || v === undefined ? '' : String(v);
};
const optStr = (o: Raw, k: string): string | null => {
  const v = o[k] ?? o[k.charAt(0).toUpperCase() + k.slice(1)];
  return v === null || v === undefined || v === '' ? null : String(v);
};

/**
 * Normalises a raw hub payload into a typed event (tolerates PascalCase and numeric/boolean variants). Pure, unit tested.
 * Payloads only carry identifiers – consumers re-fetch data through the authorised API.
 */
export function mapRealtimeEvent(name: string, raw: unknown): RealtimeEvent | null {
  if (!raw || typeof raw !== 'object') return null;
  const o = raw as Raw;
  switch (name) {
    case 'caseChanged': {
      const isNew = o['isNew'] ?? o['IsNew'];
      return {
        type: 'caseChanged',
        payload: {
          caseId: str(o, 'caseId'),
          referenceNumber: str(o, 'referenceNumber'),
          changeType: str(o, 'changeType'),
          isNew: isNew === true || isNew === 'true',
          status: str(o, 'status'),
          priority: str(o, 'priority'),
          countryCode: str(o, 'countryCode'),
          occurredAt: str(o, 'occurredAt')
        }
      };
    }
    case 'messagePosted':
      return {
        type: 'messagePosted',
        payload: {
          caseId: str(o, 'caseId'),
          conversationId: str(o, 'conversationId'),
          conversationType: str(o, 'conversationType'),
          messageId: str(o, 'messageId'),
          senderName: str(o, 'senderName')
        }
      };
    case 'messageStatus': {
      const ids = (o['messageIds'] ?? o['MessageIds']) as unknown;
      return {
        type: 'messageStatus',
        payload: {
          caseId: str(o, 'caseId'),
          conversationId: str(o, 'conversationId'),
          messageIds: Array.isArray(ids) ? ids.map(String) : [],
          status: str(o, 'status')
        }
      };
    }
    case 'notification':
      return {
        type: 'notification',
        payload: {
          id: str(o, 'id'),
          titleEn: str(o, 'titleEn'),
          titleAr: str(o, 'titleAr'),
          bodyEn: str(o, 'bodyEn'),
          bodyAr: str(o, 'bodyAr'),
          severity: str(o, 'severity') || 'info',
          caseId: optStr(o, 'caseId'),
          link: optStr(o, 'link')
        }
      };
    case 'slaChanged':
      return {
        type: 'slaChanged',
        payload: { caseId: str(o, 'caseId'), referenceNumber: str(o, 'referenceNumber'), policyCode: str(o, 'policyCode'), status: str(o, 'status') }
      };
    case 'coverageChanged':
      return { type: 'coverageChanged', payload: { coverageId: str(o, 'coverageId'), status: str(o, 'status') } };
    case 'crashDetected':
      return { type: 'crashDetected', payload: { crashEventId: str(o, 'crashEventId'), confirmationDeadline: str(o, 'confirmationDeadline') } };
    default:
      return null;
  }
}

export type ConnectionStatus = 'disconnected' | 'connecting' | 'connected' | 'reconnecting';

/** SignalR client for `/signalr-hubs/case`: automatic reconnect, typed event streams and re-sync after reconnect. */
@Injectable({ providedIn: 'root' })
export class RealtimeService {
  private readonly api = inject(ApiUrl);
  private readonly auth = inject(AuthService);
  private connection: HubConnection | null = null;
  private restartTimer: ReturnType<typeof setTimeout> | null = null;
  private stopped = true;
  private readonly joinedCases = new Set<string>();

  readonly status = signal<ConnectionStatus>('disconnected');
  readonly events$ = new Subject<RealtimeEvent>();
  readonly caseChanged$ = new Subject<CaseChangedEvent>();
  readonly messagePosted$ = new Subject<MessagePostedEvent>();
  readonly messageStatus$ = new Subject<MessageStatusEvent>();
  readonly notification$ = new Subject<NotificationEvent>();
  readonly slaChanged$ = new Subject<SlaChangedEvent>();
  readonly coverageChanged$ = new Subject<CoverageChangedEvent>();
  /** Emits after the connection was re-established: views should re-fetch (events may have been missed). */
  readonly reconnected$ = new Subject<void>();

  /** Routes a mapped event to its stream (also used by tests). */
  dispatch(name: string, raw: unknown): RealtimeEvent | null {
    const event = mapRealtimeEvent(name, raw);
    if (!event) return null;
    this.events$.next(event);
    switch (event.type) {
      case 'caseChanged':
        this.caseChanged$.next(event.payload);
        break;
      case 'messagePosted':
        this.messagePosted$.next(event.payload);
        break;
      case 'messageStatus':
        this.messageStatus$.next(event.payload);
        break;
      case 'notification':
        this.notification$.next(event.payload);
        break;
      case 'slaChanged':
        this.slaChanged$.next(event.payload);
        break;
      case 'coverageChanged':
        this.coverageChanged$.next(event.payload);
        break;
      case 'crashDetected':
        break;
    }
    return event;
  }

  async start(): Promise<void> {
    this.stopped = false;
    if (this.connection) return;
    const connection = new HubConnectionBuilder()
      .withUrl(this.api.url('/signalr-hubs/case'), { accessTokenFactory: () => this.auth.accessToken })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 20000, 30000])
      .configureLogging(LogLevel.Warning)
      .build();
    for (const name of REALTIME_EVENTS) connection.on(name, (payload: unknown) => this.dispatch(name, payload));
    connection.onreconnecting(() => this.status.set('reconnecting'));
    connection.onreconnected(() => {
      this.status.set('connected');
      this.rejoinCases();
      this.reconnected$.next();
    });
    connection.onclose(() => {
      this.status.set('disconnected');
      this.scheduleRestart();
    });
    this.connection = connection;
    await this.connect();
  }

  async stop(): Promise<void> {
    this.stopped = true;
    if (this.restartTimer) clearTimeout(this.restartTimer);
    const c = this.connection;
    this.connection = null;
    this.status.set('disconnected');
    if (c) await c.stop().catch(() => undefined);
  }

  /** Optional per-case group (delivery/read ticks for partners). */
  async joinCase(caseId: string): Promise<void> {
    this.joinedCases.add(caseId);
    if (this.connection?.state === HubConnectionState.Connected) await this.connection.invoke('JoinCase', caseId).catch(() => undefined);
  }

  async leaveCase(caseId: string): Promise<void> {
    this.joinedCases.delete(caseId);
    if (this.connection?.state === HubConnectionState.Connected) await this.connection.invoke('LeaveCase', caseId).catch(() => undefined);
  }

  private async connect(): Promise<void> {
    if (!this.connection || this.stopped) return;
    this.status.set('connecting');
    try {
      await this.connection.start();
      this.status.set('connected');
      this.rejoinCases();
    } catch {
      this.status.set('disconnected');
      this.scheduleRestart();
    }
  }

  private scheduleRestart(): void {
    if (this.stopped || this.restartTimer) return;
    this.restartTimer = setTimeout(async () => {
      this.restartTimer = null;
      if (this.connection?.state === HubConnectionState.Disconnected) {
        await this.connect();
        if (this.status() === 'connected') this.reconnected$.next();
      }
    }, 5000);
  }

  private rejoinCases(): void {
    for (const id of this.joinedCases) void this.connection?.invoke('JoinCase', id).catch(() => undefined);
  }
}

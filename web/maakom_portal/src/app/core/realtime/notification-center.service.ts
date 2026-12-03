import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { NotificationsApi } from '../api/common.api';
import { NotificationDto } from '../api/models';
import { I18nService } from '../i18n/i18n.service';
import { ToastService, ToastTone } from '../ui/toast.service';
import { NotificationEvent, RealtimeService } from './realtime.service';

/** Converts a server notification link to an in-portal route (`/portal/cases/x` → `/cases/x`). Pure, unit tested. */
export function toPortalRoute(link: string | null | undefined, caseId?: string | null): string | null {
  if (link) {
    try {
      const url = new URL(link, 'http://local');
      let path = url.pathname.replace(/^\/portal(?=\/|$)/, '');
      if (!path.startsWith('/')) path = '/' + path;
      if (path !== '/' && !path.startsWith('/api')) return path + url.search;
    } catch {
      /* ignore malformed links */
    }
  }
  return caseId ? `/cases/${caseId}` : null;
}

export function severityTone(severity: string | null | undefined): ToastTone {
  switch ((severity ?? '').toLowerCase()) {
    case 'critical':
    case 'error':
    case 'danger':
      return 'danger';
    case 'warning':
      return 'warning';
    case 'success':
      return 'success';
    default:
      return 'info';
  }
}

/** Header bell: unread badge, recent list, real-time toasts and mark-as-read. */
@Injectable({ providedIn: 'root' })
export class NotificationCenter {
  private readonly api = inject(NotificationsApi);
  private readonly realtime = inject(RealtimeService);
  private readonly toasts = inject(ToastService);
  private readonly i18n = inject(I18nService);

  readonly items = signal<NotificationDto[]>([]);
  readonly unread = signal(0);
  readonly loading = signal(false);
  private started = false;

  start(): void {
    if (this.started) return;
    this.started = true;
    void this.refresh();
    this.realtime.notification$.subscribe((n) => this.onRealtime(n));
    this.realtime.reconnected$.subscribe(() => void this.refresh());
  }

  async refresh(): Promise<void> {
    this.loading.set(true);
    try {
      const list = await firstValueFrom(this.api.list({ maxResultCount: 20 }));
      this.items.set(list.items);
      this.unread.set(list.unreadCount);
    } catch {
      /* toast already shown by the interceptor */
    } finally {
      this.loading.set(false);
    }
  }

  async markRead(n: NotificationDto): Promise<void> {
    if (n.isRead) return;
    await firstValueFrom(this.api.markRead(n.id));
    this.items.update((list) => list.map((x) => (x.id === n.id ? { ...x, isRead: true } : x)));
    this.unread.update((u) => Math.max(0, u - 1));
  }

  async markAllRead(): Promise<void> {
    await firstValueFrom(this.api.markAllRead());
    this.items.update((list) => list.map((x) => ({ ...x, isRead: true })));
    this.unread.set(0);
  }

  private onRealtime(n: NotificationEvent): void {
    this.unread.update((u) => u + 1);
    const dto: NotificationDto = {
      id: n.id,
      titleEn: n.titleEn,
      titleAr: n.titleAr,
      bodyEn: n.bodyEn,
      bodyAr: n.bodyAr,
      caseId: n.caseId,
      link: n.link,
      severity: n.severity,
      isRead: false,
      creationTime: new Date().toISOString()
    };
    this.items.update((list) => [dto, ...list.filter((x) => x.id !== n.id)].slice(0, 30));
    this.toasts.show({
      tone: severityTone(n.severity),
      title: this.i18n.pick(n.titleEn, n.titleAr),
      message: this.i18n.pick(n.bodyEn, n.bodyAr),
      link: toPortalRoute(n.link, n.caseId),
      linkLabel: this.i18n.t('common.open')
    });
  }
}

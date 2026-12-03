import { Injectable, signal } from '@angular/core';

export type ToastTone = 'info' | 'success' | 'warning' | 'danger';

export interface Toast {
  id: number;
  tone: ToastTone;
  title: string;
  message?: string;
  /** Optional router link (e.g. open the case from a notification toast). */
  link?: string | null;
  linkLabel?: string;
  timeoutMs: number;
}

/** Global toast queue rendered by `<mk-toasts>` (aria-live region). */
@Injectable({ providedIn: 'root' })
export class ToastService {
  private nextId = 1;
  readonly toasts = signal<Toast[]>([]);

  show(toast: Omit<Toast, 'id' | 'timeoutMs'> & { timeoutMs?: number }): number {
    const id = this.nextId++;
    const entry: Toast = { timeoutMs: toast.tone === 'danger' ? 8000 : 5000, ...toast, id };
    this.toasts.update((list) => [...list.slice(-4), entry]);
    if (entry.timeoutMs > 0) setTimeout(() => this.dismiss(id), entry.timeoutMs);
    return id;
  }

  success(title: string, message?: string): number {
    return this.show({ tone: 'success', title, message });
  }
  info(title: string, message?: string): number {
    return this.show({ tone: 'info', title, message });
  }
  warning(title: string, message?: string): number {
    return this.show({ tone: 'warning', title, message });
  }
  error(title: string, message?: string): number {
    return this.show({ tone: 'danger', title, message });
  }

  dismiss(id: number): void {
    this.toasts.update((list) => list.filter((t) => t.id !== id));
  }
}

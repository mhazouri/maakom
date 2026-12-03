import { DestroyRef, Injectable, inject, signal } from '@angular/core';

/** Shared clock signals so live countdowns and relative times tick without per-component timers. */
@Injectable({ providedIn: 'root' })
export class NowService {
  /** Updates every second. */
  readonly second = signal(Date.now());
  /** Updates every 30 seconds (relative "x min ago" labels). */
  readonly minute = signal(Date.now());

  constructor() {
    const secondTimer = setInterval(() => this.second.set(Date.now()), 1000);
    const minuteTimer = setInterval(() => this.minute.set(Date.now()), 30_000);
    inject(DestroyRef).onDestroy(() => {
      clearInterval(secondTimer);
      clearInterval(minuteTimer);
    });
  }
}

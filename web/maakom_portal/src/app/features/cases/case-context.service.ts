import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { CasesApi } from '../../core/api/cases.api';
import { CaseDetailDto } from '../../core/api/models';

/** Per-workspace state for one case (provided by CaseWorkspaceComponent, injected by its tabs/panels). */
@Injectable()
export class CaseContext {
  private readonly api = inject(CasesApi);

  readonly id = signal<string>('');
  readonly detail = signal<CaseDetailDto | null>(null);
  readonly loading = signal(false);
  readonly notFound = signal(false);
  readonly failed = signal(false);
  /** Incremented whenever the case changed (tabs re-fetch their own data). */
  readonly version = signal(0);
  readonly allowed = computed(() => new Set(this.detail()?.allowedActions ?? []));
  readonly isInternal = computed(() => this.detail()?.viewLevel === 'Internal');
  readonly isPartner = computed(() => this.detail()?.viewLevel === 'Partner');

  can(action: string): boolean {
    return this.allowed().has(action);
  }

  async load(id: string): Promise<void> {
    if (id !== this.id()) {
      this.id.set(id);
      this.detail.set(null);
    }
    await this.reload();
  }

  async reload(): Promise<void> {
    const id = this.id();
    if (!id) return;
    this.loading.set(true);
    try {
      const detail = await firstValueFrom(this.api.get(id));
      this.detail.set(detail);
      this.notFound.set(false);
      this.failed.set(false);
      this.version.update((v) => v + 1);
    } catch (err) {
      if (err instanceof HttpErrorResponse && (err.status === 404 || err.status === 403)) {
        this.notFound.set(true);
        this.detail.set(null);
      } else if (!this.detail()) {
        this.failed.set(true);
      }
    } finally {
      this.loading.set(false);
    }
  }

  /** Apply a fresh detail returned by an action endpoint. */
  apply(detail: CaseDetailDto | null | undefined): void {
    if (detail && typeof detail === 'object' && 'allowedActions' in detail) {
      this.detail.set(detail);
      this.version.update((v) => v + 1);
    }
  }
}

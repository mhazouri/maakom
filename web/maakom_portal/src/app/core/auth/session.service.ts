import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ApiUrl } from '../api/api-url';
import { MeDto } from '../api/models';

export type Workspace = 'citizen' | 'operations' | 'insurance' | 'embassy' | 'evacuation' | 'governance' | 'admin';

export const WORKSPACE_HOME: Record<Workspace, string> = {
  operations: '/operations',
  insurance: '/insurance',
  embassy: '/embassy',
  evacuation: '/evacuation',
  governance: '/governance',
  admin: '/admin',
  citizen: '/citizen'
};

/** Current user (`GET /api/app/me`): roles, granted permissions, organisation scope, primary workspace. */
@Injectable({ providedIn: 'root' })
export class SessionService {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiUrl);

  readonly me = signal<MeDto | null>(null);
  readonly loadError = signal<string | null>(null);
  readonly permissions = computed(() => new Set(this.me()?.grantedPermissions ?? []));
  readonly roles = computed(() => new Set(this.me()?.roles ?? []));
  readonly workspace = computed<Workspace>(() => (this.me()?.primaryWorkspace as Workspace) || 'operations');
  readonly home = computed(() => WORKSPACE_HOME[this.workspace()] ?? '/operations');
  readonly initials = computed(() => {
    const name = this.me()?.name || this.me()?.userName || '?';
    return name
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((p) => p[0]!.toUpperCase())
      .join('');
  });

  private loading: Promise<MeDto | null> | null = null;

  /** Loads the profile once (concurrent callers share the request). */
  ensureLoaded(): Promise<MeDto | null> {
    if (this.me()) return Promise.resolve(this.me());
    this.loading ??= firstValueFrom(this.http.get<MeDto>(this.api.url('/api/app/me')))
      .then((me) => {
        this.me.set(me);
        this.loadError.set(null);
        return me;
      })
      .catch((err: unknown) => {
        this.loadError.set(err instanceof Error ? err.message : 'me');
        return null;
      })
      .finally(() => (this.loading = null));
    return this.loading;
  }

  has(permission: string): boolean {
    return this.permissions().has(permission);
  }

  hasAny(permissions: readonly string[] | undefined | null): boolean {
    if (!permissions || permissions.length === 0) return true;
    const granted = this.permissions();
    return permissions.some((p) => granted.has(p));
  }

  hasRole(...roles: string[]): boolean {
    const mine = this.roles();
    return roles.some((r) => mine.has(r));
  }
}

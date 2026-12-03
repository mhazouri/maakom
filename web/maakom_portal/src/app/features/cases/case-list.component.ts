import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Subject, debounceTime, filter, firstValueFrom, merge } from 'rxjs';
import { CaseListQuery, CasesApi, OperationsApi } from '../../core/api/cases.api';
import { ReferenceApi } from '../../core/api/common.api';
import {
  CasePriorityValues,
  CaseSummaryDto,
  EmergencyCaseStatusValues,
  GopStatusValues,
  InsuranceReferralStatusValues,
  PagedResult
} from '../../core/api/models';
import { P } from '../../core/auth/permissions';
import { SessionService } from '../../core/auth/session.service';
import { I18nService } from '../../core/i18n/i18n.service';
import { CaseChangedEvent, RealtimeService } from '../../core/realtime/realtime.service';
import { ToastService } from '../../core/ui/toast.service';
import { I18nPipesModule } from '../../shared/i18n-pipes';
import { PriorityBadgeComponent, SlaFlagComponent, StatusBadgeComponent } from '../../shared/ui/badges';
import { IconComponent } from '../../shared/ui/icon.component';
import { EmptyStateComponent, ErrorStateComponent, PagerComponent, SkeletonComponent } from '../../shared/ui/ui-kit';

export type CaseListMode = 'ops' | 'insurance' | 'embassy' | 'governance';

/** URL query parameters understood by the list (also used by dashboard drill-downs). */
const QUERY_KEYS = [
  'filter',
  'scope',
  'status',
  'priority',
  'country',
  'insurer',
  'unassigned',
  'mine',
  'sla',
  'evac',
  'referral',
  'gop',
  'coverage',
  'sort',
  'from',
  'to'
] as const;
type QueryKey = (typeof QUERY_KEYS)[number];
export type ListFilters = Partial<Record<QueryKey, string>>;

/** Translates URL filters to the API query. Pure, unit tested. */
export function toCaseQuery(f: ListFilters, skip: number, take: number): CaseListQuery {
  const yes = (v?: string) => (v === 'true' || v === '1' ? true : undefined);
  return {
    Filter: f.filter || undefined,
    Scope: (f.scope as CaseListQuery['Scope']) || (f.status ? 'all' : 'active'),
    Status: (f.status as CaseListQuery['Status']) || undefined,
    Priority: (f.priority as CaseListQuery['Priority']) || undefined,
    CountryCode: f.country || undefined,
    InsuranceCompanyId: f.insurer || undefined,
    Unassigned: yes(f.unassigned),
    AssignedToMe: yes(f.mine),
    SlaBreached: yes(f.sla),
    EvacuationActive: yes(f.evac),
    ReferralStatus: (f.referral as CaseListQuery['ReferralStatus']) || undefined,
    GopStatus: (f.gop as CaseListQuery['GopStatus']) || undefined,
    CoverageStatus: (f.coverage as CaseListQuery['CoverageStatus']) || undefined,
    From: f.from || undefined,
    To: f.to || undefined,
    Sorting: (f.sort as CaseListQuery['Sorting']) || undefined,
    SkipCount: skip,
    MaxResultCount: take
  };
}

interface QuickFilter {
  id: string;
  label: string;
  icon: string;
  params: ListFilters;
}

@Component({
  selector: 'mk-case-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    FormsModule,
    I18nPipesModule,
    IconComponent,
    StatusBadgeComponent,
    PriorityBadgeComponent,
    SlaFlagComponent,
    SkeletonComponent,
    EmptyStateComponent,
    ErrorStateComponent,
    PagerComponent
  ],
  templateUrl: './case-list.component.html',
  styleUrl: './case-list.component.scss'
})
export class CaseListComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(CasesApi);
  private readonly ops = inject(OperationsApi);
  private readonly ref = inject(ReferenceApi);
  private readonly realtime = inject(RealtimeService);
  private readonly toasts = inject(ToastService);
  protected readonly i18n = inject(I18nService);
  protected readonly session = inject(SessionService);

  protected readonly mode = signal<CaseListMode>((this.route.snapshot.data['mode'] as CaseListMode) ?? 'ops');
  protected readonly filters = signal<ListFilters>({});
  protected readonly skip = signal(0);
  protected readonly take = 25;
  protected readonly result = signal<PagedResult<CaseSummaryDto> | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly highlights = signal<Record<string, 'new' | 'changed'>>({});
  protected readonly newArrivals = signal<CaseChangedEvent[]>([]);
  protected readonly acking = signal<string | null>(null);
  protected searchText = '';

  protected readonly countries = toSignal(this.ref.countries(), { initialValue: [] });
  protected readonly insurers = toSignal(this.ref.insurers(), { initialValue: [] });
  protected readonly priorities = CasePriorityValues;
  protected readonly statuses = EmergencyCaseStatusValues;
  protected readonly referralStatuses = InsuranceReferralStatusValues;
  protected readonly gopStatuses = GopStatusValues;
  protected readonly canAck = computed(() => this.mode() === 'ops' && this.session.has(P.Cases.Acknowledge));
  protected readonly canCreate = computed(() =>
    this.mode() === 'embassy' ? this.session.has(P.Embassy.CreateCase) : this.mode() === 'ops' && this.session.has(P.Cases.Create)
  );
  protected readonly createLink = computed(() => (this.mode() === 'embassy' ? '/embassy/new-case' : '/operations/new-case'));

  protected readonly title = computed(() => `caseList.title.${this.mode()}`);
  protected readonly subtitle = computed(() => `caseList.subtitle.${this.mode()}`);
  protected readonly quickFilters = computed<QuickFilter[]>(() => {
    switch (this.mode()) {
      case 'ops':
        return [
          { id: 'active', label: 'caseList.quick.active', icon: 'inbox', params: {} },
          { id: 'new', label: 'caseList.quick.new', icon: 'siren', params: { status: 'New' } },
          { id: 'unassigned', label: 'caseList.quick.unassigned', icon: 'user', params: { unassigned: 'true' } },
          { id: 'mine', label: 'caseList.quick.mine', icon: 'check', params: { mine: 'true' } },
          { id: 'critical', label: 'caseList.quick.critical', icon: 'alert', params: { priority: 'Critical' } },
          { id: 'sla', label: 'caseList.quick.sla', icon: 'clock', params: { sla: 'true' } },
          { id: 'evac', label: 'caseList.quick.evac', icon: 'plane', params: { evac: 'true' } }
        ];
      case 'insurance':
        return [
          { id: 'active', label: 'caseList.quick.active', icon: 'inbox', params: {} },
          { id: 'awaitingAck', label: 'caseList.quick.awaitingAck', icon: 'clock', params: { referral: 'Referred' } },
          { id: 'awaitingDecision', label: 'caseList.quick.awaitingDecision', icon: 'scale', params: { referral: 'Acknowledged' } },
          { id: 'accepted', label: 'caseList.quick.accepted', icon: 'shieldCheck', params: { referral: 'Accepted' } },
          { id: 'gop', label: 'caseList.quick.gopRequested', icon: 'receipt', params: { gop: 'Requested' } },
          { id: 'evac', label: 'caseList.quick.evac', icon: 'plane', params: { evac: 'true' } }
        ];
      case 'embassy':
        return [
          { id: 'active', label: 'caseList.quick.active', icon: 'inbox', params: {} },
          { id: 'critical', label: 'caseList.quick.critical', icon: 'alert', params: { priority: 'Critical' } },
          { id: 'evac', label: 'caseList.quick.evac', icon: 'plane', params: { evac: 'true' } },
          { id: 'closed', label: 'caseList.quick.closed', icon: 'lock', params: { scope: 'closed' } }
        ];
      default:
        return [
          { id: 'active', label: 'caseList.quick.active', icon: 'inbox', params: {} },
          { id: 'all', label: 'caseList.quick.all', icon: 'folder', params: { scope: 'all' } },
          { id: 'critical', label: 'caseList.quick.critical', icon: 'alert', params: { priority: 'Critical' } },
          { id: 'sla', label: 'caseList.quick.sla', icon: 'clock', params: { sla: 'true' } },
          { id: 'closed', label: 'caseList.quick.closed', icon: 'lock', params: { scope: 'closed' } }
        ];
    }
  });
  protected readonly activeQuick = computed(() => {
    const f = this.filters();
    const keys = Object.keys(f).filter((k) => k !== 'sort' && k !== 'filter');
    return (
      this.quickFilters().find((q) => {
        const qk = Object.keys(q.params);
        return qk.length === keys.length && qk.every((k) => q.params[k as QueryKey] === f[k as QueryKey]);
      })?.id ?? null
    );
  });
  protected readonly hasAdvanced = computed(() => {
    const f = this.filters();
    return !!(f.country || f.status || f.insurer || f.from || f.to || f.coverage);
  });

  private readonly reload$ = new Subject<void>();

  constructor() {
    const destroyRef = inject(DestroyRef);
    this.route.queryParamMap.pipe(takeUntilDestroyed()).subscribe((q) => {
      const f: ListFilters = {};
      for (const k of QUERY_KEYS) {
        const v = q.get(k);
        if (v) f[k] = v;
      }
      this.filters.set(f);
      this.searchText = f.filter ?? '';
      this.skip.set(Number(q.get('skip') ?? 0) || 0);
      void this.load();
    });

    this.reload$.pipe(debounceTime(350), takeUntilDestroyed()).subscribe(() => void this.load(true));

    merge(this.realtime.caseChanged$, this.realtime.slaChanged$.pipe(filter(() => true)))
      .pipe(takeUntilDestroyed())
      .subscribe((e) => {
        if ('changeType' in e) this.onCaseChanged(e);
        this.reload$.next();
      });
    this.realtime.reconnected$.pipe(takeUntilDestroyed()).subscribe(() => this.reload$.next());
    destroyRef.onDestroy(() => this.reload$.complete());
  }

  private onCaseChanged(e: CaseChangedEvent): void {
    const kind = e.isNew ? 'new' : 'changed';
    this.highlights.update((h) => ({ ...h, [e.caseId]: h[e.caseId] === 'new' ? 'new' : kind }));
    setTimeout(
      () =>
        this.highlights.update((h) => {
          const { [e.caseId]: _, ...rest } = h;
          return rest;
        }),
      e.isNew ? 12000 : 3000
    );
    if (e.isNew) {
      this.newArrivals.update((l) => [e, ...l.filter((x) => x.caseId !== e.caseId)].slice(0, 3));
      setTimeout(() => this.newArrivals.update((l) => l.filter((x) => x.caseId !== e.caseId)), 15000);
    }
  }

  async load(silent = false): Promise<void> {
    if (!silent) this.loading.set(true);
    try {
      const r = await firstValueFrom(this.api.list(toCaseQuery(this.filters(), this.skip(), this.take)));
      this.result.set(r);
      this.failed.set(false);
    } catch {
      if (!this.result()) this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  protected setFilters(next: ListFilters, resetSkip = true): void {
    const params: Record<string, string | null> = {};
    for (const k of QUERY_KEYS) params[k] = next[k] || null;
    if (resetSkip) params['skip'] = null;
    void this.router.navigate([], { relativeTo: this.route, queryParams: params, replaceUrl: true });
  }

  protected patch(key: QueryKey, value: string | null | undefined): void {
    this.setFilters({ ...this.filters(), [key]: value || undefined });
  }

  protected applyQuick(q: QuickFilter): void {
    const f = this.filters();
    this.setFilters({ ...q.params, sort: f.sort, filter: f.filter });
  }

  protected search(): void {
    this.patch('filter', this.searchText.trim());
  }

  protected clear(): void {
    this.searchText = '';
    this.setFilters({});
  }

  protected page(skip: number): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: { skip: skip || null }, queryParamsHandling: 'merge', replaceUrl: true });
  }

  protected open(c: CaseSummaryDto): void {
    void this.router.navigate(['/cases', c.id]);
  }

  protected async quickAck(c: CaseSummaryDto, event: Event): Promise<void> {
    event.stopPropagation();
    this.acking.set(c.id);
    try {
      await firstValueFrom(this.ops.acknowledge(c.id));
      this.toasts.success(this.i18n.t('actions.acknowledged'), c.referenceNumber ?? undefined);
      await this.load(true);
    } catch {
      await this.load(true);
    } finally {
      this.acking.set(null);
    }
  }

  protected dismissArrival(id: string): void {
    this.newArrivals.update((l) => l.filter((x) => x.caseId !== id));
  }

  protected isOnPage(id: string): boolean {
    return !!this.result()?.items.some((c) => c.id === id);
  }
}

import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { debounceTime, firstValueFrom, merge } from 'rxjs';
import { DashboardApi, DashboardFilter } from '../../core/api/common.api';
import { KeyValueDto, OperationsDashboardDto } from '../../core/api/models';
import { BRAND } from '../../core/brand/brand';
import { I18nService } from '../../core/i18n/i18n.service';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { I18nPipesModule } from '../../shared/i18n-pipes';
import { IconComponent } from '../../shared/ui/icon.component';
import { ErrorStateComponent, KpiTileComponent } from '../../shared/ui/ui-kit';
import { ChartComponent } from '../../shared/viz/chart.component';
import { DashboardFiltersComponent, RangePreset } from '../../shared/viz/dashboard-filters.component';
import { MapComponent, MapMarker } from '../../shared/viz/map.component';

/** Label for a dashboard key/value (bilingual labels from the server, enum keys translated client-side). */
export function kvLabel(i18n: I18nService, kv: KeyValueDto, enumName?: string): string {
  if (enumName && kv.key) return i18n.enumLabel(enumName, kv.key);
  return i18n.pick(kv.labelEn, kv.labelAr) || kv.key || '—';
}

@Component({
  selector: 'mk-operations-dashboard',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, KpiTileComponent, ErrorStateComponent, ChartComponent, MapComponent, DashboardFiltersComponent, RouterLink],
  templateUrl: './operations-dashboard.component.html'
})
export class OperationsDashboardComponent {
  private readonly api = inject(DashboardApi);
  private readonly router = inject(Router);
  private readonly realtime = inject(RealtimeService);
  protected readonly i18n = inject(I18nService);
  protected readonly brand = inject(BRAND);

  protected readonly filter = signal<DashboardFilter>({});
  protected readonly preset = signal<RangePreset>('all');
  protected readonly data = signal<OperationsDashboardDto | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);

  protected readonly byCountry = computed(() => this.series(this.data()?.byCountry));
  protected readonly byInsurer = computed(() => this.series(this.data()?.byInsurer));
  protected readonly byCategory = computed(() => this.series(this.data()?.byCategory, 'EmergencyCategory'));
  protected readonly byPriority = computed(() => this.series(this.orderBy(this.data()?.byPriority, ['Critical', 'High', 'Medium', 'Low']), 'CasePriority'));
  protected readonly byStatus = computed(() =>
    this.series(this.orderBy(this.data()?.byStatus, ['New', 'Acknowledged', 'Assigned', 'InProgress', 'Resolved', 'Closed', 'Cancelled']), 'EmergencyCaseStatus')
  );
  protected readonly trend = computed(() => {
    const t = this.data()?.trend ?? [];
    return {
      labels: t.map((p) => this.i18n.formatDate(p.date + 'T12:00:00Z', 'dayMonth')),
      series: [
        { label: this.i18n.t('dashboard.newCases'), data: t.map((p) => p.newCases) },
        { label: this.i18n.t('dashboard.resolved'), data: t.map((p) => p.resolved) },
        { label: this.i18n.t('dashboard.slaBreaches'), data: t.map((p) => p.slaBreaches) }
      ]
    };
  });
  protected readonly markers = computed<MapMarker[]>(() =>
    (this.data()?.mapCases ?? [])
      .filter((c) => c.latitude != null && c.longitude != null)
      .map((c) => ({
        id: c.id,
        lat: c.latitude!,
        lng: c.longitude!,
        label: `${c.referenceNumber} · ${this.i18n.enumLabel('CasePriority', c.priority)}`,
        sublabel: `${c.patientDisplayName ?? ''} — ${this.i18n.bi(c, 'countryName')}${c.city ? ', ' + c.city : ''}`,
        tone: c.priority === 'Critical' ? 'critical' : c.priority === 'High' ? 'high' : 'normal',
        countryCode: c.countryCode,
        countryName: this.i18n.bi(c, 'countryName')
      }))
  );

  constructor() {
    effect(() => {
      this.filter();
      untracked(() => void this.load());
    });
    merge(this.realtime.caseChanged$, this.realtime.slaChanged$, this.realtime.reconnected$)
      .pipe(debounceTime(2000), takeUntilDestroyed())
      .subscribe(() => void this.load(true));
  }

  async load(silent = false): Promise<void> {
    if (!silent) this.loading.set(true);
    try {
      this.data.set(await firstValueFrom(this.api.operations(this.filter())));
      this.failed.set(false);
    } catch {
      if (!this.data()) this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  private orderBy(list: KeyValueDto[] | undefined, order: string[]): KeyValueDto[] {
    return [...(list ?? [])].sort((a, b) => order.indexOf(a.key ?? '') - order.indexOf(b.key ?? ''));
  }

  private series(list: KeyValueDto[] | undefined, enumName?: string) {
    const items = list ?? [];
    return {
      keys: items.map((x) => x.key ?? ''),
      labels: items.map((x) => kvLabel(this.i18n, x, enumName)),
      series: [{ label: this.i18n.t('dashboard.cases'), data: items.map((x) => x.value) }]
    };
  }

  /** Drill-down: open the live inbox with the matching filter (plus the dashboard's own filters). */
  protected drill(params: Record<string, string | undefined>): void {
    const f = this.filter();
    const query: Record<string, string> = {};
    if (f.CountryCode) query['country'] = f.CountryCode;
    if (f.InsuranceCompanyId) query['insurer'] = f.InsuranceCompanyId;
    if (f.Priority) query['priority'] = f.Priority;
    if (f.Status) query['status'] = f.Status;
    if (f.From) query['from'] = f.From;
    if (f.To) query['to'] = f.To;
    for (const [k, v] of Object.entries(params)) if (v) query[k] = v;
    void this.router.navigate(['/operations/inbox'], { queryParams: query });
  }

  protected drillKey(kind: 'country' | 'insurer' | 'priority' | 'status', keys: string[], index: number): void {
    const key = keys[index];
    if (key) this.drill({ [kind]: key, ...(kind === 'status' ? { scope: 'all' } : {}) });
  }

  protected openCase(id: string): void {
    void this.router.navigate(['/cases', id]);
  }
}

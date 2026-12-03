import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { DashboardApi, DashboardFilter, GovernanceApi } from '../../core/api/common.api';
import { GovernanceDashboardDto, KeyValueDto } from '../../core/api/models';
import { P } from '../../core/auth/permissions';
import { SessionService } from '../../core/auth/session.service';
import { I18nService } from '../../core/i18n/i18n.service';
import { DownloadService } from '../../core/ui/download.service';
import { I18nPipesModule } from '../../shared/i18n-pipes';
import { IconComponent } from '../../shared/ui/icon.component';
import { ErrorStateComponent, KpiTileComponent } from '../../shared/ui/ui-kit';
import { ChartComponent } from '../../shared/viz/chart.component';
import { DashboardFiltersComponent, RangePreset } from '../../shared/viz/dashboard-filters.component';
import { kvLabel } from '../operations/operations-dashboard.component';

@Component({
  selector: 'mk-governance-dashboard',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, KpiTileComponent, ErrorStateComponent, ChartComponent, DashboardFiltersComponent, RouterLink],
  templateUrl: './governance-dashboard.component.html',
  styles: `
    .meter {
      display: flex;
      align-items: center;
      gap: 10px;
      min-width: 160px;
    }
    .meter .bar {
      flex: 1;
    }
  `
})
export class GovernanceDashboardComponent {
  private readonly api = inject(DashboardApi);
  private readonly gov = inject(GovernanceApi);
  private readonly downloads = inject(DownloadService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly session = inject(SessionService);

  protected readonly filter = signal<DashboardFilter>({});
  protected readonly preset = signal<RangePreset>('all');
  protected readonly data = signal<GovernanceDashboardDto | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly downloading = signal<string | null>(null);
  protected readonly canReport = computed(() => this.session.has(P.Governance.Reports));

  protected readonly byCountry = computed(() => this.series(this.data()?.byCountry));
  protected readonly byInsurer = computed(() => this.series(this.data()?.byInsurer));
  protected readonly byCategory = computed(() => this.series(this.data()?.byCategory, 'EmergencyCategory'));
  protected readonly byStatus = computed(() => this.series(this.data()?.byStatus, 'EmergencyCaseStatus'));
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

  constructor() {
    effect(() => {
      this.filter();
      untracked(() => void this.load());
    });
  }

  async load(): Promise<void> {
    this.loading.set(true);
    try {
      this.data.set(await firstValueFrom(this.api.governance(this.filter())));
      this.failed.set(false);
    } catch {
      if (!this.data()) this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  private series(list: KeyValueDto[] | undefined, enumName?: string) {
    const items = list ?? [];
    return {
      keys: items.map((x) => x.key ?? ''),
      labels: items.map((x) => kvLabel(this.i18n, x, enumName)),
      series: [{ label: this.i18n.t('dashboard.cases'), data: items.map((x) => x.value) }]
    };
  }

  protected drill(kind: 'country' | 'insurer' | 'status', keys: string[], index: number): void {
    const key = keys[index];
    if (!key) return;
    void this.router.navigate(['/governance/cases'], { queryParams: { [kind]: key, scope: 'all' } });
  }

  protected complianceTone(pct: number): string {
    return pct >= 90 ? '' : pct >= 70 ? 'tone-warning' : 'tone-danger';
  }

  protected async downloadPdf(): Promise<void> {
    this.downloading.set('pdf');
    try {
      await this.downloads.download(this.gov.pdfReportUrl(this.filter()), `maakom-governance-report-${new Date().toISOString().slice(0, 10)}.pdf`);
    } catch {
      /* toast shown */
    } finally {
      this.downloading.set(null);
    }
  }
}

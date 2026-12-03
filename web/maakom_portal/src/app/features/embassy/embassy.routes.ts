import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { Router, RouterLink, Routes } from '@angular/router';
import { debounceTime, firstValueFrom, merge } from 'rxjs';
import { EmbassyApi } from '../../core/api/cases.api';
import { ReferenceApi } from '../../core/api/common.api';
import { EmbassyDashboardDto } from '../../core/api/models';
import { P } from '../../core/auth/permissions';
import { I18nService } from '../../core/i18n/i18n.service';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { I18nPipesModule } from '../../shared/i18n-pipes';
import { IconComponent } from '../../shared/ui/icon.component';
import { ErrorStateComponent, KpiTileComponent } from '../../shared/ui/ui-kit';

@Component({
  selector: 'mk-embassy-dashboard',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, KpiTileComponent, ErrorStateComponent, RouterLink],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="building" />{{ 'nav.sections.embassy' | t }}</span>
          <h1>{{ data() ? (data()! | bi: 'embassyName') : ('embDashboard.title' | t) }}</h1>
          <p class="subtitle">{{ 'embDashboard.subtitle' | t }}</p>
        </div>
        <div class="actions">
          <a class="btn" routerLink="/embassy/cases"><mk-icon name="folder" />{{ 'nav.jurisdictionCases' | t }}</a>
          <a class="btn btn-primary" routerLink="/embassy/new-case" data-testid="embassy-new-case"><mk-icon name="plus" />{{ 'nav.registerCase' | t }}</a>
        </div>
      </header>
      @if (failed()) {
        <div class="card"><mk-error-state (retry)="load()" /></div>
      } @else {
        @let d = data();
        <div class="card card-pad mb-2 juris">
          <span class="section-title">{{ 'embDashboard.jurisdiction' | t }}</span>
          <div class="chips">
            @for (cc of d?.jurisdiction ?? []; track cc) {
              <span class="chip"><mk-icon name="globe" />{{ countryName(cc) }} <span class="count">{{ cc }}</span></span>
            }
          </div>
        </div>
        <section class="grid grid-kpi" data-testid="embassy-kpis">
          <mk-kpi [hero]="true" [label]="'kpi.active' | t" [value]="d?.activeCases" icon="inbox" [clickable]="true" (activate)="drill({})" [loading]="!d" />
          <mk-kpi [label]="'kpi.critical' | t" [value]="d?.criticalCases" icon="alert" tone="danger" [clickable]="true" (activate)="drill({ priority: 'Critical' })" [loading]="!d" />
          <mk-kpi [label]="'kpi.createdByEmbassy' | t" [value]="d?.createdByEmbassy" icon="building" tone="info" [loading]="!d" />
          <mk-kpi [label]="'kpi.unidentified' | t" [value]="d?.unidentifiedPatients" icon="idCard" tone="violet" [loading]="!d" />
          <mk-kpi [label]="'kpi.activeEvacuations' | t" [value]="d?.activeEvacuations" icon="plane" tone="violet" [clickable]="true" (activate)="drill({ evac: 'true' })" [loading]="!d" />
        </section>
        <div class="callout tone-brand mt-3"><mk-icon name="info" /><p>{{ 'embDashboard.scopeNote' | t }}</p></div>
      }
    </div>
  `
})
export class EmbassyDashboardComponent {
  private readonly api = inject(EmbassyApi);
  private readonly router = inject(Router);
  private readonly i18n = inject(I18nService);
  private readonly countries = toSignal(inject(ReferenceApi).countries(), { initialValue: [] });
  protected readonly data = signal<EmbassyDashboardDto | null>(null);
  protected readonly failed = signal(false);

  constructor() {
    void this.load();
    const rt = inject(RealtimeService);
    merge(rt.caseChanged$, rt.reconnected$)
      .pipe(debounceTime(2000), takeUntilDestroyed())
      .subscribe(() => void this.load());
  }

  async load(): Promise<void> {
    try {
      this.data.set(await firstValueFrom(this.api.dashboard()));
      this.failed.set(false);
    } catch {
      if (!this.data()) this.failed.set(true);
    }
  }

  protected countryName(code: string): string {
    const c = this.countries().find((x) => x.code === code);
    return c ? this.i18n.bi(c, 'name') : code;
  }

  protected drill(q: Record<string, string>): void {
    void this.router.navigate(['/embassy/cases'], { queryParams: q });
  }
}

export const EMBASSY_ROUTES: Routes = [
  { path: '', pathMatch: 'full', data: { permissions: [P.Dashboards.Embassy] }, component: EmbassyDashboardComponent, title: "Embassy · MA'AKOM" },
  {
    path: 'cases',
    data: { mode: 'embassy' },
    loadComponent: () => import('../cases/case-list.component').then((m) => m.CaseListComponent),
    title: "Jurisdiction cases · MA'AKOM"
  },
  {
    path: 'new-case',
    data: { mode: 'embassy', permissions: [P.Embassy.CreateCase] },
    loadComponent: () => import('../cases/case-create.component').then((m) => m.CaseCreateComponent),
    title: "Register case · MA'AKOM"
  }
];

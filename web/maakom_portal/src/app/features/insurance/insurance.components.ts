import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { debounceTime, firstValueFrom, merge } from 'rxjs';
import { DashboardApi } from '../../core/api/common.api';
import { GopDto, GopStatusValues, InsuranceDashboardDto, PagedResult } from '../../core/api/models';
import { PartnerApi } from '../../core/api/partner.api';
import { I18nService } from '../../core/i18n/i18n.service';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { DownloadService } from '../../core/ui/download.service';
import { I18nPipesModule } from '../../shared/i18n-pipes';
import { StatusBadgeComponent } from '../../shared/ui/badges';
import { IconComponent } from '../../shared/ui/icon.component';
import { EmptyStateComponent, ErrorStateComponent, KpiTileComponent, PagerComponent, SkeletonComponent } from '../../shared/ui/ui-kit';
import { ChartComponent } from '../../shared/viz/chart.component';
import { kvLabel } from '../operations/operations-dashboard.component';

@Component({
  selector: 'mk-insurance-dashboard',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, KpiTileComponent, ErrorStateComponent, ChartComponent, RouterLink],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="shield" />{{ 'nav.sections.insurance' | t }}</span>
          <h1>{{ data() ? (data()! | bi: 'insurerName') : ('insDashboard.title' | t) }}</h1>
          <p class="subtitle">{{ 'insDashboard.subtitle' | t }}</p>
        </div>
        <div class="actions">
          <button type="button" class="btn" (click)="load()"><mk-icon name="refresh" />{{ 'common.refresh' | t }}</button>
          <a class="btn btn-primary" routerLink="/insurance/cases"><mk-icon name="folder" />{{ 'nav.assignedCases' | t }}</a>
        </div>
      </header>
      @if (failed()) {
        <div class="card"><mk-error-state (retry)="load()" /></div>
      } @else {
        @let d = data();
        <section class="grid grid-kpi" data-testid="insurance-kpis">
          <mk-kpi [hero]="true" [label]="'kpi.awaitingAck' | t" [value]="d?.awaitingAcknowledgement" icon="clock" [clickable]="true" (activate)="drill({ referral: 'Referred' })" [loading]="!d" [hint]="'kpi.awaitingAckHint' | t" />
          <mk-kpi [label]="'kpi.awaitingDecision' | t" [value]="d?.awaitingDecision" icon="scale" tone="warning" [clickable]="true" (activate)="drill({ referral: 'Acknowledged' })" [loading]="!d" />
          <mk-kpi [label]="'kpi.accepted' | t" [value]="d?.accepted" icon="shieldCheck" tone="success" [clickable]="true" (activate)="drill({ referral: 'Accepted' })" [loading]="!d" />
          <mk-kpi [label]="'kpi.gopPending' | t" [value]="d?.gopPending" icon="receipt" tone="warning" [clickable]="true" (activate)="drill({ gop: 'Requested' })" [loading]="!d" />
          <mk-kpi [label]="'kpi.gopIssued' | t" [value]="d?.gopIssued" icon="receipt" tone="success" [loading]="!d" />
          <mk-kpi [label]="'kpi.activeEvacuations' | t" [value]="d?.activeEvacuations" icon="plane" tone="violet" [clickable]="true" (activate)="drill({ evac: 'true' })" [loading]="!d" />
          <mk-kpi [label]="'kpi.slaBreaches' | t" [value]="d?.slaBreaches" icon="clock" tone="danger" [loading]="!d" [hint]="'kpi.insurerSlaHint' | t" />
        </section>
        <section class="grid grid-2 mt-3">
          <div class="card">
            <div class="card-head"><h2><mk-icon name="currency" />{{ 'insDashboard.gopByCurrency' | t }}</h2></div>
            <div class="card-body">
              <p class="callout"><mk-icon name="info" />{{ 'gop.perCurrencyNote' | t }}</p>
              <table class="table compact mt-1">
                <thead>
                  <tr>
                    <th>{{ 'fields.currency' | t }}</th>
                    <th class="num">{{ 'gop.count' | t }}</th>
                    <th class="num">{{ 'gop.total' | t }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (c of d?.gopIssuedByCurrency ?? []; track c.currency) {
                    <tr>
                      <td><span class="badge tone-outline">{{ c.currency }}</span></td>
                      <td class="num tabular">{{ c.count }}</td>
                      <td class="num tabular strong">{{ c.amount | money: c.currency }}</td>
                    </tr>
                  } @empty {
                    <tr>
                      <td colspan="3" class="muted">{{ 'gop.noneIssued' | t }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </div>
          <div class="card">
            <div class="card-head"><h2>{{ 'dashboard.byCountry' | t }}</h2></div>
            <div class="card-body">
              <mk-chart [labels]="byCountry().labels" [series]="byCountry().series" [clickable]="true" (segmentClick)="drill({ country: byCountry().keys[$event] })" [ariaLabel]="'dashboard.byCountry' | t" />
            </div>
          </div>
        </section>
      }
    </div>
  `
})
export class InsuranceDashboardComponent {
  private readonly api = inject(DashboardApi);
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly data = signal<InsuranceDashboardDto | null>(null);
  protected readonly failed = signal(false);
  protected readonly byCountry = computed(() => {
    const l = this.data()?.byCountry ?? [];
    return { keys: l.map((x) => x.key ?? ''), labels: l.map((x) => kvLabel(this.i18n, x)), series: [{ label: this.i18n.t('dashboard.cases'), data: l.map((x) => x.value) }] };
  });

  constructor() {
    void this.load();
    const rt = inject(RealtimeService);
    merge(rt.caseChanged$, rt.slaChanged$, rt.reconnected$)
      .pipe(debounceTime(2000), takeUntilDestroyed())
      .subscribe(() => void this.load());
  }

  async load(): Promise<void> {
    try {
      this.data.set(await firstValueFrom(this.api.insurance()));
      this.failed.set(false);
    } catch {
      if (!this.data()) this.failed.set(true);
    }
  }

  protected drill(q: Record<string, string | undefined>): void {
    void this.router.navigate(['/insurance/cases'], { queryParams: q });
  }
}

/** GOP register (scope-filtered by the server) with demo PDF download (server watermarks every PDF). */
@Component({
  selector: 'mk-gop-register',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, StatusBadgeComponent, RouterLink, SkeletonComponent, EmptyStateComponent, ErrorStateComponent, PagerComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="receipt" />{{ 'nav.sections.insurance' | t }}</span>
          <h1>{{ 'nav.gopRegister' | t }}</h1>
          <p class="subtitle">{{ 'gop.registerSubtitle' | t }}</p>
        </div>
        <div class="actions">
          <label class="sr-only" for="gop-status">{{ 'fields.status' | t }}</label>
          <select id="gop-status" class="select" (change)="setStatus($any($event.target).value)">
            <option value="">{{ 'common.allStatuses' | t }}</option>
            @for (s of statuses; track s) {
              <option [value]="s">{{ s | enum: 'GopStatus' }}</option>
            }
          </select>
        </div>
      </header>
      <div class="callout tone-warning mb-2"><mk-icon name="info" /><p>{{ 'gop.demoWatermark' | t }}</p></div>
      <div class="card flush">
        @if (loading() && !result()) {
          <mk-skeleton [rows]="6" />
        } @else if (failed()) {
          <mk-error-state (retry)="load()" />
        } @else if (result(); as r) {
          @if (!r.items.length) {
            <mk-empty icon="receipt" [title]="'gop.empty' | t" />
          } @else {
            <div class="table-wrap">
              <table class="table" data-testid="gop-table">
                <thead>
                  <tr>
                    <th>{{ 'fields.reference' | t }}</th>
                    <th>{{ 'fields.case' | t }}</th>
                    <th>{{ 'fields.status' | t }}</th>
                    <th>{{ 'fields.insurer' | t }}</th>
                    <th>{{ 'fields.hospital' | t }}</th>
                    <th class="num">{{ 'fields.requestedAmount' | t }}</th>
                    <th class="num">{{ 'fields.approvedAmount' | t }}</th>
                    <th>{{ 'gop.issued' | t }}</th>
                    <th>{{ 'gop.validUntil' | t }}</th>
                    <th class="actions-cell"><span class="sr-only">{{ 'common.actions' | t }}</span></th>
                  </tr>
                </thead>
                <tbody>
                  @for (g of r.items; track g.id) {
                    <tr>
                      <td>
                        <span class="ref">{{ g.reference }}</span>
                        @if (g.isDemonstration) {
                          <br /><span class="badge tone-warning">{{ 'common.demo' | t }}</span>
                        }
                      </td>
                      <td><a class="ref" [routerLink]="['/cases', g.caseId]">{{ g.caseReference }}</a></td>
                      <td><mk-status enumName="GopStatus" [value]="g.status" /></td>
                      <td>{{ g.insurerName }}</td>
                      <td>{{ g.hospitalName }}</td>
                      <td class="num tabular">{{ g.requestedAmount | money: g.currency }}</td>
                      <td class="num tabular strong">{{ g.approvedAmount | money: g.currency }}</td>
                      <td>
                        {{ g.issueDate | dt: 'date' }}
                        @if (g.issuedByName) {
                          <br /><small class="subtle">{{ g.issuedByName }}</small>
                        }
                      </td>
                      <td>{{ g.validUntil | dt: 'date' }}</td>
                      <td class="actions-cell">
                        @if (g.status === 'Issued' || g.documentAttachmentId) {
                          <button type="button" class="btn btn-sm" (click)="download(g)" [disabled]="downloading() === g.id">
                            @if (downloading() === g.id) {
                              <span class="spinner"></span>
                            } @else {
                              <mk-icon name="download" />
                            }
                            PDF
                          </button>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            <mk-pager [total]="r.totalCount" [skip]="skip()" [take]="take" (pageChange)="skip.set($event); load()" />
          }
        }
      </div>
    </div>
  `
})
export class GopRegisterComponent {
  private readonly api = inject(PartnerApi);
  private readonly downloads = inject(DownloadService);
  protected readonly statuses = GopStatusValues.filter((s) => s !== 'NotRequired');
  protected readonly result = signal<PagedResult<GopDto> | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly downloading = signal<string | null>(null);
  protected readonly skip = signal(0);
  protected readonly take = 25;
  private status = '';

  constructor() {
    void this.load();
    inject(RealtimeService)
      .caseChanged$.pipe(debounceTime(1500), takeUntilDestroyed())
      .subscribe(() => void this.load());
  }

  setStatus(s: string): void {
    this.status = s;
    this.skip.set(0);
    void this.load();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    try {
      this.result.set(await firstValueFrom(this.api.gops({ SkipCount: this.skip(), MaxResultCount: this.take, status: this.status || undefined })));
      this.failed.set(false);
    } catch {
      if (!this.result()) this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  async download(g: GopDto): Promise<void> {
    this.downloading.set(g.id);
    try {
      await this.downloads.download(this.api.gopPdfUrl(g.id), `GOP-${g.reference ?? g.id}.pdf`);
    } catch {
      /* toast shown */
    } finally {
      this.downloading.set(null);
    }
  }
}

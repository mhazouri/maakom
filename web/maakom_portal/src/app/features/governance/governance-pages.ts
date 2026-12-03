import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ExceptionalApi, OperationsApi } from '../../core/api/cases.api';
import { CsvReportType, DashboardFilter, DocumentsApi, GovernanceApi } from '../../core/api/common.api';
import { AuditEntryDto, EscalationDto, ExceptionalRequestDto, ExceptionalRequestStatusValues, PagedResult } from '../../core/api/models';
import { P } from '../../core/auth/permissions';
import { SessionService } from '../../core/auth/session.service';
import { I18nService } from '../../core/i18n/i18n.service';
import { DownloadService } from '../../core/ui/download.service';
import { ToastService } from '../../core/ui/toast.service';
import { DialogService } from '../../shared/dialog/dialog.service';
import { I18nPipesModule } from '../../shared/i18n-pipes';
import { StatusBadgeComponent } from '../../shared/ui/badges';
import { IconComponent } from '../../shared/ui/icon.component';
import { EmptyStateComponent, ErrorStateComponent, PagerComponent, SkeletonComponent } from '../../shared/ui/ui-kit';
import { DashboardFiltersComponent, RangePreset } from '../../shared/viz/dashboard-filters.component';

const PAGE = 25;

// ───────────────────────────── Exceptional coverage ─────────────────────────────

/** Detail drawer for one exceptional coverage request (start review / approve / reject). */
@Component({
  selector: 'mk-exceptional-detail',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, StatusBadgeComponent, RouterLink],
  template: `
    @let x = item();
    <div class="drawer" role="dialog" aria-labelledby="ex-title" data-testid="exceptional-detail">
      <header class="drawer-head">
        <div>
          <span class="ref">{{ x.reference }}</span>
          <h2 id="ex-title">{{ 'exceptional.request' | t }}</h2>
          <mk-status enumName="ExceptionalRequestStatus" [value]="x.status" [large]="true" />
        </div>
        <button type="button" class="icon-btn" (click)="ref.close(changed())" [attr.aria-label]="'common.close' | t"><mk-icon name="x" /></button>
      </header>
      <div class="drawer-body stack">
        <div class="callout tone-warning"><mk-icon name="info" /><p>{{ 'exceptional.fundingNotice' | t }}</p></div>
        <dl class="dl">
          <dt>{{ 'fields.case' | t }}</dt>
          <dd><a class="ref" [routerLink]="['/cases', x.caseId]" (click)="ref.close(changed())">{{ x.caseReference }}</a></dd>
          <dt>{{ 'case.patient' | t }}</dt>
          <dd>{{ x.patientDisplayName }} <span class="badge tone-outline">{{ x.countryCode }}</span></dd>
          <dt>{{ 'exceptional.requestedBy' | t }}</dt>
          <dd>{{ x.requestedByName }} · {{ x.submittedAt | dt: 'medium' }}</dd>
          <dt>{{ 'fields.reason' | t }}</dt>
          <dd class="pre">{{ x.reason }}</dd>
          <dt>{{ 'fields.justification' | t }}</dt>
          <dd class="pre">{{ x.justification }}</dd>
          <dt>{{ 'case.coverageDecision' | t }}</dt>
          <dd>{{ x.coverageDecisionReason || '—' }}</dd>
          <dt>{{ 'fields.estimatedAmount' | t }}</dt>
          <dd class="tabular">{{ x.estimatedAmount | money: x.currency }}</dd>
          @if (x.decidedAt) {
            <dt>{{ 'exceptional.decision' | t }}</dt>
            <dd>
              {{ x.reviewerName }} · {{ x.decidedAt | dt: 'medium' }}<br />
              <span class="pre">{{ x.decisionReason }}</span>
            </dd>
            @if (x.approvedAmount != null) {
              <dt>{{ 'fields.approvedAmount' | t }}</dt>
              <dd class="tabular strong">{{ x.approvedAmount | money: x.currency }}</dd>
            }
            @if (x.financialAuthorizationReference) {
              <dt>{{ 'exceptional.authorisationRef' | t }}</dt>
              <dd class="mono ltr">{{ x.financialAuthorizationReference }}</dd>
            }
            @if (x.fundingSource) {
              <dt>{{ 'exceptional.fundingSource' | t }}</dt>
              <dd>{{ x.fundingSource }}</dd>
            }
          }
        </dl>
        <div>
          <h3 class="section-title">{{ 'fields.supportingDocuments' | t }}</h3>
          <ul class="list-plain">
            @for (a of x.supportingDocuments; track a.id) {
              <li class="row-between">
                <span><mk-icon name="file" /> {{ a.fileName }} <small class="subtle">({{ a.category | enum: 'AttachmentCategory' }})</small></span>
                <button type="button" class="btn btn-sm" (click)="download(a.id, a.fileName)"><mk-icon name="download" />{{ 'common.download' | t }}</button>
              </li>
            } @empty {
              <li class="muted">{{ 'common.none' | t }}</li>
            }
          </ul>
        </div>
      </div>
      @if (canReview() && (x.status === 'Submitted' || x.status === 'UnderReview')) {
        <footer class="drawer-foot">
          @if (x.status === 'Submitted') {
            <button type="button" class="btn" (click)="startReview()" [disabled]="busy()"><mk-icon name="eye" />{{ 'exceptional.startReview' | t }}</button>
          }
          <button type="button" class="btn btn-danger" (click)="decide(false)" [disabled]="busy()" data-testid="exceptional-reject"><mk-icon name="x" />{{ 'exceptional.reject' | t }}</button>
          <button type="button" class="btn btn-primary" (click)="decide(true)" [disabled]="busy()" data-testid="exceptional-approve"><mk-icon name="check" />{{ 'exceptional.approve' | t }}</button>
        </footer>
      }
    </div>
  `
})
export class ExceptionalDetailComponent {
  protected readonly ref = inject<DialogRef<boolean>>(DialogRef);
  private readonly data = inject<{ item: ExceptionalRequestDto }>(DIALOG_DATA);
  private readonly api = inject(ExceptionalApi);
  private readonly docs = inject(DocumentsApi);
  private readonly downloads = inject(DownloadService);
  private readonly dialogs = inject(DialogService);
  private readonly i18n = inject(I18nService);
  private readonly toasts = inject(ToastService);
  private readonly session = inject(SessionService);
  protected readonly item = signal(this.data.item);
  protected readonly busy = signal(false);
  protected readonly changed = signal(false);
  protected readonly canReview = computed(() => this.session.has(P.Exceptional.Review));

  constructor() {
    void firstValueFrom(this.api.get(this.data.item.id))
      .then((x) => this.item.set(x))
      .catch(() => undefined);
  }

  async startReview(): Promise<void> {
    this.busy.set(true);
    try {
      this.item.set(await firstValueFrom(this.api.startReview(this.item().id)));
      this.changed.set(true);
      this.toasts.success(this.i18n.t('exceptional.reviewStarted'));
    } catch {
      /* toast shown */
    } finally {
      this.busy.set(false);
    }
  }

  async decide(approve: boolean): Promise<void> {
    const x = this.item();
    const result = await this.dialogs.form<ExceptionalRequestDto>({
      title: this.i18n.t(approve ? 'exceptional.approve' : 'exceptional.reject'),
      icon: approve ? 'check' : 'x',
      tone: approve ? 'brand' : 'danger',
      notice: this.i18n.t('exceptional.fundingNotice'),
      noticeTone: 'warning',
      testId: 'exceptional-decision',
      fields: [
        { key: 'decisionReason', label: this.i18n.t('fields.reason'), type: 'textarea', required: true, minLength: 3 },
        ...(approve
          ? [
              { key: 'approvedAmount', label: `${this.i18n.t('fields.approvedAmount')} (${x.currency ?? ''})`, type: 'number' as const, min: 0, value: x.estimatedAmount ?? '' },
              { key: 'financialAuthorizationReference', label: this.i18n.t('exceptional.authorisationRef'), type: 'text' as const, required: true, dir: 'ltr' as const },
              { key: 'fundingSource', label: this.i18n.t('exceptional.fundingSource'), type: 'text' as const, required: true }
            ]
          : [])
      ],
      submit: (v) => this.api.decide(x.id, { approve, ...v } as never)
    });
    if (result) {
      this.item.set(result);
      this.changed.set(true);
      this.toasts.success(this.i18n.t(approve ? 'exceptional.approved' : 'exceptional.rejected'));
    }
  }

  download(id: string, name?: string | null): void {
    void this.downloads.download(this.docs.downloadUrl(id), name ?? 'document');
  }
}

@Component({
  selector: 'mk-exceptional-queue',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, StatusBadgeComponent, RouterLink, SkeletonComponent, EmptyStateComponent, ErrorStateComponent, PagerComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="scale" />{{ 'nav.sections.governance' | t }}</span>
          <h1>{{ 'nav.exceptional' | t }}</h1>
          <p class="subtitle">{{ 'exceptional.subtitle' | t }}</p>
        </div>
        <div class="actions">
          <div class="pill-tabs" role="tablist">
            @for (s of statuses; track s) {
              <button type="button" role="tab" [attr.aria-selected]="status() === s" (click)="setStatus(s)">{{ s ? (s | enum: 'ExceptionalRequestStatus') : ('common.all' | t) }}</button>
            }
          </div>
        </div>
      </header>
      <div class="callout tone-warning mb-2"><mk-icon name="info" /><p>{{ 'exceptional.fundingNotice' | t }}</p></div>
      <div class="card flush">
        @if (loading() && !result()) {
          <mk-skeleton [rows]="5" />
        } @else if (failed()) {
          <mk-error-state (retry)="load()" />
        } @else if (result(); as r) {
          @if (!r.items.length) {
            <mk-empty icon="scale" [title]="'exceptional.empty' | t" />
          } @else {
            <div class="table-wrap">
              <table class="table" data-testid="exceptional-table">
                <thead>
                  <tr>
                    <th>{{ 'fields.reference' | t }}</th>
                    <th>{{ 'fields.case' | t }}</th>
                    <th>{{ 'case.patient' | t }}</th>
                    <th>{{ 'fields.reason' | t }}</th>
                    <th class="num">{{ 'fields.estimatedAmount' | t }}</th>
                    <th>{{ 'exceptional.submitted' | t }}</th>
                    <th>{{ 'fields.status' | t }}</th>
                    <th class="actions-cell"><span class="sr-only">{{ 'common.actions' | t }}</span></th>
                  </tr>
                </thead>
                <tbody>
                  @for (x of r.items; track x.id) {
                    <tr class="clickable" (click)="open(x)">
                      <td><span class="ref">{{ x.reference }}</span></td>
                      <td><a class="ref" [routerLink]="['/cases', x.caseId]" (click)="$event.stopPropagation()">{{ x.caseReference }}</a></td>
                      <td>{{ x.patientDisplayName }} <span class="badge tone-outline">{{ x.countryCode }}</span></td>
                      <td class="truncate" style="max-width: 280px">{{ x.reason }}</td>
                      <td class="num tabular">{{ x.estimatedAmount | money: x.currency }}</td>
                      <td>{{ x.submittedAt | dt: 'short' }}<br /><small class="subtle">{{ x.requestedByName }}</small></td>
                      <td><mk-status enumName="ExceptionalRequestStatus" [value]="x.status" /></td>
                      <td class="actions-cell">
                        <button type="button" class="btn btn-sm" (click)="open(x); $event.stopPropagation()"><mk-icon name="eye" />{{ 'common.review' | t }}</button>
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
export class ExceptionalQueueComponent {
  private readonly api = inject(ExceptionalApi);
  private readonly dialogs = inject(DialogService);
  protected readonly statuses = ['', ...ExceptionalRequestStatusValues];
  protected readonly status = signal('Submitted');
  protected readonly result = signal<PagedResult<ExceptionalRequestDto> | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly skip = signal(0);
  protected readonly take = PAGE;

  constructor() {
    void this.load();
  }

  setStatus(s: string): void {
    this.status.set(s);
    this.skip.set(0);
    void this.load();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    try {
      this.result.set(await firstValueFrom(this.api.list({ SkipCount: this.skip(), MaxResultCount: this.take, status: this.status() || undefined })));
      this.failed.set(false);
    } catch {
      if (!this.result()) this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  async open(x: ExceptionalRequestDto): Promise<void> {
    const ref = this.dialogs.open<boolean, { item: ExceptionalRequestDto }>(ExceptionalDetailComponent, { item: x }, { drawer: true });
    const changed = await firstValueFrom(ref.closed);
    if (changed) void this.load();
  }
}

// ───────────────────────────── Escalations ─────────────────────────────

@Component({
  selector: 'mk-escalations',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, StatusBadgeComponent, RouterLink, SkeletonComponent, EmptyStateComponent, ErrorStateComponent, PagerComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="alert" />{{ 'nav.sections.governance' | t }}</span>
          <h1>{{ 'nav.escalations' | t }}</h1>
          <p class="subtitle">{{ 'escalations.subtitle' | t }}</p>
        </div>
        <div class="actions">
          <label class="check"><input type="checkbox" [checked]="openOnly()" (change)="toggleOpen()" />{{ 'escalations.openOnly' | t }}</label>
        </div>
      </header>
      <div class="card flush">
        @if (loading() && !result()) {
          <mk-skeleton [rows]="6" />
        } @else if (failed()) {
          <mk-error-state (retry)="load()" />
        } @else if (result(); as r) {
          @if (!r.items.length) {
            <mk-empty icon="check" [title]="'escalations.empty' | t" />
          } @else {
            <div class="table-wrap">
              <table class="table" data-testid="escalations-table">
                <thead>
                  <tr>
                    <th>{{ 'fields.case' | t }}</th>
                    <th>{{ 'escalations.type' | t }}</th>
                    <th>{{ 'escalations.level' | t }}</th>
                    <th>{{ 'fields.reason' | t }}</th>
                    <th>{{ 'escalations.target' | t }}</th>
                    <th>{{ 'escalations.raised' | t }}</th>
                    <th>{{ 'fields.status' | t }}</th>
                    <th class="actions-cell"><span class="sr-only">{{ 'common.actions' | t }}</span></th>
                  </tr>
                </thead>
                <tbody>
                  @for (e of r.items; track e.id) {
                    <tr>
                      <td><a class="ref" [routerLink]="['/cases', e.caseId]">{{ e.caseReference }}</a></td>
                      <td>{{ e.type | enum: 'EscalationType' }}</td>
                      <td class="tabular">{{ e.level }}</td>
                      <td>
                        {{ e.reason }}
                        @if (e.resolutionNotes) {
                          <br /><small class="subtle">{{ e.resolutionNotes }}</small>
                        }
                      </td>
                      <td>{{ e.targetRole | enum: 'Role' }}</td>
                      <td class="nowrap">{{ e.raisedAt | dt: 'short' }}<br /><small class="subtle">{{ e.raisedAt | ago }}</small></td>
                      <td><mk-status enumName="EscalationStatus" [value]="e.status" /></td>
                      <td class="actions-cell">
                        @if (canResolve() && e.status !== 'Resolved') {
                          <button type="button" class="btn btn-sm btn-soft" (click)="resolve(e)"><mk-icon name="check" />{{ 'escalations.resolve' | t }}</button>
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
export class EscalationsComponent {
  private readonly api = inject(GovernanceApi);
  private readonly ops = inject(OperationsApi);
  private readonly dialogs = inject(DialogService);
  private readonly i18n = inject(I18nService);
  private readonly session = inject(SessionService);
  protected readonly result = signal<PagedResult<EscalationDto> | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly openOnly = signal(true);
  protected readonly skip = signal(0);
  protected readonly take = PAGE;
  protected readonly canResolve = computed(() => this.session.has(P.Cases.Escalate));

  constructor() {
    void this.load();
  }

  toggleOpen(): void {
    this.openOnly.update((v) => !v);
    this.skip.set(0);
    void this.load();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    try {
      this.result.set(await firstValueFrom(this.api.escalations({ SkipCount: this.skip(), MaxResultCount: this.take, openOnly: this.openOnly() })));
      this.failed.set(false);
    } catch {
      if (!this.result()) this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  async resolve(e: EscalationDto): Promise<void> {
    const r = await this.dialogs.form({
      title: this.i18n.t('escalations.resolve'),
      icon: 'check',
      fields: [{ key: 'reason', label: this.i18n.t('fields.resolutionNotes'), type: 'textarea', required: true, minLength: 3 }],
      submit: (v) => this.ops.resolveEscalation(e.id, { reason: v['reason'] }),
      successMessage: this.i18n.t('escalations.resolved')
    });
    if (r !== undefined) void this.load();
  }
}

// ───────────────────────────── Audit trail ─────────────────────────────

@Component({
  selector: 'mk-audit-trail',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, FormsModule, RouterLink, SkeletonComponent, EmptyStateComponent, ErrorStateComponent, PagerComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="shieldCheck" />{{ 'nav.sections.governance' | t }}</span>
          <h1>{{ 'nav.auditTrail' | t }}</h1>
          <p class="subtitle">{{ 'audit.subtitle' | t }}</p>
        </div>
      </header>
      <div class="card flush">
        <form class="filters" (ngSubmit)="apply()">
          <div class="field">
            <label for="au-action">{{ 'audit.action' | t }}</label>
            <input id="au-action" class="input" name="action" [(ngModel)]="action" placeholder="Case.Acknowledged" dir="ltr" />
          </div>
          <div class="field">
            <label for="au-case">{{ 'audit.caseId' | t }}</label>
            <input id="au-case" class="input" name="caseId" [(ngModel)]="caseId" dir="ltr" />
          </div>
          <div class="field">
            <label for="au-from">{{ 'dashboard.from' | t }}</label>
            <input id="au-from" class="input" type="date" name="from" [(ngModel)]="from" />
          </div>
          <div class="field">
            <label for="au-to">{{ 'dashboard.to' | t }}</label>
            <input id="au-to" class="input" type="date" name="to" [(ngModel)]="to" />
          </div>
          <div class="filters-actions">
            <button type="submit" class="btn btn-soft"><mk-icon name="filter" />{{ 'common.apply' | t }}</button>
            <button type="button" class="btn btn-ghost" (click)="reset()">{{ 'common.clear' | t }}</button>
          </div>
        </form>
        @if (loading() && !result()) {
          <mk-skeleton [rows]="8" />
        } @else if (failed()) {
          <mk-error-state (retry)="load()" />
        } @else if (result(); as r) {
          @if (!r.items.length) {
            <mk-empty icon="shieldCheck" [title]="'audit.empty' | t" />
          } @else {
            <div class="table-wrap">
              <table class="table compact" data-testid="audit-table">
                <thead>
                  <tr>
                    <th>{{ 'transitions.when' | t }}</th>
                    <th>{{ 'audit.action' | t }}</th>
                    <th>{{ 'transitions.actor' | t }}</th>
                    <th>{{ 'audit.entity' | t }}</th>
                    <th>{{ 'fields.case' | t }}</th>
                    <th>{{ 'audit.details' | t }}</th>
                    <th>{{ 'audit.ip' | t }}</th>
                    <th>{{ 'audit.result' | t }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (a of r.items; track a.id) {
                    <tr>
                      <td class="nowrap">{{ a.occurredAt | dt: 'short' }}</td>
                      <td class="mono">{{ a.action }}</td>
                      <td>
                        {{ a.actorName }}<br /><small class="subtle">{{ a.actorRoles }}</small>
                      </td>
                      <td><small>{{ a.entityType }}</small></td>
                      <td>
                        @if (a.caseId) {
                          <a [routerLink]="['/cases', a.caseId]" class="mono">{{ a.caseId.slice(0, 8) }}…</a>
                        }
                      </td>
                      <td>
                        <small>{{ a.details }}</small>
                        @if (a.reason) {
                          <br /><small class="subtle">{{ a.reason }}</small>
                        }
                      </td>
                      <td class="mono"><small>{{ a.clientIp }}</small></td>
                      <td>
                        <span class="badge" [class.tone-success]="a.succeeded" [class.tone-danger]="!a.succeeded">{{ (a.succeeded ? 'audit.ok' : 'audit.failed') | t }}</span>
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
export class AuditTrailComponent {
  private readonly api = inject(GovernanceApi);
  protected readonly result = signal<PagedResult<AuditEntryDto> | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly skip = signal(0);
  protected readonly take = 50;
  protected action = '';
  protected caseId = '';
  protected from = '';
  protected to = '';

  constructor() {
    void this.load();
  }

  apply(): void {
    this.skip.set(0);
    void this.load();
  }

  reset(): void {
    this.action = this.caseId = this.from = this.to = '';
    this.apply();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    try {
      this.result.set(
        await firstValueFrom(
          this.api.auditTrail({
            SkipCount: this.skip(),
            MaxResultCount: this.take,
            action: this.action.trim() || undefined,
            caseId: /^[0-9a-f-]{36}$/i.test(this.caseId.trim()) ? this.caseId.trim() : undefined,
            from: this.from ? new Date(this.from + 'T00:00:00').toISOString() : undefined,
            to: this.to ? new Date(this.to + 'T23:59:59').toISOString() : undefined
          })
        )
      );
      this.failed.set(false);
    } catch {
      if (!this.result()) this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }
}

// ───────────────────────────── Reports ─────────────────────────────

/** CSV reports a user may download: the audit-trail export needs the audit permission (server returns 403 otherwise). */
export function availableCsvReports(canViewAudit: boolean): CsvReportType[] {
  const reports: CsvReportType[] = ['cases', 'sla', 'gop', 'exceptional'];
  return canViewAudit ? [...reports, 'audit'] : reports;
}

@Component({
  selector: 'mk-reports',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, DashboardFiltersComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="download" />{{ 'nav.sections.governance' | t }}</span>
          <h1>{{ 'nav.reports' | t }}</h1>
          <p class="subtitle">{{ 'reports.subtitle' | t }}</p>
        </div>
      </header>
      <mk-dashboard-filters [(filter)]="filter" [(preset)]="preset" />
      <section class="grid grid-auto mt-2">
        @for (r of reports(); track r) {
          <div class="card card-pad report">
            <span class="kpi-icon"><mk-icon name="grid" /></span>
            <h2>{{ 'reports.types.' + r | t }}</h2>
            <p class="muted">{{ 'reports.desc.' + r | t }}</p>
            <button type="button" class="btn btn-soft" (click)="csv(r)" [disabled]="busy() !== null" [attr.data-testid]="'csv-' + r">
              @if (busy() === r) {
                <span class="spinner"></span>
              } @else {
                <mk-icon name="download" />
              }
              CSV
            </button>
          </div>
        }
        <div class="card card-pad report hero-report">
          <span class="kpi-icon"><mk-icon name="file" /></span>
          <h2>{{ 'reports.pdf' | t }}</h2>
          <p>{{ 'reports.pdfDesc' | t }}</p>
          <button type="button" class="btn" (click)="pdf()" [disabled]="busy() !== null" data-testid="report-pdf">
            @if (busy() === 'pdf') {
              <span class="spinner"></span>
            } @else {
              <mk-icon name="download" />
            }
            PDF
          </button>
        </div>
      </section>
    </div>
  `,
  styles: `
    .report {
      display: flex;
      flex-direction: column;
      gap: 8px;
      align-items: flex-start;
    }
    .report .kpi-icon {
      width: 40px;
      height: 40px;
      border-radius: 12px;
      display: grid;
      place-items: center;
      background: var(--mk-tone-brand-bg);
      color: var(--mk-primary);
    }
    .report p {
      flex: 1;
    }
    .hero-report {
      background: linear-gradient(135deg, var(--mk-primary-800), var(--mk-secondary));
      color: #fff;
    }
    .hero-report h2 {
      color: #fff;
    }
    .hero-report .kpi-icon {
      background: rgba(255, 255, 255, 0.15);
      color: #fff;
    }
  `
})
export class ReportsComponent {
  private readonly api = inject(GovernanceApi);
  private readonly downloads = inject(DownloadService);
  private readonly session = inject(SessionService);
  protected readonly reports = computed(() => availableCsvReports(this.session.hasAny([P.Governance.Audit])));
  protected readonly filter = signal<DashboardFilter>({});
  protected readonly preset = signal<RangePreset>('all');
  protected readonly busy = signal<string | null>(null);

  async csv(type: CsvReportType): Promise<void> {
    this.busy.set(type);
    try {
      await this.downloads.download(this.api.csvReportUrl(type, this.filter()), `maakom-${type}-${new Date().toISOString().slice(0, 10)}.csv`);
    } catch {
      /* toast shown */
    } finally {
      this.busy.set(null);
    }
  }

  async pdf(): Promise<void> {
    this.busy.set('pdf');
    try {
      await this.downloads.download(this.api.pdfReportUrl(this.filter()), `maakom-governance-report-${new Date().toISOString().slice(0, 10)}.pdf`);
    } catch {
      /* toast shown */
    } finally {
      this.busy.set(null);
    }
  }
}

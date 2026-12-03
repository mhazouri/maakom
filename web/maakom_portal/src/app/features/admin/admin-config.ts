import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { AdminApi } from '../../core/api/admin.api';
import { ReferenceApi } from '../../core/api/common.api';
import {
  CoverageTerminationRuleValues,
  EmergencyCategoryValues,
  ExchangeRateDto,
  HospitalDto,
  InsuranceCompanyDto,
  InsurancePolicyStatusValues,
  InsurerAllocationStrategyValues,
  NotificationTemplateDto,
  PlatformSettingsDto,
  PolicyDto,
  SlaPolicyDto
} from '../../core/api/models';
import { I18nService } from '../../core/i18n/i18n.service';
import { ToastService } from '../../core/ui/toast.service';
import { DialogService } from '../../shared/dialog/dialog.service';
import { I18nPipesModule } from '../../shared/i18n-pipes';
import { StatusBadgeComponent } from '../../shared/ui/badges';
import { IconComponent } from '../../shared/ui/icon.component';
import { EmptyStateComponent, ErrorStateComponent, SkeletonComponent } from '../../shared/ui/ui-kit';

// ───────────────────────────── Platform settings ─────────────────────────────

@Component({
  selector: 'mk-admin-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, FormsModule, SkeletonComponent, ErrorStateComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="settings" />{{ 'nav.sections.admin' | t }}</span>
          <h1>{{ 'nav.settings' | t }}</h1>
          <p class="subtitle">{{ 'admin.settingsSubtitle' | t }}</p>
        </div>
      </header>
      @if (!model() && !failed()) {
        <div class="card"><mk-skeleton [rows]="6" /></div>
      } @else if (failed()) {
        <div class="card"><mk-error-state (retry)="load()" /></div>
      } @else {
        @let m = model()!;
        <form class="stack" (ngSubmit)="save()" data-testid="settings-form">
          <section class="card">
            <div class="card-head"><h2><mk-icon name="clock" />{{ 'admin.slaSection' | t }}</h2></div>
            <div class="card-body form-grid">
              <div class="field">
                <label for="s-acc">{{ 'admin.slaAcceleration' | t }}</label>
                <input id="s-acc" class="input" type="number" min="1" max="3600" name="acc" [(ngModel)]="m.slaAccelerationFactor" />
                <span class="hint">{{ 'admin.slaAccelerationHint' | t }}</span>
              </div>
            </div>
          </section>
          <section class="card">
            <div class="card-head"><h2><mk-icon name="shield" />{{ 'admin.insuranceSection' | t }}</h2></div>
            <div class="card-body form-grid">
              <div class="field">
                <label for="s-strat">{{ 'admin.allocationStrategy' | t }}</label>
                <select id="s-strat" class="select" name="strategy" [(ngModel)]="m.insurerAllocationStrategy">
                  @for (s of strategies; track s) {
                    <option [value]="s">{{ s | enum: 'InsurerAllocationStrategy' }}</option>
                  }
                </select>
              </div>
              <div class="field">
                <label for="s-def">{{ 'admin.defaultInsurer' | t }}</label>
                <select id="s-def" class="select" name="defIns" [(ngModel)]="m.defaultInsurerCode">
                  <option [ngValue]="null">—</option>
                  @for (i of insurers(); track i.id) {
                    <option [value]="i.code">{{ i | bi: 'name' }} ({{ i.code }})</option>
                  }
                </select>
              </div>
              <div class="field">
                <label for="s-grace">{{ 'admin.graceHours' | t }}</label>
                <input id="s-grace" class="input" type="number" min="0" name="grace" [(ngModel)]="m.coverageReturnGraceHours" />
              </div>
              <div class="field">
                <span class="label">{{ 'admin.autoActivation' | t }}</span>
                <label class="check"><input type="checkbox" name="auto" [(ngModel)]="m.coverageAutoActivation" />{{ 'admin.autoActivationHint' | t }}</label>
              </div>
            </div>
          </section>
          <section class="card">
            <div class="card-head"><h2><mk-icon name="car" />{{ 'admin.crashSection' | t }}</h2></div>
            <div class="card-body form-grid">
              <div class="field">
                <label for="s-crash">{{ 'admin.crashSeconds' | t }}</label>
                <input id="s-crash" class="input" type="number" min="5" name="crash" [(ngModel)]="m.crashConfirmationSeconds" />
              </div>
              <div class="field">
                <span class="label">{{ 'admin.crashAutoCreate' | t }}</span>
                <label class="check"><input type="checkbox" name="crashAuto" [(ngModel)]="m.crashAutoCreateOnTimeout" />{{ 'admin.crashAutoCreateHint' | t }}</label>
              </div>
            </div>
          </section>
          <section class="card">
            <div class="card-head"><h2><mk-icon name="lock" />{{ 'admin.dataSection' | t }}</h2></div>
            <div class="card-body form-grid">
              <div class="field">
                <label for="s-att">{{ 'admin.attachmentSize' | t }}</label>
                <input id="s-att" class="input" type="number" min="1" max="50" name="att" [(ngModel)]="m.attachmentMaxSizeMb" />
              </div>
              <div class="field">
                <label for="s-loc">{{ 'admin.retentionLocation' | t }}</label>
                <input id="s-loc" class="input" type="number" min="1" name="retLoc" [(ngModel)]="m.retentionClosedCaseLocationDays" />
              </div>
              <div class="field">
                <label for="s-years">{{ 'admin.retentionYears' | t }}</label>
                <input id="s-years" class="input" type="number" min="1" name="retYears" [(ngModel)]="m.retentionCaseYears" />
              </div>
              <div class="field">
                <label for="s-cur">{{ 'admin.reportingCurrency' | t }}</label>
                <input id="s-cur" class="input" maxlength="3" name="cur" [(ngModel)]="m.reportingCurrency" dir="ltr" />
              </div>
              <div class="field full">
                <label for="s-fund">{{ 'admin.fundingModel' | t }}</label>
                <textarea id="s-fund" class="textarea" name="fund" [(ngModel)]="m.exceptionalFundingModel"></textarea>
                <span class="hint">{{ 'exceptional.fundingNotice' | t }}</span>
              </div>
            </div>
          </section>
          <div class="row">
            <span class="spacer"></span>
            <button type="button" class="btn" (click)="load()">{{ 'common.reset' | t }}</button>
            <button type="submit" class="btn btn-primary" [disabled]="saving()"><mk-icon name="check" />{{ 'common.save' | t }}</button>
          </div>
        </form>
      }
    </div>
  `
})
export class AdminSettingsComponent {
  private readonly api = inject(AdminApi);
  private readonly toasts = inject(ToastService);
  private readonly i18n = inject(I18nService);
  protected readonly strategies = InsurerAllocationStrategyValues;
  protected readonly insurers = toSignal(inject(ReferenceApi).insurers(), { initialValue: [] });
  protected readonly model = signal<PlatformSettingsDto | null>(null);
  protected readonly failed = signal(false);
  protected readonly saving = signal(false);

  constructor() {
    void this.load();
  }

  async load(): Promise<void> {
    try {
      this.model.set({ ...(await firstValueFrom(this.api.settings())) });
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    }
  }

  async save(): Promise<void> {
    const m = this.model();
    if (!m) return;
    this.saving.set(true);
    try {
      const n = (v: unknown) => Number(v);
      this.model.set(
        await firstValueFrom(
          this.api.updateSettings({
            ...m,
            slaAccelerationFactor: n(m.slaAccelerationFactor),
            coverageReturnGraceHours: n(m.coverageReturnGraceHours),
            crashConfirmationSeconds: n(m.crashConfirmationSeconds),
            attachmentMaxSizeMb: n(m.attachmentMaxSizeMb),
            retentionClosedCaseLocationDays: n(m.retentionClosedCaseLocationDays),
            retentionCaseYears: n(m.retentionCaseYears),
            reportingCurrency: m.reportingCurrency?.toUpperCase() || null
          })
        )
      );
      this.toasts.success(this.i18n.t('admin.saved'));
    } catch {
      /* toast shown */
    } finally {
      this.saving.set(false);
    }
  }
}

// ───────────────────────────── SLA policies ─────────────────────────────

@Component({
  selector: 'mk-admin-sla',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, SkeletonComponent, ErrorStateComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="clock" />{{ 'nav.sections.admin' | t }}</span>
          <h1>{{ 'nav.slaPolicies' | t }}</h1>
          <p class="subtitle">{{ 'admin.slaSubtitle' | t }}</p>
        </div>
      </header>
      <div class="card flush">
        @if (!items().length && !failed()) {
          <mk-skeleton [rows]="8" />
        } @else if (failed()) {
          <mk-error-state (retry)="load()" />
        } @else {
          <div class="table-wrap">
            <table class="table" data-testid="sla-policies">
              <thead>
                <tr>
                  <th>{{ 'sla.policy' | t }}</th>
                  <th>{{ 'admin.slaAction' | t }}</th>
                  <th>{{ 'admin.appliesTo' | t }}</th>
                  <th class="num">{{ 'sla.target' | t }}</th>
                  <th class="num">{{ 'admin.warningPercent' | t }}</th>
                  <th>{{ 'admin.flags' | t }}</th>
                  <th>{{ 'fields.status' | t }}</th>
                  <th class="actions-cell"><span class="sr-only">{{ 'common.actions' | t }}</span></th>
                </tr>
              </thead>
              <tbody>
                @for (p of items(); track p.id) {
                  <tr>
                    <td>
                      <strong>{{ p | bi: 'name' }}</strong><br /><small class="subtle mono">{{ p.code }}</small>
                    </td>
                    <td>{{ p.action | enum: 'SlaAction' }}</td>
                    <td><small>{{ p.appliesToPriority | enum: 'CasePriority' }}</small></td>
                    <td class="num tabular">{{ p.targetSeconds | duration }}</td>
                    <td class="num tabular">{{ p.warningPercent }}%</td>
                    <td>
                      <div class="chips">
                        @if (p.isRecurring) {
                          <span class="badge tone-info">{{ 'admin.recurring' | t }}</span>
                        }
                        @if (p.notifySupervisor) {
                          <span class="badge tone-outline">{{ 'admin.notifySupervisor' | t }}</span>
                        }
                        @if (p.notifyInsurer) {
                          <span class="badge tone-outline">{{ 'admin.notifyInsurer' | t }}</span>
                        }
                      </div>
                    </td>
                    <td>
                      <span class="badge" [class.tone-success]="p.isActive" [class.tone-outline]="!p.isActive">{{ (p.isActive ? 'common.active' : 'common.inactive') | t }}</span>
                    </td>
                    <td class="actions-cell"><button type="button" class="btn btn-sm" (click)="edit(p)"><mk-icon name="edit" />{{ 'common.edit' | t }}</button></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </div>
    </div>
  `
})
export class AdminSlaComponent {
  private readonly api = inject(AdminApi);
  private readonly dialogs = inject(DialogService);
  private readonly i18n = inject(I18nService);
  protected readonly items = signal<SlaPolicyDto[]>([]);
  protected readonly failed = signal(false);

  constructor() {
    void this.load();
  }

  async load(): Promise<void> {
    try {
      this.items.set(await firstValueFrom(this.api.slaPolicies()));
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    }
  }

  async edit(p: SlaPolicyDto): Promise<void> {
    const r = await this.dialogs.form<SlaPolicyDto[]>({
      title: `${this.i18n.t('common.edit')} · ${p.code}`,
      icon: 'clock',
      fields: [
        { key: 'targetSeconds', label: this.i18n.t('admin.targetSeconds'), type: 'number', required: true, min: 1, value: p.targetSeconds, hint: this.i18n.formatDuration(p.targetSeconds) },
        { key: 'warningPercent', label: this.i18n.t('admin.warningPercent'), type: 'number', required: true, min: 1, max: 99, value: p.warningPercent },
        { key: 'isRecurring', label: this.i18n.t('admin.recurring'), type: 'checkbox', value: p.isRecurring },
        { key: 'notifyInsurer', label: this.i18n.t('admin.notifyInsurer'), type: 'checkbox', value: p.notifyInsurer },
        { key: 'isActive', label: this.i18n.t('common.active'), type: 'checkbox', value: p.isActive }
      ],
      submit: (v) => this.api.updateSlaPolicy(p.id, v as never),
      successMessage: this.i18n.t('admin.saved')
    });
    if (Array.isArray(r)) this.items.set(r);
    else if (r !== undefined) void this.load();
  }
}

// ───────────────────────────── Insurers ─────────────────────────────

@Component({
  selector: 'mk-admin-insurers',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, SkeletonComponent, ErrorStateComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="shield" />{{ 'nav.sections.admin' | t }}</span>
          <h1>{{ 'nav.insurers' | t }}</h1>
          <p class="subtitle">{{ 'admin.insurersSubtitle' | t }}</p>
        </div>
      </header>
      <div class="card flush">
        @if (!items().length && !failed()) {
          <mk-skeleton [rows]="4" />
        } @else if (failed()) {
          <mk-error-state (retry)="load()" />
        } @else {
          <div class="table-wrap">
            <table class="table" data-testid="insurers-table">
              <thead>
                <tr>
                  <th>{{ 'fields.insurer' | t }}</th>
                  <th>{{ 'admin.license' | t }}</th>
                  <th>{{ 'admin.poolShare' | t }}</th>
                  <th>{{ 'admin.opsContact' | t }}</th>
                  <th>{{ 'fields.status' | t }}</th>
                  <th class="actions-cell"><span class="sr-only">{{ 'common.actions' | t }}</span></th>
                </tr>
              </thead>
              <tbody>
                @for (i of items(); track i.id) {
                  <tr>
                    <td>
                      <strong>{{ i | bi: 'name' }}</strong>
                      @if (i.isFictional) {
                        <span class="badge tone-warning">{{ 'common.fictional' | t }}</span>
                      }
                      <br /><small class="subtle mono">{{ i.code }}</small>
                    </td>
                    <td class="mono">{{ i.licenseNumber }}</td>
                    <td style="min-width: 160px">
                      <div class="row">
                        <div class="bar" style="flex: 1"><span [style.width.%]="share(i)"></span></div>
                        <span class="tabular strong">{{ i.poolShare }}</span>
                      </div>
                    </td>
                    <td>
                      <small class="ltr">{{ i.operationsPhone }}</small><br /><small class="subtle ltr">{{ i.operationsEmail }}</small>
                    </td>
                    <td>
                      <span class="badge" [class.tone-success]="i.isActive" [class.tone-outline]="!i.isActive">{{ (i.isActive ? 'common.active' : 'common.inactive') | t }}</span>
                    </td>
                    <td class="actions-cell"><button type="button" class="btn btn-sm" (click)="edit(i)"><mk-icon name="edit" />{{ 'common.edit' | t }}</button></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          <p class="card-foot legend-note"><mk-icon name="info" />{{ 'admin.poolShareHint' | t }}</p>
        }
      </div>
    </div>
  `
})
export class AdminInsurersComponent {
  private readonly api = inject(AdminApi);
  private readonly dialogs = inject(DialogService);
  private readonly i18n = inject(I18nService);
  protected readonly items = signal<InsuranceCompanyDto[]>([]);
  protected readonly failed = signal(false);
  private readonly totalShare = computed(() => this.items().filter((i) => i.isActive).reduce((s, i) => s + i.poolShare, 0) || 1);

  constructor() {
    void this.load();
  }

  protected share(i: InsuranceCompanyDto): number {
    return i.isActive ? Math.round((i.poolShare / this.totalShare()) * 100) : 0;
  }

  async load(): Promise<void> {
    try {
      this.items.set(await firstValueFrom(this.api.insurers()));
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    }
  }

  async edit(i: InsuranceCompanyDto): Promise<void> {
    const r = await this.dialogs.form({
      title: this.i18n.bi(i, 'name'),
      icon: 'shield',
      fields: [
        { key: 'poolShare', label: this.i18n.t('admin.poolShare'), type: 'number', required: true, min: 0, max: 100, value: i.poolShare },
        { key: 'operationsPhone', label: this.i18n.t('fields.phone'), type: 'text', value: i.operationsPhone ?? '', dir: 'ltr' },
        { key: 'operationsEmail', label: this.i18n.t('fields.email'), type: 'email', value: i.operationsEmail ?? '', dir: 'ltr' },
        { key: 'isActive', label: this.i18n.t('common.active'), type: 'checkbox', value: i.isActive }
      ],
      submit: (v) => this.api.updateInsurer(i.id, v as never),
      successMessage: this.i18n.t('admin.saved')
    });
    if (r !== undefined) void this.load();
  }
}

// ───────────────────────────── Insurance policy (benefits / exclusions) ─────────────────────────────

@Component({
  selector: 'mk-admin-policy',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, StatusBadgeComponent, SkeletonComponent, ErrorStateComponent, EmptyStateComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="file" />{{ 'nav.sections.admin' | t }}</span>
          <h1>{{ 'nav.policy' | t }}</h1>
          <p class="subtitle">{{ 'admin.policySubtitle' | t }}</p>
        </div>
      </header>
      @if (!loaded() && !failed()) {
        <div class="card"><mk-skeleton [rows]="6" /></div>
      } @else if (failed()) {
        <div class="card"><mk-error-state (retry)="load()" /></div>
      } @else {
        @for (p of items(); track p.id) {
          <section class="card mb-2">
            <div class="card-head">
              <h2><mk-icon name="file" />{{ p | bi: 'name' }}</h2>
              <div class="card-head-actions">
                <mk-status enumName="InsurancePolicyStatus" [value]="p.status" />
                <button type="button" class="btn btn-sm" (click)="edit(p)"><mk-icon name="edit" />{{ 'common.edit' | t }}</button>
              </div>
            </div>
            <div class="card-body stack">
              <p class="muted">{{ p | bi: 'description' }}</p>
              <dl class="dl">
                <dt>{{ 'admin.code' | t }}</dt>
                <dd class="mono">{{ p.code }}</dd>
                <dt>{{ 'admin.overallLimit' | t }}</dt>
                <dd class="tabular">{{ p.overallLimit | money: p.currency }}</dd>
                <dt>{{ 'admin.maxTripDays' | t }}</dt>
                <dd>{{ p.maxTripDays }}</dd>
                <dt>{{ 'admin.terminationRule' | t }}</dt>
                <dd>{{ p.terminationRule | enum: 'CoverageTerminationRule' }}</dd>
                <dt>{{ 'admin.graceHours' | t }}</dt>
                <dd>{{ p.returnGraceHours }}</dd>
                <dt>{{ 'admin.minimumAge' | t }}</dt>
                <dd>{{ p.minimumAgeYears }}</dd>
              </dl>
              <div class="grid grid-2">
                <div>
                  <div class="row-between">
                    <h3 class="section-title">{{ 'admin.benefits' | t }}</h3>
                    <button type="button" class="btn btn-sm btn-soft" (click)="addBenefit(p)"><mk-icon name="plus" />{{ 'common.add' | t }}</button>
                  </div>
                  <ul class="list-plain">
                    @for (b of p.benefits; track b.id) {
                      <li class="row-between">
                        <span>
                          <strong>{{ b | bi: 'name' }}</strong>
                          @if (b.limitAmount != null) {
                            <span class="badge tone-brand">{{ b.limitAmount | money: b.currency || p.currency }}</span>
                          }
                          <br /><small class="subtle">{{ b | bi: 'description' }}</small>
                        </span>
                        <button type="button" class="icon-btn sm" (click)="removeBenefit(p, b.id)" [attr.aria-label]="'common.remove' | t"><mk-icon name="trash" /></button>
                      </li>
                    } @empty {
                      <li class="muted">{{ 'common.none' | t }}</li>
                    }
                  </ul>
                </div>
                <div>
                  <div class="row-between">
                    <h3 class="section-title">{{ 'admin.exclusions' | t }}</h3>
                    <button type="button" class="btn btn-sm btn-soft" (click)="addExclusion(p)"><mk-icon name="plus" />{{ 'common.add' | t }}</button>
                  </div>
                  <ul class="list-plain">
                    @for (x of p.exclusions; track x.id) {
                      <li class="row-between">
                        <span>
                          <strong>{{ x | bi: 'name' }}</strong>
                          <span class="badge tone-danger">{{ x.excludedCategory | enum: 'EmergencyCategory' }}</span>
                          <br /><small class="subtle">{{ x | bi: 'description' }}</small>
                        </span>
                        <button type="button" class="icon-btn sm" (click)="removeExclusion(p, x.id)" [attr.aria-label]="'common.remove' | t"><mk-icon name="trash" /></button>
                      </li>
                    } @empty {
                      <li class="muted">{{ 'common.none' | t }}</li>
                    }
                  </ul>
                </div>
              </div>
            </div>
          </section>
        } @empty {
          <div class="card"><mk-empty icon="file" [title]="'common.none' | t" /></div>
        }
      }
    </div>
  `
})
export class AdminPolicyComponent {
  private readonly api = inject(AdminApi);
  private readonly dialogs = inject(DialogService);
  private readonly i18n = inject(I18nService);
  private readonly toasts = inject(ToastService);
  protected readonly items = signal<PolicyDto[]>([]);
  protected readonly loaded = signal(false);
  protected readonly failed = signal(false);

  constructor() {
    void this.load();
  }

  async load(): Promise<void> {
    try {
      this.items.set(await firstValueFrom(this.api.policies()));
      this.loaded.set(true);
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    }
  }

  private replace(p: PolicyDto): void {
    this.items.update((l) => l.map((x) => (x.id === p.id ? p : x)));
  }

  async edit(p: PolicyDto): Promise<void> {
    const r = await this.dialogs.form<PolicyDto>({
      title: `${this.i18n.t('common.edit')} · ${p.code}`,
      icon: 'file',
      wide: true,
      fields: [
        { key: 'nameEn', label: this.i18n.t('admin.nameEn'), type: 'text', required: true, value: p.nameEn ?? '', dir: 'ltr' },
        { key: 'nameAr', label: this.i18n.t('admin.nameAr'), type: 'text', required: true, value: p.nameAr ?? '', dir: 'rtl' },
        { key: 'descriptionEn', label: this.i18n.t('admin.descriptionEn'), type: 'textarea', value: p.descriptionEn ?? '', dir: 'ltr' },
        { key: 'descriptionAr', label: this.i18n.t('admin.descriptionAr'), type: 'textarea', value: p.descriptionAr ?? '', dir: 'rtl' },
        { key: 'status', label: this.i18n.t('fields.status'), type: 'select', required: true, value: p.status, options: InsurancePolicyStatusValues.map((s) => ({ value: s, label: this.i18n.enumLabel('InsurancePolicyStatus', s) })) },
        { key: 'overallLimit', label: this.i18n.t('admin.overallLimit'), type: 'number', required: true, min: 0, value: p.overallLimit },
        { key: 'currency', label: this.i18n.t('fields.currency'), type: 'text', required: true, maxLength: 3, value: p.currency ?? 'SAR', dir: 'ltr' },
        { key: 'maxTripDays', label: this.i18n.t('admin.maxTripDays'), type: 'number', required: true, min: 1, value: p.maxTripDays },
        { key: 'terminationRule', label: this.i18n.t('admin.terminationRule'), type: 'select', required: true, value: p.terminationRule, options: CoverageTerminationRuleValues.map((s) => ({ value: s, label: this.i18n.enumLabel('CoverageTerminationRule', s) })) },
        { key: 'returnGraceHours', label: this.i18n.t('admin.graceHours'), type: 'number', required: true, min: 0, value: p.returnGraceHours },
        { key: 'minimumAgeYears', label: this.i18n.t('admin.minimumAge'), type: 'number', required: true, min: 0, value: p.minimumAgeYears }
      ],
      submit: (v) => this.api.updatePolicy(p.id, v as never),
      successMessage: this.i18n.t('admin.saved')
    });
    if (r && typeof r === 'object') this.replace(r);
  }

  async addBenefit(p: PolicyDto): Promise<void> {
    const r = await this.dialogs.form<PolicyDto>({
      title: this.i18n.t('admin.addBenefit'),
      icon: 'plus',
      wide: true,
      fields: [
        { key: 'code', label: this.i18n.t('admin.code'), type: 'text', required: true, dir: 'ltr' },
        { key: 'limitAmount', label: this.i18n.t('admin.limitAmount'), type: 'number', min: 0 },
        { key: 'nameEn', label: this.i18n.t('admin.nameEn'), type: 'text', required: true, dir: 'ltr' },
        { key: 'nameAr', label: this.i18n.t('admin.nameAr'), type: 'text', required: true, dir: 'rtl' },
        { key: 'descriptionEn', label: this.i18n.t('admin.descriptionEn'), type: 'textarea', dir: 'ltr' },
        { key: 'descriptionAr', label: this.i18n.t('admin.descriptionAr'), type: 'textarea', dir: 'rtl' },
        { key: 'currency', label: this.i18n.t('fields.currency'), type: 'text', maxLength: 3, value: p.currency ?? '', dir: 'ltr' }
      ],
      submit: (v) => this.api.addBenefit(p.id, v as never),
      successMessage: this.i18n.t('admin.saved')
    });
    if (r && typeof r === 'object') this.replace(r);
  }

  async addExclusion(p: PolicyDto): Promise<void> {
    const r = await this.dialogs.form<PolicyDto>({
      title: this.i18n.t('admin.addExclusion'),
      icon: 'plus',
      wide: true,
      fields: [
        { key: 'code', label: this.i18n.t('admin.code'), type: 'text', required: true, dir: 'ltr' },
        { key: 'excludedCategory', label: this.i18n.t('fields.category'), type: 'select', required: true, options: EmergencyCategoryValues.map((c) => ({ value: c, label: this.i18n.enumLabel('EmergencyCategory', c) })) },
        { key: 'nameEn', label: this.i18n.t('admin.nameEn'), type: 'text', required: true, dir: 'ltr' },
        { key: 'nameAr', label: this.i18n.t('admin.nameAr'), type: 'text', required: true, dir: 'rtl' },
        { key: 'descriptionEn', label: this.i18n.t('admin.descriptionEn'), type: 'textarea', dir: 'ltr' },
        { key: 'descriptionAr', label: this.i18n.t('admin.descriptionAr'), type: 'textarea', dir: 'rtl' }
      ],
      submit: (v) => this.api.addExclusion(p.id, v as never),
      successMessage: this.i18n.t('admin.saved')
    });
    if (r && typeof r === 'object') this.replace(r);
  }

  async removeBenefit(p: PolicyDto, id: string): Promise<void> {
    if (!(await this.dialogs.confirm({ title: this.i18n.t('common.remove'), message: this.i18n.t('admin.removeConfirm'), tone: 'danger' }))) return;
    this.replace(await firstValueFrom(this.api.removeBenefit(p.id, id)));
    this.toasts.success(this.i18n.t('admin.saved'));
  }

  async removeExclusion(p: PolicyDto, id: string): Promise<void> {
    if (!(await this.dialogs.confirm({ title: this.i18n.t('common.remove'), message: this.i18n.t('admin.removeConfirm'), tone: 'danger' }))) return;
    this.replace(await firstValueFrom(this.api.removeExclusion(p.id, id)));
    this.toasts.success(this.i18n.t('admin.saved'));
  }
}

// ───────────────────────────── Notification templates ─────────────────────────────

@Component({
  selector: 'mk-admin-templates',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, SkeletonComponent, ErrorStateComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="message" />{{ 'nav.sections.admin' | t }}</span>
          <h1>{{ 'nav.templates' | t }}</h1>
          <p class="subtitle">{{ 'admin.templatesSubtitle' | t }}</p>
        </div>
      </header>
      <div class="card flush">
        @if (!items().length && !failed()) {
          <mk-skeleton [rows]="8" />
        } @else if (failed()) {
          <mk-error-state (retry)="load()" />
        } @else {
          <div class="table-wrap">
            <table class="table" data-testid="templates-table">
              <thead>
                <tr>
                  <th>{{ 'admin.code' | t }}</th>
                  <th>English</th>
                  <th>العربية</th>
                  <th>{{ 'admin.channels' | t }}</th>
                  <th>{{ 'fields.status' | t }}</th>
                  <th class="actions-cell"><span class="sr-only">{{ 'common.actions' | t }}</span></th>
                </tr>
              </thead>
              <tbody>
                @for (tp of items(); track tp.id) {
                  <tr>
                    <td class="mono">
                      {{ tp.code }}<br /><span class="badge tone-outline">{{ tp.severity }}</span>
                    </td>
                    <td dir="ltr" lang="en">
                      <strong>{{ tp.titleEn }}</strong><br /><small class="subtle">{{ tp.bodyEn }}</small>
                    </td>
                    <td dir="rtl" lang="ar">
                      <strong>{{ tp.titleAr }}</strong><br /><small class="subtle">{{ tp.bodyAr }}</small>
                    </td>
                    <td><small>{{ tp.externalChannels || '—' }}</small></td>
                    <td>
                      <span class="badge" [class.tone-success]="tp.isActive" [class.tone-outline]="!tp.isActive">{{ (tp.isActive ? 'common.active' : 'common.inactive') | t }}</span>
                    </td>
                    <td class="actions-cell"><button type="button" class="btn btn-sm" (click)="edit(tp)"><mk-icon name="edit" />{{ 'common.edit' | t }}</button></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </div>
    </div>
  `
})
export class AdminTemplatesComponent {
  private readonly api = inject(AdminApi);
  private readonly dialogs = inject(DialogService);
  private readonly i18n = inject(I18nService);
  protected readonly items = signal<NotificationTemplateDto[]>([]);
  protected readonly failed = signal(false);

  constructor() {
    void this.load();
  }

  async load(): Promise<void> {
    try {
      this.items.set(await firstValueFrom(this.api.templates()));
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    }
  }

  async edit(tp: NotificationTemplateDto): Promise<void> {
    const r = await this.dialogs.form({
      title: `${this.i18n.t('common.edit')} · ${tp.code}`,
      icon: 'message',
      wide: true,
      notice: this.i18n.t('admin.placeholdersHint'),
      fields: [
        { key: 'titleEn', label: this.i18n.t('admin.titleEn'), type: 'text', required: true, value: tp.titleEn ?? '', dir: 'ltr' },
        { key: 'titleAr', label: this.i18n.t('admin.titleAr'), type: 'text', required: true, value: tp.titleAr ?? '', dir: 'rtl' },
        { key: 'bodyEn', label: this.i18n.t('admin.bodyEn'), type: 'textarea', required: true, value: tp.bodyEn ?? '', dir: 'ltr' },
        { key: 'bodyAr', label: this.i18n.t('admin.bodyAr'), type: 'textarea', required: true, value: tp.bodyAr ?? '', dir: 'rtl' },
        { key: 'externalChannels', label: this.i18n.t('admin.channels'), type: 'text', value: tp.externalChannels ?? '', dir: 'ltr', hint: 'Sms,WhatsApp,Email,Push' },
        { key: 'isActive', label: this.i18n.t('common.active'), type: 'checkbox', value: tp.isActive }
      ],
      submit: (v) => this.api.updateTemplate(tp.id, v as never),
      successMessage: this.i18n.t('admin.saved')
    });
    if (r !== undefined) void this.load();
  }
}

// ───────────────────────────── Hospitals ─────────────────────────────

@Component({
  selector: 'mk-admin-hospitals',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, SkeletonComponent, ErrorStateComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="hospital" />{{ 'nav.sections.admin' | t }}</span>
          <h1>{{ 'nav.hospitals' | t }}</h1>
          <p class="subtitle">{{ 'admin.hospitalsSubtitle' | t }}</p>
        </div>
        <div class="actions">
          <label class="sr-only" for="h-country">{{ 'fields.country' | t }}</label>
          <select id="h-country" class="select" (change)="country.set($any($event.target).value); load()">
            <option value="">{{ 'common.allCountries' | t }}</option>
            @for (c of countries(); track c.code) {
              <option [value]="c.code">{{ c | bi: 'name' }}</option>
            }
          </select>
          <button type="button" class="btn btn-primary" (click)="edit()"><mk-icon name="plus" />{{ 'admin.newHospital' | t }}</button>
        </div>
      </header>
      <div class="card flush">
        @if (loading() && !items().length) {
          <mk-skeleton [rows]="8" />
        } @else if (failed()) {
          <mk-error-state (retry)="load()" />
        } @else {
          <div class="table-wrap">
            <table class="table" data-testid="hospitals-table">
              <thead>
                <tr>
                  <th>{{ 'fields.hospital' | t }}</th>
                  <th>{{ 'fields.country' | t }}</th>
                  <th>{{ 'admin.capabilities' | t }}</th>
                  <th>{{ 'fields.phone' | t }}</th>
                  <th class="actions-cell"><span class="sr-only">{{ 'common.actions' | t }}</span></th>
                </tr>
              </thead>
              <tbody>
                @for (h of items(); track h.id) {
                  <tr>
                    <td>
                      <strong>{{ h | bi: 'name' }}</strong>
                      @if (h.isFictional) {
                        <span class="badge tone-warning">{{ 'common.fictional' | t }}</span>
                      }
                      <br /><small class="subtle mono">{{ h.code }}</small>
                    </td>
                    <td>{{ h.countryCode }} · {{ h.city }}</td>
                    <td>
                      <div class="chips">
                        @if (h.isPartner) {
                          <span class="badge tone-brand">{{ 'hospital.partner' | t }}</span>
                        }
                        @if (h.acceptsGop) {
                          <span class="badge tone-info">{{ 'hospital.acceptsGop' | t }}</span>
                        }
                        @if (h.hasEmergencyDepartment) {
                          <span class="badge tone-danger">{{ 'hospital.emergencyDept' | t }}</span>
                        }
                        @if (h.isReceivingFacilityInKingdom) {
                          <span class="badge tone-violet">{{ 'hospital.receivingKsa' | t }}</span>
                        }
                      </div>
                    </td>
                    <td class="ltr"><small>{{ h.phone }}</small></td>
                    <td class="actions-cell"><button type="button" class="btn btn-sm" (click)="edit(h)"><mk-icon name="edit" />{{ 'common.edit' | t }}</button></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </div>
    </div>
  `
})
export class AdminHospitalsComponent {
  private readonly api = inject(AdminApi);
  private readonly ref = inject(ReferenceApi);
  private readonly dialogs = inject(DialogService);
  private readonly i18n = inject(I18nService);
  protected readonly countries = toSignal(this.ref.countries(), { initialValue: [] });
  protected readonly country = signal('');
  protected readonly items = signal<HospitalDto[]>([]);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);

  constructor() {
    void this.load();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    try {
      this.items.set(await firstValueFrom(this.ref.hospitals({ countryCode: this.country() || undefined })));
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  async edit(h?: HospitalDto): Promise<void> {
    const countryOptions = this.countries().map((c) => ({ value: c.code ?? '', label: `${this.i18n.bi(c, 'name')} (${c.code})` }));
    if (!countryOptions.some((c) => c.value === 'SA')) countryOptions.unshift({ value: 'SA', label: 'Saudi Arabia (SA)' });
    const r = await this.dialogs.form({
      title: h ? `${this.i18n.t('common.edit')} · ${h.code}` : this.i18n.t('admin.newHospital'),
      icon: 'hospital',
      wide: true,
      fields: [
        { key: 'code', label: this.i18n.t('admin.code'), type: 'text', required: true, value: h?.code ?? '', dir: 'ltr' },
        { key: 'countryCode', label: this.i18n.t('fields.country'), type: 'select', required: true, value: h?.countryCode ?? this.country(), options: countryOptions },
        { key: 'nameEn', label: this.i18n.t('admin.nameEn'), type: 'text', required: true, value: h?.nameEn ?? '', dir: 'ltr' },
        { key: 'nameAr', label: this.i18n.t('admin.nameAr'), type: 'text', required: true, value: h?.nameAr ?? '', dir: 'rtl' },
        { key: 'city', label: this.i18n.t('fields.city'), type: 'text', required: true, value: h?.city ?? '' },
        { key: 'phone', label: this.i18n.t('fields.phone'), type: 'text', value: h?.phone ?? '', dir: 'ltr' },
        { key: 'address', label: this.i18n.t('admin.address'), type: 'text', value: h?.address ?? '', full: true },
        { key: 'latitude', label: this.i18n.t('fields.latitude'), type: 'number', required: true, min: -90, max: 90, step: 0.000001, value: h?.latitude ?? '' },
        { key: 'longitude', label: this.i18n.t('fields.longitude'), type: 'number', required: true, min: -180, max: 180, step: 0.000001, value: h?.longitude ?? '' },
        { key: 'specialties', label: this.i18n.t('admin.specialties'), type: 'text', value: h?.specialties ?? '', full: true },
        { key: 'isPartner', label: this.i18n.t('hospital.partner'), type: 'checkbox', value: h?.isPartner ?? false },
        { key: 'acceptsGop', label: this.i18n.t('hospital.acceptsGop'), type: 'checkbox', value: h?.acceptsGop ?? true },
        { key: 'hasEmergencyDepartment', label: this.i18n.t('hospital.emergencyDept'), type: 'checkbox', value: h?.hasEmergencyDepartment ?? true },
        { key: 'isReceivingFacilityInKingdom', label: this.i18n.t('hospital.receivingKsa'), type: 'checkbox', value: h?.isReceivingFacilityInKingdom ?? false }
      ],
      submit: (v) => (h ? this.api.updateHospital(h.id, v as never) : this.api.createHospital(v as never)),
      successMessage: this.i18n.t('admin.saved')
    });
    if (r !== undefined) void this.load();
  }
}

// ───────────────────────────── Exchange rates ─────────────────────────────

@Component({
  selector: 'mk-admin-rates',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, SkeletonComponent, ErrorStateComponent, EmptyStateComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="currency" />{{ 'nav.sections.admin' | t }}</span>
          <h1>{{ 'nav.exchangeRates' | t }}</h1>
          <p class="subtitle">{{ 'admin.ratesSubtitle' | t }}</p>
        </div>
        <div class="actions"><button type="button" class="btn btn-primary" (click)="add()"><mk-icon name="plus" />{{ 'admin.newRate' | t }}</button></div>
      </header>
      <div class="callout mb-2"><mk-icon name="info" /><p>{{ 'admin.ratesNote' | t }}</p></div>
      <div class="card flush">
        @if (!loaded() && !failed()) {
          <mk-skeleton [rows]="5" />
        } @else if (failed()) {
          <mk-error-state (retry)="load()" />
        } @else if (!items().length) {
          <mk-empty icon="currency" [title]="'common.none' | t" />
        } @else {
          <div class="table-wrap">
            <table class="table" data-testid="rates-table">
              <thead>
                <tr>
                  <th>{{ 'admin.pair' | t }}</th>
                  <th class="num">{{ 'admin.rate' | t }}</th>
                  <th>{{ 'admin.effectiveDate' | t }}</th>
                  <th>{{ 'admin.source' | t }}</th>
                </tr>
              </thead>
              <tbody>
                @for (r of items(); track r.id) {
                  <tr>
                    <td class="ltr"><span class="badge tone-outline">{{ r.fromCurrency }}</span> → <span class="badge tone-brand">{{ r.toCurrency }}</span></td>
                    <td class="num tabular strong">{{ r.rate | num: 6 }}</td>
                    <td>{{ r.effectiveDate | dt: 'date' }}</td>
                    <td>{{ r.source }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </div>
    </div>
  `
})
export class AdminExchangeRatesComponent {
  private readonly api = inject(AdminApi);
  private readonly dialogs = inject(DialogService);
  private readonly i18n = inject(I18nService);
  protected readonly items = signal<ExchangeRateDto[]>([]);
  protected readonly loaded = signal(false);
  protected readonly failed = signal(false);

  constructor() {
    void this.load();
  }

  async load(): Promise<void> {
    try {
      this.items.set(await firstValueFrom(this.api.exchangeRates()));
      this.loaded.set(true);
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    }
  }

  async add(): Promise<void> {
    const r = await this.dialogs.form<ExchangeRateDto[]>({
      title: this.i18n.t('admin.newRate'),
      icon: 'currency',
      fields: [
        { key: 'fromCurrency', label: this.i18n.t('admin.fromCurrency'), type: 'text', required: true, maxLength: 3, pattern: '^[A-Za-z]{3}$', dir: 'ltr' },
        { key: 'toCurrency', label: this.i18n.t('admin.toCurrency'), type: 'text', required: true, maxLength: 3, pattern: '^[A-Za-z]{3}$', value: 'SAR', dir: 'ltr' },
        { key: 'rate', label: this.i18n.t('admin.rate'), type: 'number', required: true, min: 0, step: 0.000001 },
        { key: 'effectiveDate', label: this.i18n.t('admin.effectiveDate'), type: 'date', required: true, value: new Date().toISOString().slice(0, 10) },
        { key: 'source', label: this.i18n.t('admin.source'), type: 'text', required: true, value: 'Manual (demo)' }
      ],
      submit: (v) =>
        this.api.createExchangeRate({ ...v, fromCurrency: String(v['fromCurrency']).toUpperCase(), toCurrency: String(v['toCurrency']).toUpperCase() } as never),
      successMessage: this.i18n.t('admin.saved')
    });
    if (Array.isArray(r)) this.items.set(r);
    else if (r !== undefined) void this.load();
  }
}

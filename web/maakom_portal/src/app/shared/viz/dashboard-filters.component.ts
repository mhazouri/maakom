import { ChangeDetectionStrategy, Component, computed, inject, input, model } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { DashboardFilter, ReferenceApi } from '../../core/api/common.api';
import { CasePriorityValues, EmergencyCaseStatusValues } from '../../core/api/models';
import { I18nService } from '../../core/i18n/i18n.service';
import { I18nPipesModule } from '../i18n-pipes';
import { IconComponent } from '../ui/icon.component';

export type RangePreset = 'all' | '24h' | '7d' | '30d' | '90d' | 'custom';

/** Converts a preset into From/To ISO bounds. Pure, unit tested. */
export function presetRange(preset: RangePreset, now: Date = new Date()): { From?: string; To?: string } {
  const hours: Record<string, number> = { '24h': 24, '7d': 24 * 7, '30d': 24 * 30, '90d': 24 * 90 };
  if (!(preset in hours)) return {};
  return { From: new Date(now.getTime() - hours[preset]! * 3600_000).toISOString(), To: now.toISOString() };
}

/** Date range + country + insurer + priority (+ status) filters shared by the dashboards. */
@Component({
  selector: 'mk-dashboard-filters',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent],
  template: `
    <div class="card filters" role="search" [attr.aria-label]="'dashboard.filters' | t">
      <div class="field">
        <label for="df-range">{{ 'dashboard.range' | t }}</label>
        <select id="df-range" class="select" [value]="preset()" (change)="setPreset($any($event.target).value)">
          @for (p of presets; track p) {
            <option [value]="p" [selected]="preset() === p">{{ 'dashboard.ranges.' + p | t }}</option>
          }
        </select>
      </div>
      @if (preset() === 'custom') {
        <div class="field">
          <label for="df-from">{{ 'dashboard.from' | t }}</label>
          <input id="df-from" class="input" type="date" [value]="dateOnly(filter().From)" (change)="setDate('From', $any($event.target).value)" />
        </div>
        <div class="field">
          <label for="df-to">{{ 'dashboard.to' | t }}</label>
          <input id="df-to" class="input" type="date" [value]="dateOnly(filter().To)" (change)="setDate('To', $any($event.target).value)" />
        </div>
      }
      <div class="field">
        <label for="df-country">{{ 'fields.country' | t }}</label>
        <select id="df-country" class="select" (change)="set('CountryCode', $any($event.target).value)">
          <option value="">{{ 'common.all' | t }}</option>
          @for (c of countries(); track c.code) {
            <option [value]="c.code" [selected]="filter().CountryCode === c.code">{{ c | bi: 'name' }}</option>
          }
        </select>
      </div>
      <div class="field">
        <label for="df-insurer">{{ 'fields.insurer' | t }}</label>
        <select id="df-insurer" class="select" (change)="set('InsuranceCompanyId', $any($event.target).value)">
          <option value="">{{ 'common.all' | t }}</option>
          @for (i of insurers(); track i.id) {
            <option [value]="i.id" [selected]="filter().InsuranceCompanyId === i.id">{{ i | bi: 'name' }}</option>
          }
        </select>
      </div>
      <div class="field">
        <label for="df-priority">{{ 'fields.priority' | t }}</label>
        <select id="df-priority" class="select" (change)="set('Priority', $any($event.target).value)">
          <option value="">{{ 'common.all' | t }}</option>
          @for (p of priorities; track p) {
            <option [value]="p" [selected]="filter().Priority === p">{{ p | enum: 'CasePriority' }}</option>
          }
        </select>
      </div>
      @if (showStatus()) {
        <div class="field">
          <label for="df-status">{{ 'fields.status' | t }}</label>
          <select id="df-status" class="select" (change)="set('Status', $any($event.target).value)">
            <option value="">{{ 'common.all' | t }}</option>
            @for (s of statuses; track s) {
              <option [value]="s" [selected]="filter().Status === s">{{ s | enum: 'EmergencyCaseStatus' }}</option>
            }
          </select>
        </div>
      }
      <div class="filters-actions">
        @if (active()) {
          <button type="button" class="btn btn-ghost" (click)="reset()"><mk-icon name="x" />{{ 'common.clear' | t }}</button>
        }
      </div>
    </div>
  `
})
export class DashboardFiltersComponent {
  private readonly ref = inject(ReferenceApi);
  protected readonly i18n = inject(I18nService);
  readonly filter = model<DashboardFilter>({});
  readonly preset = model<RangePreset>('all');
  readonly showStatus = input(true);
  protected readonly presets: RangePreset[] = ['all', '24h', '7d', '30d', '90d', 'custom'];
  protected readonly priorities = CasePriorityValues;
  protected readonly statuses = EmergencyCaseStatusValues;
  protected readonly countries = toSignal(this.ref.countries(), { initialValue: [] });
  protected readonly insurers = toSignal(this.ref.insurers(), { initialValue: [] });
  protected readonly active = computed(() => this.preset() !== 'all' || Object.values(this.filter()).some((v) => !!v));

  protected setPreset(p: RangePreset): void {
    this.preset.set(p);
    if (p === 'custom') return;
    const { From, To } = presetRange(p);
    this.filter.update((f) => ({ ...f, From, To }));
  }

  protected setDate(key: 'From' | 'To', value: string): void {
    const iso = value ? new Date(`${value}T${key === 'From' ? '00:00:00' : '23:59:59'}`).toISOString() : undefined;
    this.filter.update((f) => ({ ...f, [key]: iso }));
  }

  protected set(key: keyof DashboardFilter, value: string): void {
    this.filter.update((f) => ({ ...f, [key]: value || undefined }));
  }

  protected dateOnly(iso?: string): string {
    return iso ? iso.slice(0, 10) : '';
  }

  protected reset(): void {
    this.preset.set('all');
    this.filter.set({});
  }
}

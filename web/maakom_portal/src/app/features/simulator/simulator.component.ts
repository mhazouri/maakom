import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { SimulatorApi } from '../../core/api/admin.api';
import { CasesApi } from '../../core/api/cases.api';
import { ReferenceApi } from '../../core/api/common.api';
import {
  BorderEventDto,
  CaseSummaryDto,
  EvacuationMilestone,
  IntegrationEventDto,
  NotificationChannel,
  NotificationDeliveryDto,
  OutboxMessageDto,
  PagedResult,
  ProviderBehaviorDto,
  SimulatedBehaviorValues,
  SimulatorCitizenDto,
  SimulatorStatusDto
} from '../../core/api/models';
import { abpErrorMessage } from '../../core/http/interceptors';
import { I18nService } from '../../core/i18n/i18n.service';
import { ToastService } from '../../core/ui/toast.service';
import { DialogService } from '../../shared/dialog/dialog.service';
import { toLocalInputValue } from '../../shared/dialog/form-dialog.component';
import { I18nPipesModule } from '../../shared/i18n-pipes';
import { StatusBadgeComponent } from '../../shared/ui/badges';
import { IconComponent } from '../../shared/ui/icon.component';
import { EmptyStateComponent, PagerComponent } from '../../shared/ui/ui-kit';
import { PROGRESS_MILESTONES } from '../evacuation/evacuation-panel.component';

/** Removes JSON quoting from plain-string API results. Pure, unit tested. */
export function unquote(value: string | null | undefined): string {
  if (!value) return '';
  const v = value.trim();
  if (v.startsWith('"') && v.endsWith('"')) {
    try {
      return JSON.parse(v) as string;
    } catch {
      return v.slice(1, -1);
    }
  }
  return v;
}

export const SLA_FACTORS = [1, 60, 600] as const;
export const DELIVERY_CHANNELS: (NotificationChannel | '')[] = ['', 'Sms', 'WhatsApp', 'Email', 'Push', 'InApp'];
export const INSURER_ACTIONS = ['acknowledge', 'accept', 'reject', 'issue-gop', 'reject-gop'] as const;
export const HOSPITAL_ACTIONS = ['accept', 'decline', 'admit', 'treatment', 'discharge'] as const;
export const AUTO_RESPOND = ['none', 'acknowledge', 'acknowledge-accept', 'accept'] as const;

type Section = 'border' | 'partners' | 'deliveries' | 'events' | 'outbox';

@Component({
  selector: 'mk-simulator',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, FormsModule, RouterLink, StatusBadgeComponent, EmptyStateComponent, PagerComponent],
  templateUrl: './simulator.component.html',
  styleUrl: './simulator.component.scss'
})
export class SimulatorComponent {
  private readonly api = inject(SimulatorApi);
  private readonly cases = inject(CasesApi);
  private readonly dialogs = inject(DialogService);
  private readonly toasts = inject(ToastService);
  protected readonly i18n = inject(I18nService);

  protected readonly countries = toSignal(inject(ReferenceApi).countries(), { initialValue: [] });
  protected readonly behaviorsValues = SimulatedBehaviorValues;
  protected readonly autoRespondValues = AUTO_RESPOND;
  protected readonly slaFactors = SLA_FACTORS;
  protected readonly channels = DELIVERY_CHANNELS;
  protected readonly insurerActions = INSURER_ACTIONS;
  protected readonly hospitalActions = HOSPITAL_ACTIONS;
  protected readonly milestones: EvacuationMilestone[] = PROGRESS_MILESTONES;

  protected readonly section = signal<Section>('border');
  protected readonly status = signal<SimulatorStatusDto | null>(null);
  protected readonly busy = signal<string | null>(null);
  protected readonly lastResult = signal<string | null>(null);

  // Citizens & border events
  protected citizenFilter = '';
  protected readonly citizens = signal<SimulatorCitizenDto[]>([]);
  protected readonly citizen = signal<SimulatorCitizenDto | null>(null);
  protected readonly borderEvents = signal<BorderEventDto[]>([]);
  protected border = { direction: 'Departure', countryCode: 'FR', occurredAt: '', portOfEntry: '', travelReference: '', reuseEventId: '', deliveryCount: 1 };
  protected crash = { latitude: null as number | null, longitude: null as number | null, countryCode: '' };

  // Behaviours
  protected readonly behaviors = signal<ProviderBehaviorDto[]>([]);

  // Partner responses (case-bound)
  protected caseFilter = '';
  protected readonly caseResults = signal<CaseSummaryDto[]>([]);
  protected readonly selectedCase = signal<CaseSummaryDto | null>(null);
  protected insurer = { action: 'acknowledge', reason: '', amount: null as number | null, currency: '' };
  protected hospital = { action: 'accept', reason: '' };
  protected evac = { milestone: 'PatientPickedUp' as EvacuationMilestone, note: '' };

  // Deliveries / events / outbox
  protected readonly channel = signal<NotificationChannel | ''>('');
  protected readonly deliveries = signal<PagedResult<NotificationDeliveryDto> | null>(null);
  protected readonly deliveriesSkip = signal(0);
  protected readonly events = signal<PagedResult<IntegrationEventDto> | null>(null);
  protected readonly eventsSkip = signal(0);
  protected readonly outbox = signal<OutboxMessageDto[]>([]);
  protected readonly pendingOnly = signal(true);
  protected readonly take = 20;

  protected readonly behaviorGroups = computed(() => {
    const groups = new Map<string, ProviderBehaviorDto[]>();
    for (const b of this.behaviors()) groups.set(b.provider ?? '', [...(groups.get(b.provider ?? '') ?? []), b]);
    return [...groups.entries()].map(([provider, items]) => ({ provider, items }));
  });

  constructor() {
    void this.refreshStatus();
    void this.searchCitizens();
    void this.loadBorderEvents();
    void this.searchCases();
  }

  private async run<T>(key: string, work: () => Promise<T>, success?: (r: T) => string): Promise<T | undefined> {
    if (this.busy()) return undefined;
    this.busy.set(key);
    try {
      const r = await work();
      const msg = success ? success(r) : this.i18n.t('actions.done');
      this.lastResult.set(msg);
      this.toasts.success(this.i18n.t('sim.done'), msg);
      return r;
    } catch (err) {
      this.lastResult.set(abpErrorMessage(err) ?? this.i18n.t('errors.requestFailed'));
      return undefined;
    } finally {
      this.busy.set(null);
    }
  }

  protected setSection(s: Section): void {
    this.section.set(s);
    if (s === 'deliveries') void this.loadDeliveries();
    if (s === 'events') void this.loadEvents();
    if (s === 'outbox') void this.loadOutbox();
  }

  async refreshStatus(): Promise<void> {
    try {
      const s = await firstValueFrom(this.api.status());
      this.status.set(s);
      this.behaviors.set(s.behaviors.map((b) => ({ ...b })));
    } catch {
      /* toast shown */
    }
  }

  // ── Citizens & border events ──
  async searchCitizens(): Promise<void> {
    try {
      const list = await firstValueFrom(this.api.citizens(this.citizenFilter.trim() || undefined));
      this.citizens.set(list);
      if (!this.citizen() && list.length) this.pickCitizen(list[0]!);
    } catch {
      this.citizens.set([]);
    }
  }

  pickCitizen(c: SimulatorCitizenDto): void {
    this.citizen.set(c);
    if (c.currentCountry) this.crash.countryCode = c.currentCountry;
    void this.loadBorderEvents();
  }

  async loadBorderEvents(): Promise<void> {
    try {
      this.borderEvents.set(await firstValueFrom(this.api.borderEvents(this.citizen()?.id)));
    } catch {
      this.borderEvents.set([]);
    }
  }

  async triggerBorder(): Promise<void> {
    const c = this.citizen();
    if (!c) return;
    const b = this.border;
    const r = await this.run(
      'border',
      () =>
        firstValueFrom(
          this.api.triggerBorderEvent({
            citizenId: c.id,
            direction: b.direction,
            countryCode: b.countryCode,
            occurredAt: b.occurredAt ? new Date(b.occurredAt).toISOString() : null,
            portOfEntry: b.portOfEntry || null,
            travelReference: b.travelReference || null,
            reuseEventId: b.reuseEventId || null,
            deliveryCount: Math.max(1, Math.min(5, Number(b.deliveryCount) || 1))
          })
        ),
      (list) => this.i18n.t('sim.borderSent', { n: b.deliveryCount, status: list[0]?.status ?? '' })
    );
    if (r) {
      this.borderEvents.set(r);
      void this.searchCitizens();
      void this.refreshStatus();
    }
  }

  setPastTime(hoursAgo: number): void {
    this.border.occurredAt = hoursAgo ? toLocalInputValue(new Date(Date.now() - hoursAgo * 3600_000)) : '';
  }

  async triggerCrash(): Promise<void> {
    const c = this.citizen();
    if (!c) return;
    await this.run(
      'crash',
      () =>
        firstValueFrom(
          this.api.triggerCrash({ citizenId: c.id, latitude: this.crash.latitude, longitude: this.crash.longitude, countryCode: this.crash.countryCode || null })
        ),
      (r) => this.i18n.t('sim.crashTriggered', { deadline: this.i18n.formatDate(r.confirmationDeadline, 'timeSeconds') })
    );
  }

  // ── Behaviours ──
  async saveBehavior(b: ProviderBehaviorDto): Promise<void> {
    const r = await this.run(
      'beh-' + b.provider + b.code,
      () => firstValueFrom(this.api.setBehavior({ ...b, delaySeconds: Number(b.delaySeconds) || 0 })),
      () => this.i18n.t('sim.behaviorSaved', { provider: `${b.provider}/${b.code}`, behavior: b.behavior })
    );
    if (r) {
      this.status.set(r);
      this.behaviors.set(r.behaviors.map((x) => ({ ...x })));
    }
  }

  // ── SLA ──
  async setFactor(f: number): Promise<void> {
    const r = await this.run('sla-' + f, () => firstValueFrom(this.api.setSlaAcceleration(f)), () => this.i18n.t('sim.slaFactorSet', { f }));
    if (r) this.status.set({ ...r, behaviors: r.behaviors?.length ? r.behaviors : (this.status()?.behaviors ?? []) });
  }

  async evaluateSla(): Promise<void> {
    await this.run('sla-eval', () => firstValueFrom(this.api.evaluateSlaNow()), (n) => this.i18n.t('sim.slaEvaluated', { n }));
  }

  // ── Partner responses ──
  async searchCases(): Promise<void> {
    try {
      const r = await firstValueFrom(this.cases.list({ Filter: this.caseFilter.trim() || undefined, Scope: 'active', Sorting: 'updated', MaxResultCount: 15 }));
      this.caseResults.set(r.items);
      if (!this.selectedCase() && r.items.length) this.selectedCase.set(r.items[0]!);
    } catch {
      this.caseResults.set([]);
    }
  }

  selectCase(id: string): void {
    this.selectedCase.set(this.caseResults().find((c) => c.id === id) ?? null);
  }

  async insurerResponse(): Promise<void> {
    const c = this.selectedCase();
    if (!c) return;
    const i = this.insurer;
    await this.run(
      'insurer',
      () =>
        firstValueFrom(
          this.api.insurerResponse({ caseId: c.id, action: i.action, reason: i.reason || null, amount: i.amount, currency: i.currency ? i.currency.toUpperCase() : null })
        ),
      (r) => unquote(r) || this.i18n.t('actions.done')
    );
  }

  async hospitalResponse(): Promise<void> {
    const c = this.selectedCase();
    if (!c) return;
    await this.run(
      'hospital',
      () => firstValueFrom(this.api.hospitalResponse({ caseId: c.id, action: this.hospital.action, reason: this.hospital.reason || null })),
      (r) => unquote(r) || this.i18n.t('actions.done')
    );
  }

  async evacuationUpdate(): Promise<void> {
    const c = this.selectedCase();
    if (!c) return;
    await this.run(
      'evac',
      () => firstValueFrom(this.api.evacuationUpdate({ caseId: c.id, milestone: this.evac.milestone, note: this.evac.note || null })),
      (r) => unquote(r) || this.i18n.t('actions.done')
    );
  }

  // ── Deliveries / events / outbox ──
  setChannel(c: NotificationChannel | ''): void {
    this.channel.set(c);
    this.deliveriesSkip.set(0);
    void this.loadDeliveries();
  }

  async loadDeliveries(): Promise<void> {
    try {
      this.deliveries.set(
        await firstValueFrom(this.api.deliveries({ SkipCount: this.deliveriesSkip(), MaxResultCount: this.take, channel: this.channel() || undefined }))
      );
    } catch {
      /* toast shown */
    }
  }

  async loadEvents(): Promise<void> {
    try {
      this.events.set(await firstValueFrom(this.api.integrationEvents({ SkipCount: this.eventsSkip(), MaxResultCount: this.take })));
    } catch {
      /* toast shown */
    }
  }

  async loadOutbox(): Promise<void> {
    try {
      this.outbox.set(await firstValueFrom(this.api.outbox(this.pendingOnly())));
    } catch {
      /* toast shown */
    }
  }

  togglePending(): void {
    this.pendingOnly.update((v) => !v);
    void this.loadOutbox();
  }

  async retry(m: OutboxMessageDto): Promise<void> {
    await this.run('retry-' + m.id, () => firstValueFrom(this.api.retryOutbox(m.id)), () => this.i18n.t('sim.retryQueued'));
    void this.loadOutbox();
    void this.refreshStatus();
  }

  async resetDemo(): Promise<void> {
    const ok = await this.dialogs.confirm({
      title: this.i18n.t('sim.resetTitle'),
      message: this.i18n.t('sim.resetMessage'),
      confirmLabel: this.i18n.t('sim.resetConfirm'),
      tone: 'danger',
      icon: 'reset'
    });
    if (!ok) return;
    await this.run('reset', () => firstValueFrom(this.api.resetDemoData()), (r) => unquote(r) || this.i18n.t('sim.resetDone'));
    this.citizen.set(null);
    this.selectedCase.set(null);
    void this.refreshStatus();
    void this.searchCitizens();
    void this.searchCases();
  }
}

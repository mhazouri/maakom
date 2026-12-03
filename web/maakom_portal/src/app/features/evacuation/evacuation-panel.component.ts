import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Observable, firstValueFrom, map } from 'rxjs';
import { ReferenceApi } from '../../core/api/common.api';
import {
  EvacuationDto,
  EvacuationMilestone,
  EvacuationMilestoneValues,
  EvacuationSegmentDto,
  EvacuationSegmentStatus,
  EvacuationSegmentStatusValues,
  TransportModeValues
} from '../../core/api/models';
import { EvacuationApi } from '../../core/api/partner.api';
import { P } from '../../core/auth/permissions';
import { SessionService } from '../../core/auth/session.service';
import { I18nService } from '../../core/i18n/i18n.service';
import { ToastService } from '../../core/ui/toast.service';
import { DialogService } from '../../shared/dialog/dialog.service';
import { FormOption, toLocalInputValue } from '../../shared/dialog/form-dialog.component';
import { I18nPipesModule } from '../../shared/i18n-pipes';
import { StatusBadgeComponent } from '../../shared/ui/badges';
import { IconComponent } from '../../shared/ui/icon.component';
import { EmptyStateComponent } from '../../shared/ui/ui-kit';
import { CaseActionRunner } from '../cases/case-action-runner.service';
import { CaseContext } from '../cases/case-context.service';

export const PROGRESS_MILESTONES: EvacuationMilestone[] = [
  'PatientPickedUp',
  'TransferredToDeparture',
  'InTransit',
  'ArrivedInSaudiArabia',
  'ReceivingHospitalHandover',
  'Completed'
];

/** Tracker state for each of the 14 milestones. Pure, unit tested. */
export function milestoneStates(current: EvacuationMilestone | null | undefined, status?: string | null): { milestone: EvacuationMilestone; state: 'done' | 'current' | 'todo' }[] {
  const idx = current ? EvacuationMilestoneValues.indexOf(current) : -1;
  const completed = status === 'Completed' || current === 'Completed';
  return EvacuationMilestoneValues.map((m, i) => ({
    milestone: m,
    state: completed || i < idx ? 'done' : i === idx ? 'current' : 'todo'
  }));
}

/** Which progress milestones can be recorded for the current evacuation status. Pure, unit tested. */
export function allowedProgress(status: string | null | undefined): EvacuationMilestone[] {
  switch (status) {
    case 'Scheduled':
      return ['PatientPickedUp', 'TransferredToDeparture', 'InTransit'];
    case 'InTransit':
      return ['PatientPickedUp', 'TransferredToDeparture', 'InTransit', 'ArrivedInSaudiArabia'];
    case 'Arrived':
      return ['ReceivingHospitalHandover', 'Completed'];
    default:
      return [];
  }
}

@Component({
  selector: 'mk-evacuation-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, StatusBadgeComponent, EmptyStateComponent],
  templateUrl: './evacuation-panel.component.html',
  styleUrl: './evacuation-panel.component.scss'
})
export class EvacuationPanelComponent {
  protected readonly ctx = inject(CaseContext);
  protected readonly runner = inject(CaseActionRunner);
  protected readonly i18n = inject(I18nService);
  private readonly api = inject(EvacuationApi);
  private readonly ref = inject(ReferenceApi);
  private readonly dialogs = inject(DialogService);
  private readonly toasts = inject(ToastService);
  private readonly session = inject(SessionService);

  protected readonly busy = signal<string | null>(null);
  protected readonly e = computed<EvacuationDto | null>(() => this.ctx.detail()?.evacuation ?? null);
  protected readonly tracker = computed(() => milestoneStates(this.e()?.milestone, this.e()?.status));
  protected readonly canManage = computed(() => this.ctx.can('manageEvacuation'));
  protected readonly canStartReview = computed(() => {
    const e = this.e();
    return !!e && e.status === 'Requested' && (this.canManage() || this.session.hasRole('MedicalReviewer')) && this.session.has(P.Evacuation.Default);
  });
  protected readonly progress = computed(() => allowedProgress(this.e()?.status));
  protected readonly segmentStatuses = EvacuationSegmentStatusValues;
  protected readonly active = computed(() => {
    const s = this.e()?.status;
    return !!s && s !== 'Completed' && s !== 'Cancelled';
  });

  private async exec<T>(key: string, work: () => Observable<T>, message = 'actions.done'): Promise<void> {
    if (this.busy()) return;
    this.busy.set(key);
    try {
      await firstValueFrom(work());
      this.toasts.success(this.i18n.t(message));
      await this.ctx.reload();
    } catch {
      /* toast shown */
    } finally {
      this.busy.set(null);
    }
  }

  private async dialog(config: Parameters<DialogService['form']>[0]): Promise<void> {
    const r = await this.dialogs.form(config);
    if (r !== undefined) await this.ctx.reload();
  }

  protected startReview(): void {
    void this.exec('review', () => this.api.startMedicalReview(this.ctx.id()));
  }

  protected schedule(): void {
    void this.exec('schedule', () => this.api.schedule(this.ctx.id()), 'evacuation.scheduledDone');
  }

  protected recordProgress(m: EvacuationMilestone): void {
    void this.dialog({
      title: this.i18n.enumLabel('EvacuationMilestone', m),
      description: this.i18n.t('evacuation.progressConfirm'),
      icon: 'plane',
      fields: [{ key: 'note', label: this.i18n.t('fields.noteOptional'), type: 'textarea' }],
      submitLabel: this.i18n.t('evacuation.record'),
      submit: (v) => this.api.recordProgress(this.ctx.id(), m, v['note']),
      successMessage: this.i18n.t('evacuation.progressRecorded')
    });
  }

  protected assignProvider(): void {
    const e = this.e();
    void this.dialog({
      title: this.i18n.t('evacuation.assignProvider'),
      icon: 'plane',
      fields: [
        {
          key: 'transportProviderId',
          label: this.i18n.t('evacuation.provider'),
          type: 'select',
          required: true,
          value: e?.transportProviderId ?? '',
          optionsLoader: () =>
            this.api.providers().pipe(
              map((l) => l.map((p) => ({ value: p.id, label: this.i18n.bi(p, 'name'), hint: this.i18n.enumLabel('TransportProviderType', p.type) })))
            )
        },
        { key: 'providerReference', label: this.i18n.t('fields.externalReference'), type: 'text', dir: 'ltr', value: e?.providerReference ?? '' }
      ],
      submit: (v) => this.api.assignProvider(this.ctx.id(), { transportProviderId: v['transportProviderId'], providerReference: v['providerReference'] }),
      successMessage: this.i18n.t('evacuation.providerAssigned')
    });
  }

  protected confirmHospital(): void {
    void this.dialog({
      title: this.i18n.t('evacuation.receivingHospital'),
      description: this.i18n.t('evacuation.receivingHint'),
      icon: 'hospital',
      fields: [
        {
          key: 'hospitalId',
          label: this.i18n.t('fields.hospital'),
          type: 'select',
          required: true,
          value: this.e()?.receivingHospitalId ?? '',
          optionsLoader: () =>
            this.ref.hospitals({ receivingInKingdom: true }).pipe(map((l) => l.map((h) => ({ value: h.id, label: `${this.i18n.bi(h, 'name')} · ${h.city ?? ''}` }))))
        }
      ],
      submit: (v) => this.api.confirmReceivingHospital(this.ctx.id(), v['hospitalId']),
      successMessage: this.i18n.t('evacuation.hospitalConfirmed')
    });
  }

  private countryOptions(): Observable<FormOption[]> {
    return this.ref.countries().pipe(
      map((l) => {
        const opts = l.map((c) => ({ value: c.code ?? '', label: `${this.i18n.bi(c, 'name')} (${c.code})` }));
        if (!opts.some((o) => o.value === 'SA')) opts.unshift({ value: 'SA', label: this.i18n.t('evacuation.saudiArabia') + ' (SA)' });
        return opts;
      })
    );
  }

  protected addSegment(): void {
    const e = this.e();
    const last = e?.segments?.[e.segments.length - 1];
    void this.dialog({
      title: this.i18n.t('evacuation.addSegment'),
      icon: 'route',
      wide: true,
      fields: [
        { key: 'mode', label: this.i18n.t('evacuation.mode'), type: 'select', required: true, value: e?.plannedMode ?? 'AirAmbulance', options: TransportModeValues.map((m) => ({ value: m, label: this.i18n.enumLabel('TransportMode', m) })) },
        { key: 'medicalEscort', label: this.i18n.t('fields.medicalEscortRequired'), type: 'checkbox', value: e?.medicalEscortRequired ?? false },
        { key: 'fromLocation', label: this.i18n.t('evacuation.from'), type: 'text', required: true, value: last?.toLocation ?? e?.departureLocation ?? '' },
        { key: 'fromCountryCode', label: this.i18n.t('evacuation.fromCountry'), type: 'select', required: true, value: last?.toCountryCode ?? e?.departureCountryCode ?? '', optionsLoader: () => this.countryOptions() },
        { key: 'toLocation', label: this.i18n.t('evacuation.to'), type: 'text', required: true, value: e?.receivingHospitalName ?? e?.destination ?? '' },
        { key: 'toCountryCode', label: this.i18n.t('evacuation.toCountry'), type: 'select', required: true, value: 'SA', optionsLoader: () => this.countryOptions() },
        { key: 'scheduledDeparture', label: this.i18n.t('evacuation.scheduledDeparture'), type: 'datetime', value: toLocalInputValue(new Date(Date.now() + 6 * 3600_000)) },
        { key: 'scheduledArrival', label: this.i18n.t('evacuation.scheduledArrival'), type: 'datetime', value: toLocalInputValue(new Date(Date.now() + 12 * 3600_000)) },
        { key: 'transportReference', label: this.i18n.t('evacuation.transportReference'), type: 'text', dir: 'ltr', full: true }
      ],
      submit: (v) => this.api.addSegment(this.ctx.id(), v as never),
      successMessage: this.i18n.t('evacuation.segmentAdded')
    });
  }

  protected setSegmentStatus(s: EvacuationSegmentDto, status: string): void {
    if (status === s.status) return;
    void this.exec('seg-' + s.id, () => this.api.updateSegment(this.ctx.id(), s.id, status as EvacuationSegmentStatus));
  }

  protected publishUpdate(): void {
    const e = this.e();
    void this.dialog({
      title: this.i18n.t('evacuation.publishUpdate'),
      icon: 'message',
      fields: [
        { key: 'update', label: this.i18n.t('evacuation.updateText'), type: 'textarea', required: true, minLength: 3 },
        { key: 'estimatedDeparture', label: this.i18n.t('evacuation.etd'), type: 'datetime', value: toLocalInputValue(e?.estimatedDeparture) },
        { key: 'estimatedArrival', label: this.i18n.t('evacuation.eta'), type: 'datetime', value: toLocalInputValue(e?.estimatedArrival) }
      ],
      submit: (v) => this.api.publishUpdate(this.ctx.id(), v as never),
      successMessage: this.i18n.t('actions.updatePublished')
    });
  }

  protected cancel(): void {
    void this.dialog({
      title: this.i18n.t('evacuation.cancel'),
      icon: 'x',
      tone: 'danger',
      fields: [{ key: 'reason', label: this.i18n.t('fields.reason'), type: 'textarea', required: true, minLength: 3 }],
      submit: (v) => this.api.cancel(this.ctx.id(), { reason: v['reason'] }),
      successMessage: this.i18n.t('evacuation.cancelled')
    });
  }

  protected missingLabel(item: string): string {
    const key = `evacuation.missing.${item}`;
    return this.i18n.has(key) ? this.i18n.t(key) : item;
  }
}

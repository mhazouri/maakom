import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { CasesApi } from '../../core/api/cases.api';
import { ReferenceApi } from '../../core/api/common.api';
import { CasePriorityValues, CreateCaseInput, EmergencyCategoryValues, HospitalDto } from '../../core/api/models';
import { SessionService } from '../../core/auth/session.service';
import { abpErrorMessage } from '../../core/http/interceptors';
import { I18nService } from '../../core/i18n/i18n.service';
import { ToastService } from '../../core/ui/toast.service';
import { I18nPipesModule } from '../../shared/i18n-pipes';
import { IconComponent } from '../../shared/ui/icon.component';
import { newClientMessageId } from './tabs/communication-tab.component';

export type PatientMode = 'citizen' | 'passport' | 'unidentified';

/** Builds the API payload from the form. Pure, unit tested. */
export function buildCreateCaseInput(v: Record<string, any>, clientRequestId: string): CreateCaseInput {
  const mode = v['patientMode'] as PatientMode;
  const num = (x: unknown) => (x === '' || x === null || x === undefined ? null : Number(x));
  const str = (x: unknown) => (typeof x === 'string' && x.trim() ? x.trim() : null);
  return {
    nationalId: mode === 'citizen' ? str(v['nationalId']) : null,
    patientName: mode === 'unidentified' ? str(v['patientName']) : str(v['patientName']),
    passportNumber: mode === 'passport' ? str(v['passportNumber']) : str(v['passportNumber']),
    isUnidentified: mode === 'unidentified',
    patientUnconscious: !!v['patientUnconscious'],
    unidentifiedDescription: mode === 'unidentified' ? str(v['unidentifiedDescription']) : null,
    category: v['category'],
    priority: v['priority'],
    description: String(v['description'] ?? '').trim(),
    countryCode: String(v['countryCode'] ?? '').toUpperCase(),
    city: str(v['city']),
    locationText: str(v['locationText']),
    latitude: num(v['latitude']),
    longitude: num(v['longitude']),
    hospitalId: str(v['hospitalId']),
    hospitalName: str(v['hospitalId']) ? null : str(v['hospitalName']),
    contactPhone: str(v['contactPhone']),
    clientRequestId
  };
}

@Component({
  selector: 'mk-case-create',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, I18nPipesModule, IconComponent, RouterLink],
  templateUrl: './case-create.component.html',
  styles: `
    .mode-cards {
      display: grid;
      grid-template-columns: repeat(3, minmax(0, 1fr));
      gap: 10px;
    }
    .mode-card {
      display: flex;
      gap: 10px;
      align-items: flex-start;
      padding: 12px 14px;
      border-radius: 12px;
      border: 1.5px solid var(--mk-line-strong);
      cursor: pointer;
      background: #fff;
    }
    .mode-card:has(input:checked) {
      border-color: var(--mk-secondary);
      background: var(--mk-tone-brand-bg);
    }
    .mode-card:has(input:focus-visible) {
      box-shadow: var(--mk-focus);
    }
    .mode-card input {
      margin-top: 3px;
      accent-color: var(--mk-secondary);
    }
    .mode-card small {
      display: block;
      color: var(--mk-muted);
    }
    @media (max-width: 760px) {
      .mode-cards {
        grid-template-columns: 1fr;
      }
    }
    .create-layout {
      display: grid;
      grid-template-columns: minmax(0, 1fr) 320px;
      gap: 16px;
      align-items: start;
    }
    @media (max-width: 1100px) {
      .create-layout {
        grid-template-columns: minmax(0, 1fr);
      }
    }
  `
})
export class CaseCreateComponent {
  private readonly api = inject(CasesApi);
  private readonly ref = inject(ReferenceApi);
  private readonly router = inject(Router);
  private readonly toasts = inject(ToastService);
  protected readonly i18n = inject(I18nService);
  protected readonly session = inject(SessionService);
  protected readonly embassyMode = inject(ActivatedRoute).snapshot.data['mode'] === 'embassy';

  protected readonly categories = EmergencyCategoryValues;
  protected readonly priorities = CasePriorityValues;
  private readonly allCountries = toSignal(this.ref.countries(), { initialValue: [] });
  protected readonly countries = computed(() => {
    const jurisdiction = this.session.me()?.jurisdictionCountries ?? [];
    const list = this.allCountries();
    return this.embassyMode && jurisdiction.length ? list.filter((c) => jurisdiction.includes(c.code ?? '')) : list;
  });
  protected readonly hospitals = signal<HospitalDto[]>([]);
  protected readonly saving = signal(false);
  protected readonly serverError = signal<string | null>(null);
  private readonly clientRequestId = newClientMessageId();

  protected readonly form = new FormGroup({
    patientMode: new FormControl<PatientMode>('citizen', { nonNullable: true }),
    nationalId: new FormControl('', [Validators.pattern(/^[0-9]{10}$/)]),
    patientName: new FormControl('', [Validators.maxLength(256)]),
    passportNumber: new FormControl('', [Validators.maxLength(32)]),
    patientUnconscious: new FormControl(false),
    unidentifiedDescription: new FormControl('', [Validators.maxLength(1000)]),
    category: new FormControl('Accident', { nonNullable: true, validators: [Validators.required] }),
    priority: new FormControl('High', { nonNullable: true, validators: [Validators.required] }),
    description: new FormControl('', [Validators.required, Validators.maxLength(4000)]),
    countryCode: new FormControl('', [Validators.required]),
    city: new FormControl(''),
    locationText: new FormControl(''),
    latitude: new FormControl<number | null>(null, [Validators.min(-90), Validators.max(90)]),
    longitude: new FormControl<number | null>(null, [Validators.min(-180), Validators.max(180)]),
    hospitalId: new FormControl(''),
    hospitalName: new FormControl(''),
    contactPhone: new FormControl('')
  });
  protected readonly mode = toSignal(this.form.controls.patientMode.valueChanges, { initialValue: 'citizen' as PatientMode });
  private readonly country = toSignal(this.form.controls.countryCode.valueChanges, { initialValue: '' });

  constructor() {
    effect(() => {
      const mode = this.mode();
      untracked(() => {
        const c = this.form.controls;
        c.nationalId.setValidators(mode === 'citizen' ? [Validators.required, Validators.pattern(/^[0-9]{10}$/)] : [Validators.pattern(/^[0-9]{10}$/)]);
        c.passportNumber.setValidators(mode === 'passport' ? [Validators.required, Validators.maxLength(32)] : [Validators.maxLength(32)]);
        c.patientName.setValidators(mode === 'passport' ? [Validators.required, Validators.maxLength(256)] : [Validators.maxLength(256)]);
        c.unidentifiedDescription.setValidators(mode === 'unidentified' ? [Validators.required, Validators.maxLength(1000)] : [Validators.maxLength(1000)]);
        for (const k of ['nationalId', 'passportNumber', 'patientName', 'unidentifiedDescription'] as const) c[k].updateValueAndValidity({ emitEvent: false });
        if (mode === 'unidentified') c.priority.setValue('Critical');
      });
    });
    effect(() => {
      const code = this.country();
      untracked(() => void this.loadHospitals(code ?? ''));
    });
    effect(() => {
      const list = this.countries();
      if (this.embassyMode && list.length === 1) untracked(() => this.form.controls.countryCode.setValue(list[0]!.code ?? ''));
    });
  }

  private async loadHospitals(code: string): Promise<void> {
    this.form.controls.hospitalId.setValue('');
    if (!code) {
      this.hospitals.set([]);
      return;
    }
    try {
      this.hospitals.set(await firstValueFrom(this.ref.hospitals({ countryCode: code })));
    } catch {
      this.hospitals.set([]);
    }
  }

  protected invalid(name: string): boolean {
    const c = this.form.get(name);
    return !!c && c.invalid && (c.touched || c.dirty);
  }

  protected useHospitalLocation(): void {
    const h = this.hospitals().find((x) => x.id === this.form.controls.hospitalId.value);
    if (!h) return;
    this.form.patchValue({ latitude: h.latitude, longitude: h.longitude, city: this.form.controls.city.value || h.city || '' });
  }

  async submit(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.saving()) return;
    this.saving.set(true);
    this.serverError.set(null);
    try {
      const input = buildCreateCaseInput(this.form.getRawValue(), this.clientRequestId);
      const created = await firstValueFrom(this.api.create(input));
      this.toasts.success(this.i18n.t('create.created'), created.referenceNumber ?? undefined);
      await this.router.navigate(['/cases', created.id]);
    } catch (err) {
      this.serverError.set(abpErrorMessage(err) ?? this.i18n.t('errors.requestFailed'));
    } finally {
      this.saving.set(false);
    }
  }
}

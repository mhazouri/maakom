import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
import { Observable, firstValueFrom, isObservable } from 'rxjs';
import { abpErrorMessage } from '../../core/http/interceptors';
import { I18nService } from '../../core/i18n/i18n.service';
import { ToastService } from '../../core/ui/toast.service';
import { IconComponent } from '../ui/icon.component';

export interface FormOption {
  value: string;
  label: string;
  hint?: string;
}

export type FormFieldType = 'text' | 'textarea' | 'number' | 'select' | 'checkbox' | 'datetime' | 'date' | 'multiselect' | 'email' | 'password';

export interface FormFieldDef {
  key: string;
  /** Already-translated label. */
  label: string;
  type: FormFieldType;
  required?: boolean;
  options?: FormOption[];
  /** Async options (e.g. officers, insurers, nearby hospitals). */
  optionsLoader?: () => Observable<FormOption[]> | Promise<FormOption[]>;
  /** Text shown as the first, empty option of a select. */
  emptyOption?: string;
  placeholder?: string;
  hint?: string;
  min?: number;
  max?: number;
  step?: number;
  minLength?: number;
  maxLength?: number;
  pattern?: string;
  patternMessage?: string;
  value?: unknown;
  dir?: 'ltr' | 'rtl' | 'auto';
  full?: boolean;
  rows?: number;
  visibleWhen?: (values: Record<string, unknown>) => boolean;
}

export interface FormDialogConfig {
  title: string;
  description?: string;
  icon?: string;
  tone?: 'brand' | 'danger';
  fields: FormFieldDef[];
  submitLabel?: string;
  notice?: string;
  noticeTone?: 'info' | 'warning' | 'brand' | 'danger';
  wide?: boolean;
  successMessage?: string;
  testId?: string;
  /** Receives normalised values (numbers parsed, datetimes → ISO, empty → null). */
  submit: (values: Record<string, any>) => Observable<unknown> | Promise<unknown>;
}

/** Converts raw form values to API-ready values. Pure, unit tested. */
export function normaliseFormValues(fields: FormFieldDef[], raw: Record<string, unknown>, visible: (f: FormFieldDef) => boolean): Record<string, any> {
  const out: Record<string, any> = {};
  for (const f of fields) {
    if (!visible(f)) continue;
    const v = raw[f.key];
    switch (f.type) {
      case 'checkbox':
        out[f.key] = !!v;
        break;
      case 'number':
        out[f.key] = v === '' || v === null || v === undefined ? null : Number(v);
        break;
      case 'datetime':
        out[f.key] = v ? new Date(String(v)).toISOString() : null;
        break;
      case 'multiselect':
        out[f.key] = Array.isArray(v) ? v : [];
        break;
      default:
        out[f.key] = typeof v === 'string' ? (v.trim() === '' ? null : v.trim()) : (v ?? null);
    }
  }
  return out;
}

/** Converts an ISO string to the `datetime-local` input format in local time. */
export function toLocalInputValue(iso: string | Date | null | undefined): string {
  if (!iso) return '';
  const d = typeof iso === 'string' ? new Date(iso) : iso;
  if (Number.isNaN(d.getTime())) return '';
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

/** Generic, accessible form dialog driven by a field schema (used by every case action). */
@Component({
  selector: 'mk-form-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, IconComponent],
  template: `
    <form class="dialog" [class.wide]="cfg.wide" [formGroup]="form" (ngSubmit)="submit()" [attr.data-testid]="cfg.testId || 'form-dialog'" novalidate>
      <header class="dialog-head">
        <span class="dialog-icon" [class.danger]="cfg.tone === 'danger'"><mk-icon [name]="cfg.icon || 'edit'" /></span>
        <div>
          <h2 id="dlg-title">{{ cfg.title }}</h2>
          @if (cfg.description) {
            <p>{{ cfg.description }}</p>
          }
        </div>
        <button type="button" class="icon-btn" (click)="ref.close()" [attr.aria-label]="i18n.t('common.close')"><mk-icon name="x" /></button>
      </header>
      <div class="dialog-body">
        @if (cfg.notice) {
          <div class="callout mb-2" [class]="'callout mb-2 tone-' + (cfg.noticeTone || 'info')"><mk-icon name="info" /><p>{{ cfg.notice }}</p></div>
        }
        <div class="form-grid">
          @for (f of cfg.fields; track f.key) {
            @if (isVisible(f)) {
              <div class="field" [class.full]="f.full || f.type === 'textarea' || f.type === 'multiselect' || f.type === 'checkbox'">
                @switch (f.type) {
                  @case ('checkbox') {
                    <label class="check"><input type="checkbox" [formControlName]="f.key" [attr.data-testid]="'field-' + f.key" />{{ f.label }}</label>
                  }
                  @case ('select') {
                    <label [for]="'f-' + f.key">{{ f.label }}@if (f.required) {<span class="req" aria-hidden="true">*</span>}</label>
                    <select class="select" [id]="'f-' + f.key" [formControlName]="f.key" [attr.data-testid]="'field-' + f.key" [attr.aria-required]="!!f.required">
                      <option value="">{{ f.emptyOption ?? i18n.t('common.select') }}</option>
                      @for (o of optionsFor(f); track o.value) {
                        <option [value]="o.value">{{ o.label }}{{ o.hint ? ' — ' + o.hint : '' }}</option>
                      }
                    </select>
                    @if (loadingOptions()[f.key]) {
                      <span class="hint">{{ i18n.t('common.loading') }}</span>
                    }
                  }
                  @case ('multiselect') {
                    <span class="label">{{ f.label }}</span>
                    <div class="stack-sm">
                      @for (o of optionsFor(f); track o.value) {
                        <label class="check"><input type="checkbox" [checked]="isChecked(f.key, o.value)" (change)="toggleMulti(f.key, o.value)" />{{ o.label }}</label>
                      } @empty {
                        <span class="hint">{{ i18n.t('common.noOptions') }}</span>
                      }
                    </div>
                  }
                  @case ('textarea') {
                    <label [for]="'f-' + f.key">{{ f.label }}@if (f.required) {<span class="req" aria-hidden="true">*</span>}</label>
                    <textarea
                      class="textarea"
                      [id]="'f-' + f.key"
                      [formControlName]="f.key"
                      [rows]="f.rows || 3"
                      [attr.placeholder]="f.placeholder || null"
                      [attr.dir]="f.dir || null"
                      [attr.maxlength]="f.maxLength || null"
                      [attr.data-testid]="'field-' + f.key"
                      [attr.aria-required]="!!f.required"
                    ></textarea>
                  }
                  @default {
                    <label [for]="'f-' + f.key">{{ f.label }}@if (f.required) {<span class="req" aria-hidden="true">*</span>}</label>
                    <input
                      class="input"
                      [id]="'f-' + f.key"
                      [type]="inputType(f)"
                      [formControlName]="f.key"
                      [attr.placeholder]="f.placeholder || null"
                      [attr.dir]="f.dir || null"
                      [attr.min]="f.min ?? null"
                      [attr.max]="f.max ?? null"
                      [attr.step]="f.step ?? null"
                      [attr.maxlength]="f.maxLength || null"
                      [attr.data-testid]="'field-' + f.key"
                      [attr.aria-required]="!!f.required"
                    />
                  }
                }
                @if (f.hint) {
                  <span class="hint">{{ f.hint }}</span>
                }
                @if (errorFor(f); as err) {
                  <span class="error" role="alert">{{ err }}</span>
                }
              </div>
            }
          }
        </div>
        @if (serverError()) {
          <div class="callout tone-danger mt-2" role="alert"><mk-icon name="alert" /><p>{{ serverError() }}</p></div>
        }
      </div>
      <footer class="dialog-foot">
        <button type="button" class="btn" (click)="ref.close()">{{ i18n.t('common.cancel') }}</button>
        <button type="submit" class="btn" [class.btn-primary]="cfg.tone !== 'danger'" [class.btn-danger]="cfg.tone === 'danger'" [disabled]="busy()" data-testid="dialog-submit">
          @if (busy()) {
            <span class="spinner" aria-hidden="true"></span>
          }
          {{ cfg.submitLabel || i18n.t('common.save') }}
        </button>
      </footer>
    </form>
  `
})
export class FormDialogComponent implements OnInit {
  protected readonly ref = inject<DialogRef<unknown>>(DialogRef);
  protected readonly cfg = inject<FormDialogConfig>(DIALOG_DATA);
  protected readonly i18n = inject(I18nService);
  private readonly toasts = inject(ToastService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly form = new FormGroup<Record<string, AbstractControl>>({});
  protected readonly busy = signal(false);
  protected readonly serverError = signal<string | null>(null);
  protected readonly loadedOptions = signal<Record<string, FormOption[]>>({});
  protected readonly loadingOptions = signal<Record<string, boolean>>({});
  private readonly values = signal<Record<string, unknown>>({});
  private submitted = signal(false);

  ngOnInit(): void {
    for (const f of this.cfg.fields) {
      const validators: ValidatorFn[] = [];
      if (f.required) validators.push(f.type === 'checkbox' ? Validators.requiredTrue : Validators.required);
      if (f.minLength) validators.push(Validators.minLength(f.minLength));
      if (f.maxLength) validators.push(Validators.maxLength(f.maxLength));
      if (f.min !== undefined) validators.push(Validators.min(f.min));
      if (f.max !== undefined) validators.push(Validators.max(f.max));
      if (f.pattern) validators.push(Validators.pattern(f.pattern));
      if (f.type === 'email') validators.push(Validators.email);
      const initial = f.type === 'checkbox' ? !!f.value : f.type === 'multiselect' ? (f.value ?? []) : (f.value ?? '');
      this.form.addControl(f.key, new FormControl(initial, validators));
      if (f.optionsLoader) void this.loadOptions(f);
    }
    this.values.set(this.form.getRawValue());
    this.syncVisibility();
    this.form.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.values.set(this.form.getRawValue());
      this.syncVisibility();
    });
  }

  protected isVisible(f: FormFieldDef): boolean {
    return !f.visibleWhen || f.visibleWhen(this.values());
  }

  protected optionsFor(f: FormFieldDef): FormOption[] {
    return f.options ?? this.loadedOptions()[f.key] ?? [];
  }

  protected inputType(f: FormFieldDef): string {
    switch (f.type) {
      case 'number':
        return 'number';
      case 'datetime':
        return 'datetime-local';
      case 'date':
        return 'date';
      case 'email':
        return 'email';
      case 'password':
        return 'password';
      default:
        return 'text';
    }
  }

  protected isChecked(key: string, value: string): boolean {
    const v = this.form.get(key)?.value as string[] | undefined;
    return !!v?.includes(value);
  }

  protected toggleMulti(key: string, value: string): void {
    const ctrl = this.form.get(key)!;
    const current = (ctrl.value as string[]) ?? [];
    ctrl.setValue(current.includes(value) ? current.filter((x) => x !== value) : [...current, value]);
  }

  protected errorFor(f: FormFieldDef): string | null {
    const ctrl = this.form.get(f.key);
    this.values(); // re-evaluate on change
    if (!ctrl || ctrl.valid || !(ctrl.touched || this.submitted())) return null;
    const e = ctrl.errors ?? {};
    if (e['required']) return this.i18n.t('validation.required');
    if (e['minlength']) return this.i18n.t('validation.minLength', { n: f.minLength });
    if (e['maxlength']) return this.i18n.t('validation.maxLength', { n: f.maxLength });
    if (e['min']) return this.i18n.t('validation.min', { n: f.min });
    if (e['max']) return this.i18n.t('validation.max', { n: f.max });
    if (e['pattern']) return f.patternMessage ?? this.i18n.t('validation.pattern');
    if (e['email']) return this.i18n.t('validation.email');
    return this.i18n.t('validation.invalid');
  }

  async submit(): Promise<void> {
    this.submitted.set(true);
    this.form.markAllAsTouched();
    if (this.form.invalid || this.busy()) return;
    this.busy.set(true);
    this.serverError.set(null);
    try {
      const values = normaliseFormValues(this.cfg.fields, this.form.getRawValue(), (f) => this.isVisible(f));
      const result = this.cfg.submit(values);
      const value = isObservable(result) ? await firstValueFrom(result, { defaultValue: undefined }) : await result;
      if (this.cfg.successMessage) this.toasts.success(this.cfg.successMessage);
      this.ref.close(value ?? true);
    } catch (err) {
      if (err instanceof HttpErrorResponse && err.status === 409) {
        this.ref.close();
        return;
      }
      this.serverError.set(abpErrorMessage(err) ?? this.i18n.t('errors.requestFailed'));
    } finally {
      this.busy.set(false);
    }
  }

  private syncVisibility(): void {
    for (const f of this.cfg.fields) {
      const ctrl = this.form.get(f.key);
      if (!ctrl) continue;
      const visible = this.isVisible(f);
      if (visible && ctrl.disabled) ctrl.enable({ emitEvent: false });
      if (!visible && ctrl.enabled) ctrl.disable({ emitEvent: false });
    }
  }

  private async loadOptions(f: FormFieldDef): Promise<void> {
    this.loadingOptions.update((m) => ({ ...m, [f.key]: true }));
    try {
      const r = f.optionsLoader!();
      const options = isObservable(r) ? await firstValueFrom(r) : await r;
      this.loadedOptions.update((m) => ({ ...m, [f.key]: options }));
      // Preselect when there is exactly one choice for a required field.
      const ctrl = this.form.get(f.key);
      if (f.required && options.length === 1 && ctrl && !ctrl.value) ctrl.setValue(options[0]!.value);
    } catch {
      this.loadedOptions.update((m) => ({ ...m, [f.key]: [] }));
    } finally {
      this.loadingOptions.update((m) => ({ ...m, [f.key]: false }));
    }
  }
}

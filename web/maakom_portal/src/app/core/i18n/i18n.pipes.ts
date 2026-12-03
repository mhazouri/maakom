import { Pipe, PipeTransform, inject } from '@angular/core';
import { DatePreset, I18nService } from './i18n.service';
import { NowService } from '../util/now.service';

/** `{{ 'nav.inbox' | t }}` – impure so it re-evaluates when the language signal changes. */
@Pipe({ name: 't', pure: false })
export class TranslatePipe implements PipeTransform {
  private readonly i18n = inject(I18nService);
  transform(key: string, params?: Record<string, unknown>): string {
    return this.i18n.t(key, params);
  }
}

/** `{{ hospital | bi:'name' }}` → nameAr / nameEn according to the language. */
@Pipe({ name: 'bi', pure: false })
export class BilingualPipe implements PipeTransform {
  private readonly i18n = inject(I18nService);
  transform(source: object | null | undefined, field = 'name'): string {
    return this.i18n.bi(source, field);
  }
}

/** `{{ c.priority | enum:'CasePriority' }}` */
@Pipe({ name: 'enum', pure: false })
export class EnumLabelPipe implements PipeTransform {
  private readonly i18n = inject(I18nService);
  transform(value: string | null | undefined, enumName: string): string {
    return this.i18n.enumLabel(enumName, value);
  }
}

/** `{{ c.reportedAt | dt:'short' }}` – optional time zone (IANA). */
@Pipe({ name: 'dt', pure: false })
export class DateTimePipe implements PipeTransform {
  private readonly i18n = inject(I18nService);
  transform(value: string | Date | null | undefined, preset: DatePreset = 'medium', timeZone?: string | null): string {
    return this.i18n.formatDate(value, preset, timeZone);
  }
}

/** `{{ c.reportedAt | ago }}` – ticks with the shared clock. */
@Pipe({ name: 'ago', pure: false })
export class RelativeTimePipe implements PipeTransform {
  private readonly i18n = inject(I18nService);
  private readonly now = inject(NowService);
  transform(value: string | Date | null | undefined): string {
    return this.i18n.formatRelative(value, this.now.minute());
  }
}

@Pipe({ name: 'money', pure: false })
export class MoneyPipe implements PipeTransform {
  private readonly i18n = inject(I18nService);
  transform(amount: number | null | undefined, currency: string | null | undefined): string {
    return this.i18n.formatMoney(amount, currency);
  }
}

@Pipe({ name: 'num', pure: false })
export class NumberPipe implements PipeTransform {
  private readonly i18n = inject(I18nService);
  transform(value: number | null | undefined, digits = 0): string {
    return this.i18n.formatNumber(value, digits);
  }
}

@Pipe({ name: 'duration', pure: false })
export class DurationPipe implements PipeTransform {
  private readonly i18n = inject(I18nService);
  transform(seconds: number | null | undefined): string {
    return this.i18n.formatDuration(seconds);
  }
}

export const I18N_PIPES = [
  TranslatePipe,
  BilingualPipe,
  EnumLabelPipe,
  DateTimePipe,
  RelativeTimePipe,
  MoneyPipe,
  NumberPipe,
  DurationPipe
] as const;

import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { I18nService } from '../../core/i18n/i18n.service';
import { NowService } from '../../core/util/now.service';
import { IconComponent } from './icon.component';
import { Tone, toneFor } from './status';

/** Generic status pill coloured by `STATUS_TONES[enumName][value]`. */
@Component({
  selector: 'mk-status',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="badge tone-{{ tone() }}" [class.lg]="large()" [class.pulse]="pulse()" [attr.title]="title()"
    ><span class="dot" aria-hidden="true"></span>{{ label() }}</span
  >`
})
export class StatusBadgeComponent {
  private readonly i18n = inject(I18nService);
  readonly enumName = input.required<string>();
  readonly value = input<string | null | undefined>(null);
  readonly large = input(false);
  readonly pulse = input(false);
  readonly prefix = input<string | null>(null);
  readonly tone = computed<Tone>(() => toneFor(this.enumName(), this.value()));
  readonly label = computed(() => this.i18n.enumLabel(this.enumName(), this.value()));
  readonly title = computed(() => (this.prefix() ? `${this.prefix()}: ${this.label()}` : null));
}

/** Priority pill – Critical pulses (visual only, no sound). */
@Component({
  selector: 'mk-priority',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="badge tone-{{ tone() }}" [class.pulse]="value() === 'Critical'" [class.lg]="large()"
    ><span class="dot" aria-hidden="true"></span>{{ i18n.enumLabel('CasePriority', value()) }}</span
  >`
})
export class PriorityBadgeComponent {
  protected readonly i18n = inject(I18nService);
  readonly value = input<string | null | undefined>(null);
  readonly large = input(false);
  readonly tone = computed(() => toneFor('CasePriority', this.value()));
}

/** Small "Internal / Partner / Citizen" visibility marker. */
@Component({
  selector: 'mk-visibility',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `<span class="badge tone-{{ tone() }}" [attr.title]="i18n.t('visibility.title')"
    ><mk-icon [name]="icon()" />{{ i18n.enumLabel('CaseVisibility', value()) }}</span
  >`
})
export class VisibilityBadgeComponent {
  protected readonly i18n = inject(I18nService);
  readonly value = input<string | null | undefined>(null);
  readonly tone = computed(() => toneFor('CaseVisibility', this.value()));
  readonly icon = computed(() => (this.value() === 'Internal' ? 'lock' : this.value() === 'Partner' ? 'users' : 'user'));
}

/** SLA indicator for lists: breached / warning / ok. */
@Component({
  selector: 'mk-sla-flag',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `
    @if (breached()) {
      <span class="badge tone-danger"><mk-icon name="clock" />{{ i18n.t('sla.breached') }}</span>
    } @else if (warning()) {
      <span class="badge tone-warning"><mk-icon name="clock" />{{ i18n.t('sla.warning') }}</span>
    } @else {
      <span class="badge tone-outline"><mk-icon name="check" />{{ i18n.t('sla.onTrack') }}</span>
    }
  `
})
export class SlaFlagComponent {
  protected readonly i18n = inject(I18nService);
  readonly breached = input(false);
  readonly warning = input(false);
}

/** Pure countdown computation (unit tested): remaining seconds and state for an SLA due date. */
export function slaCountdown(
  dueAt: string | null | undefined,
  warningAt: string | null | undefined,
  now: number,
  status?: string | null
): { remaining: number; state: 'met' | 'breached' | 'warning' | 'running' | 'closed' } {
  if (status === 'Met') return { remaining: 0, state: 'met' };
  if (status === 'Cancelled') return { remaining: 0, state: 'closed' };
  if (!dueAt) return { remaining: 0, state: 'running' };
  const remaining = Math.round((new Date(dueAt).getTime() - now) / 1000);
  if (status === 'Breached' || remaining <= 0) return { remaining, state: 'breached' };
  if (status === 'Warning' || (warningAt && new Date(warningAt).getTime() <= now)) return { remaining, state: 'warning' };
  return { remaining, state: 'running' };
}

/** Live SLA countdown (ticks every second via the shared clock). */
@Component({
  selector: 'mk-sla-timer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `
    @let c = countdown();
    <span
      class="badge lg"
      [class.tone-danger]="c.state === 'breached'"
      [class.tone-warning]="c.state === 'warning'"
      [class.tone-info]="c.state === 'running'"
      [class.tone-success]="c.state === 'met'"
      [class.tone-outline]="c.state === 'closed'"
      [attr.aria-label]="ariaLabel()"
    >
      <mk-icon [name]="c.state === 'met' ? 'check' : 'clock'" />
      @switch (c.state) {
        @case ('met') {
          {{ i18n.t('sla.met') }}
        }
        @case ('closed') {
          {{ i18n.t('sla.cancelled') }}
        }
        @case ('breached') {
          <span class="tabular">{{ i18n.t('sla.overdueBy', { d: i18n.formatDuration(-c.remaining) }) }}</span>
        }
        @default {
          <span class="tabular">{{ i18n.formatDuration(c.remaining) }}</span>
        }
      }
    </span>
  `
})
export class SlaTimerComponent {
  protected readonly i18n = inject(I18nService);
  private readonly now = inject(NowService);
  readonly dueAt = input<string | null | undefined>(null);
  readonly warningAt = input<string | null | undefined>(null);
  readonly status = input<string | null | undefined>(null);
  readonly countdown = computed(() => slaCountdown(this.dueAt(), this.warningAt(), this.now.second(), this.status()));
  readonly ariaLabel = computed(() => {
    const c = this.countdown();
    return c.state === 'breached' ? this.i18n.t('sla.breached') : `${this.i18n.t('sla.remaining')} ${this.i18n.formatDuration(c.remaining)}`;
  });
}

import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { BRAND } from '../../core/brand/brand';
import { I18nService } from '../../core/i18n/i18n.service';
import { IconComponent } from './icon.component';

/**
 * Logo mark of the active brand: "classic" – rounded square with "م" on a primary→secondary gradient; "maakum" – the
 * arc-and-dot mark (Midnight arc + Horizon dot on light surfaces, white arc + Beacon dot when `onDark`).
 */
@Component({
  selector: 'mk-brand-mark',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `@if (brand.id === 'classic') {
      <span class="mark" [style.width.px]="size()" [style.height.px]="size()" [style.font-size.px]="size() * 0.56" aria-hidden="true"
        >م</span
      >
    } @else {
      <svg class="logo" data-testid="brand-logo" viewBox="0 0 100 100" [attr.width]="size()" [attr.height]="size()" aria-hidden="true" focusable="false">
        <path [attr.d]="arcPath" fill="none" [attr.stroke]="onDark() ? '#FFFFFF' : '#0E1B3D'" stroke-width="11" stroke-linecap="round" />
        <circle cx="61" cy="50" r="13" [attr.fill]="onDark() ? '#FF5A4E' : '#2F6BFF'" />
      </svg>
    }`,
  styles: `
    :host {
      display: inline-flex;
    }
    .mark {
      display: grid;
      place-items: center;
      border-radius: 28%;
      color: #fff;
      font-family: 'Plex Arabic', 'Plex Sans', sans-serif;
      font-weight: 700;
      line-height: 1;
      padding-bottom: 0.08em;
      background: linear-gradient(135deg, var(--mk-primary) 0%, var(--mk-secondary) 100%);
      box-shadow:
        inset 0 0 0 1.5px rgba(255, 255, 255, 0.22),
        0 6px 16px rgba(11, 51, 41, 0.28);
    }
    .logo {
      display: block;
    }
  `
})
export class BrandMarkComponent {
  protected readonly brand = inject(BRAND);
  /** Arc of the MA'AKUM mark (viewBox 100×100): radius 34 around (61, 50), open to the right, round caps. */
  protected readonly arcPath = 'M72.63 18.05A34 34 0 1 0 72.63 81.95';
  readonly size = input(40);
  /** Rendered on a Midnight / dark surface (reversed colours). */
  readonly onDark = input(false);
}

/** Permanent bilingual demonstration banner (warning colour, dark text for AA contrast). */
@Component({
  selector: 'mk-demo-banner',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `
    <div class="banner" role="note" data-testid="demo-banner">
      <mk-icon name="alert" />
      <span lang="en" dir="ltr">DEMONSTRATION ENVIRONMENT – SYNTHETIC DATA</span>
      <span class="sep" aria-hidden="true">•</span>
      <span lang="ar" dir="rtl">بيئة تجريبية – بيانات افتراضية</span>
    </div>
  `,
  styles: `
    .banner {
      display: flex;
      align-items: center;
      justify-content: center;
      gap: 10px;
      flex-wrap: wrap;
      min-height: 30px;
      padding: 4px 12px;
      background: repeating-linear-gradient(-45deg, #c48520 0 14px, #c98c27 14px 28px);
      color: #1c1404;
      font-size: 0.78rem;
      font-weight: 700;
      letter-spacing: 0.03em;
      text-align: center;
    }
    mk-icon {
      width: 16px;
      height: 16px;
    }
    .sep {
      opacity: 0.6;
    }
  `
})
export class DemoBannerComponent {}

/** KPI tile; when `clickable`, emits `activate` (drill-down to a filtered list). */
@Component({
  selector: 'mk-kpi',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `
    @if (clickable()) {
      <button type="button" class="kpi clickable tone-{{ tone() }}" [class.hero]="hero()" (click)="activate.emit()" [attr.data-testid]="testId()">
        <span class="kpi-top"
          ><span class="kpi-icon"><mk-icon [name]="icon()" /></span><span class="kpi-label">{{ label() }}</span></span
        >
        <span class="kpi-value">{{ display() }}</span>
        @if (hint()) {
          <span class="kpi-hint">{{ hint() }}</span>
        }
      </button>
    } @else {
      <div class="kpi tone-{{ tone() }}" [class.hero]="hero()" [attr.data-testid]="testId()">
        <span class="kpi-top"
          ><span class="kpi-icon"><mk-icon [name]="icon()" /></span><span class="kpi-label">{{ label() }}</span></span
        >
        <span class="kpi-value">{{ display() }}</span>
        @if (hint()) {
          <span class="kpi-hint">{{ hint() }}</span>
        }
      </div>
    }
  `
})
export class KpiTileComponent {
  private readonly i18n = inject(I18nService);
  readonly label = input.required<string>();
  readonly value = input<number | string | null | undefined>(null);
  readonly icon = input('activity');
  readonly tone = input<'brand' | 'danger' | 'warning' | 'info' | 'violet' | 'success'>('brand');
  readonly hint = input<string | null>(null);
  readonly clickable = input(false);
  readonly hero = input(false);
  readonly loading = input(false);
  readonly testId = input<string | null>(null);
  readonly activate = output<void>();
  readonly display = computed(() => {
    if (this.loading()) return '…';
    const v = this.value();
    if (v === null || v === undefined || v === '') return '—';
    return typeof v === 'number' ? this.i18n.formatNumber(v, 1) : v;
  });
}

@Component({
  selector: 'mk-empty',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `
    <div class="state" role="status">
      <span class="state-icon"><mk-icon [name]="icon()" /></span>
      <h3>{{ title() }}</h3>
      @if (message()) {
        <p>{{ message() }}</p>
      }
      <ng-content />
    </div>
  `
})
export class EmptyStateComponent {
  readonly title = input.required<string>();
  readonly message = input<string | null>(null);
  readonly icon = input('inbox');
}

@Component({
  selector: 'mk-error-state',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `
    <div class="state error" role="alert">
      <span class="state-icon"><mk-icon name="alert" /></span>
      <h3>{{ title() || i18n.t('errors.loadFailed') }}</h3>
      @if (message()) {
        <p>{{ message() }}</p>
      }
      <button type="button" class="btn btn-sm" (click)="retry.emit()"><mk-icon name="refresh" />{{ i18n.t('common.retry') }}</button>
    </div>
  `
})
export class ErrorStateComponent {
  protected readonly i18n = inject(I18nService);
  readonly title = input<string | null>(null);
  readonly message = input<string | null>(null);
  readonly retry = output<void>();
}

/** Skeleton placeholder rows while loading. */
@Component({
  selector: 'mk-skeleton',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="sk" [attr.aria-label]="i18n.t('common.loading')" role="status" aria-busy="true">
      @for (r of rowsArray(); track $index) {
        <div class="sk-row">
          <span class="skeleton" style="width: 22%"></span>
          <span class="skeleton" style="width: 38%"></span>
          <span class="skeleton" style="width: 14%"></span>
          <span class="skeleton" style="width: 12%"></span>
        </div>
      }
    </div>
  `,
  styles: `
    .sk {
      padding: 8px 16px;
    }
    .sk-row {
      display: flex;
      gap: 16px;
      padding: 12px 0;
      border-bottom: 1px solid var(--mk-line);
    }
    .sk-row:last-child {
      border-bottom: 0;
    }
  `
})
export class SkeletonComponent {
  protected readonly i18n = inject(I18nService);
  readonly rows = input(5);
  readonly rowsArray = computed(() => Array.from({ length: this.rows() }));
}

/** Server paging footer (`SkipCount`/`MaxResultCount`). */
@Component({
  selector: 'mk-pager',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `
    <nav class="pager" [attr.aria-label]="i18n.t('pager.label')">
      <span class="tabular">{{ i18n.t('pager.range', { from: from(), to: to(), total: i18n.formatNumber(total()) }) }}</span>
      <span class="pager-buttons">
        <button type="button" class="btn btn-sm" [disabled]="skip() === 0" (click)="pageChange.emit(Math.max(0, skip() - take()))">
          <mk-icon name="chevronLeft" class="flip-rtl" />{{ i18n.t('pager.previous') }}
        </button>
        <button type="button" class="btn btn-sm" [disabled]="skip() + take() >= total()" (click)="pageChange.emit(skip() + take())">
          {{ i18n.t('pager.next') }}<mk-icon name="chevronRight" class="flip-rtl" />
        </button>
      </span>
    </nav>
  `
})
export class PagerComponent {
  protected readonly i18n = inject(I18nService);
  protected readonly Math = Math;
  readonly total = input(0);
  readonly skip = input(0);
  readonly take = input(25);
  readonly pageChange = output<number>();
  readonly from = computed(() => (this.total() === 0 ? 0 : this.skip() + 1));
  readonly to = computed(() => Math.min(this.total(), this.skip() + this.take()));
}

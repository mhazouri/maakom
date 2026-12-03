import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { debounceTime, firstValueFrom, merge } from 'rxjs';
import { CaseSummaryDto, EvacuationStatus } from '../../core/api/models';
import { EvacuationApi } from '../../core/api/partner.api';
import { I18nService } from '../../core/i18n/i18n.service';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { I18nPipesModule } from '../../shared/i18n-pipes';
import { PriorityBadgeComponent, SlaFlagComponent, StatusBadgeComponent } from '../../shared/ui/badges';
import { IconComponent } from '../../shared/ui/icon.component';
import { EmptyStateComponent, ErrorStateComponent, SkeletonComponent } from '../../shared/ui/ui-kit';

const ACTIVE_COLUMNS: EvacuationStatus[] = ['Requested', 'MedicalReview', 'Approved', 'Scheduled', 'InTransit', 'Arrived'];

/** Groups board cases into status columns. Pure, unit tested. */
export function groupBoard(cases: CaseSummaryDto[], includeClosed: boolean): { status: EvacuationStatus; items: CaseSummaryDto[] }[] {
  const columns: EvacuationStatus[] = includeClosed ? [...ACTIVE_COLUMNS, 'Completed', 'Cancelled'] : ACTIVE_COLUMNS;
  return columns.map((status) => ({ status, items: cases.filter((c) => c.evacuationStatus === status) }));
}

@Component({
  selector: 'mk-evacuation-board',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, RouterLink, PriorityBadgeComponent, StatusBadgeComponent, SlaFlagComponent, SkeletonComponent, EmptyStateComponent, ErrorStateComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="plane" />{{ 'nav.sections.evacuation' | t }}</span>
          <h1>{{ 'nav.evacuationBoard' | t }}</h1>
          <p class="subtitle">{{ 'evacBoard.subtitle' | t }}</p>
        </div>
        <div class="actions">
          <label class="check"><input type="checkbox" [checked]="includeCompleted()" (change)="toggleCompleted()" />{{ 'evacBoard.includeCompleted' | t }}</label>
          <button type="button" class="btn" (click)="load()"><mk-icon name="refresh" />{{ 'common.refresh' | t }}</button>
        </div>
      </header>
      @if (loading() && !cases().length) {
        <div class="card"><mk-skeleton [rows]="5" /></div>
      } @else if (failed()) {
        <div class="card"><mk-error-state (retry)="load()" /></div>
      } @else if (!cases().length) {
        <div class="card"><mk-empty icon="plane" [title]="'evacBoard.empty' | t" [message]="'evacBoard.emptyHint' | t" /></div>
      } @else {
        <div class="board" data-testid="evacuation-board">
          @for (col of columns(); track col.status) {
            <section class="col" [attr.aria-label]="col.status | enum: 'EvacuationStatus'">
              <header class="col-head">
                <mk-status enumName="EvacuationStatus" [value]="col.status" />
                <span class="count tabular">{{ col.items.length }}</span>
              </header>
              <div class="col-body">
                @for (c of col.items; track c.id) {
                  <a class="ev-card" [routerLink]="['/cases', c.id]" [queryParams]="{ tab: 'evacuation' }" [class.critical]="c.priority === 'Critical'">
                    <div class="row-between">
                      <span class="ref">{{ c.referenceNumber }}</span>
                      <mk-priority [value]="c.priority" />
                    </div>
                    <strong class="pt">{{ c.patientDisplayName || ('case.unknownPatient' | t) }}</strong>
                    <span class="subtle"><mk-icon name="mapPin" />{{ c | bi: 'countryName' }}{{ c.city ? ' · ' + c.city : '' }}</span>
                    @if (c.hospitalName) {
                      <span class="subtle"><mk-icon name="hospital" />{{ c.hospitalName }}</span>
                    }
                    @if (c.insuranceCompanyName) {
                      <span class="subtle"><mk-icon name="shield" />{{ c.insuranceCompanyName }}</span>
                    }
                    <div class="row">
                      <mk-sla-flag [breached]="c.hasSlaBreach" [warning]="c.hasSlaWarning" />
                      <small class="subtle">{{ c.lastUpdatedAt | ago }}</small>
                    </div>
                  </a>
                } @empty {
                  <p class="col-empty">{{ 'evacBoard.columnEmpty' | t }}</p>
                }
              </div>
            </section>
          }
        </div>
      }
    </div>
  `,
  styles: `
    .board {
      display: grid;
      grid-auto-flow: column;
      grid-auto-columns: minmax(240px, 1fr);
      gap: 14px;
      overflow-x: auto;
      padding-bottom: 8px;
    }
    .col {
      background: var(--mk-surface-3);
      border-radius: var(--mk-radius-lg);
      padding: 10px;
      min-height: 200px;
    }
    .col-head {
      display: flex;
      justify-content: space-between;
      align-items: center;
      padding: 2px 4px 10px;
    }
    .count {
      font-weight: 700;
      color: var(--mk-muted);
    }
    .col-body {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .ev-card {
      display: flex;
      flex-direction: column;
      gap: 6px;
      padding: 12px;
      border-radius: 12px;
      background: #fff;
      border: 1px solid var(--mk-line);
      box-shadow: var(--mk-shadow-xs);
      color: inherit;
      text-decoration: none;
      border-inline-start: 4px solid var(--mk-secondary);
      transition: transform 0.12s, box-shadow 0.12s;
    }
    .ev-card:hover {
      transform: translateY(-2px);
      box-shadow: var(--mk-shadow);
    }
    .ev-card:focus-visible {
      outline: none;
      box-shadow: var(--mk-focus);
    }
    .ev-card.critical {
      border-inline-start-color: var(--mk-emergency);
    }
    .ev-card .subtle {
      display: inline-flex;
      gap: 6px;
      align-items: center;
    }
    .ev-card mk-icon {
      width: 14px;
      height: 14px;
    }
    .pt {
      font-size: 0.92rem;
    }
    .col-empty {
      color: var(--mk-subtle);
      font-size: 0.82rem;
      text-align: center;
      padding: 16px 0;
    }
  `
})
export class EvacuationBoardComponent {
  private readonly api = inject(EvacuationApi);
  protected readonly i18n = inject(I18nService);
  protected readonly cases = signal<CaseSummaryDto[]>([]);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly includeCompleted = signal(false);
  protected readonly columns = computed(() => groupBoard(this.cases(), this.includeCompleted()));

  constructor() {
    void this.load();
    const rt = inject(RealtimeService);
    merge(rt.caseChanged$, rt.reconnected$)
      .pipe(debounceTime(1200), takeUntilDestroyed())
      .subscribe(() => void this.load());
  }

  toggleCompleted(): void {
    this.includeCompleted.update((v) => !v);
    void this.load();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    try {
      const r = await firstValueFrom(this.api.board({ MaxResultCount: 200, includeCompleted: this.includeCompleted() }));
      this.cases.set(r.items);
      this.failed.set(false);
    } catch {
      if (!this.cases().length) this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }
}

import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { CasesApi } from '../../../core/api/cases.api';
import { TimelineEventDto } from '../../../core/api/models';
import { I18nService } from '../../../core/i18n/i18n.service';
import { I18nPipesModule } from '../../../shared/i18n-pipes';
import { VisibilityBadgeComponent } from '../../../shared/ui/badges';
import { IconComponent } from '../../../shared/ui/icon.component';
import { EmptyStateComponent, ErrorStateComponent, SkeletonComponent } from '../../../shared/ui/ui-kit';
import { CaseContext } from '../case-context.service';

/** Icon + tone for a timeline event type (keyword based, so new server event types degrade gracefully). Pure, unit tested. */
export function timelineVisual(eventType: string | null | undefined): { icon: string; tone: string } {
  const t = (eventType ?? '').toLowerCase();
  const rules: [string[], string, string][] = [
    [['escalat', 'sla', 'breach'], 'alert', 'danger'],
    [['cancel', 'reject', 'declin'], 'x', 'neutral'],
    [['sos', 'crash', 'created', 'reported'], 'siren', 'danger'],
    [['acknowledg'], 'check', 'brand'],
    [['assign'], 'user', 'info'],
    [['coverage', 'exceptional'], 'shield', 'violet'],
    [['gop', 'guarantee'], 'receipt', 'violet'],
    [['refer', 'insurer'], 'arrowRight', 'info'],
    [['hospital', 'admission', 'treatment', 'discharg'], 'hospital', 'brand'],
    [['evacuat', 'clearance', 'segment', 'arrived', 'transit', 'pickup', 'picked', 'handover'], 'plane', 'violet'],
    [['message', 'contact'], 'message', 'info'],
    [['document', 'upload'], 'file', 'neutral'],
    [['note'], 'note', 'neutral'],
    [['embassy', 'consular'], 'building', 'info'],
    [['resolv', 'closed', 'complet'], 'checkDouble', 'brand'],
    [['location'], 'mapPin', 'neutral'],
    [['priority'], 'flag', 'warning']
  ];
  for (const [keys, icon, tone] of rules) if (keys.some((k) => t.includes(k))) return { icon, tone };
  return { icon: 'activity', tone: 'brand' };
}

type VisFilter = 'All' | 'Citizen' | 'Partner' | 'Internal';

@Component({
  selector: 'mk-case-timeline',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, VisibilityBadgeComponent, SkeletonComponent, EmptyStateComponent, ErrorStateComponent],
  template: `
    <section class="card">
      <div class="card-head">
        <h2><mk-icon name="activity" />{{ 'case.tabs.timeline' | t }}</h2>
        <div class="card-head-actions">
          <div class="pill-tabs" role="group" [attr.aria-label]="'fields.visibility' | t">
            @for (v of filters; track v) {
              <button type="button" [attr.aria-pressed]="filter() === v" (click)="filter.set(v)">
                {{ v === 'All' ? ('common.all' | t) : (v | enum: 'CaseVisibility') }}
              </button>
            }
          </div>
        </div>
      </div>
      <div class="card-body">
        @if (loading() && !items().length) {
          <mk-skeleton [rows]="5" />
        } @else if (failed()) {
          <mk-error-state (retry)="load()" />
        } @else {
          <ol class="timeline" data-testid="timeline">
            @for (e of visible(); track e.id) {
              @let v = visual(e.eventType);
              <li>
                <span class="tl-node tone-{{ v.tone }}"><mk-icon [name]="v.icon" /></span>
                <div class="tl-body">
                  <div class="tl-title">{{ e | bi: 'title' }} <mk-visibility [value]="e.visibility" /></div>
                  <div class="tl-meta">
                    {{ e.occurredAt | dt: 'medium' }} · {{ e.occurredAt | ago }}
                    @if (e.actorName) {
                      · {{ e.actorName }}
                    }
                  </div>
                  @if (i18n.bi(e, 'description')) {
                    <p class="tl-desc">{{ e | bi: 'description' }}</p>
                  }
                </div>
              </li>
            } @empty {
              <mk-empty icon="activity" [title]="'case.noTimeline' | t" />
            }
          </ol>
        }
      </div>
    </section>
  `
})
export class TimelineTabComponent {
  protected readonly i18n = inject(I18nService);
  private readonly ctx = inject(CaseContext);
  private readonly api = inject(CasesApi);
  protected readonly filters: VisFilter[] = ['All', 'Citizen', 'Partner', 'Internal'];
  protected readonly filter = signal<VisFilter>('All');
  protected readonly items = signal<TimelineEventDto[]>([]);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly visual = timelineVisual;
  protected readonly visible = computed(() => {
    const f = this.filter();
    const list = [...this.items()].sort((a, b) => new Date(b.occurredAt).getTime() - new Date(a.occurredAt).getTime());
    return f === 'All' ? list : list.filter((e) => e.visibility === f);
  });

  constructor() {
    effect(() => {
      this.ctx.version();
      untracked(() => void this.load());
    });
  }

  async load(): Promise<void> {
    const id = this.ctx.id();
    if (!id) return;
    this.loading.set(true);
    try {
      this.items.set(await firstValueFrom(this.api.timeline(id)));
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }
}

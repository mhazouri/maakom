import { CdkMenu, CdkMenuItem, CdkMenuTrigger } from '@angular/cdk/menu';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { debounceTime, filter, merge } from 'rxjs';
import { CaseDetailDto } from '../../core/api/models';
import { P } from '../../core/auth/permissions';
import { SessionService } from '../../core/auth/session.service';
import { ConflictBus } from '../../core/http/interceptors';
import { I18nService } from '../../core/i18n/i18n.service';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { I18nPipesModule } from '../../shared/i18n-pipes';
import { PriorityBadgeComponent, SlaTimerComponent, StatusBadgeComponent } from '../../shared/ui/badges';
import { IconComponent } from '../../shared/ui/icon.component';
import { LIFECYCLES } from '../../shared/ui/status';
import { EmptyStateComponent, ErrorStateComponent, SkeletonComponent } from '../../shared/ui/ui-kit';
import { EvacuationPanelComponent } from '../evacuation/evacuation-panel.component';
import { ActionDef, CaseTab, buildActionBar } from './case-actions';
import { CaseActionRunner } from './case-action-runner.service';
import { CaseContext } from './case-context.service';
import { CommunicationTabComponent } from './tabs/communication-tab.component';
import { DocumentsTabComponent } from './tabs/documents-tab.component';
import { NotesTabComponent } from './tabs/notes-tab.component';
import { OverviewTabComponent } from './tabs/overview-tab.component';
import { SlaAuditTabComponent } from './tabs/sla-audit-tab.component';
import { TimelineTabComponent } from './tabs/timeline-tab.component';

interface TabDef {
  id: CaseTab;
  label: string;
  icon: string;
}

/** Shared case workspace for all staff (content filtered by the server's `viewLevel`). */
@Component({
  selector: 'mk-case-workspace',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [CaseContext, CaseActionRunner],
  imports: [
    RouterLink,
    CdkMenu,
    CdkMenuItem,
    CdkMenuTrigger,
    I18nPipesModule,
    IconComponent,
    StatusBadgeComponent,
    PriorityBadgeComponent,
    SlaTimerComponent,
    EmptyStateComponent,
    ErrorStateComponent,
    SkeletonComponent,
    OverviewTabComponent,
    TimelineTabComponent,
    CommunicationTabComponent,
    DocumentsTabComponent,
    NotesTabComponent,
    SlaAuditTabComponent,
    EvacuationPanelComponent
  ],
  templateUrl: './case-workspace.component.html',
  styleUrl: './case-workspace.component.scss'
})
export class CaseWorkspaceComponent {
  /** Route parameter (component input binding). */
  readonly id = input.required<string>();
  /** Optional `?tab=` query parameter (e.g. links from the evacuation board). */
  readonly initialTab = input<string | undefined>(undefined, { alias: 'tab' });

  protected readonly ctx = inject(CaseContext);
  protected readonly runner = inject(CaseActionRunner);
  protected readonly i18n = inject(I18nService);
  protected readonly session = inject(SessionService);
  private readonly realtime = inject(RealtimeService);
  private readonly conflicts = inject(ConflictBus);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly lifecycles = LIFECYCLES;
  protected readonly tab = signal<CaseTab>('overview');
  protected readonly busyAction = signal<string | null>(null);
  protected readonly flash = signal(false);

  protected readonly c = computed(() => this.ctx.detail());
  protected readonly bar = computed(() => buildActionBar(this.c()?.allowedActions));
  protected readonly activeSla = computed(() =>
    (this.c()?.sla ?? [])
      .filter((s) => s.status !== 'Met' && s.status !== 'Cancelled')
      .sort((a, b) => new Date(a.dueAt).getTime() - new Date(b.dueAt).getTime())
      .slice(0, 3)
  );
  protected readonly openEscalations = computed(() => (this.c()?.escalations ?? []).filter((e) => e.status !== 'Resolved'));
  protected readonly backLink = computed(() => {
    switch (this.session.workspace()) {
      case 'insurance':
        return '/insurance/cases';
      case 'embassy':
        return '/embassy/cases';
      case 'evacuation':
        return this.session.has(P.Cases.ViewInternal) ? '/operations/inbox' : '/evacuation';
      case 'governance':
        return '/governance/cases';
      case 'admin':
        return '/governance/cases';
      default:
        return '/operations/inbox';
    }
  });

  protected readonly tabs = computed<TabDef[]>(() => {
    const c = this.c();
    if (!c) return [];
    const internal = c.viewLevel === 'Internal';
    const tabs: TabDef[] = [
      { id: 'overview', label: 'case.tabs.overview', icon: 'dashboard' },
      { id: 'timeline', label: 'case.tabs.timeline', icon: 'activity' }
    ];
    if (!this.session.hasRole('Auditor', 'GovernanceReviewer') || this.ctx.can('message')) tabs.push({ id: 'communication', label: 'case.tabs.communication', icon: 'message' });
    tabs.push({ id: 'documents', label: 'case.tabs.documents', icon: 'file' });
    if (internal) tabs.push({ id: 'notes', label: 'case.tabs.notes', icon: 'note' });
    const evacVisible =
      this.session.has(P.Evacuation.Default) && (c.evacuationStatus !== 'NotRequired' || this.ctx.can('requestEvacuation') || !!c.evacuation);
    if (evacVisible) tabs.push({ id: 'evacuation', label: 'case.tabs.evacuation', icon: 'plane' });
    if (internal || (c.sla?.length ?? 0) > 0) tabs.push({ id: 'sla', label: 'case.tabs.slaAudit', icon: 'clock' });
    return tabs;
  });

  protected readonly localTime = computed(() => this.c()?.localTimeZone ?? null);

  constructor() {
    effect(() => {
      const id = this.id();
      untracked(() => {
        this.tab.set((this.initialTab() as CaseTab | undefined) ?? 'overview');
        void this.ctx.load(id);
        void this.realtime.joinCase(id);
      });
    });
    this.destroyRef.onDestroy(() => void this.realtime.leaveCase(this.ctx.id()));

    const mine = <T extends { caseId: string }>(e: T) => e.caseId === this.ctx.id();
    merge(
      this.realtime.caseChanged$.pipe(filter(mine)),
      this.realtime.slaChanged$.pipe(filter(mine)),
      this.realtime.reconnected$,
      this.conflicts.conflicts$
    )
      .pipe(debounceTime(250), takeUntilDestroyed())
      .subscribe(() => {
        void this.ctx.reload();
        this.flash.set(true);
        setTimeout(() => this.flash.set(false), 1600);
      });

    // Keep the selected tab valid when the visible tabs change.
    effect(() => {
      const tabs = this.tabs();
      if (tabs.length && !tabs.some((t) => t.id === this.tab())) untracked(() => this.tab.set('overview'));
    });
  }

  protected async runAction(a: ActionDef): Promise<void> {
    if (a.tab) {
      this.tab.set(a.tab);
      return;
    }
    if (this.busyAction()) return;
    this.busyAction.set(a.key);
    try {
      await this.runner.run(a.key);
    } catch {
      /* the interceptor already surfaced the error */
    } finally {
      this.busyAction.set(null);
    }
  }

  protected btnClass(a: ActionDef): string {
    switch (a.tone) {
      case 'primary':
        return 'btn btn-primary';
      case 'danger':
        return 'btn btn-danger';
      case 'warning':
        return 'btn btn-warning';
      case 'soft':
        return 'btn btn-soft';
      default:
        return 'btn';
    }
  }

  protected lifecycleValue(c: CaseDetailDto, field: string): string {
    return (c as unknown as Record<string, string>)[field];
  }

  protected onTabKey(event: KeyboardEvent): void {
    const tabs = this.tabs();
    const i = tabs.findIndex((t) => t.id === this.tab());
    const rtl = this.i18n.isRtl();
    let next = i;
    if (event.key === (rtl ? 'ArrowLeft' : 'ArrowRight')) next = (i + 1) % tabs.length;
    else if (event.key === (rtl ? 'ArrowRight' : 'ArrowLeft')) next = (i - 1 + tabs.length) % tabs.length;
    else if (event.key === 'Home') next = 0;
    else if (event.key === 'End') next = tabs.length - 1;
    else return;
    event.preventDefault();
    this.tab.set(tabs[next]!.id);
    setTimeout(() => document.getElementById('tab-' + tabs[next]!.id)?.focus());
  }
}

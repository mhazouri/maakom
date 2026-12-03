import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { CasesApi, OperationsApi } from '../../../core/api/cases.api';
import { AuditEntryDto, EscalationDto, StateTransitionDto } from '../../../core/api/models';
import { P } from '../../../core/auth/permissions';
import { SessionService } from '../../../core/auth/session.service';
import { I18nService } from '../../../core/i18n/i18n.service';
import { DialogService } from '../../../shared/dialog/dialog.service';
import { I18nPipesModule } from '../../../shared/i18n-pipes';
import { SlaTimerComponent, StatusBadgeComponent } from '../../../shared/ui/badges';
import { IconComponent } from '../../../shared/ui/icon.component';
import { CaseContext } from '../case-context.service';

@Component({
  selector: 'mk-case-sla-audit',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, SlaTimerComponent, StatusBadgeComponent],
  template: `
    @let cs = ctx.detail()!;
    <div class="stack">
      <section class="card flush">
        <div class="card-head"><h2><mk-icon name="clock" />{{ 'sla.instances' | t }}</h2></div>
        <div class="table-wrap">
          <table class="table" data-testid="sla-table">
            <thead>
              <tr>
                <th>{{ 'sla.policy' | t }}</th>
                <th>{{ 'sla.started' | t }}</th>
                <th>{{ 'sla.due' | t }}</th>
                <th>{{ 'fields.status' | t }}</th>
                <th>{{ 'sla.timer' | t }}</th>
                <th class="num">{{ 'sla.elapsed' | t }}</th>
                <th class="num">{{ 'sla.factor' | t }}</th>
              </tr>
            </thead>
            <tbody>
              @for (s of cs.sla; track s.id) {
                <tr>
                  <td>
                    <strong>{{ s | bi: 'policyName' }}</strong>
                    <br /><small class="subtle mono">{{ s.policyCode }}{{ s.iteration > 1 ? ' #' + s.iteration : '' }}</small>
                  </td>
                  <td>{{ s.startedAt | dt: 'short' }}</td>
                  <td>{{ s.dueAt | dt: 'short' }}</td>
                  <td><mk-status enumName="SlaStatus" [value]="s.status" /></td>
                  <td><mk-sla-timer [dueAt]="s.dueAt" [warningAt]="s.warningAt" [status]="s.status" /></td>
                  <td class="num tabular">{{ s.elapsedSeconds | duration }}</td>
                  <td class="num tabular">{{ s.accelerationFactor }}×</td>
                </tr>
              } @empty {
                <tr>
                  <td colspan="7" class="muted">{{ 'sla.none' | t }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </section>

      @if (cs.escalations?.length) {
        <section class="card flush">
          <div class="card-head"><h2><mk-icon name="alert" />{{ 'nav.escalations' | t }}</h2></div>
          <div class="table-wrap">
            <table class="table">
              <thead>
                <tr>
                  <th>{{ 'escalations.type' | t }}</th>
                  <th>{{ 'escalations.level' | t }}</th>
                  <th>{{ 'fields.reason' | t }}</th>
                  <th>{{ 'escalations.raised' | t }}</th>
                  <th>{{ 'fields.status' | t }}</th>
                  <th class="actions-cell"><span class="sr-only">{{ 'common.actions' | t }}</span></th>
                </tr>
              </thead>
              <tbody>
                @for (e of cs.escalations; track e.id) {
                  <tr>
                    <td>{{ e.type | enum: 'EscalationType' }}</td>
                    <td>{{ e.level }}</td>
                    <td>
                      {{ e.reason }}
                      @if (e.resolutionNotes) {
                        <br /><small class="subtle">{{ e.resolutionNotes }}</small>
                      }
                    </td>
                    <td>{{ e.raisedAt | dt: 'short' }}</td>
                    <td><mk-status enumName="EscalationStatus" [value]="e.status" /></td>
                    <td class="actions-cell">
                      @if (canEscalate() && e.status !== 'Resolved') {
                        <button type="button" class="btn btn-sm btn-soft" (click)="resolve(e)"><mk-icon name="check" />{{ 'escalations.resolve' | t }}</button>
                      }
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      }

      @if (cs.viewLevel === 'Internal') {
        <section class="card flush">
          <div class="card-head"><h2><mk-icon name="route" />{{ 'transitions.title' | t }}</h2></div>
          <div class="table-wrap">
            <table class="table compact">
              <thead>
                <tr>
                  <th>{{ 'transitions.when' | t }}</th>
                  <th>{{ 'transitions.machine' | t }}</th>
                  <th>{{ 'transitions.change' | t }}</th>
                  <th>{{ 'transitions.actor' | t }}</th>
                  <th>{{ 'fields.reason' | t }}</th>
                </tr>
              </thead>
              <tbody>
                @for (tr of transitions(); track tr.id) {
                  <tr>
                    <td class="nowrap">{{ tr.occurredAt | dt: 'short' }}</td>
                    <td>{{ tr.machine | enum: 'CaseStateMachine' }}</td>
                    <td class="nowrap">
                      <span class="badge tone-outline">{{ tr.fromState }}</span> → <span class="badge tone-brand">{{ tr.toState }}</span>
                    </td>
                    <td>{{ tr.actorName }}</td>
                    <td>{{ tr.reason }}</td>
                  </tr>
                } @empty {
                  <tr>
                    <td colspan="5" class="muted">{{ 'common.none' | t }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      }

      @if (canAudit()) {
        <section class="card flush">
          <div class="card-head"><h2><mk-icon name="shieldCheck" />{{ 'nav.auditTrail' | t }}</h2></div>
          <div class="table-wrap">
            <table class="table compact" data-testid="case-audit">
              <thead>
                <tr>
                  <th>{{ 'transitions.when' | t }}</th>
                  <th>{{ 'audit.action' | t }}</th>
                  <th>{{ 'transitions.actor' | t }}</th>
                  <th>{{ 'audit.details' | t }}</th>
                  <th>{{ 'audit.result' | t }}</th>
                </tr>
              </thead>
              <tbody>
                @for (a of audit(); track a.id) {
                  <tr>
                    <td class="nowrap">{{ a.occurredAt | dt: 'short' }}</td>
                    <td class="mono">{{ a.action }}</td>
                    <td>
                      {{ a.actorName }}<br /><small class="subtle">{{ a.actorRoles }}</small>
                    </td>
                    <td>
                      <small>{{ a.details }}</small>
                      @if (a.reason) {
                        <br /><small class="subtle">{{ a.reason }}</small>
                      }
                    </td>
                    <td>
                      <span class="badge" [class.tone-success]="a.succeeded" [class.tone-danger]="!a.succeeded">{{
                        (a.succeeded ? 'audit.ok' : 'audit.failed') | t
                      }}</span>
                    </td>
                  </tr>
                } @empty {
                  <tr>
                    <td colspan="5" class="muted">{{ 'common.none' | t }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      }
    </div>
  `
})
export class SlaAuditTabComponent {
  protected readonly ctx = inject(CaseContext);
  private readonly cases = inject(CasesApi);
  private readonly ops = inject(OperationsApi);
  private readonly session = inject(SessionService);
  private readonly dialogs = inject(DialogService);
  private readonly i18n = inject(I18nService);
  protected readonly transitions = signal<StateTransitionDto[]>([]);
  protected readonly audit = signal<AuditEntryDto[]>([]);
  protected readonly canAudit = computed(() => this.session.has(P.Cases.ViewAudit));
  protected readonly canEscalate = computed(() => this.session.has(P.Cases.Escalate));

  constructor() {
    effect(() => {
      this.ctx.version();
      untracked(() => void this.load());
    });
  }

  private async load(): Promise<void> {
    const id = this.ctx.id();
    if (this.ctx.isInternal()) {
      this.transitions.set(
        await firstValueFrom(this.cases.transitions(id))
          .then((l) => [...l].sort((a, b) => new Date(b.occurredAt).getTime() - new Date(a.occurredAt).getTime()))
          .catch(() => [])
      );
    }
    if (this.canAudit()) {
      this.audit.set(
        await firstValueFrom(this.cases.audit(id))
          .then((l) => [...l].sort((a, b) => new Date(b.occurredAt).getTime() - new Date(a.occurredAt).getTime()))
          .catch(() => [])
      );
    }
  }

  async resolve(e: EscalationDto): Promise<void> {
    const r = await this.dialogs.form({
      title: this.i18n.t('escalations.resolve'),
      icon: 'check',
      fields: [{ key: 'reason', label: this.i18n.t('fields.resolutionNotes'), type: 'textarea', required: true, minLength: 3 }],
      submit: (v) => this.ops.resolveEscalation(e.id, { reason: v['reason'] }),
      successMessage: this.i18n.t('escalations.resolved')
    });
    if (r !== undefined) await this.ctx.reload();
  }
}

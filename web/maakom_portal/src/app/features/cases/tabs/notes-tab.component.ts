import { ChangeDetectionStrategy, Component, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { CasesApi, OperationsApi } from '../../../core/api/cases.api';
import { CaseNoteDto, CaseVisibility } from '../../../core/api/models';
import { I18nService } from '../../../core/i18n/i18n.service';
import { ToastService } from '../../../core/ui/toast.service';
import { I18nPipesModule } from '../../../shared/i18n-pipes';
import { VisibilityBadgeComponent } from '../../../shared/ui/badges';
import { IconComponent } from '../../../shared/ui/icon.component';
import { EmptyStateComponent, ErrorStateComponent, SkeletonComponent } from '../../../shared/ui/ui-kit';
import { CaseContext } from '../case-context.service';

@Component({
  selector: 'mk-case-notes',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, FormsModule, VisibilityBadgeComponent, SkeletonComponent, EmptyStateComponent, ErrorStateComponent],
  template: `
    <div class="grid" style="grid-template-columns: minmax(0, 1fr)">
      @if (ctx.can('addNote')) {
        <form class="card card-pad" (ngSubmit)="add()">
          <div class="field">
            <label for="note-text">{{ 'fields.note' | t }}</label>
            <textarea id="note-text" class="textarea" name="text" [(ngModel)]="text" rows="3" maxlength="4000" required data-testid="note-text"></textarea>
          </div>
          <div class="row mt-1">
            <div class="pill-tabs" role="radiogroup" [attr.aria-label]="'fields.visibility' | t">
              @for (v of visibilities; track v) {
                <button type="button" role="radio" [attr.aria-checked]="visibility === v" [attr.aria-pressed]="visibility === v" (click)="visibility = v">
                  <mk-icon [name]="v === 'Internal' ? 'lock' : v === 'Partner' ? 'users' : 'user'" />{{ v | enum: 'CaseVisibility' }}
                </button>
              }
            </div>
            <span class="subtle">{{ ('notes.hint' + visibility) | t }}</span>
            <span class="spacer"></span>
            <button type="submit" class="btn btn-primary" [disabled]="!text.trim() || saving()" data-testid="note-add">
              <mk-icon name="plus" />{{ 'actions.addNote' | t }}
            </button>
          </div>
        </form>
      }
      <section class="card">
        <div class="card-head"><h2><mk-icon name="note" />{{ 'case.tabs.notes' | t }}</h2></div>
        <div class="card-body">
          @if (loading() && !items().length) {
            <mk-skeleton [rows]="3" />
          } @else if (failed()) {
            <mk-error-state (retry)="load()" />
          } @else {
            <ul class="list-plain">
              @for (n of items(); track n.id) {
                <li>
                  <div class="row-between">
                    <strong>{{ n.authorName }}</strong>
                    <span class="row"><mk-visibility [value]="n.visibility" /><small class="subtle">{{ n.creationTime | dt: 'medium' }}</small></span>
                  </div>
                  <p class="pre" style="margin: 6px 0 0">{{ n.text }}</p>
                </li>
              } @empty {
                <mk-empty icon="note" [title]="'notes.empty' | t" />
              }
            </ul>
          }
        </div>
      </section>
    </div>
  `
})
export class NotesTabComponent {
  protected readonly ctx = inject(CaseContext);
  private readonly cases = inject(CasesApi);
  private readonly ops = inject(OperationsApi);
  private readonly toasts = inject(ToastService);
  private readonly i18n = inject(I18nService);
  protected readonly items = signal<CaseNoteDto[]>([]);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly saving = signal(false);
  protected readonly visibilities: CaseVisibility[] = ['Internal', 'Partner', 'Citizen'];
  protected text = '';
  protected visibility: CaseVisibility = 'Internal';

  constructor() {
    effect(() => {
      this.ctx.version();
      untracked(() => void this.load());
    });
  }

  async load(): Promise<void> {
    this.loading.set(true);
    try {
      const list = await firstValueFrom(this.cases.notes(this.ctx.id()));
      this.items.set([...list].sort((a, b) => new Date(b.creationTime).getTime() - new Date(a.creationTime).getTime()));
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  async add(): Promise<void> {
    if (!this.text.trim()) return;
    this.saving.set(true);
    try {
      await firstValueFrom(this.ops.addNote(this.ctx.id(), { text: this.text.trim(), visibility: this.visibility }));
      this.text = '';
      this.toasts.success(this.i18n.t('notes.added'));
      await this.load();
    } catch {
      /* toast shown */
    } finally {
      this.saving.set(false);
    }
  }
}

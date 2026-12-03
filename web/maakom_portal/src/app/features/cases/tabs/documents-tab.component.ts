import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { DocumentsApi } from '../../../core/api/common.api';
import { AttachmentCategory, AttachmentDto, CaseVisibility } from '../../../core/api/models';
import { SessionService } from '../../../core/auth/session.service';
import { I18nService } from '../../../core/i18n/i18n.service';
import { DownloadService } from '../../../core/ui/download.service';
import { ToastService } from '../../../core/ui/toast.service';
import { I18nPipesModule } from '../../../shared/i18n-pipes';
import { VisibilityBadgeComponent } from '../../../shared/ui/badges';
import { IconComponent } from '../../../shared/ui/icon.component';
import { EmptyStateComponent, ErrorStateComponent, SkeletonComponent } from '../../../shared/ui/ui-kit';
import { CaseActionRunner } from '../case-action-runner.service';
import { CaseContext } from '../case-context.service';

export const MAX_UPLOAD_BYTES = 10 * 1024 * 1024;
export const ACCEPTED_UPLOADS = '.pdf,.jpg,.jpeg,.png,.webp,.heic,.webm,.ogg,.mp4,.aac,.mp3,.wav,application/pdf,image/*,audio/*';

export function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(0)} KB`;
  return `${(bytes / 1024 / 1024).toFixed(1)} MB`;
}

@Component({
  selector: 'mk-case-documents',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, FormsModule, VisibilityBadgeComponent, SkeletonComponent, EmptyStateComponent, ErrorStateComponent],
  template: `
    <div class="stack">
      @if (ctx.can('uploadDocument')) {
        <section class="card">
          <div class="card-head"><h2><mk-icon name="upload" />{{ 'documents.upload' | t }}</h2></div>
          <form class="card-body" (ngSubmit)="upload()">
            <div class="form-grid">
              <div class="field full">
                <label for="doc-file">{{ 'documents.file' | t }}<span class="req">*</span></label>
                <input id="doc-file" class="input" type="file" [accept]="accepted" (change)="pick($event)" data-testid="doc-file" />
                <span class="hint">{{ 'documents.allowed' | t }}</span>
              </div>
              <div class="field">
                <label for="doc-cat">{{ 'fields.category' | t }}</label>
                <select id="doc-cat" class="select" name="category" [(ngModel)]="category">
                  @for (o of categories(); track o.value) {
                    <option [value]="o.value">{{ o.label }}</option>
                  }
                </select>
              </div>
              <div class="field">
                <label for="doc-vis">{{ 'fields.visibility' | t }}</label>
                <select id="doc-vis" class="select" name="visibility" [(ngModel)]="visibility">
                  @for (v of visibilities(); track v) {
                    <option [value]="v">{{ v | enum: 'CaseVisibility' }}</option>
                  }
                </select>
              </div>
              <div class="field full">
                <label for="doc-desc">{{ 'fields.description' | t }}</label>
                <input id="doc-desc" class="input" name="description" [(ngModel)]="description" maxlength="500" />
              </div>
            </div>
            <div class="row mt-2">
              <span class="spacer"></span>
              <button type="submit" class="btn btn-primary" [disabled]="!file() || uploading()" data-testid="doc-upload">
                @if (uploading()) {
                  <span class="spinner"></span>
                } @else {
                  <mk-icon name="upload" />
                }
                {{ 'documents.uploadAction' | t }}
              </button>
            </div>
          </form>
        </section>
      }
      <section class="card flush">
        <div class="card-head">
          <h2><mk-icon name="file" />{{ 'case.tabs.documents' | t }}</h2>
          <div class="card-head-actions"><span class="subtle">{{ 'documents.protectedNote' | t }}</span></div>
        </div>
        @if (loading() && !items().length) {
          <mk-skeleton [rows]="3" />
        } @else if (failed()) {
          <mk-error-state (retry)="load()" />
        } @else if (!items().length) {
          <mk-empty icon="file" [title]="'documents.empty' | t" />
        } @else {
          <div class="table-wrap">
            <table class="table" data-testid="documents-table">
              <thead>
                <tr>
                  <th>{{ 'documents.name' | t }}</th>
                  <th>{{ 'fields.category' | t }}</th>
                  <th>{{ 'fields.visibility' | t }}</th>
                  <th class="num">{{ 'documents.size' | t }}</th>
                  <th>{{ 'documents.uploadedBy' | t }}</th>
                  <th>{{ 'documents.uploadedAt' | t }}</th>
                  <th class="actions-cell"><span class="sr-only">{{ 'common.actions' | t }}</span></th>
                </tr>
              </thead>
              <tbody>
                @for (d of items(); track d.id) {
                  <tr>
                    <td>
                      <strong>{{ d.fileName }}</strong>
                      @if (d.isMedical) {
                        <span class="badge tone-danger"><mk-icon name="lock" />{{ 'documents.medical' | t }}</span>
                      }
                      @if (d.description) {
                        <br /><small class="subtle">{{ d.description }}</small>
                      }
                    </td>
                    <td>{{ d.category | enum: 'AttachmentCategory' }}</td>
                    <td><mk-visibility [value]="d.visibility" /></td>
                    <td class="num tabular">{{ size(d.sizeBytes) }}</td>
                    <td>{{ d.uploadedByName }}</td>
                    <td>{{ d.creationTime | dt: 'short' }}</td>
                    <td class="actions-cell">
                      <button type="button" class="btn btn-sm" (click)="download(d)" [disabled]="downloading() === d.id">
                        @if (downloading() === d.id) {
                          <span class="spinner"></span>
                        } @else {
                          <mk-icon name="download" />
                        }
                        {{ 'common.download' | t }}
                      </button>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </section>
    </div>
  `
})
export class DocumentsTabComponent {
  protected readonly ctx = inject(CaseContext);
  private readonly runner = inject(CaseActionRunner);
  private readonly api = inject(DocumentsApi);
  private readonly downloads = inject(DownloadService);
  private readonly toasts = inject(ToastService);
  private readonly i18n = inject(I18nService);
  private readonly session = inject(SessionService);

  protected readonly accepted = ACCEPTED_UPLOADS;
  protected readonly items = signal<AttachmentDto[]>([]);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly uploading = signal(false);
  protected readonly downloading = signal<string | null>(null);
  protected readonly file = signal<File | null>(null);
  protected category: AttachmentCategory = 'Supporting';
  protected visibility: CaseVisibility = 'Partner';
  protected description = '';
  protected readonly size = formatBytes;

  private readonly isEmbassy = computed(() => this.session.hasRole('EmbassyOfficer'));
  protected readonly categories = computed(() => this.runner.uploadCategories(this.isEmbassy()));
  protected readonly visibilities = computed<CaseVisibility[]>(() => (this.ctx.isInternal() ? ['Internal', 'Partner', 'Citizen'] : ['Partner', 'Citizen']));

  constructor() {
    effect(() => {
      this.ctx.version();
      untracked(() => void this.load());
    });
  }

  async load(): Promise<void> {
    this.loading.set(true);
    try {
      this.items.set(await firstValueFrom(this.api.list(this.ctx.id())));
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  protected pick(event: Event): void {
    const f = (event.target as HTMLInputElement).files?.[0] ?? null;
    if (f && f.size > MAX_UPLOAD_BYTES) {
      this.toasts.error(this.i18n.t('documents.tooLarge'));
      (event.target as HTMLInputElement).value = '';
      this.file.set(null);
      return;
    }
    this.file.set(f);
  }

  async upload(): Promise<void> {
    const f = this.file();
    if (!f) return;
    this.uploading.set(true);
    try {
      await firstValueFrom(this.api.upload(this.ctx.id(), f, this.category, this.visibility, this.description));
      this.toasts.success(this.i18n.t('documents.uploaded'));
      this.file.set(null);
      this.description = '';
      const input = document.getElementById('doc-file') as HTMLInputElement | null;
      if (input) input.value = '';
      await this.ctx.reload();
    } catch {
      /* toast shown */
    } finally {
      this.uploading.set(false);
    }
  }

  async download(d: AttachmentDto): Promise<void> {
    this.downloading.set(d.id);
    try {
      await this.downloads.download(this.api.downloadUrl(d.id), d.fileName ?? 'document');
    } catch {
      /* toast shown by interceptor */
    } finally {
      this.downloading.set(null);
    }
  }
}

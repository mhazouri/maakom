import { ChangeDetectionStrategy, Component, ElementRef, computed, effect, inject, input, signal, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { debounceTime, filter, firstValueFrom } from 'rxjs';
import { DocumentsApi, MessagingApi } from '../../../core/api/common.api';
import { AttachmentDto, ConversationDto, ConversationType, MessageDto, MessageType } from '../../../core/api/models';
import { I18nService } from '../../../core/i18n/i18n.service';
import { RealtimeService } from '../../../core/realtime/realtime.service';
import { DownloadService } from '../../../core/ui/download.service';
import { ToastService } from '../../../core/ui/toast.service';
import { I18nPipesModule } from '../../../shared/i18n-pipes';
import { IconComponent } from '../../../shared/ui/icon.component';
import { EmptyStateComponent, SkeletonComponent } from '../../../shared/ui/ui-kit';
import { CaseContext } from '../case-context.service';

/** Media type for an uploaded chat file. Pure, unit tested. */
export function mediaTypeFor(mime: string): MessageType {
  if (mime.startsWith('image/')) return 'Image';
  if (mime.startsWith('audio/') || mime === 'video/webm') return 'Voice';
  return 'Document';
}

export function newClientMessageId(): string {
  return typeof crypto !== 'undefined' && 'randomUUID' in crypto ? crypto.randomUUID() : `m-${Date.now()}-${Math.random().toString(16).slice(2)}`;
}

/** Renders a protected attachment (fetched as a blob with the bearer header). */
@Component({
  selector: 'mk-protected-media',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `
    @switch (kind()) {
      @case ('Voice') {
        @if (url()) {
          <audio controls preload="metadata" [src]="url()" [attr.aria-label]="i18n.t('chat.voiceMessage')"></audio>
        } @else {
          <button type="button" class="btn btn-sm" (click)="load()"><mk-icon name="play" />{{ i18n.t('chat.loadVoice') }}</button>
        }
      }
      @case ('Image') {
        @if (url()) {
          <a [href]="url()" target="_blank" rel="noopener"><img [src]="url()" [alt]="attachment().fileName || i18n.t('chat.image')" /></a>
        } @else {
          <span class="spinner muted"></span>
        }
      }
      @default {
        <button type="button" class="btn btn-sm" (click)="download()"><mk-icon name="file" />{{ attachment().fileName }}</button>
      }
    }
  `
})
export class ProtectedMediaComponent {
  protected readonly i18n = inject(I18nService);
  private readonly downloads = inject(DownloadService);
  private readonly docs = inject(DocumentsApi);
  readonly attachment = input.required<AttachmentDto>();
  readonly kind = input<MessageType>('Document');
  protected readonly url = signal<string | null>(null);

  constructor() {
    effect(() => {
      if (this.kind() === 'Image') untracked(() => void this.load());
    });
  }

  async load(): Promise<void> {
    try {
      this.url.set(await this.downloads.objectUrl(this.docs.downloadUrl(this.attachment().id)));
    } catch {
      this.url.set(null);
    }
  }

  download(): void {
    void this.downloads.download(this.docs.downloadUrl(this.attachment().id), this.attachment().fileName ?? 'document');
  }
}

const CONVERSATION_ORDER: ConversationType[] = ['CitizenOperations', 'OperationsPartner', 'OperationsEmbassy'];

@Component({
  selector: 'mk-case-communication',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, FormsModule, ProtectedMediaComponent, EmptyStateComponent, SkeletonComponent],
  template: `
    <section class="card flush comm">
      <div class="card-head">
        <h2><mk-icon name="message" />{{ 'case.tabs.communication' | t }}</h2>
        <div class="card-head-actions">
          <div class="pill-tabs" role="tablist" [attr.aria-label]="'chat.conversations' | t">
            @for (t of types(); track t) {
              <button type="button" role="tab" [attr.aria-selected]="selected() === t" (click)="select(t)" [attr.data-testid]="'conv-' + t">
                {{ t | enum: 'ConversationType' }}
                @if (unread(t); as n) {
                  <span class="badge tone-critical">{{ n }}</span>
                }
              </button>
            }
          </div>
        </div>
      </div>
      <div class="chat" #scroller role="log" aria-live="polite" [attr.aria-label]="selected() | enum: 'ConversationType'" data-testid="chat-log">
        @if (loading() && !messages().length) {
          <mk-skeleton [rows]="3" />
        }
        @for (m of messages(); track m.id) {
          @if (m.type === 'System') {
            <div class="bubble system">{{ m.body }}</div>
          } @else {
            <div class="bubble" [class.mine]="m.isMine">
              <div class="bubble-sender">
                {{ m.senderName || (m.senderKind | enum: 'ParticipantKind') }}
                <span class="badge tone-outline">{{ m.senderKind | enum: 'ParticipantKind' }}</span>
              </div>
              @if (m.body) {
                <div class="bubble-text">{{ m.body }}</div>
              }
              @if (m.attachment) {
                <mk-protected-media [attachment]="m.attachment" [kind]="m.type" />
              }
              <div class="bubble-meta">
                <span>{{ m.sentAt | dt: 'short' }}</span>
                @if (m.isMine) {
                  @switch (m.status) {
                    @case ('Read') {
                      <mk-icon name="checkDouble" class="read" [label]="'chat.read' | t" />
                    }
                    @case ('Delivered') {
                      <mk-icon name="checkDouble" [label]="'chat.delivered' | t" />
                    }
                    @default {
                      <mk-icon name="check" [label]="'chat.sent' | t" />
                    }
                  }
                }
              </div>
            </div>
          }
        } @empty {
          @if (!loading()) {
            <mk-empty icon="message" [title]="'chat.empty' | t" [message]="'chat.emptyHint' | t" />
          }
        }
      </div>
      @if (ctx.can('message')) {
        <form class="composer" (ngSubmit)="send()">
          <input #file type="file" hidden accept="image/*,audio/*,application/pdf,video/webm" (change)="sendFile($event)" />
          <button type="button" class="icon-btn" (click)="file.click()" [disabled]="sending()" [attr.aria-label]="'chat.attach' | t">
            <mk-icon name="paperclip" />
          </button>
          <label class="sr-only" for="chat-input">{{ 'chat.placeholder' | t }}</label>
          <textarea
            id="chat-input"
            class="textarea"
            rows="1"
            name="body"
            [(ngModel)]="draft"
            [placeholder]="'chat.placeholder' | t"
            (keydown.enter)="onEnter($event)"
            maxlength="4000"
            data-testid="chat-input"
          ></textarea>
          <button type="submit" class="btn btn-primary" [disabled]="sending() || !draft.trim()" data-testid="chat-send">
            @if (sending()) {
              <span class="spinner"></span>
            } @else {
              <mk-icon name="send" class="flip-rtl" />
            }
            {{ 'chat.send' | t }}
          </button>
        </form>
      } @else {
        <p class="card-foot muted">{{ 'chat.readOnly' | t }}</p>
      }
    </section>
  `
})
export class CommunicationTabComponent {
  protected readonly ctx = inject(CaseContext);
  private readonly api = inject(MessagingApi);
  private readonly realtime = inject(RealtimeService);
  private readonly toasts = inject(ToastService);
  private readonly i18n = inject(I18nService);
  private readonly scroller = viewChild<ElementRef<HTMLElement>>('scroller');

  protected readonly conversations = signal<ConversationDto[]>([]);
  protected readonly selected = signal<ConversationType>('CitizenOperations');
  protected readonly messages = signal<MessageDto[]>([]);
  protected readonly loading = signal(false);
  protected readonly sending = signal(false);
  protected draft = '';

  protected readonly types = computed<ConversationType[]>(() => {
    const c = this.ctx.detail();
    const fromServer = this.conversations().map((x) => x.type);
    const defaults: ConversationType[] =
      c?.viewLevel === 'Internal'
        ? CONVERSATION_ORDER
        : c?.embassyOrganizationId && !c.insuranceCompanyId
          ? ['OperationsEmbassy']
          : fromServer.length
            ? []
            : ['OperationsPartner'];
    const set = new Set<ConversationType>([...fromServer, ...defaults]);
    return CONVERSATION_ORDER.filter((t) => set.has(t));
  });

  constructor() {
    void this.init();
    this.realtime.messagePosted$
      .pipe(
        filter((e) => e.caseId === this.ctx.id()),
        takeUntilDestroyed()
      )
      .subscribe((e) => {
        if (e.conversationType === this.selected()) void this.loadMessages(true);
        else void this.loadConversations();
      });
    this.realtime.messageStatus$
      .pipe(
        filter((e) => e.caseId === this.ctx.id()),
        debounceTime(200),
        takeUntilDestroyed()
      )
      .subscribe((e) => {
        const ids = new Set(e.messageIds);
        this.messages.update((list) => list.map((m) => (ids.has(m.id) ? { ...m, status: e.status as MessageDto['status'] } : m)));
      });
    this.realtime.reconnected$.pipe(takeUntilDestroyed()).subscribe(() => void this.loadMessages(true));
  }

  private async init(): Promise<void> {
    await this.loadConversations();
    const types = this.types();
    const firstUnread = this.conversations().find((c) => c.unreadCount > 0)?.type;
    this.selected.set(firstUnread ?? types[0] ?? 'CitizenOperations');
    await this.loadMessages(true);
  }

  protected unread(t: ConversationType): number {
    return this.conversations().find((c) => c.type === t)?.unreadCount ?? 0;
  }

  protected select(t: ConversationType): void {
    if (t === this.selected()) return;
    this.selected.set(t);
    this.messages.set([]);
    void this.loadMessages(true);
  }

  private async loadConversations(): Promise<void> {
    try {
      this.conversations.set(await firstValueFrom(this.api.conversations(this.ctx.id())));
    } catch {
      /* handled globally */
    }
  }

  private async loadMessages(markRead: boolean): Promise<void> {
    const type = this.selected();
    this.loading.set(true);
    try {
      const list = await firstValueFrom(this.api.messages(this.ctx.id(), type));
      if (type !== this.selected()) return;
      this.messages.set(list);
      this.scrollToEnd();
      if (markRead && list.some((m) => !m.isMine && m.status !== 'Read')) {
        await firstValueFrom(this.api.mark(this.ctx.id(), type, 'Read')).catch(() => 0);
        this.conversations.update((cs) => cs.map((c) => (c.type === type ? { ...c, unreadCount: 0 } : c)));
      }
    } catch {
      /* 404 when the conversation does not exist yet → empty */
      this.messages.set([]);
    } finally {
      this.loading.set(false);
    }
  }

  protected onEnter(event: Event): void {
    const e = event as KeyboardEvent;
    if (e.shiftKey) return;
    e.preventDefault();
    void this.send();
  }

  async send(): Promise<void> {
    const body = this.draft.trim();
    if (!body || this.sending()) return;
    this.sending.set(true);
    try {
      const msg = await firstValueFrom(this.api.send(this.ctx.id(), { conversationType: this.selected(), body, clientMessageId: newClientMessageId() }));
      this.draft = '';
      this.messages.update((l) => (l.some((m) => m.id === msg.id) ? l : [...l, msg]));
      this.scrollToEnd();
    } catch {
      /* toast shown */
    } finally {
      this.sending.set(false);
    }
  }

  async sendFile(event: Event): Promise<void> {
    const inputEl = event.target as HTMLInputElement;
    const file = inputEl.files?.[0];
    inputEl.value = '';
    if (!file) return;
    if (file.size > 10 * 1024 * 1024) {
      this.toasts.error(this.i18n.t('documents.tooLarge'));
      return;
    }
    this.sending.set(true);
    try {
      const msg = await firstValueFrom(
        this.api.sendMedia(this.ctx.id(), file, this.selected(), mediaTypeFor(file.type), this.draft.trim(), newClientMessageId())
      );
      this.draft = '';
      this.messages.update((l) => [...l, msg]);
      this.scrollToEnd();
    } catch {
      /* toast shown */
    } finally {
      this.sending.set(false);
    }
  }

  private scrollToEnd(): void {
    setTimeout(() => {
      const el = this.scroller()?.nativeElement;
      if (el) el.scrollTop = el.scrollHeight;
    });
  }
}

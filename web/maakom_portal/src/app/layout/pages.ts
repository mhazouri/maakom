import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { NotificationsApi } from '../core/api/common.api';
import { NotificationDto } from '../core/api/models';
import { AuthService } from '../core/auth/auth.service';
import { BRAND } from '../core/brand/brand';
import { SessionService } from '../core/auth/session.service';
import { I18nService } from '../core/i18n/i18n.service';
import { NotificationCenter, severityTone, toPortalRoute } from '../core/realtime/notification-center.service';
import { I18nPipesModule } from '../shared/i18n-pipes';
import { IconComponent } from '../shared/ui/icon.component';
import { BrandMarkComponent, EmptyStateComponent, ErrorStateComponent, PagerComponent, SkeletonComponent } from '../shared/ui/ui-kit';

/** Signed-out landing (after logout or when the identity provider is unreachable). */
@Component({
  selector: 'mk-welcome',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [BrandMarkComponent, IconComponent, I18nPipesModule],
  template: `
    <div class="welcome">
      <section class="hero" aria-labelledby="w-title">
        <mk-brand-mark [size]="72" />
        <h1 id="w-title">{{ brand.nameEn }} <span lang="ar">{{ brand.nameAr }}</span></h1>
        <p class="tag" lang="ar" dir="rtl">معك أينما كنت</p>
        <p class="tag">With you, wherever you are.</p>
        <p class="lead">{{ 'welcome.lead' | t }}</p>
        @if (error()) {
          <div class="callout tone-danger" role="alert">
            <mk-icon name="alert" />
            <p>{{ (error() === 'profile' ? 'welcome.profileError' : 'welcome.authError') | t }} {{ auth.initError() || '' }}</p>
          </div>
        }
        <div class="row" style="justify-content:center">
          <button type="button" class="btn btn-primary btn-lg" (click)="auth.login()" data-testid="sign-in">
            <mk-icon name="lock" />{{ 'auth.signIn' | t }}
          </button>
          <button type="button" class="btn btn-lg" (click)="i18n.toggle()"><mk-icon name="globe" />{{ i18n.lang() === 'en' ? 'العربية' : 'English' }}</button>
        </div>
        <p class="fine">{{ 'welcome.fine' | t }}</p>
      </section>
    </div>
  `,
  styles: `
    .welcome {
      min-height: calc(100vh - 30px);
      display: grid;
      place-items: center;
      padding: 24px;
      background:
        radial-gradient(900px 500px at 80% 0%, rgba(var(--mk-accent-rgb), 0.18), transparent 60%),
        radial-gradient(700px 400px at 0% 100%, rgba(196, 133, 32, 0.12), transparent 60%);
    }
    .hero {
      max-width: 560px;
      text-align: center;
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 12px;
      background: #fff;
      border: 1px solid var(--mk-line);
      border-radius: 28px;
      padding: 40px 32px;
      box-shadow: var(--mk-shadow);
    }
    h1 {
      font-size: 2rem;
      color: var(--mk-primary);
    }
    .tag {
      margin: 0;
      color: var(--mk-link);
      font-weight: 600;
    }
    .lead {
      color: var(--mk-muted);
      margin: 8px 0 12px;
    }
    .fine {
      font-size: 0.78rem;
      color: var(--mk-subtle);
      margin-top: 12px;
    }
  `
})
export class WelcomePage {
  protected readonly auth = inject(AuthService);
  protected readonly brand = inject(BRAND);
  protected readonly i18n = inject(I18nService);
  protected readonly error = signal(inject(ActivatedRoute).snapshot.queryParamMap.get('error'));
}

@Component({
  selector: 'mk-forbidden',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmptyStateComponent, RouterLink, I18nPipesModule],
  template: `
    <div class="page">
      <div class="card">
        <mk-empty icon="lock" [title]="'errors.forbiddenTitle' | t" [message]="'errors.forbiddenMessage' | t">
          <a class="btn btn-primary" [routerLink]="session.home()">{{ 'common.backHome' | t }}</a>
        </mk-empty>
      </div>
    </div>
  `
})
export class ForbiddenPage {
  protected readonly session = inject(SessionService);
}

@Component({
  selector: 'mk-not-found',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmptyStateComponent, RouterLink, I18nPipesModule],
  template: `
    <div class="page">
      <div class="card" data-testid="not-found">
        <mk-empty icon="search" [title]="'errors.notFoundTitle' | t" [message]="'errors.notFoundMessage' | t">
          <a class="btn btn-primary" [routerLink]="session.home()">{{ 'common.backHome' | t }}</a>
        </mk-empty>
      </div>
    </div>
  `
})
export class NotFoundPage {
  protected readonly session = inject(SessionService);
}

/** Citizens use the mobile/web citizen app, not the administrative portal. */
@Component({
  selector: 'mk-citizen-notice',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmptyStateComponent, I18nPipesModule],
  template: `
    <div class="page">
      <div class="card">
        <mk-empty icon="user" [title]="'citizen.title' | t" [message]="'citizen.message' | t">
          <a class="btn btn-primary" href="/citizen/">{{ 'citizen.open' | t }}</a>
        </mk-empty>
      </div>
    </div>
  `
})
export class CitizenNoticePage {}

/** Full notifications list with mark-as-read. */
@Component({
  selector: 'mk-notifications-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent, RouterLink, I18nPipesModule, EmptyStateComponent, ErrorStateComponent, SkeletonComponent, PagerComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="bell" />{{ 'nav.sections.personal' | t }}</span>
          <h1>{{ 'nav.notifications' | t }}</h1>
          <p class="subtitle">{{ 'notifications.subtitle' | t }}</p>
        </div>
        <div class="actions">
          <div class="pill-tabs" role="tablist">
            <button type="button" role="tab" [attr.aria-selected]="!unreadOnly()" (click)="setUnread(false)">{{ 'common.all' | t }}</button>
            <button type="button" role="tab" [attr.aria-selected]="unreadOnly()" (click)="setUnread(true)">{{ 'notifications.unread' | t }}</button>
          </div>
          <button type="button" class="btn" (click)="markAll()" [disabled]="center.unread() === 0"><mk-icon name="checkDouble" />{{ 'notifications.markAllRead' | t }}</button>
        </div>
      </header>
      <div class="card flush">
        @if (loading()) {
          <mk-skeleton [rows]="6" />
        } @else if (failed()) {
          <mk-error-state (retry)="load()" />
        } @else {
          <ul class="list-plain notif-list">
            @for (n of items(); track n.id) {
              <li class="notif" [class.unread]="!n.isRead">
                <span class="badge tone-{{ tone(n) }}"><span class="dot"></span>{{ ('severity.' + (n.severity || 'info')) | t }}</span>
                <div class="notif-text">
                  <strong>{{ i18n.pick(n.titleEn, n.titleAr) }}</strong>
                  <p>{{ i18n.pick(n.bodyEn, n.bodyAr) }}</p>
                  <small class="subtle">{{ n.creationTime | dt: 'medium' }} · {{ n.creationTime | ago }}</small>
                </div>
                <div class="row">
                  @if (route(n); as r) {
                    <a class="btn btn-sm" [routerLink]="r" (click)="read(n)"><mk-icon name="external" />{{ 'common.open' | t }}</a>
                  }
                  @if (!n.isRead) {
                    <button type="button" class="btn btn-sm btn-ghost" (click)="read(n)"><mk-icon name="check" />{{ 'notifications.markRead' | t }}</button>
                  }
                </div>
              </li>
            } @empty {
              <mk-empty icon="bell" [title]="'notifications.empty' | t" />
            }
          </ul>
          <mk-pager [total]="total()" [skip]="skip()" [take]="take" (pageChange)="skip.set($event); load()" />
        }
      </div>
    </div>
  `,
  styles: `
    .notif-list {
      padding: 0 16px;
    }
    .notif {
      display: grid;
      grid-template-columns: auto 1fr auto;
      gap: 14px;
      align-items: start;
      padding: 14px 0;
    }
    .notif.unread strong {
      color: var(--mk-primary);
    }
    .notif-text p {
      margin: 2px 0;
      color: var(--mk-ink-2);
    }
    @media (max-width: 640px) {
      .notif {
        grid-template-columns: 1fr;
      }
    }
  `
})
export class NotificationsPage {
  protected readonly i18n = inject(I18nService);
  protected readonly center = inject(NotificationCenter);
  private readonly api = inject(NotificationsApi);
  protected readonly items = signal<NotificationDto[]>([]);
  protected readonly total = signal(0);
  protected readonly skip = signal(0);
  protected readonly take = 25;
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly unreadOnly = signal(false);
  protected readonly tone = (n: NotificationDto) => severityTone(n.severity);
  protected readonly route = (n: NotificationDto) => toPortalRoute(n.link, n.caseId);
  protected readonly unreadCount = computed(() => this.center.unread());

  constructor() {
    void this.load();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    this.failed.set(false);
    try {
      const r = await firstValueFrom(this.api.list({ skipCount: this.skip(), maxResultCount: this.take, unreadOnly: this.unreadOnly() || undefined }));
      this.items.set(r.items);
      this.total.set(r.totalCount);
      this.center.unread.set(r.unreadCount);
    } catch {
      this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  setUnread(v: boolean): void {
    this.unreadOnly.set(v);
    this.skip.set(0);
    void this.load();
  }

  async read(n: NotificationDto): Promise<void> {
    await this.center.markRead(n).catch(() => undefined);
    this.items.update((l) => l.map((x) => (x.id === n.id ? { ...x, isRead: true } : x)));
  }

  async markAll(): Promise<void> {
    await this.center.markAllRead();
    this.items.update((l) => l.map((x) => ({ ...x, isRead: true })));
  }
}

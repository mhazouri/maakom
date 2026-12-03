import { CdkConnectedOverlay, CdkOverlayOrigin } from '@angular/cdk/overlay';
import { CdkMenu, CdkMenuItem, CdkMenuTrigger } from '@angular/cdk/menu';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { AuthService } from '../core/auth/auth.service';
import { BRAND } from '../core/brand/brand';
import { SessionService } from '../core/auth/session.service';
import { I18nPipesModule } from '../shared/i18n-pipes';
import { I18nService } from '../core/i18n/i18n.service';
import { visibleNavigation } from '../core/nav/navigation';
import { NotificationCenter, toPortalRoute } from '../core/realtime/notification-center.service';
import { RealtimeService } from '../core/realtime/realtime.service';
import { NotificationDto } from '../core/api/models';
import { IconComponent } from '../shared/ui/icon.component';
import { BrandMarkComponent } from '../shared/ui/ui-kit';

@Component({
  selector: 'mk-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    IconComponent,
    BrandMarkComponent,
    CdkOverlayOrigin,
    CdkConnectedOverlay,
    CdkMenu,
    CdkMenuItem,
    CdkMenuTrigger,
    I18nPipesModule
  ],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss'
})
export class ShellComponent {
  protected readonly i18n = inject(I18nService);
  protected readonly brand = inject(BRAND);
  protected readonly session = inject(SessionService);
  protected readonly auth = inject(AuthService);
  protected readonly realtime = inject(RealtimeService);
  protected readonly notifications = inject(NotificationCenter);
  private readonly router = inject(Router);

  protected readonly navOpen = signal(false);
  protected readonly bellOpen = signal(false);
  protected readonly nav = computed(() => {
    this.session.permissions();
    return visibleNavigation(this.session);
  });
  protected readonly orgName = computed(() => {
    const me = this.session.me();
    return me ? this.i18n.pick(me.organizationNameEn, me.organizationNameAr) : '';
  });
  protected readonly roleLabels = computed(() => (this.session.me()?.roles ?? []).map((r) => this.i18n.enumLabel('Role', r)).join(' · '));

  constructor() {
    this.router.events
      .pipe(
        filter((e) => e instanceof NavigationEnd),
        takeUntilDestroyed()
      )
      .subscribe(() => {
        this.navOpen.set(false);
        this.bellOpen.set(false);
      });
  }

  protected toggleBell(): void {
    const open = !this.bellOpen();
    this.bellOpen.set(open);
    if (open) void this.notifications.refresh();
  }

  protected async openNotification(n: NotificationDto): Promise<void> {
    this.bellOpen.set(false);
    void this.notifications.markRead(n).catch(() => undefined);
    const route = toPortalRoute(n.link, n.caseId);
    if (route) await this.router.navigateByUrl(route);
  }

  protected logout(): void {
    void this.realtime.stop();
    this.auth.logout();
  }
}

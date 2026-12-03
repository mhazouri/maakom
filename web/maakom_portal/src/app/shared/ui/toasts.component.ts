import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { I18nService } from '../../core/i18n/i18n.service';
import { ToastService } from '../../core/ui/toast.service';
import { IconComponent } from './icon.component';

@Component({
  selector: 'mk-toasts',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent, RouterLink],
  template: `
    <section class="toasts" aria-live="polite" aria-relevant="additions" [attr.aria-label]="i18n.t('common.notifications')">
      @for (t of toasts.toasts(); track t.id) {
        <div class="toast tone-{{ t.tone }}" [attr.role]="t.tone === 'danger' ? 'alert' : 'status'" data-testid="toast">
          <span class="toast-icon"
            ><mk-icon [name]="t.tone === 'danger' ? 'alert' : t.tone === 'success' ? 'check' : t.tone === 'warning' ? 'alert' : 'bell'"
          /></span>
          <div class="toast-text">
            <strong>{{ t.title }}</strong>
            @if (t.message) {
              <p>{{ t.message }}</p>
            }
            @if (t.link) {
              <a [routerLink]="t.link" (click)="toasts.dismiss(t.id)">{{ t.linkLabel || i18n.t('common.open') }}</a>
            }
          </div>
          <button type="button" class="icon-btn sm" (click)="toasts.dismiss(t.id)" [attr.aria-label]="i18n.t('common.dismiss')"><mk-icon name="x" /></button>
        </div>
      }
    </section>
  `
})
export class ToastsComponent {
  protected readonly toasts = inject(ToastService);
  protected readonly i18n = inject(I18nService);
}

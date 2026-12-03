import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { I18nService } from './core/i18n/i18n.service';
import { DemoBannerComponent } from './shared/ui/ui-kit';
import { ToastsComponent } from './shared/ui/toasts.component';

@Component({
  selector: 'mk-root',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, DemoBannerComponent, ToastsComponent],
  template: `
    <button type="button" class="skip-link" (click)="skipToContent()">{{ i18n.t('common.skipToContent') }}</button>
    <mk-demo-banner />
    <router-outlet />
    <mk-toasts />
  `
})
export class App {
  protected readonly i18n = inject(I18nService);

  skipToContent(): void {
    const main = document.getElementById('main');
    main?.focus();
    main?.scrollIntoView();
  }
}

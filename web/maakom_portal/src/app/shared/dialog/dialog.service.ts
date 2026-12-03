import { Dialog, DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { ComponentType } from '@angular/cdk/portal';
import { createGlobalPositionStrategy } from '@angular/cdk/overlay';
import { ChangeDetectionStrategy, Component, Injectable, Injector, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../core/i18n/i18n.service';
import { IconComponent } from '../ui/icon.component';
import { FormDialogComponent, FormDialogConfig } from './form-dialog.component';

export interface ConfirmConfig {
  title: string;
  message: string;
  confirmLabel?: string;
  tone?: 'brand' | 'danger';
  icon?: string;
}

@Component({
  selector: 'mk-confirm-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `
    <div class="dialog" role="alertdialog" aria-labelledby="cf-title" aria-describedby="cf-msg" data-testid="confirm-dialog">
      <header class="dialog-head">
        <span class="dialog-icon" [class.danger]="data.tone === 'danger'"><mk-icon [name]="data.icon || 'info'" /></span>
        <div>
          <h2 id="cf-title">{{ data.title }}</h2>
          <p id="cf-msg">{{ data.message }}</p>
        </div>
      </header>
      <footer class="dialog-foot">
        <button type="button" class="btn" (click)="ref.close(false)">{{ i18n.t('common.cancel') }}</button>
        <button
          type="button"
          class="btn"
          [class.btn-danger]="data.tone === 'danger'"
          [class.btn-primary]="data.tone !== 'danger'"
          (click)="ref.close(true)"
          data-testid="confirm-ok"
        >
          {{ data.confirmLabel || i18n.t('common.confirm') }}
        </button>
      </footer>
    </div>
  `
})
export class ConfirmDialogComponent {
  protected readonly ref = inject<DialogRef<boolean>>(DialogRef);
  protected readonly data = inject<ConfirmConfig>(DIALOG_DATA);
  protected readonly i18n = inject(I18nService);
}

/** Opens accessible modal dialogs and side drawers (CDK Dialog: focus trap, Esc, restore focus, RTL aware). */
@Injectable({ providedIn: 'root' })
export class DialogService {
  private readonly dialog = inject(Dialog);
  private readonly i18n = inject(I18nService);
  private readonly injector = inject(Injector);

  form<R = unknown>(config: FormDialogConfig): Promise<R | undefined> {
    const ref = this.dialog.open<R, FormDialogConfig>(FormDialogComponent, {
      data: config,
      panelClass: 'mk-dialog-panel',
      backdropClass: 'mk-backdrop',
      direction: this.i18n.dir(),
      autoFocus: 'first-tabbable',
      restoreFocus: true,
      ariaLabelledBy: 'dlg-title'
    });
    return firstValueFrom(ref.closed);
  }

  async confirm(config: ConfirmConfig): Promise<boolean> {
    const ref = this.dialog.open<boolean, ConfirmConfig>(ConfirmDialogComponent, {
      data: config,
      panelClass: 'mk-dialog-panel',
      backdropClass: 'mk-backdrop',
      direction: this.i18n.dir(),
      autoFocus: 'dialog',
      restoreFocus: true
    });
    return (await firstValueFrom(ref.closed)) === true;
  }

  open<R, D>(component: ComponentType<unknown>, data: D, opts: { drawer?: boolean } = {}): DialogRef<R, unknown> {
    return this.dialog.open<R, D>(component, {
      data,
      panelClass: opts.drawer ? 'mk-drawer-panel' : 'mk-dialog-panel',
      backdropClass: 'mk-backdrop',
      direction: this.i18n.dir(),
      autoFocus: 'first-tabbable',
      restoreFocus: true,
      ...(opts.drawer ? { positionStrategy: createGlobalPositionStrategy(this.injector).top('0').end('0') } : {})
    });
  }
}

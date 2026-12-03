import { NgModule } from '@angular/core';
import { I18N_PIPES } from '../core/i18n/i18n.pipes';

/** Convenience bundle of the i18n/format pipes for standalone component `imports`. */
@NgModule({ imports: [...I18N_PIPES], exports: [...I18N_PIPES] })
export class I18nPipesModule {}

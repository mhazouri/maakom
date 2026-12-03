import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { TitleStrategy, provideRouter, withComponentInputBinding, withInMemoryScrolling, withRouterConfig } from '@angular/router';
import { provideOAuthClient } from 'angular-oauth2-oidc';
import { routes } from './app.routes';
import { AuthService } from './core/auth/auth.service';
import { BRAND, BRANDS, BrandDefinition, BrandTitleStrategy, DEFAULT_BRAND } from './core/brand';
import { RUNTIME_CONFIG, RuntimeConfig } from './core/config/runtime-config';
import { authHeadersInterceptor, errorInterceptor } from './core/http/interceptors';
import { I18nService } from './core/i18n/i18n.service';

export function appConfig(runtime: RuntimeConfig, brand: BrandDefinition = BRANDS[DEFAULT_BRAND]): ApplicationConfig {
  return {
    providers: [
      provideBrowserGlobalErrorListeners(),
      { provide: RUNTIME_CONFIG, useValue: runtime },
      { provide: BRAND, useValue: brand },
      { provide: TitleStrategy, useClass: BrandTitleStrategy },
      provideRouter(
        routes,
        withComponentInputBinding(),
        withInMemoryScrolling({ scrollPositionRestoration: 'top' }),
        withRouterConfig({ paramsInheritanceStrategy: 'always' })
      ),
      provideHttpClient(withInterceptors([authHeadersInterceptor, errorInterceptor])),
      provideOAuthClient(),
      provideAppInitializer(async () => {
        const i18n = inject(I18nService);
        const auth = inject(AuthService);
        await i18n.init();
        await auth.init();
      })
    ]
  };
}

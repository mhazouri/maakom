import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding, withInMemoryScrolling, withRouterConfig } from '@angular/router';
import { provideOAuthClient } from 'angular-oauth2-oidc';
import { routes } from './app.routes';
import { AuthService } from './core/auth/auth.service';
import { RUNTIME_CONFIG, RuntimeConfig } from './core/config/runtime-config';
import { authHeadersInterceptor, errorInterceptor } from './core/http/interceptors';
import { I18nService } from './core/i18n/i18n.service';

export function appConfig(runtime: RuntimeConfig): ApplicationConfig {
  return {
    providers: [
      provideBrowserGlobalErrorListeners(),
      { provide: RUNTIME_CONFIG, useValue: runtime },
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

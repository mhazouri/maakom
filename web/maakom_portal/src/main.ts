import { bootstrapApplication } from '@angular/platform-browser';
import { App } from './app/app';
import { appConfig } from './app/app.config';
import { applyBrand, loadBrand } from './app/core/brand/brand';
import { loadRuntimeConfig } from './app/core/config/runtime-config';

loadRuntimeConfig()
  .then(async (runtime) => {
    const brand = await loadBrand(runtime.apiBaseUrl);
    applyBrand(brand);
    return bootstrapApplication(App, appConfig(runtime, brand));
  })
  .catch((err: unknown) => {
    console.error(err);
    const box = document.createElement('div');
    box.setAttribute('role', 'alert');
    box.style.cssText =
      'max-width:560px;margin:80px auto;padding:24px;font-family:system-ui;border:1px solid var(--mk-line);border-radius:16px;background:#fff';
    box.innerHTML =
      '<h1 style="color:var(--mk-primary);font-size:20px;margin:0 0 8px">The administrative portal could not start</h1>' +
      '<p style="color:var(--mk-muted)">The runtime configuration or the platform API is unavailable. Please retry shortly.</p>' +
      '<p dir="rtl" lang="ar" style="color:var(--mk-muted)">تعذّر تشغيل البوابة. يرجى المحاولة لاحقاً.</p>';
    document.body.appendChild(box);
  });

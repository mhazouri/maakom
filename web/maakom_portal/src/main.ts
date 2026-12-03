import { bootstrapApplication } from '@angular/platform-browser';
import { App } from './app/app';
import { appConfig } from './app/app.config';
import { loadRuntimeConfig } from './app/core/config/runtime-config';

loadRuntimeConfig()
  .then((runtime) => bootstrapApplication(App, appConfig(runtime)))
  .catch((err: unknown) => {
    console.error(err);
    const box = document.createElement('div');
    box.setAttribute('role', 'alert');
    box.style.cssText = 'max-width:560px;margin:80px auto;padding:24px;font-family:system-ui;border:1px solid #e1e8e4;border-radius:16px;background:#fff';
    box.innerHTML =
      '<h1 style="color:#124B3C;font-size:20px;margin:0 0 8px">MA\'AKOM portal could not start</h1>' +
      '<p style="color:#56635e">The runtime configuration or the platform API is unavailable. Please retry shortly.</p>' +
      '<p dir="rtl" lang="ar" style="color:#56635e">تعذّر تشغيل البوابة. يرجى المحاولة لاحقاً.</p>';
    document.body.appendChild(box);
  });

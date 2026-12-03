import { Injectable, inject } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';
import { BRAND } from './brand';

/** Document title = "<route title> · <brand name>" (or the brand name alone), so tab titles follow the active brand. */
export function brandedTitle(routeTitle: string | undefined, brandName: string): string {
  const title = (routeTitle ?? '').trim();
  return title ? `${title} · ${brandName}` : brandName;
}

@Injectable()
export class BrandTitleStrategy extends TitleStrategy {
  private readonly title = inject(Title);
  private readonly brand = inject(BRAND);

  override updateTitle(snapshot: RouterStateSnapshot): void {
    this.title.setTitle(brandedTitle(this.buildTitle(snapshot), this.brand.nameEn));
  }
}

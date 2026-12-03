import { HttpClient, HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

/** Parses `Content-Disposition` (RFC 5987 `filename*` first). Pure, unit tested. */
export function fileNameFromDisposition(header: string | null | undefined): string | null {
  if (!header) return null;
  const star = /filename\*\s*=\s*(?:UTF-8'')?([^;]+)/i.exec(header);
  if (star?.[1]) {
    try {
      return decodeURIComponent(star[1].trim().replace(/^"|"$/g, ''));
    } catch {
      /* fall through */
    }
  }
  const plain = /filename\s*=\s*("?)([^";]+)\1/i.exec(header);
  return plain?.[2]?.trim() ?? null;
}

/** Authenticated blob fetching (bearer header via interceptor) – credentials never go into URLs. */
@Injectable({ providedIn: 'root' })
export class DownloadService {
  private readonly http = inject(HttpClient);
  private readonly objectUrls = new Map<string, Promise<string>>();

  async fetchBlob(url: string): Promise<{ blob: Blob; fileName: string | null }> {
    const response: HttpResponse<Blob> = await firstValueFrom(this.http.get(url, { responseType: 'blob', observe: 'response' }));
    return { blob: response.body ?? new Blob(), fileName: fileNameFromDisposition(response.headers.get('Content-Disposition')) };
  }

  /** Triggers a browser download of a protected file. */
  async download(url: string, fallbackName: string): Promise<void> {
    const { blob, fileName } = await this.fetchBlob(url);
    const objectUrl = URL.createObjectURL(blob);
    const anchor = document.createElement('a');
    anchor.href = objectUrl;
    anchor.download = fileName ?? fallbackName;
    anchor.rel = 'noopener';
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    setTimeout(() => URL.revokeObjectURL(objectUrl), 30_000);
  }

  /** Object URL for inline rendering (audio/images in chat); cached per source URL for the session. */
  objectUrl(url: string): Promise<string> {
    let cached = this.objectUrls.get(url);
    if (!cached) {
      cached = this.fetchBlob(url).then(({ blob }) => URL.createObjectURL(blob));
      cached.catch(() => this.objectUrls.delete(url));
      this.objectUrls.set(url, cached);
    }
    return cached;
  }
}

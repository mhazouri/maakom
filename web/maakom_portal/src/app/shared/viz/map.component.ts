import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  viewChild
} from '@angular/core';
import type { CircleMarker, LayerGroup, Map as LeafletMap } from 'leaflet';
import { BRAND } from '../../core/brand/brand';
import { I18nService } from '../../core/i18n/i18n.service';
import { IconComponent } from '../ui/icon.component';

export interface MapMarker {
  id: string;
  lat: number;
  lng: number;
  label: string;
  sublabel?: string;
  tone?: 'critical' | 'high' | 'normal' | 'resolved';
  countryCode?: string | null;
  countryName?: string | null;
}


/** Groups markers per country for the offline fallback list. Pure, unit tested. */
export function groupByCountry(markers: MapMarker[]): { code: string; name: string; count: number; critical: number }[] {
  const map = new Map<string, { code: string; name: string; count: number; critical: number }>();
  for (const m of markers) {
    const code = m.countryCode ?? '—';
    const entry = map.get(code) ?? { code, name: m.countryName ?? code, count: 0, critical: 0 };
    entry.count++;
    if (m.tone === 'critical') entry.critical++;
    map.set(code, entry);
  }
  return [...map.values()].sort((a, b) => b.count - a.count);
}

type LeafletModule = typeof import('leaflet');

/**
 * The Leaflet API from a dynamic `import('leaflet')`. Leaflet 1.x is a UMD/CommonJS bundle: the production build exposes its
 * functions only on `default`, so using the namespace directly made `L.map` undefined and the map always fell back to
 * "offline". Pure, unit tested.
 */
export function leafletApi(mod: LeafletModule | { default: LeafletModule }): LeafletModule {
  const withDefault = mod as { default?: LeafletModule };
  return withDefault.default && typeof withDefault.default.map === 'function' ? withDefault.default : (mod as LeafletModule);
}

/**
 * Leaflet map with OpenStreetMap tiles (attribution shown). Degrades gracefully: when offline or tiles fail to load,
 * a per-country list is shown instead.
 */
@Component({
  selector: 'mk-map',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `
    @if (!offline()) {
      <div class="map-box" [style.height.px]="height()">
        <div #host class="leaflet-host" role="region" [attr.aria-label]="ariaLabel() || i18n.t('map.label')"></div>
      </div>
    } @else {
      <div class="fallback" role="region" [attr.aria-label]="i18n.t('map.offlineTitle')" data-testid="map-fallback">
        <p class="callout tone-warning"><mk-icon name="globe" />{{ i18n.t('map.offline') }}</p>
        <ul class="list-plain">
          @for (c of countries(); track c.code) {
            <li class="row-between">
              <span class="row"><span class="badge tone-outline">{{ c.code }}</span>{{ c.name }}</span>
              <span class="row">
                @if (c.critical) {
                  <span class="badge tone-danger">{{ i18n.t('map.criticalN', { n: c.critical }) }}</span>
                }
                <strong class="tabular">{{ c.count }}</strong>
              </span>
            </li>
          } @empty {
            <li class="muted">{{ i18n.t('map.noLocations') }}</li>
          }
        </ul>
      </div>
    }
  `,
  styles: `
    .leaflet-host {
      width: 100%;
      height: 100%;
    }
    .fallback {
      padding: 4px 0;
    }
    .fallback .callout {
      margin-bottom: 8px;
    }
  `
})
export class MapComponent {
  protected readonly i18n = inject(I18nService);
  private readonly tones: Record<string, string> = inject(BRAND).map;
  readonly markers = input<MapMarker[]>([]);
  readonly height = input(360);
  readonly zoom = input(3);
  readonly ariaLabel = input<string | null>(null);
  readonly markerClick = output<string>();

  protected readonly offline = signal(typeof navigator !== 'undefined' && navigator.onLine === false);
  protected readonly countries = computed(() => groupByCountry(this.markers()));
  private readonly host = viewChild<ElementRef<HTMLElement>>('host');
  private map: LeafletMap | null = null;
  private layer: LayerGroup | null = null;
  private leaflet: typeof import('leaflet') | null = null;
  private readonly ready = signal(false);

  constructor() {
    afterNextRender(() => void this.init());
    effect(() => {
      const markers = this.markers();
      if (this.ready()) this.draw(markers);
    });
    inject(DestroyRef).onDestroy(() => this.map?.remove());
  }

  private async init(): Promise<void> {
    if (this.offline()) return;
    const el = this.host()?.nativeElement;
    if (!el) return;
    try {
      const L = (this.leaflet = leafletApi(await import('leaflet')));
      const map = L.map(el, { zoomControl: true, worldCopyJump: true, attributionControl: true }).setView([30, 20], this.zoom());
      let loaded = 0;
      let errors = 0;
      const tiles = L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 18,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noopener">OpenStreetMap</a> contributors'
      });
      tiles.on('tileload', () => loaded++);
      tiles.on('tileerror', () => {
        errors++;
        if (errors >= 4 && loaded === 0) this.goOffline();
      });
      tiles.addTo(map);
      setTimeout(() => {
        if (loaded === 0) this.goOffline();
      }, 9000);
      this.layer = L.layerGroup().addTo(map);
      this.map = map;
      this.ready.set(true);
      setTimeout(() => map.invalidateSize(), 50);
    } catch {
      this.goOffline();
    }
  }

  private goOffline(): void {
    if (this.offline()) return;
    this.map?.remove();
    this.map = null;
    this.offline.set(true);
  }

  private draw(markers: MapMarker[]): void {
    const L = this.leaflet;
    if (!L || !this.map || !this.layer) return;
    this.layer.clearLayers();
    const points: [number, number][] = [];
    for (const m of markers) {
      if (!Number.isFinite(m.lat) || !Number.isFinite(m.lng)) continue;
      const color = this.tones[m.tone ?? 'normal'] ?? this.tones['normal']!;
      const marker: CircleMarker = L.circleMarker([m.lat, m.lng], {
        radius: m.tone === 'critical' ? 9 : 7,
        color: '#ffffff',
        weight: 2,
        fillColor: color,
        fillOpacity: 0.92
      });
      marker.bindTooltip(`<strong>${escapeHtml(m.label)}</strong>${m.sublabel ? `<br>${escapeHtml(m.sublabel)}` : ''}`, { direction: 'top' });
      marker.on('click', () => this.markerClick.emit(m.id));
      marker.addTo(this.layer);
      points.push([m.lat, m.lng]);
    }
    if (points.length > 1) this.map.fitBounds(L.latLngBounds(points), { padding: [30, 30], maxZoom: 6 });
    else if (points.length === 1) this.map.setView(points[0]!, Math.max(this.zoom(), 10));
  }
}

function escapeHtml(value: string): string {
  return value.replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]!);
}

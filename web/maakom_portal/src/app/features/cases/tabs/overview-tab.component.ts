import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { CasesApi } from '../../../core/api/cases.api';
import { CaseSummaryDto, GopDto } from '../../../core/api/models';
import { PartnerApi } from '../../../core/api/partner.api';
import { I18nService } from '../../../core/i18n/i18n.service';
import { DownloadService } from '../../../core/ui/download.service';
import { ToastService } from '../../../core/ui/toast.service';
import { I18nPipesModule } from '../../../shared/i18n-pipes';
import { PriorityBadgeComponent, StatusBadgeComponent } from '../../../shared/ui/badges';
import { IconComponent } from '../../../shared/ui/icon.component';
import { MapComponent, MapMarker } from '../../../shared/viz/map.component';
import { CaseActionRunner, PENDING_GOP } from '../case-action-runner.service';
import { CaseContext } from '../case-context.service';

@Component({
  selector: 'mk-case-overview',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, StatusBadgeComponent, PriorityBadgeComponent, MapComponent, RouterLink],
  templateUrl: './overview-tab.component.html',
  styles: `
    .overview {
      display: grid;
      grid-template-columns: minmax(0, 1.6fr) minmax(300px, 1fr);
      gap: 16px;
      align-items: start;
    }
    @media (max-width: 1100px) {
      .overview {
        grid-template-columns: minmax(0, 1fr);
      }
    }
    .contacts li {
      display: flex;
      justify-content: space-between;
      gap: 10px;
    }
    .desc {
      white-space: pre-line;
      background: var(--mk-surface-2);
      border-radius: 10px;
      padding: 10px 12px;
      margin: 0 0 12px;
    }
    .cov-card {
      border-radius: 14px;
      padding: 16px;
      color: #fff;
      background: linear-gradient(135deg, var(--mk-primary-800), var(--mk-secondary));
      position: relative;
      overflow: hidden;
      margin-bottom: 14px;
    }
    .cov-card::after {
      content: 'م';
      position: absolute;
      inset-inline-end: 14px;
      bottom: -26px;
      font-size: 110px;
      font-weight: 700;
      opacity: 0.08;
      font-family: 'Plex Arabic', sans-serif;
    }
    .cov-card small {
      color: rgba(255, 255, 255, 0.75);
      display: block;
    }
    .cov-card strong {
      font-size: 1.05rem;
    }
    .cov-row {
      display: flex;
      gap: 20px;
      flex-wrap: wrap;
      margin-top: 10px;
    }
  `
})
export class OverviewTabComponent {
  protected readonly ctx = inject(CaseContext);
  protected readonly runner = inject(CaseActionRunner);
  protected readonly i18n = inject(I18nService);
  private readonly cases = inject(CasesApi);
  private readonly partner = inject(PartnerApi);
  private readonly downloads = inject(DownloadService);
  private readonly toasts = inject(ToastService);

  protected readonly c = computed(() => this.ctx.detail()!);
  protected readonly related = signal<CaseSummaryDto[]>([]);
  protected readonly downloading = signal<string | null>(null);
  protected readonly marker = computed<MapMarker[]>(() => {
    const c = this.c();
    if (c?.latitude == null || c.longitude == null) return [];
    return [
      {
        id: c.id,
        lat: c.latitude,
        lng: c.longitude,
        label: c.referenceNumber ?? '',
        sublabel: c.locationText ?? c.city ?? '',
        tone: c.priority === 'Critical' ? 'critical' : 'high',
        countryCode: c.countryCode,
        countryName: this.i18n.bi(c, 'countryName')
      }
    ];
  });
  protected readonly canManageGop = computed(() => this.ctx.can('issueGop'));
  protected readonly pendingGop = PENDING_GOP;

  constructor() {
    effect(() => {
      this.ctx.version();
      const c = this.ctx.detail();
      if (c && c.viewLevel === 'Internal') untracked(() => void this.loadRelated(c.id));
    });
  }

  private async loadRelated(id: string): Promise<void> {
    try {
      this.related.set((await firstValueFrom(this.cases.related(id))).filter((r) => r.id !== id));
    } catch {
      this.related.set([]);
    }
  }

  protected async downloadGop(g: GopDto): Promise<void> {
    this.downloading.set(g.id);
    try {
      await this.downloads.download(this.partner.gopPdfUrl(g.id), `GOP-${g.reference ?? g.id}.pdf`);
    } catch {
      this.toasts.error(this.i18n.t('errors.downloadFailed'));
    } finally {
      this.downloading.set(null);
    }
  }
}

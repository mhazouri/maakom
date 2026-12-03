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
import type { Chart, ChartConfiguration, Plugin } from 'chart.js';
import { I18nService } from '../../core/i18n/i18n.service';
import { IconComponent } from '../ui/icon.component';

export interface ChartSeries {
  label: string;
  data: number[];
}

/** Single-series magnitude hue (brand) and the validated 3-slot categorical order for multi-series lines. */
export const SINGLE_HUE = '#17654F';
export const SERIES_COLORS = ['#0E8A62', '#257DE0', '#E0782B'];
const POINT_STYLES = ['circle', 'rectRot', 'triangle'] as const;
const GRID = '#E1E8E4';
const TEXT = '#56635E';

let chartJs: Promise<typeof import('chart.js')> | null = null;
function loadChartJs(): Promise<typeof import('chart.js')> {
  chartJs ??= import('chart.js').then((m) => {
    m.Chart.register(
      m.BarController,
      m.BarElement,
      m.LineController,
      m.LineElement,
      m.PointElement,
      m.CategoryScale,
      m.LinearScale,
      m.Tooltip,
      m.Legend,
      m.Filler
    );
    m.Chart.defaults.font.family = "'Plex Sans', 'Plex Arabic', system-ui, sans-serif";
    m.Chart.defaults.color = TEXT;
    return m;
  });
  return chartJs;
}

/** Draws the value at the tip of each bar (text ink, never the series colour). */
const barValueLabels: Plugin<'bar'> = {
  id: 'mkBarValues',
  afterDatasetsDraw(chart) {
    const { ctx } = chart;
    const horizontal = chart.options.indexAxis === 'y';
    const rtl = !!(chart.options.plugins?.legend as { rtl?: boolean } | undefined)?.rtl;
    ctx.save();
    ctx.font = "600 11px 'Plex Sans', 'Plex Arabic', sans-serif";
    ctx.fillStyle = '#2F3D38';
    chart.data.datasets.forEach((ds, di) => {
      chart.getDatasetMeta(di).data.forEach((bar, i) => {
        const value = ds.data[i] as number;
        if (value === null || value === undefined) return;
        const { x, y } = bar.getProps(['x', 'y'], true) as { x: number; y: number };
        const text = new Intl.NumberFormat().format(value);
        if (horizontal) {
          ctx.textBaseline = 'middle';
          ctx.textAlign = rtl ? 'right' : 'left';
          ctx.fillText(text, rtl ? x - 6 : x + 6, y);
        } else {
          ctx.textAlign = 'center';
          ctx.textBaseline = 'bottom';
          ctx.fillText(text, x, y - 4);
        }
      });
    });
    ctx.restore();
  }
};

/**
 * Chart.js wrapper: thin horizontal bars (single hue) or a multi-series trend line. Click on a bar emits its index
 * (drill-down). Always offers a table view for accessibility.
 */
@Component({
  selector: 'mk-chart',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `
    <div class="chart-tools">
      <button type="button" class="btn btn-ghost btn-sm" (click)="showTable.set(!showTable())" [attr.aria-pressed]="showTable()">
        <mk-icon [name]="showTable() ? 'chart' : 'grid'" />{{ showTable() ? i18n.t('charts.showChart') : i18n.t('charts.showTable') }}
      </button>
    </div>
    @if (empty()) {
      <div class="chart-empty">{{ i18n.t('charts.noData') }}</div>
    }
    <div class="chart-box" [hidden]="showTable() || empty()" [style.height.px]="boxHeight()">
      <canvas #canvas role="img" [attr.aria-label]="ariaLabel() || null"></canvas>
    </div>
    @if (showTable() && !empty()) {
      <div class="table-wrap">
        <table class="table compact">
          <thead>
            <tr>
              <th scope="col">{{ categoryHeader() || i18n.t('charts.category') }}</th>
              @for (s of series(); track s.label) {
                <th scope="col" class="num">{{ s.label }}</th>
              }
            </tr>
          </thead>
          <tbody>
            @for (l of labels(); track $index; let i = $index) {
              <tr [class.clickable]="clickable()" (click)="clickable() && segmentClick.emit(i)">
                <td>{{ l }}</td>
                @for (s of series(); track s.label) {
                  <td class="num tabular">{{ i18n.formatNumber(s.data[i]) }}</td>
                }
              </tr>
            }
          </tbody>
        </table>
      </div>
    }
  `,
  styles: `
    :host {
      display: block;
      position: relative;
    }
    .chart-tools {
      display: flex;
      justify-content: flex-end;
      margin: -6px 0 2px;
    }
    .chart-box {
      position: relative;
      width: 100%;
    }
    .chart-empty {
      padding: 40px 0;
      text-align: center;
      color: var(--mk-muted);
    }
    .table-wrap {
      max-height: 320px;
      overflow: auto;
    }
  `
})
export class ChartComponent {
  protected readonly i18n = inject(I18nService);
  readonly kind = input<'bar' | 'line'>('bar');
  readonly labels = input<string[]>([]);
  readonly series = input<ChartSeries[]>([]);
  /** Horizontal bars (default for categorical comparisons). */
  readonly horizontal = input(true);
  readonly height = input<number | null>(null);
  readonly ariaLabel = input<string | null>(null);
  readonly categoryHeader = input<string | null>(null);
  readonly clickable = input(false);
  readonly segmentClick = output<number>();

  protected readonly showTable = signal(false);
  protected readonly empty = computed(() => this.labels().length === 0 || this.series().every((s) => s.data.every((v) => !v)));
  protected readonly boxHeight = computed(() => {
    if (this.height()) return this.height()!;
    if (this.kind() === 'bar' && this.horizontal()) return Math.max(140, this.labels().length * 34 + 30);
    return 260;
  });

  private readonly canvas = viewChild<ElementRef<HTMLCanvasElement>>('canvas');
  private chart: Chart | null = null;
  private ready = signal(false);

  constructor() {
    afterNextRender(() => this.ready.set(true));
    effect(() => {
      if (!this.ready()) return;
      const config = this.buildConfig();
      void this.render(config);
    });
    inject(DestroyRef).onDestroy(() => this.chart?.destroy());
  }

  private buildConfig(): ChartConfiguration {
    const rtl = this.i18n.isRtl();
    const labels = this.labels();
    const series = this.series();
    const multi = series.length > 1;
    const grid = { color: GRID, lineWidth: 1, drawTicks: false };
    const border = { display: false };
    const ticks = { padding: 8, font: { size: 11 } };
    const tooltip = { rtl, textDirection: rtl ? 'rtl' : 'ltr', padding: 10, cornerRadius: 10, backgroundColor: '#14211D', titleFont: { weight: 600 as const } };
    const legend = { display: multi, rtl, position: 'bottom' as const, labels: { usePointStyle: true, boxWidth: 8, boxHeight: 8, padding: 16 } };

    if (this.kind() === 'line') {
      const last = labels.length - 1;
      return {
        type: 'line',
        data: {
          labels,
          datasets: series.map((s, i) => ({
            label: s.label,
            data: s.data,
            borderColor: SERIES_COLORS[i % SERIES_COLORS.length],
            backgroundColor: i === 0 ? 'rgba(14, 138, 98, 0.10)' : 'transparent',
            fill: i === 0,
            borderWidth: 2,
            tension: 0.3,
            pointStyle: POINT_STYLES[i % POINT_STYLES.length],
            pointRadius: (ctx: { dataIndex: number }) => (ctx.dataIndex === last ? 4.5 : 0),
            pointHoverRadius: 5,
            pointBorderColor: '#fff',
            pointBorderWidth: 2,
            pointBackgroundColor: SERIES_COLORS[i % SERIES_COLORS.length]
          }))
        },
        options: {
          responsive: true,
          maintainAspectRatio: false,
          interaction: { mode: 'index', intersect: false },
          plugins: { legend, tooltip },
          scales: {
            x: { reverse: rtl, grid: { display: false }, border, ticks: { ...ticks, maxRotation: 0, autoSkipPadding: 16 } },
            y: { position: rtl ? 'right' : 'left', beginAtZero: true, grid, border, ticks: { ...ticks, precision: 0 } }
          }
        }
      } as ChartConfiguration;
    }

    const horizontal = this.horizontal();
    return {
      type: 'bar',
      data: {
        labels,
        datasets: series.map((s, i) => ({
          label: s.label,
          data: s.data,
          backgroundColor: multi ? SERIES_COLORS[i % SERIES_COLORS.length] : SINGLE_HUE,
          hoverBackgroundColor: '#124B3C',
          borderRadius: 4,
          borderSkipped: 'start',
          maxBarThickness: 22,
          categoryPercentage: 0.8,
          barPercentage: 0.9
        }))
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        indexAxis: horizontal ? 'y' : 'x',
        layout: { padding: horizontal ? { left: rtl ? 36 : 0, right: rtl ? 0 : 36 } : { top: 18 } },
        onClick: (_e, elements) => {
          if (this.clickable() && elements.length) this.segmentClick.emit(elements[0]!.index);
        },
        onHover: (e, elements) => {
          const target = e.native?.target as HTMLElement | undefined;
          if (target) target.style.cursor = this.clickable() && elements.length ? 'pointer' : 'default';
        },
        plugins: { legend, tooltip },
        scales: horizontal
          ? {
              x: { reverse: rtl, beginAtZero: true, grid, border, ticks: { ...ticks, precision: 0 } },
              y: { position: rtl ? 'right' : 'left', grid: { display: false }, border, ticks }
            }
          : {
              x: { reverse: rtl, grid: { display: false }, border, ticks },
              y: { position: rtl ? 'right' : 'left', beginAtZero: true, grid, border, ticks: { ...ticks, precision: 0 } }
            }
      },
      plugins: [barValueLabels as Plugin]
    } as ChartConfiguration;
  }

  private async render(config: ChartConfiguration): Promise<void> {
    const el = this.canvas()?.nativeElement;
    if (!el) return;
    const m = await loadChartJs();
    this.chart?.destroy();
    this.chart = new m.Chart(el, config);
  }
}

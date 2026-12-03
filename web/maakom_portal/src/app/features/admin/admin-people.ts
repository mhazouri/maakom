import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { firstValueFrom, map } from 'rxjs';
import { AdminApi } from '../../core/api/admin.api';
import { ReferenceApi } from '../../core/api/common.api';
import { OrganizationDto, OrganizationTypeValues, PagedResult, PermissionMatrixDto, UserDto } from '../../core/api/models';
import { ROLES } from '../../core/auth/permissions';
import { I18nService } from '../../core/i18n/i18n.service';
import { ToastService } from '../../core/ui/toast.service';
import { DialogService } from '../../shared/dialog/dialog.service';
import { FormFieldDef } from '../../shared/dialog/form-dialog.component';
import { I18nPipesModule } from '../../shared/i18n-pipes';
import { IconComponent } from '../../shared/ui/icon.component';
import { EmptyStateComponent, ErrorStateComponent, PagerComponent, SkeletonComponent } from '../../shared/ui/ui-kit';

const ALL_ROLES = Object.values(ROLES);

// ───────────────────────────── Users ─────────────────────────────

@Component({
  selector: 'mk-admin-users',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, FormsModule, SkeletonComponent, EmptyStateComponent, ErrorStateComponent, PagerComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="users" />{{ 'nav.sections.admin' | t }}</span>
          <h1>{{ 'nav.users' | t }}</h1>
          <p class="subtitle">{{ 'admin.usersSubtitle' | t }}</p>
        </div>
        <div class="actions">
          <button type="button" class="btn btn-primary" (click)="create()" data-testid="user-create"><mk-icon name="plus" />{{ 'admin.newUser' | t }}</button>
        </div>
      </header>
      <div class="card flush">
        <form class="filters" (ngSubmit)="search()" role="search">
          <div class="field grow">
            <label class="sr-only" for="u-search">{{ 'common.search' | t }}</label>
            <div class="search-input">
              <mk-icon name="search" />
              <input id="u-search" class="input" name="q" [(ngModel)]="filter" [placeholder]="'admin.searchUsers' | t" />
            </div>
          </div>
          <div class="filters-actions"><button type="submit" class="btn btn-soft">{{ 'common.search' | t }}</button></div>
        </form>
        @if (loading() && !result()) {
          <mk-skeleton [rows]="8" />
        } @else if (failed()) {
          <mk-error-state (retry)="load()" />
        } @else if (result(); as r) {
          @if (!r.items.length) {
            <mk-empty icon="users" [title]="'common.noResults' | t" />
          } @else {
            <div class="table-wrap">
              <table class="table" data-testid="users-table">
                <thead>
                  <tr>
                    <th>{{ 'admin.user' | t }}</th>
                    <th>{{ 'admin.roles' | t }}</th>
                    <th>{{ 'admin.organization' | t }}</th>
                    <th>{{ 'fields.status' | t }}</th>
                    <th class="actions-cell"><span class="sr-only">{{ 'common.actions' | t }}</span></th>
                  </tr>
                </thead>
                <tbody>
                  @for (u of r.items; track u.id) {
                    <tr>
                      <td>
                        <strong>{{ u.name }}</strong><br />
                        <small class="subtle ltr">{{ u.userName }} · {{ u.email }}</small>
                      </td>
                      <td>
                        <div class="chips">
                          @for (role of u.roles; track role) {
                            <span class="badge tone-brand">{{ role | enum: 'Role' }}</span>
                          }
                        </div>
                      </td>
                      <td>{{ u.organizationName || '—' }}</td>
                      <td>
                        @if (u.isActive) {
                          <span class="badge tone-success"><span class="dot"></span>{{ 'common.active' | t }}</span>
                        } @else {
                          <span class="badge tone-outline">{{ 'common.inactive' | t }}</span>
                        }
                        @if (u.isLockedOut) {
                          <span class="badge tone-danger"><mk-icon name="lock" />{{ 'admin.locked' | t }}</span>
                        }
                      </td>
                      <td class="actions-cell">
                        <button type="button" class="btn btn-sm" (click)="edit(u)"><mk-icon name="edit" />{{ 'common.edit' | t }}</button>
                        <button type="button" class="btn btn-sm btn-ghost" (click)="toggle(u)">
                          {{ (u.isActive ? 'admin.deactivate' : 'admin.activate') | t }}
                        </button>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            <mk-pager [total]="r.totalCount" [skip]="skip()" [take]="take" (pageChange)="skip.set($event); load()" />
          }
        }
      </div>
    </div>
  `
})
export class AdminUsersComponent {
  private readonly api = inject(AdminApi);
  private readonly dialogs = inject(DialogService);
  private readonly toasts = inject(ToastService);
  protected readonly i18n = inject(I18nService);
  protected readonly result = signal<PagedResult<UserDto> | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly skip = signal(0);
  protected readonly take = 25;
  protected filter = '';

  constructor() {
    void this.load();
  }

  search(): void {
    this.skip.set(0);
    void this.load();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    try {
      this.result.set(await firstValueFrom(this.api.users({ filter: this.filter.trim() || undefined, SkipCount: this.skip(), MaxResultCount: this.take })));
      this.failed.set(false);
    } catch {
      if (!this.result()) this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  private orgOptions() {
    return this.api.organizations().pipe(map((l) => l.map((o) => ({ value: o.id, label: `${this.i18n.bi(o, 'name')} (${this.i18n.enumLabel('OrganizationType', o.type)})` }))));
  }

  private commonFields(u?: UserDto): FormFieldDef[] {
    return [
      { key: 'name', label: this.i18n.t('fields.fullName'), type: 'text', required: true, value: u?.name ?? '' },
      { key: 'email', label: this.i18n.t('fields.email'), type: 'email', required: true, value: u?.email ?? '', dir: 'ltr' },
      { key: 'phoneNumber', label: this.i18n.t('fields.phone'), type: 'text', value: u?.phoneNumber ?? '', dir: 'ltr' },
      { key: 'organizationId', label: this.i18n.t('admin.organization'), type: 'select', value: u?.organizationId ?? '', emptyOption: this.i18n.t('common.none'), optionsLoader: () => this.orgOptions() },
      { key: 'roles', label: this.i18n.t('admin.roles'), type: 'multiselect', value: u?.roles ?? [], options: ALL_ROLES.map((r) => ({ value: r, label: this.i18n.enumLabel('Role', r) })) }
    ];
  }

  async create(): Promise<void> {
    const r = await this.dialogs.form({
      title: this.i18n.t('admin.newUser'),
      icon: 'user',
      wide: true,
      fields: [
        { key: 'userName', label: this.i18n.t('admin.userName'), type: 'text', required: true, dir: 'ltr', pattern: '^[A-Za-z0-9._@-]+$' },
        { key: 'password', label: this.i18n.t('admin.password'), type: 'password', required: true, minLength: 8, hint: this.i18n.t('admin.passwordHint') },
        ...this.commonFields()
      ],
      submit: (v) => this.api.createUser({ ...v, organizationId: v['organizationId'] || null } as never),
      successMessage: this.i18n.t('admin.saved')
    });
    if (r !== undefined) void this.load();
  }

  async edit(u: UserDto): Promise<void> {
    const r = await this.dialogs.form({
      title: `${this.i18n.t('common.edit')} · ${u.userName}`,
      icon: 'edit',
      wide: true,
      fields: [...this.commonFields(u), { key: 'isActive', label: this.i18n.t('common.active'), type: 'checkbox', value: u.isActive }],
      submit: (v) => this.api.updateUser(u.id, { ...v, organizationId: v['organizationId'] || null } as never),
      successMessage: this.i18n.t('admin.saved')
    });
    if (r !== undefined) void this.load();
  }

  async toggle(u: UserDto): Promise<void> {
    const ok = await this.dialogs.confirm({
      title: this.i18n.t(u.isActive ? 'admin.deactivate' : 'admin.activate'),
      message: this.i18n.t(u.isActive ? 'admin.deactivateConfirm' : 'admin.activateConfirm', { name: u.userName }),
      tone: u.isActive ? 'danger' : 'brand'
    });
    if (!ok) return;
    await firstValueFrom(
      this.api.updateUser(u.id, { name: u.name ?? '', email: u.email ?? '', phoneNumber: u.phoneNumber, isActive: !u.isActive, roles: u.roles, organizationId: u.organizationId })
    );
    this.toasts.success(this.i18n.t('admin.saved'));
    void this.load();
  }
}

// ───────────────────────────── Organisations ─────────────────────────────

@Component({
  selector: 'mk-admin-orgs',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, SkeletonComponent, ErrorStateComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="building" />{{ 'nav.sections.admin' | t }}</span>
          <h1>{{ 'nav.organizations' | t }}</h1>
          <p class="subtitle">{{ 'admin.orgsSubtitle' | t }}</p>
        </div>
        <div class="actions">
          <label class="sr-only" for="org-type">{{ 'admin.type' | t }}</label>
          <select id="org-type" class="select" (change)="type.set($any($event.target).value); load()">
            <option value="">{{ 'common.allTypes' | t }}</option>
            @for (t of types; track t) {
              <option [value]="t">{{ t | enum: 'OrganizationType' }}</option>
            }
          </select>
          <button type="button" class="btn btn-primary" (click)="edit()"><mk-icon name="plus" />{{ 'admin.newOrg' | t }}</button>
        </div>
      </header>
      <div class="card flush">
        @if (loading() && !items().length) {
          <mk-skeleton [rows]="8" />
        } @else if (failed()) {
          <mk-error-state (retry)="load()" />
        } @else {
          <div class="table-wrap">
            <table class="table" data-testid="orgs-table">
              <thead>
                <tr>
                  <th>{{ 'admin.organization' | t }}</th>
                  <th>{{ 'admin.type' | t }}</th>
                  <th>{{ 'fields.country' | t }}</th>
                  <th>{{ 'admin.jurisdiction' | t }}</th>
                  <th class="num">{{ 'admin.members' | t }}</th>
                  <th>{{ 'fields.status' | t }}</th>
                  <th class="actions-cell"><span class="sr-only">{{ 'common.actions' | t }}</span></th>
                </tr>
              </thead>
              <tbody>
                @for (o of items(); track o.id) {
                  <tr>
                    <td>
                      <strong>{{ o | bi: 'name' }}</strong>
                      @if (o.isFictional) {
                        <span class="badge tone-warning">{{ 'common.fictional' | t }}</span>
                      }
                      <br /><small class="subtle mono">{{ o.code }}</small>
                    </td>
                    <td>{{ o.type | enum: 'OrganizationType' }}</td>
                    <td>{{ o.countryCode }} {{ o.city ? '· ' + o.city : '' }}</td>
                    <td>
                      <div class="chips">
                        @for (cc of o.jurisdiction; track cc) {
                          <span class="badge tone-outline">{{ cc }}</span>
                        }
                      </div>
                    </td>
                    <td class="num tabular">{{ o.memberCount }}</td>
                    <td>
                      <span class="badge" [class.tone-success]="o.isActive" [class.tone-outline]="!o.isActive">{{ (o.isActive ? 'common.active' : 'common.inactive') | t }}</span>
                    </td>
                    <td class="actions-cell"><button type="button" class="btn btn-sm" (click)="edit(o)"><mk-icon name="edit" />{{ 'common.edit' | t }}</button></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </div>
    </div>
  `
})
export class AdminOrganizationsComponent {
  private readonly api = inject(AdminApi);
  private readonly ref = inject(ReferenceApi);
  private readonly dialogs = inject(DialogService);
  private readonly i18n = inject(I18nService);
  protected readonly types = OrganizationTypeValues;
  protected readonly type = signal('');
  protected readonly items = signal<OrganizationDto[]>([]);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  private readonly countries = toSignal(this.ref.countries(), { initialValue: [] });

  constructor() {
    void this.load();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    try {
      this.items.set(await firstValueFrom(this.api.organizations((this.type() || undefined) as never)));
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  async edit(o?: OrganizationDto): Promise<void> {
    const countryOptions = this.countries().map((c) => ({ value: c.code ?? '', label: `${this.i18n.bi(c, 'name')} (${c.code})` }));
    const r = await this.dialogs.form({
      title: o ? `${this.i18n.t('common.edit')} · ${o.code}` : this.i18n.t('admin.newOrg'),
      icon: 'building',
      wide: true,
      fields: [
        { key: 'code', label: this.i18n.t('admin.code'), type: 'text', required: true, value: o?.code ?? '', dir: 'ltr' },
        { key: 'type', label: this.i18n.t('admin.type'), type: 'select', required: true, value: o?.type ?? 'Embassy', options: OrganizationTypeValues.map((t) => ({ value: t, label: this.i18n.enumLabel('OrganizationType', t) })) },
        { key: 'nameEn', label: this.i18n.t('admin.nameEn'), type: 'text', required: true, value: o?.nameEn ?? '', dir: 'ltr' },
        { key: 'nameAr', label: this.i18n.t('admin.nameAr'), type: 'text', required: true, value: o?.nameAr ?? '', dir: 'rtl' },
        { key: 'countryCode', label: this.i18n.t('fields.country'), type: 'select', value: o?.countryCode ?? '', emptyOption: '—', options: countryOptions },
        { key: 'city', label: this.i18n.t('fields.city'), type: 'text', value: o?.city ?? '' },
        { key: 'phone', label: this.i18n.t('fields.phone'), type: 'text', value: o?.phone ?? '', dir: 'ltr' },
        { key: 'email', label: this.i18n.t('fields.email'), type: 'email', value: o?.email ?? '', dir: 'ltr' },
        { key: 'isActive', label: this.i18n.t('common.active'), type: 'checkbox', value: o?.isActive ?? true },
        {
          key: 'jurisdiction',
          label: this.i18n.t('admin.jurisdictionEditor'),
          type: 'multiselect',
          value: o?.jurisdiction ?? [],
          options: countryOptions,
          visibleWhen: (v) => v['type'] === 'Embassy'
        }
      ],
      submit: (v) => {
        const input = { ...v, countryCode: v['countryCode'] || null, jurisdiction: v['jurisdiction'] ?? [] } as never;
        return o ? this.api.updateOrganization(o.id, input) : this.api.createOrganization(input);
      },
      successMessage: this.i18n.t('admin.saved')
    });
    if (r !== undefined) void this.load();
  }
}

// ───────────────────────────── Permission matrix ─────────────────────────────

/** Groups permission names by their second segment (Maakom.<Group>.…). Pure, unit tested. */
export function groupPermissions(all: string[]): { group: string; permissions: string[] }[] {
  const groups = new Map<string, string[]>();
  for (const p of all) {
    const g = p.split('.')[1] ?? p;
    groups.set(g, [...(groups.get(g) ?? []), p]);
  }
  return [...groups.entries()].map(([group, permissions]) => ({ group, permissions }));
}

@Component({
  selector: 'mk-permission-matrix',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [I18nPipesModule, IconComponent, SkeletonComponent, ErrorStateComponent],
  template: `
    <div class="page">
      <header class="page-head">
        <div class="titles">
          <span class="eyebrow"><mk-icon name="grid" />{{ 'nav.sections.admin' | t }}</span>
          <h1>{{ 'nav.permissionMatrix' | t }}</h1>
          <p class="subtitle">{{ 'admin.matrixSubtitle' | t }}</p>
        </div>
      </header>
      <div class="card flush">
        @if (!data() && !failed()) {
          <mk-skeleton [rows]="10" />
        } @else if (failed()) {
          <mk-error-state (retry)="load()" />
        } @else {
          <div class="table-wrap matrix-wrap">
            <table class="table compact matrix" data-testid="permission-matrix">
              <thead>
                <tr>
                  <th scope="col" class="perm-col">{{ 'admin.permission' | t }}</th>
                  @for (r of data()!.roles; track r.role) {
                    <th scope="col" class="role-col">
                      <span>{{ r.role | enum: 'Role' }}</span><br /><small class="subtle">{{ 'admin.usersN' | t: { n: r.userCount } }}</small>
                    </th>
                  }
                </tr>
              </thead>
              <tbody>
                @for (g of groups(); track g.group) {
                  <tr class="group-row">
                    <th scope="rowgroup" [attr.colspan]="data()!.roles.length + 1">{{ g.group }}</th>
                  </tr>
                  @for (p of g.permissions; track p) {
                    <tr>
                      <th scope="row" class="perm-col mono">{{ p }}</th>
                      @for (r of data()!.roles; track r.role) {
                        <td class="cell">
                          @if (granted(r.role, p)) {
                            <mk-icon name="check" class="yes" [label]="'admin.granted' | t" />
                          } @else {
                            <span class="no" aria-label="—">·</span>
                          }
                        </td>
                      }
                    </tr>
                  }
                }
              </tbody>
            </table>
          </div>
        }
      </div>
    </div>
  `,
  styles: `
    .matrix-wrap {
      max-height: 75vh;
    }
    .matrix .perm-col {
      position: sticky;
      inset-inline-start: 0;
      background: #fff;
      z-index: 2;
      white-space: nowrap;
      font-weight: 500;
      font-size: 0.78rem;
      text-transform: none;
      letter-spacing: 0;
    }
    .matrix thead .perm-col {
      background: var(--mk-surface-2);
      z-index: 3;
    }
    .role-col {
      text-align: center;
      text-transform: none;
      letter-spacing: 0;
      min-width: 96px;
      white-space: normal;
    }
    .cell {
      text-align: center;
    }
    .yes {
      color: var(--mk-secondary);
      width: 18px;
      height: 18px;
    }
    .no {
      color: var(--mk-line-strong);
    }
    .group-row th {
      background: var(--mk-tone-brand-bg);
      color: var(--mk-primary);
      position: static;
    }
  `
})
export class PermissionMatrixComponent {
  private readonly api = inject(AdminApi);
  protected readonly data = signal<PermissionMatrixDto | null>(null);
  protected readonly failed = signal(false);
  protected readonly groups = computed(() => groupPermissions(this.data()?.allPermissions ?? []));
  private readonly lookup = computed(() => new Map((this.data()?.roles ?? []).map((r) => [r.role ?? '', new Set(r.permissions)])));

  constructor() {
    void this.load();
  }

  async load(): Promise<void> {
    try {
      this.data.set(await firstValueFrom(this.api.permissionMatrix()));
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    }
  }

  granted(role: string | null | undefined, permission: string): boolean {
    return !!this.lookup().get(role ?? '')?.has(permission);
  }
}

import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, shareReplay } from 'rxjs';
import { ApiUrl, toParams } from './api-url';
import {
  AttachmentCategory,
  AttachmentDto,
  CaseVisibility,
  ConversationDto,
  ConversationType,
  CountryDto,
  EmbassyDto,
  GovernanceDashboardDto,
  HospitalDto,
  InsuranceCompanyDto,
  InsuranceDashboardDto,
  MessageDto,
  MessageType,
  NotificationListDto,
  OperationsDashboardDto,
  OrganizationDto,
  PagedResult,
  AuditEntryDto,
  EscalationDto
} from './models';

/** Case conversations (citizen↔ops, ops↔partner, ops↔embassy). */
@Injectable({ providedIn: 'root' })
export class MessagingApi {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiUrl);

  conversations(caseId: string): Observable<ConversationDto[]> {
    return this.http.get<ConversationDto[]>(this.api.url(`/api/app/messaging/${caseId}/conversations`));
  }
  messages(caseId: string, conversationType: ConversationType, after?: string): Observable<MessageDto[]> {
    return this.http.get<MessageDto[]>(this.api.url(`/api/app/messaging/${caseId}/messages`), {
      params: toParams({ conversationType, after })
    });
  }
  send(caseId: string, input: { conversationType: ConversationType; body: string; clientMessageId: string }): Observable<MessageDto> {
    return this.http.post<MessageDto>(this.api.url(`/api/app/messaging/${caseId}/send`), input);
  }
  sendMedia(caseId: string, file: File, conversationType: ConversationType, type: MessageType, body: string, clientMessageId: string): Observable<MessageDto> {
    const form = new FormData();
    form.append('File', file, file.name);
    form.append('ConversationType', conversationType);
    form.append('Type', type);
    form.append('Body', body);
    form.append('ClientMessageId', clientMessageId);
    return this.http.post<MessageDto>(this.api.url(`/api/app/messaging/${caseId}/send-media`), form);
  }
  mark(caseId: string, conversationType: ConversationType, status: 'Delivered' | 'Read'): Observable<number> {
    return this.http.post<number>(this.api.url(`/api/app/messaging/${caseId}/mark`), { conversationType, status });
  }
}

/** Case documents (protected blob download – never put credentials in URLs). */
@Injectable({ providedIn: 'root' })
export class DocumentsApi {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiUrl);

  list(caseId: string): Observable<AttachmentDto[]> {
    return this.http.get<AttachmentDto[]>(this.api.url(`/api/app/document/${caseId}`));
  }
  upload(caseId: string, file: File, category: AttachmentCategory, visibility: CaseVisibility, description: string): Observable<AttachmentDto> {
    const form = new FormData();
    form.append('File', file, file.name);
    form.append('Category', category);
    form.append('Visibility', visibility);
    form.append('Description', description ?? '');
    return this.http.post<AttachmentDto>(this.api.url(`/api/app/document/${caseId}/upload`), form);
  }
  downloadUrl(attachmentId: string): string {
    return this.api.url(`/api/app/document/${attachmentId}/download`);
  }
}

@Injectable({ providedIn: 'root' })
export class NotificationsApi {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiUrl);

  list(query: { skipCount?: number; maxResultCount?: number; unreadOnly?: boolean }): Observable<NotificationListDto> {
    return this.http.get<NotificationListDto>(this.api.url('/api/app/notification'), { params: toParams(query) });
  }
  markRead(id: string): Observable<void> {
    return this.http.post<void>(this.api.url(`/api/app/notification/${id}/mark-read`), {});
  }
  markAllRead(): Observable<number> {
    return this.http.post<number>(this.api.url('/api/app/notification/mark-all-read'), {});
  }
}

/** Reference data (cached for the session where it is static). */
@Injectable({ providedIn: 'root' })
export class ReferenceApi {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiUrl);
  private countries$?: Observable<CountryDto[]>;
  private insurers$?: Observable<InsuranceCompanyDto[]>;
  private assistance$?: Observable<OrganizationDto[]>;

  countries(): Observable<CountryDto[]> {
    return (this.countries$ ??= this.http.get<CountryDto[]>(this.api.url('/api/app/reference-data/countries')).pipe(shareReplay(1)));
  }
  insurers(): Observable<InsuranceCompanyDto[]> {
    return (this.insurers$ ??= this.http.get<InsuranceCompanyDto[]>(this.api.url('/api/app/reference-data/insurers')).pipe(shareReplay(1)));
  }
  assistanceProviders(): Observable<OrganizationDto[]> {
    return (this.assistance$ ??= this.http
      .get<OrganizationDto[]>(this.api.url('/api/app/reference-data/assistance-providers'))
      .pipe(shareReplay(1)));
  }
  embassies(countryCode?: string): Observable<EmbassyDto[]> {
    return this.http.get<EmbassyDto[]>(this.api.url('/api/app/reference-data/embassies'), { params: toParams({ countryCode }) });
  }
  hospitals(query: { countryCode?: string; receivingInKingdom?: boolean }): Observable<HospitalDto[]> {
    return this.http.get<HospitalDto[]>(this.api.url('/api/app/reference-data/hospitals'), { params: toParams(query) });
  }
  nearbyHospitals(query: { Latitude: number; Longitude: number; RadiusKm?: number; Max?: number }): Observable<HospitalDto[]> {
    return this.http.get<HospitalDto[]>(this.api.url('/api/app/reference-data/nearby-hospitals'), { params: toParams(query) });
  }
}

export interface DashboardFilter {
  From?: string;
  To?: string;
  CountryCode?: string;
  InsuranceCompanyId?: string;
  Priority?: string;
  Status?: string;
}

@Injectable({ providedIn: 'root' })
export class DashboardApi {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiUrl);

  operations(filter: DashboardFilter): Observable<OperationsDashboardDto> {
    return this.http.get<OperationsDashboardDto>(this.api.url('/api/app/dashboard/operations'), { params: toParams(filter) });
  }
  insurance(): Observable<InsuranceDashboardDto> {
    return this.http.get<InsuranceDashboardDto>(this.api.url('/api/app/dashboard/insurance'));
  }
  governance(filter: DashboardFilter): Observable<GovernanceDashboardDto> {
    return this.http.get<GovernanceDashboardDto>(this.api.url('/api/app/dashboard/governance'), { params: toParams(filter) });
  }
}

export type CsvReportType = 'cases' | 'sla' | 'gop' | 'exceptional' | 'audit';

@Injectable({ providedIn: 'root' })
export class GovernanceApi {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiUrl);

  escalations(query: { SkipCount?: number; MaxResultCount?: number; openOnly?: boolean }): Observable<PagedResult<EscalationDto>> {
    return this.http.get<PagedResult<EscalationDto>>(this.api.url('/api/app/governance/escalations'), { params: toParams(query) });
  }
  auditTrail(query: {
    SkipCount?: number;
    MaxResultCount?: number;
    action?: string;
    caseId?: string;
    from?: string;
    to?: string;
  }): Observable<PagedResult<AuditEntryDto>> {
    return this.http.get<PagedResult<AuditEntryDto>>(this.api.url('/api/app/governance/audit-trail'), { params: toParams(query) });
  }
  csvReportUrl(type: CsvReportType, filter: DashboardFilter): string {
    const params = toParams({ type, ...filter }).toString();
    return this.api.url(`/api/app/governance/csv-report${params ? '?' + params : ''}`);
  }
  pdfReportUrl(filter: DashboardFilter): string {
    const params = toParams(filter).toString();
    return this.api.url(`/api/app/governance/pdf-report${params ? '?' + params : ''}`);
  }
}

export type { PagedResult };

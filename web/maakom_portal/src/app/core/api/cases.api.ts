import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiUrl, toParams } from './api-url';
import {
  AddNoteInput,
  AssignCaseInput,
  AuditEntryDto,
  CaseDetailDto,
  CaseNoteDto,
  CasePriority,
  CaseSummaryDto,
  ChangePriorityInput,
  CitizenContactInput,
  ConsularAssistanceDto,
  ConsularAssistanceInput,
  CoverageDecisionInput,
  CreateCaseInput,
  EmergencyCaseStatus,
  EscalationDto,
  ExceptionalRequestInput,
  ExceptionalRequestDto,
  IdentifyPatientInput,
  OfficerDto,
  OperationalUpdateInput,
  OptionalReasonInput,
  PagedResult,
  ReasonInput,
  ReferInput,
  RequestDocumentsInput,
  ResolveInput,
  StateTransitionDto,
  TimelineEventDto,
  UpdateCaseDetailsInput,
  UpdateLocationInput,
  CoverageVerificationStatus,
  InsuranceReferralStatus,
  GopStatus,
  EvacuationStatus
} from './models';

export interface CaseListQuery {
  Filter?: string;
  Scope?: 'active' | 'closed' | 'all';
  Status?: EmergencyCaseStatus;
  Priority?: CasePriority;
  CountryCode?: string;
  InsuranceCompanyId?: string;
  CoverageStatus?: CoverageVerificationStatus;
  ReferralStatus?: InsuranceReferralStatus;
  GopStatus?: GopStatus;
  EvacuationStatus?: EvacuationStatus;
  AssignedToMe?: boolean;
  Unassigned?: boolean;
  SlaBreached?: boolean;
  EvacuationActive?: boolean;
  From?: string;
  To?: string;
  Sorting?: 'priority' | 'reportedAt' | 'updated' | '';
  SkipCount?: number;
  MaxResultCount?: number;
}

/** Case read model (all staff, scope-filtered by the server) and manual creation. */
@Injectable({ providedIn: 'root' })
export class CasesApi {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiUrl);

  list(query: CaseListQuery): Observable<PagedResult<CaseSummaryDto>> {
    return this.http.get<PagedResult<CaseSummaryDto>>(this.api.url('/api/app/case'), { params: toParams(query) });
  }
  get(id: string): Observable<CaseDetailDto> {
    return this.http.get<CaseDetailDto>(this.api.url(`/api/app/case/${id}`));
  }
  create(input: CreateCaseInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.api.url('/api/app/case'), input);
  }
  timeline(id: string): Observable<TimelineEventDto[]> {
    return this.http.get<TimelineEventDto[]>(this.api.url(`/api/app/case/${id}/timeline`));
  }
  transitions(id: string): Observable<StateTransitionDto[]> {
    return this.http.get<StateTransitionDto[]>(this.api.url(`/api/app/case/${id}/transitions`));
  }
  notes(id: string): Observable<CaseNoteDto[]> {
    return this.http.get<CaseNoteDto[]>(this.api.url(`/api/app/case/${id}/notes`));
  }
  audit(id: string): Observable<AuditEntryDto[]> {
    return this.http.get<AuditEntryDto[]>(this.api.url(`/api/app/case/${id}/audit`));
  }
  related(id: string): Observable<CaseSummaryDto[]> {
    return this.http.get<CaseSummaryDto[]>(this.api.url(`/api/app/case/${id}/related`));
  }
  officers(): Observable<OfficerDto[]> {
    return this.http.get<OfficerDto[]>(this.api.url('/api/app/case/officers'));
  }
}

/** National operations actions: `POST /api/app/case-operations/{id}/…`. */
@Injectable({ providedIn: 'root' })
export class OperationsApi {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiUrl);
  private u(id: string, action: string): string {
    return this.api.url(`/api/app/case-operations/${id}/${action}`);
  }

  acknowledge(id: string): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'acknowledge'), {});
  }
  assign(id: string, input: AssignCaseInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'assign'), input);
  }
  escalate(id: string, input: ReasonInput): Observable<EscalationDto> {
    return this.http.post<EscalationDto>(this.u(id, 'escalate'), input);
  }
  /** `id` is the escalation id. */
  resolveEscalation(escalationId: string, input: ReasonInput): Observable<EscalationDto> {
    return this.http.post<EscalationDto>(this.u(escalationId, 'resolve-escalation'), input);
  }
  updateDetails(id: string, input: UpdateCaseDetailsInput): Observable<CaseDetailDto> {
    return this.http.put<CaseDetailDto>(this.u(id, 'details'), input);
  }
  changePriority(id: string, input: ChangePriorityInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'change-priority'), input);
  }
  updateLocation(id: string, input: UpdateLocationInput): Observable<CaseDetailDto> {
    return this.http.put<CaseDetailDto>(this.u(id, 'location'), input);
  }
  recordCitizenContact(id: string, input: CitizenContactInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'record-citizen-contact'), input);
  }
  requestDocuments(id: string, input: RequestDocumentsInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'request-documents'), input);
  }
  addNote(id: string, input: AddNoteInput): Observable<CaseNoteDto> {
    return this.http.post<CaseNoteDto>(this.u(id, 'note'), input);
  }
  verifyCoverage(id: string): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'verify-coverage'), {});
  }
  setCoverageDecision(id: string, input: CoverageDecisionInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'set-coverage-decision'), input);
  }
  referToInsurer(id: string, input: ReferInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'refer-to-insurer'), input);
  }
  notifyEmbassy(id: string): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'notify-embassy'), {});
  }
  identifyPatient(id: string, input: IdentifyPatientInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'identify-patient'), input);
  }
  publishUpdate(id: string, input: OperationalUpdateInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'publish-update'), input);
  }
  resolve(id: string, input: ResolveInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'resolve'), input);
  }
  close(id: string, input: OptionalReasonInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'close'), input);
  }
  reopen(id: string, input: ReasonInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'reopen'), input);
  }
  cancel(id: string, input: ReasonInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'cancel'), input);
  }
}

/** Exceptional coverage requests. */
@Injectable({ providedIn: 'root' })
export class ExceptionalApi {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiUrl);

  submit(caseId: string, input: ExceptionalRequestInput): Observable<ExceptionalRequestDto> {
    return this.http.post<ExceptionalRequestDto>(this.api.url(`/api/app/exceptional-coverage/${caseId}/submit`), input);
  }
  list(query: { SkipCount?: number; MaxResultCount?: number; status?: string }): Observable<PagedResult<ExceptionalRequestDto>> {
    return this.http.get<PagedResult<ExceptionalRequestDto>>(this.api.url('/api/app/exceptional-coverage'), { params: toParams(query) });
  }
  get(id: string): Observable<ExceptionalRequestDto> {
    return this.http.get<ExceptionalRequestDto>(this.api.url(`/api/app/exceptional-coverage/${id}`));
  }
  startReview(id: string): Observable<ExceptionalRequestDto> {
    return this.http.post<ExceptionalRequestDto>(this.api.url(`/api/app/exceptional-coverage/${id}/start-review`), {});
  }
  decide(
    id: string,
    input: { approve: boolean; decisionReason: string; approvedAmount?: number | null; financialAuthorizationReference?: string | null; fundingSource?: string | null }
  ): Observable<ExceptionalRequestDto> {
    return this.http.post<ExceptionalRequestDto>(this.api.url(`/api/app/exceptional-coverage/${id}/decide`), input);
  }
}

/** Embassy workspace. */
@Injectable({ providedIn: 'root' })
export class EmbassyApi {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiUrl);

  dashboard(): Observable<import('./models').EmbassyDashboardDto> {
    return this.http.get<import('./models').EmbassyDashboardDto>(this.api.url('/api/app/embassy/dashboard'));
  }
  recordAssistance(caseId: string, input: ConsularAssistanceInput): Observable<ConsularAssistanceDto> {
    return this.http.post<ConsularAssistanceDto>(this.api.url(`/api/app/embassy/${caseId}/record-assistance`), input);
  }
}

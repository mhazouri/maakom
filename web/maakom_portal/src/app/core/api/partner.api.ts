import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiUrl, toParams } from './api-url';
import {
  AddSegmentInput,
  AssignAssistanceInput,
  AssignEvacuationProviderInput,
  CaseDetailDto,
  CaseSummaryDto,
  EvacuationDto,
  EvacuationMilestone,
  EvacuationSegmentStatus,
  EvacuationUpdateInput,
  FinancialApprovalInput,
  GopDto,
  HospitalResponseInput,
  InsurerDecisionInput,
  IssueGopInput,
  PagedResult,
  ReasonInput,
  RecordClearanceInput,
  RequestEvacuationInput,
  RequestGopInput,
  SelectHospitalInput,
  TransportProviderDto,
  TreatmentStatusInput
} from './models';

/** Insurer / assistance / treatment / GOP actions: `/api/app/partner-case/{id}/…`. */
@Injectable({ providedIn: 'root' })
export class PartnerApi {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiUrl);
  private u(id: string, action: string): string {
    return this.api.url(`/api/app/partner-case/${id}/${action}`);
  }

  acknowledgeReferral(id: string, input: InsurerDecisionInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'acknowledge-referral'), input);
  }
  acceptReferral(id: string, input: InsurerDecisionInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'accept-referral'), input);
  }
  rejectReferral(id: string, input: { reason: string }): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'reject-referral'), input);
  }
  requestInformation(id: string, input: { information: string }): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'request-information'), input);
  }
  assignAssistanceProvider(id: string, input: AssignAssistanceInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'assign-assistance-provider'), input);
  }
  setExternalReference(id: string, input: InsurerDecisionInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'set-external-reference'), input);
  }
  selectHospital(id: string, input: SelectHospitalInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'select-hospital'), input);
  }
  recordHospitalAcceptance(id: string, input: HospitalResponseInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'record-hospital-acceptance'), input);
  }
  recordHospitalDecline(id: string, input: ReasonInput): Observable<CaseDetailDto> {
    return this.http.post<CaseDetailDto>(this.u(id, 'record-hospital-decline'), input);
  }
  updateTreatmentStatus(id: string, input: TreatmentStatusInput): Observable<CaseDetailDto> {
    return this.http.put<CaseDetailDto>(this.u(id, 'treatment-status'), input);
  }
  requestGop(caseId: string, input: RequestGopInput): Observable<GopDto> {
    return this.http.post<GopDto>(this.u(caseId, 'request-gop'), input);
  }
  issueGop(gopId: string, input: IssueGopInput): Observable<GopDto> {
    return this.http.post<GopDto>(this.u(gopId, 'issue-gop'), input);
  }
  markGopUnderReview(gopId: string): Observable<GopDto> {
    return this.http.post<GopDto>(this.u(gopId, 'mark-gop-under-review'), {});
  }
  rejectGop(gopId: string, input: ReasonInput): Observable<GopDto> {
    return this.http.post<GopDto>(this.u(gopId, 'reject-gop'), input);
  }
  cancelGop(gopId: string, input: ReasonInput): Observable<GopDto> {
    return this.http.post<GopDto>(this.u(gopId, 'cancel-gop'), input);
  }
  gops(query: { SkipCount?: number; MaxResultCount?: number; status?: string }): Observable<PagedResult<GopDto>> {
    return this.http.get<PagedResult<GopDto>>(this.api.url('/api/app/partner-case/gops'), { params: toParams(query) });
  }
  gopPdfUrl(gopId: string): string {
    return this.u(gopId, 'gop-pdf');
  }
}

/** Medical evacuation: `/api/app/evacuation/{caseId}/…`. */
@Injectable({ providedIn: 'root' })
export class EvacuationApi {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiUrl);
  private u(caseId: string, action = ''): string {
    return this.api.url(`/api/app/evacuation/${caseId}${action ? '/' + action : ''}`);
  }

  get(caseId: string): Observable<EvacuationDto | null> {
    return this.http.get<EvacuationDto | null>(this.u(caseId));
  }
  board(query: { SkipCount?: number; MaxResultCount?: number; includeCompleted?: boolean }): Observable<PagedResult<CaseSummaryDto>> {
    return this.http.get<PagedResult<CaseSummaryDto>>(this.api.url('/api/app/evacuation/board'), { params: toParams(query) });
  }
  providers(): Observable<TransportProviderDto[]> {
    return this.http.get<TransportProviderDto[]>(this.api.url('/api/app/evacuation/providers'));
  }
  request(caseId: string, input: RequestEvacuationInput): Observable<EvacuationDto> {
    return this.http.post<EvacuationDto>(this.u(caseId, 'request'), input);
  }
  startMedicalReview(caseId: string): Observable<EvacuationDto> {
    return this.http.post<EvacuationDto>(this.u(caseId, 'start-medical-review'), {});
  }
  recordClearance(caseId: string, input: RecordClearanceInput): Observable<EvacuationDto> {
    return this.http.post<EvacuationDto>(this.u(caseId, 'record-clearance'), input);
  }
  recordFinancialApproval(caseId: string, input: FinancialApprovalInput): Observable<EvacuationDto> {
    return this.http.post<EvacuationDto>(this.u(caseId, 'record-financial-approval'), input);
  }
  assignProvider(caseId: string, input: AssignEvacuationProviderInput): Observable<EvacuationDto> {
    return this.http.post<EvacuationDto>(this.u(caseId, 'assign-provider'), input);
  }
  confirmReceivingHospital(caseId: string, hospitalId: string): Observable<EvacuationDto> {
    return this.http.post<EvacuationDto>(this.u(caseId, 'confirm-receiving-hospital'), { hospitalId });
  }
  addSegment(caseId: string, input: AddSegmentInput): Observable<EvacuationDto> {
    return this.http.post<EvacuationDto>(this.u(caseId, 'segment'), input);
  }
  updateSegment(caseId: string, segmentId: string, status: EvacuationSegmentStatus): Observable<EvacuationDto> {
    return this.http.put<EvacuationDto>(this.u(caseId, `segment/${segmentId}`), { status });
  }
  schedule(caseId: string): Observable<EvacuationDto> {
    return this.http.post<EvacuationDto>(this.u(caseId, 'schedule'), {});
  }
  recordProgress(caseId: string, milestone: EvacuationMilestone, note?: string | null): Observable<EvacuationDto> {
    return this.http.post<EvacuationDto>(this.u(caseId, 'record-progress'), { milestone, note });
  }
  publishUpdate(caseId: string, input: EvacuationUpdateInput): Observable<EvacuationDto> {
    return this.http.post<EvacuationDto>(this.u(caseId, 'publish-update'), input);
  }
  cancel(caseId: string, input: ReasonInput): Observable<EvacuationDto> {
    return this.http.post<EvacuationDto>(this.u(caseId, 'cancel'), input);
  }
}

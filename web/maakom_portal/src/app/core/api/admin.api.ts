import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiUrl, toParams } from './api-url';
import {
  BorderEventDto,
  CreateExchangeRateInput,
  CreateUpdateBenefitInput,
  CreateUpdateExclusionInput,
  CreateUpdateHospitalInput,
  CreateUpdateOrganizationInput,
  CreateUserInput,
  CrashEventDto,
  ExchangeRateDto,
  HospitalDto,
  InsuranceCompanyDto,
  IntegrationEventDto,
  NotificationChannel,
  NotificationDeliveryDto,
  NotificationTemplateDto,
  OrganizationDto,
  OrganizationType,
  OutboxMessageDto,
  PagedResult,
  PermissionMatrixDto,
  PlatformSettingsDto,
  PolicyDto,
  ProviderBehaviorDto,
  SimulateBorderEventInput,
  SimulateCrashInput,
  SimulateEvacuationUpdateInput,
  SimulateHospitalResponseInput,
  SimulateInsurerResponseInput,
  SimulatorCitizenDto,
  SimulatorStatusDto,
  SlaPolicyDto,
  TransportProviderDto,
  UpdateInsuranceCompanyInput,
  UpdateNotificationTemplateInput,
  UpdatePlatformSettingsInput,
  UpdatePolicyInput,
  UpdateSlaPolicyInput,
  UpdateUserInput,
  UserDto
} from './models';

/** System administration: `/api/app/admin/…`. */
@Injectable({ providedIn: 'root' })
export class AdminApi {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiUrl);
  private u(path: string): string {
    return this.api.url(`/api/app/admin/${path}`);
  }

  organizations(type?: OrganizationType): Observable<OrganizationDto[]> {
    return this.http.get<OrganizationDto[]>(this.u('organizations'), { params: toParams({ type }) });
  }
  createOrganization(input: CreateUpdateOrganizationInput): Observable<OrganizationDto> {
    return this.http.post<OrganizationDto>(this.u('organization'), input);
  }
  updateOrganization(id: string, input: CreateUpdateOrganizationInput): Observable<OrganizationDto> {
    return this.http.put<OrganizationDto>(this.u(`${id}/organization`), input);
  }
  users(query: { filter?: string; SkipCount?: number; MaxResultCount?: number; Sorting?: string }): Observable<PagedResult<UserDto>> {
    return this.http.get<PagedResult<UserDto>>(this.u('users'), { params: toParams(query) });
  }
  createUser(input: CreateUserInput): Observable<UserDto> {
    return this.http.post<UserDto>(this.u('user'), input);
  }
  updateUser(id: string, input: UpdateUserInput): Observable<UserDto> {
    return this.http.put<UserDto>(this.u(`${id}/user`), input);
  }
  permissionMatrix(): Observable<PermissionMatrixDto> {
    return this.http.get<PermissionMatrixDto>(this.u('permission-matrix'));
  }
  settings(): Observable<PlatformSettingsDto> {
    return this.http.get<PlatformSettingsDto>(this.u('settings'));
  }
  updateSettings(input: UpdatePlatformSettingsInput): Observable<PlatformSettingsDto> {
    return this.http.put<PlatformSettingsDto>(this.u('settings'), input);
  }
  slaPolicies(): Observable<SlaPolicyDto[]> {
    return this.http.get<SlaPolicyDto[]>(this.u('sla-policies'));
  }
  updateSlaPolicy(id: string, input: UpdateSlaPolicyInput): Observable<SlaPolicyDto[]> {
    return this.http.put<SlaPolicyDto[]>(this.u(`${id}/sla-policy`), input);
  }
  insurers(): Observable<InsuranceCompanyDto[]> {
    return this.http.get<InsuranceCompanyDto[]>(this.u('insurers'));
  }
  updateInsurer(id: string, input: UpdateInsuranceCompanyInput): Observable<InsuranceCompanyDto> {
    return this.http.put<InsuranceCompanyDto>(this.u(`${id}/insurer`), input);
  }
  policies(): Observable<PolicyDto[]> {
    return this.http.get<PolicyDto[]>(this.u('policies'));
  }
  updatePolicy(id: string, input: UpdatePolicyInput): Observable<PolicyDto> {
    return this.http.put<PolicyDto>(this.u(`${id}/policy`), input);
  }
  addBenefit(policyId: string, input: CreateUpdateBenefitInput): Observable<PolicyDto> {
    return this.http.post<PolicyDto>(this.u(`benefit/${policyId}`), input);
  }
  removeBenefit(policyId: string, benefitId: string): Observable<PolicyDto> {
    return this.http.delete<PolicyDto>(this.u('benefit'), { params: toParams({ policyId, benefitId }) });
  }
  addExclusion(policyId: string, input: CreateUpdateExclusionInput): Observable<PolicyDto> {
    return this.http.post<PolicyDto>(this.u(`exclusion/${policyId}`), input);
  }
  removeExclusion(policyId: string, exclusionId: string): Observable<PolicyDto> {
    return this.http.delete<PolicyDto>(this.u('exclusion'), { params: toParams({ policyId, exclusionId }) });
  }
  templates(): Observable<NotificationTemplateDto[]> {
    return this.http.get<NotificationTemplateDto[]>(this.u('templates'));
  }
  updateTemplate(id: string, input: UpdateNotificationTemplateInput): Observable<NotificationTemplateDto> {
    return this.http.put<NotificationTemplateDto>(this.u(`${id}/template`), input);
  }
  createHospital(input: CreateUpdateHospitalInput): Observable<HospitalDto> {
    return this.http.post<HospitalDto>(this.u('hospital'), input);
  }
  updateHospital(id: string, input: CreateUpdateHospitalInput): Observable<HospitalDto> {
    return this.http.put<HospitalDto>(this.u(`${id}/hospital`), input);
  }
  exchangeRates(): Observable<ExchangeRateDto[]> {
    return this.http.get<ExchangeRateDto[]>(this.u('exchange-rates'));
  }
  createExchangeRate(input: CreateExchangeRateInput): Observable<ExchangeRateDto[]> {
    return this.http.post<ExchangeRateDto[]>(this.u('exchange-rate'), input);
  }
  transportProviders(): Observable<TransportProviderDto[]> {
    return this.http.get<TransportProviderDto[]>(this.u('transport-providers'));
  }
}

/** Integration simulator (demo only): `/api/app/simulator/…`. */
@Injectable({ providedIn: 'root' })
export class SimulatorApi {
  private readonly http = inject(HttpClient);
  private readonly api = inject(ApiUrl);
  private u(path: string): string {
    return this.api.url(`/api/app/simulator/${path}`);
  }

  status(): Observable<SimulatorStatusDto> {
    return this.http.get<SimulatorStatusDto>(this.u('status'));
  }
  citizens(filter?: string): Observable<SimulatorCitizenDto[]> {
    return this.http.get<SimulatorCitizenDto[]>(this.u('citizens'), { params: toParams({ filter }) });
  }
  triggerBorderEvent(input: SimulateBorderEventInput): Observable<BorderEventDto[]> {
    return this.http.post<BorderEventDto[]>(this.u('trigger-border-event'), input);
  }
  borderEvents(citizenId?: string): Observable<BorderEventDto[]> {
    return this.http.get<BorderEventDto[]>(this.u('border-events'), { params: toParams({ citizenId }) });
  }
  setBehavior(input: ProviderBehaviorDto): Observable<SimulatorStatusDto> {
    return this.http.post<SimulatorStatusDto>(this.u('set-behavior'), input);
  }
  insurerResponse(input: SimulateInsurerResponseInput): Observable<string> {
    return this.http.post(this.u('simulate-insurer-response'), input, { responseType: 'text' });
  }
  hospitalResponse(input: SimulateHospitalResponseInput): Observable<string> {
    return this.http.post(this.u('simulate-hospital-response'), input, { responseType: 'text' });
  }
  evacuationUpdate(input: SimulateEvacuationUpdateInput): Observable<string> {
    return this.http.post(this.u('simulate-evacuation-update'), input, { responseType: 'text' });
  }
  triggerCrash(input: SimulateCrashInput): Observable<CrashEventDto> {
    return this.http.post<CrashEventDto>(this.u('trigger-crash'), input);
  }
  setSlaAcceleration(factor: number): Observable<SimulatorStatusDto> {
    return this.http.post<SimulatorStatusDto>(this.u('set-sla-acceleration'), {}, { params: toParams({ factor }) });
  }
  evaluateSlaNow(): Observable<number> {
    return this.http.post<number>(this.u('evaluate-sla-now'), {});
  }
  deliveries(query: { SkipCount?: number; MaxResultCount?: number; channel?: NotificationChannel }): Observable<PagedResult<NotificationDeliveryDto>> {
    return this.http.get<PagedResult<NotificationDeliveryDto>>(this.u('deliveries'), { params: toParams(query) });
  }
  integrationEvents(query: { SkipCount?: number; MaxResultCount?: number; caseId?: string }): Observable<PagedResult<IntegrationEventDto>> {
    return this.http.get<PagedResult<IntegrationEventDto>>(this.u('integration-events'), { params: toParams(query) });
  }
  outbox(pendingOnly: boolean): Observable<OutboxMessageDto[]> {
    return this.http.get<OutboxMessageDto[]>(this.u('outbox'), { params: toParams({ pendingOnly }) });
  }
  retryOutbox(id: string): Observable<void> {
    return this.http.post<void>(this.u(`${id}/retry-outbox`), {});
  }
  resetDemoData(): Observable<string> {
    return this.http.post(this.u('reset-demo-data'), {}, { responseType: 'text' });
  }
}

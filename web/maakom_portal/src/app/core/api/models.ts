/* eslint-disable */
// GENERATED from docs/api/openapi.json (Maakom.* schemas). Enums are serialized as strings.

export interface PagedResult<T> { totalCount: number; items: T[]; }

export interface AddNoteInput {
  text: string;
  visibility: CaseVisibility;
}

export interface AddSegmentInput {
  mode: TransportMode;
  fromLocation: string;
  fromCountryCode: string;
  toLocation: string;
  toCountryCode: string;
  scheduledDeparture?: string | null;
  scheduledArrival?: string | null;
  transportReference?: string | null;
  medicalEscort: boolean;
}

export interface AssignAssistanceInput {
  assistanceOrganizationId: string;
  externalReference?: string | null;
}

export interface AssignCaseInput {
  officerUserId: string;
  reason?: string | null;
}

export interface AssignEvacuationProviderInput {
  transportProviderId: string;
  providerReference?: string | null;
}

export const AttachmentCategoryValues = ['MedicalReport', 'Identity', 'Photo', 'VoiceRecording', 'GuaranteeOfPayment', 'MedicalClearance', 'Supporting', 'Other'] as const;
export type AttachmentCategory = (typeof AttachmentCategoryValues)[number];

export interface AttachmentDto {
  id: string;
  caseId?: string | null;
  fileName?: string | null;
  contentType?: string | null;
  sizeBytes: number;
  category: AttachmentCategory;
  isMedical: boolean;
  visibility: CaseVisibility;
  uploadedByName?: string | null;
  description?: string | null;
  creationTime: string;
  downloadUrl?: string | null;
}

export interface AuditEntryDto {
  id: string;
  occurredAt: string;
  actorName?: string | null;
  actorRoles?: string | null;
  action?: string | null;
  entityType?: string | null;
  entityId?: string | null;
  caseId?: string | null;
  details?: string | null;
  reason?: string | null;
  clientIp?: string | null;
  correlationId?: string | null;
  succeeded: boolean;
}

export interface BenefitDto {
  id: string;
  code?: string | null;
  nameEn?: string | null;
  nameAr?: string | null;
  descriptionEn?: string | null;
  descriptionAr?: string | null;
  limitAmount?: number | null;
  currency?: string | null;
}

export interface BorderEventDto {
  id: string;
  externalEventId?: string | null;
  nationalIdMasked?: string | null;
  citizenName?: string | null;
  direction?: string | null;
  occurredAt: string;
  receivedAt: string;
  countryCode?: string | null;
  portOfEntry?: string | null;
  travelReference?: string | null;
  status?: string | null;
  processingNotes?: string | null;
}

export interface CaseAssignmentDto {
  assigneeUserId: string;
  assigneeName?: string | null;
  assignedByName?: string | null;
  assignedAt: string;
  endedAt?: string | null;
  reason?: string | null;
  isCurrent: boolean;
}

export interface CaseDetailDto {
  id: string;
  referenceNumber?: string | null;
  source: CaseSource;
  patientDisplayName?: string | null;
  isUnidentified: boolean;
  patientUnconscious: boolean;
  category: EmergencyCategory;
  priority: CasePriority;
  status: EmergencyCaseStatus;
  coverageStatus: CoverageVerificationStatus;
  referralStatus: InsuranceReferralStatus;
  gopStatus: GopStatus;
  treatmentStatus: TreatmentStatus;
  evacuationStatus: EvacuationStatus;
  countryCode?: string | null;
  countryNameEn?: string | null;
  countryNameAr?: string | null;
  city?: string | null;
  reportedAt: string;
  acknowledgedAt?: string | null;
  assignedOfficerId?: string | null;
  assignedOfficerName?: string | null;
  insuranceCompanyId?: string | null;
  insuranceCompanyName?: string | null;
  hospitalName?: string | null;
  lastUpdatedAt: string;
  hasSlaBreach: boolean;
  hasSlaWarning: boolean;
  openEscalations: number;
  potentialDuplicateOfCaseId?: string | null;
  latitude?: number | null;
  longitude?: number | null;
  description?: string | null;
  locationText?: string | null;
  locationAccuracyMeters?: number | null;
  alternativePhone?: string | null;
  reportedHospitalName?: string | null;
  unidentifiedDescription?: string | null;
  patientPassportNumber?: string | null;
  citizen?: CitizenBriefDto | null;
  coverage?: CoverageBriefDto | null;
  coverageDecisionReason?: string | null;
  externalInsurerReference?: string | null;
  externalAssistanceReference?: string | null;
  assistanceProviderId?: string | null;
  assistanceProviderName?: string | null;
  hospital?: HospitalDto | null;
  admission?: HospitalAdmissionDto | null;
  gops: GopDto[];
  evacuation?: EvacuationDto | null;
  embassyOrganizationId?: string | null;
  embassyName?: string | null;
  resolutionSummary?: string | null;
  cancellationReason?: string | null;
  firstCitizenContactAt?: string | null;
  referredAt?: string | null;
  insurerAcknowledgedAt?: string | null;
  resolvedAt?: string | null;
  closedAt?: string | null;
  reopenCount: number;
  localTimeZone?: string | null;
  localEmergencyNumber?: string | null;
  sla: SlaInstanceDto[];
  escalations: EscalationDto[];
  exceptionalRequests: ExceptionalRequestDto[];
  assignments: CaseAssignmentDto[];
  consularAssistance: ConsularAssistanceDto[];
  allowedActions: string[];
  viewLevel?: string | null;
  concurrencyStamp?: string | null;
}

export interface CaseNoteDto {
  id: string;
  text?: string | null;
  visibility: CaseVisibility;
  authorName?: string | null;
  creationTime: string;
}

export const CasePriorityValues = ['Low', 'Medium', 'High', 'Critical'] as const;
export type CasePriority = (typeof CasePriorityValues)[number];

export const CaseSourceValues = ['MobileSos', 'WebSos', 'CrashDetection', 'Embassy', 'OperationsManual', 'Simulator'] as const;
export type CaseSource = (typeof CaseSourceValues)[number];

export const CaseStateMachineValues = ['Case', 'Coverage', 'Referral', 'Gop', 'Treatment', 'Evacuation'] as const;
export type CaseStateMachine = (typeof CaseStateMachineValues)[number];

export interface CaseSummaryDto {
  id: string;
  referenceNumber?: string | null;
  source: CaseSource;
  patientDisplayName?: string | null;
  isUnidentified: boolean;
  patientUnconscious: boolean;
  category: EmergencyCategory;
  priority: CasePriority;
  status: EmergencyCaseStatus;
  coverageStatus: CoverageVerificationStatus;
  referralStatus: InsuranceReferralStatus;
  gopStatus: GopStatus;
  treatmentStatus: TreatmentStatus;
  evacuationStatus: EvacuationStatus;
  countryCode?: string | null;
  countryNameEn?: string | null;
  countryNameAr?: string | null;
  city?: string | null;
  reportedAt: string;
  acknowledgedAt?: string | null;
  assignedOfficerId?: string | null;
  assignedOfficerName?: string | null;
  insuranceCompanyId?: string | null;
  insuranceCompanyName?: string | null;
  hospitalName?: string | null;
  lastUpdatedAt: string;
  hasSlaBreach: boolean;
  hasSlaWarning: boolean;
  openEscalations: number;
  potentialDuplicateOfCaseId?: string | null;
  latitude?: number | null;
  longitude?: number | null;
}

export const CaseVisibilityValues = ['Citizen', 'Partner', 'Internal'] as const;
export type CaseVisibility = (typeof CaseVisibilityValues)[number];

export interface ChangePriorityInput {
  priority: CasePriority;
  reason: string;
}

export interface CitizenBriefDto {
  id: string;
  fullNameEn?: string | null;
  fullNameAr?: string | null;
  nationalId?: string | null;
  phoneNumber?: string | null;
  email?: string | null;
  dateOfBirth: string;
  gender?: string | null;
  passportNumber?: string | null;
  bloodType?: string | null;
  medicalNotes?: string | null;
  preferredLanguage?: string | null;
  emergencyContacts: EmergencyContactDto[];
}

export interface CitizenContactInput {
  channel: string;
  summary: string;
  shareWithCitizen: boolean;
}

export const CitizenCoverageStatusValues = ['Inactive', 'PendingVerification', 'Active', 'Expired', 'Terminated'] as const;
export type CitizenCoverageStatus = (typeof CitizenCoverageStatusValues)[number];

export interface CitizenProfileDto {
  id: string;
  nationalIdMasked?: string | null;
  fullNameEn?: string | null;
  fullNameAr?: string | null;
  dateOfBirth: string;
  gender: Gender;
  phoneNumber?: string | null;
  email?: string | null;
  passportNumber?: string | null;
  bloodType?: string | null;
  medicalNotes?: string | null;
  preferredLanguage?: string | null;
  locationSharing: LocationSharingPreference;
  locationSharingUpdatedAt?: string | null;
  crashDetectionConsent: boolean;
  identityVerified: boolean;
  identityVerificationProvider?: string | null;
  isSynthetic: boolean;
  currentTrip?: TravelRecordDto | null;
  dependents: DependentDto[];
  emergencyContacts: EmergencyContactDto[];
  followedCitizens: FollowedCitizenDto[];
}

export interface ConfirmCrashInput {
  description?: string | null;
  latitude?: number | null;
  longitude?: number | null;
}

export interface ConfirmReceivingHospitalInput {
  hospitalId: string;
}

export interface ConsularAssistanceDto {
  id: string;
  assistanceType?: string | null;
  details?: string | null;
  performedAt: string;
  officerName?: string | null;
}

export interface ConsularAssistanceInput {
  assistanceType: string;
  details: string;
  performedAt?: string | null;
  shareWithCitizen: boolean;
}

export interface ContentArticleDto {
  id: string;
  type: ContentType;
  titleEn?: string | null;
  titleAr?: string | null;
  bodyEn?: string | null;
  bodyAr?: string | null;
  icon?: string | null;
  sortOrder: number;
}

export const ContentTypeValues = ['Awareness', 'Faq'] as const;
export type ContentType = (typeof ContentTypeValues)[number];

export interface ConversationDto {
  id: string;
  caseId: string;
  type: ConversationType;
  lastMessageAt?: string | null;
  unreadCount: number;
}

export const ConversationTypeValues = ['CitizenOperations', 'OperationsPartner', 'OperationsEmbassy'] as const;
export type ConversationType = (typeof ConversationTypeValues)[number];

export interface CountryDto {
  code?: string | null;
  nameEn?: string | null;
  nameAr?: string | null;
  timeZone?: string | null;
  emergencyNumber?: string | null;
  ambulanceNumber?: string | null;
  policeNumber?: string | null;
  defaultCurrency?: string | null;
  latitude: number;
  longitude: number;
  travelAdvisoryEn?: string | null;
  travelAdvisoryAr?: string | null;
}

export interface CoverageBriefDto {
  id: string;
  certificateNumber?: string | null;
  status: CitizenCoverageStatus;
  policyCode?: string | null;
  policyNameEn?: string | null;
  policyNameAr?: string | null;
  insurerNameEn?: string | null;
  insurerNameAr?: string | null;
  validFrom?: string | null;
  validTo?: string | null;
  destinationCountryCode?: string | null;
}

export interface CoverageDecisionInput {
  decision: CoverageVerificationStatus;
  reason: string;
}

export const CoverageTerminationRuleValues = ['OnReturnToKingdom', 'FixedDuration'] as const;
export type CoverageTerminationRule = (typeof CoverageTerminationRuleValues)[number];

export const CoverageVerificationStatusValues = ['Pending', 'Eligible', 'Ineligible', 'UnderReview', 'ExceptionalApproval'] as const;
export type CoverageVerificationStatus = (typeof CoverageVerificationStatusValues)[number];

export interface CrashConsentInput {
  consent: boolean;
}

export interface CrashEventDto {
  id: string;
  citizenId: string;
  status?: string | null;
  detectedAt: string;
  confirmationDeadline: string;
  latitude?: number | null;
  longitude?: number | null;
  countryCode?: string | null;
  caseId?: string | null;
  caseReference?: string | null;
  isSimulated: boolean;
}

export interface CreateCaseInput {
  citizenId?: string | null;
  nationalId?: string | null;
  patientName?: string | null;
  passportNumber?: string | null;
  isUnidentified: boolean;
  patientUnconscious: boolean;
  unidentifiedDescription?: string | null;
  category: EmergencyCategory;
  priority: CasePriority;
  description: string;
  countryCode: string;
  city?: string | null;
  locationText?: string | null;
  latitude?: number | null;
  longitude?: number | null;
  hospitalId?: string | null;
  hospitalName?: string | null;
  contactPhone?: string | null;
  clientRequestId?: string | null;
}

export interface CreateExchangeRateInput {
  fromCurrency: string;
  toCurrency: string;
  rate: number;
  effectiveDate: string;
  source: string;
}

export interface CreateSosInput {
  clientRequestId: string;
  clientSubmittedAt?: string | null;
  category: EmergencyCategory;
  description?: string | null;
  latitude?: number | null;
  longitude?: number | null;
  accuracyMeters?: number | null;
  manualLocation?: string | null;
  countryCode?: string | null;
  city?: string | null;
  hospitalName?: string | null;
  alternativePhone?: string | null;
  dependentId?: string | null;
  isLifeThreatening: boolean;
  viaWeb: boolean;
}

export interface CreateUpdateBenefitInput {
  code: string;
  nameEn: string;
  nameAr: string;
  descriptionEn?: string | null;
  descriptionAr?: string | null;
  limitAmount?: number | null;
  currency?: string | null;
}

export interface CreateUpdateDependentInput {
  fullNameEn: string;
  fullNameAr: string;
  relationship: FamilyRelationship;
  dateOfBirth?: string | null;
  nationalId?: string | null;
  canFollowCases: boolean;
}

export interface CreateUpdateEmergencyContactInput {
  name: string;
  relationship: string;
  phoneNumber: string;
  isPrimary: boolean;
}

export interface CreateUpdateExclusionInput {
  code: string;
  nameEn: string;
  nameAr: string;
  descriptionEn?: string | null;
  descriptionAr?: string | null;
  excludedCategory: EmergencyCategory;
}

export interface CreateUpdateHospitalInput {
  code: string;
  nameEn: string;
  nameAr: string;
  countryCode: string;
  city: string;
  address?: string | null;
  phone?: string | null;
  latitude: number;
  longitude: number;
  isPartner: boolean;
  acceptsGop: boolean;
  hasEmergencyDepartment: boolean;
  isReceivingFacilityInKingdom: boolean;
  specialties?: string | null;
}

export interface CreateUpdateOrganizationInput {
  code: string;
  nameEn: string;
  nameAr: string;
  type: OrganizationType;
  countryCode?: string | null;
  city?: string | null;
  phone?: string | null;
  email?: string | null;
  isActive: boolean;
  jurisdiction: string[];
}

export interface CreateUserInput {
  userName: string;
  name: string;
  email: string;
  phoneNumber?: string | null;
  password: string;
  roles: string[];
  organizationId?: string | null;
}

export interface CurrencyAmountDto {
  currency?: string | null;
  amount: number;
  count: number;
}

export const DeliveryStatusValues = ['Pending', 'Sent', 'Delivered', 'Failed', 'Retrying', 'Simulated'] as const;
export type DeliveryStatus = (typeof DeliveryStatusValues)[number];

export interface DependentDto {
  id: string;
  fullNameEn?: string | null;
  fullNameAr?: string | null;
  relationship: FamilyRelationship;
  dateOfBirth?: string | null;
  canFollowCases: boolean;
  hasAccount: boolean;
}

export interface DeviceCapabilityDto {
  platform?: string | null;
  crashDetectionSupported: boolean;
  requiresEntitlement: boolean;
  mechanism?: string | null;
  limitations?: string | null;
}

export const DevicePlatformValues = ['Android', 'IOS', 'Web'] as const;
export type DevicePlatform = (typeof DevicePlatformValues)[number];

export interface EmbassyDashboardDto {
  embassyNameEn?: string | null;
  embassyNameAr?: string | null;
  jurisdiction: string[];
  activeCases: number;
  criticalCases: number;
  createdByEmbassy: number;
  unidentifiedPatients: number;
  activeEvacuations: number;
}

export interface EmbassyDto {
  id: string;
  organizationId: string;
  nameEn?: string | null;
  nameAr?: string | null;
  countryCode?: string | null;
  city?: string | null;
  address?: string | null;
  phone?: string | null;
  emergencyPhone?: string | null;
  email?: string | null;
  workingHours?: string | null;
  latitude?: number | null;
  longitude?: number | null;
  isConsulate: boolean;
  isFictionalContact: boolean;
  jurisdiction: string[];
}

export const EmergencyCaseStatusValues = ['New', 'Acknowledged', 'Assigned', 'InProgress', 'Resolved', 'Closed', 'Cancelled'] as const;
export type EmergencyCaseStatus = (typeof EmergencyCaseStatusValues)[number];

export const EmergencyCategoryValues = ['Accident', 'Cardiac', 'Respiratory', 'Trauma', 'AcuteIllness', 'Neurological', 'Maternity', 'MentalHealth', 'Infectious', 'Burns', 'Poisoning', 'Other'] as const;
export type EmergencyCategory = (typeof EmergencyCategoryValues)[number];

export interface EmergencyContactDto {
  id: string;
  name?: string | null;
  relationship?: string | null;
  phoneNumber?: string | null;
  isPrimary: boolean;
}

export interface EscalationDto {
  id: string;
  caseId: string;
  caseReference?: string | null;
  type: EscalationType;
  status: EscalationStatus;
  level: number;
  reason?: string | null;
  targetRole?: string | null;
  raisedAt: string;
  acknowledgedAt?: string | null;
  resolvedAt?: string | null;
  resolutionNotes?: string | null;
}

export const EscalationStatusValues = ['Open', 'Acknowledged', 'Resolved'] as const;
export type EscalationStatus = (typeof EscalationStatusValues)[number];

export const EscalationTypeValues = ['SlaBreach', 'Manual', 'SupervisorReview'] as const;
export type EscalationType = (typeof EscalationTypeValues)[number];

export interface EvacuationDto {
  id: string;
  caseId: string;
  status: EvacuationStatus;
  milestone: EvacuationMilestone;
  plannedMode: TransportMode;
  reason?: string | null;
  medicalEscortRequired: boolean;
  transportProviderId?: string | null;
  transportProviderName?: string | null;
  providerReference?: string | null;
  receivingHospitalId?: string | null;
  receivingHospitalName?: string | null;
  receivingHospitalConfirmed: boolean;
  departureLocation?: string | null;
  departureCountryCode?: string | null;
  destination?: string | null;
  fitToFly: FitToFlyDecision;
  financialApproval: FinancialApprovalStatus;
  financialApprovalReference?: string | null;
  financialApprovedBy?: string | null;
  requestedAt: string;
  estimatedDeparture?: string | null;
  estimatedArrival?: string | null;
  actualDeparture?: string | null;
  actualArrival?: string | null;
  completedAt?: string | null;
  latestUpdate?: string | null;
  latestUpdateAt?: string | null;
  cancellationReason?: string | null;
  segments: EvacuationSegmentDto[];
  clearances: MedicalClearanceDto[];
  missingForApproval: string[];
  missingForScheduling: string[];
}

export const EvacuationMilestoneValues = ['Requested', 'MedicalAssessment', 'FitToFlyRecorded', 'FinancialApproval', 'ProviderSelected', 'ReceivingHospitalConfirmed', 'TransportPlanning', 'SegmentsScheduled', 'PatientPickedUp', 'TransferredToDeparture', 'InTransit', 'ArrivedInSaudiArabia', 'ReceivingHospitalHandover', 'Completed'] as const;
export type EvacuationMilestone = (typeof EvacuationMilestoneValues)[number];

export interface EvacuationProgressInput {
  milestone: EvacuationMilestone;
  note?: string | null;
}

export interface EvacuationSegmentDto {
  id: string;
  sequence: number;
  mode: TransportMode;
  fromLocation?: string | null;
  fromCountryCode?: string | null;
  toLocation?: string | null;
  toCountryCode?: string | null;
  scheduledDeparture?: string | null;
  scheduledArrival?: string | null;
  actualDeparture?: string | null;
  actualArrival?: string | null;
  transportReference?: string | null;
  medicalEscort: boolean;
  status: EvacuationSegmentStatus;
}

export const EvacuationSegmentStatusValues = ['Planned', 'InProgress', 'Completed', 'Cancelled'] as const;
export type EvacuationSegmentStatus = (typeof EvacuationSegmentStatusValues)[number];

export const EvacuationStatusValues = ['NotRequired', 'Requested', 'MedicalReview', 'Approved', 'Scheduled', 'InTransit', 'Arrived', 'Completed', 'Cancelled'] as const;
export type EvacuationStatus = (typeof EvacuationStatusValues)[number];

export interface EvacuationUpdateInput {
  update: string;
  estimatedDeparture?: string | null;
  estimatedArrival?: string | null;
}

export interface ExceptionalDecisionInput {
  approve: boolean;
  decisionReason: string;
  approvedAmount?: number | null;
  financialAuthorizationReference?: string | null;
  fundingSource?: string | null;
}

export interface ExceptionalRequestDto {
  id: string;
  reference?: string | null;
  caseId: string;
  caseReference?: string | null;
  reason?: string | null;
  justification?: string | null;
  estimatedAmount?: number | null;
  currency?: string | null;
  status?: string | null;
  requestedByName?: string | null;
  submittedAt: string;
  reviewerName?: string | null;
  decidedAt?: string | null;
  decisionReason?: string | null;
  approvedAmount?: number | null;
  financialAuthorizationReference?: string | null;
  fundingSource?: string | null;
  patientDisplayName?: string | null;
  countryCode?: string | null;
  coverageDecisionReason?: string | null;
  supportingDocuments: AttachmentDto[];
}

export interface ExceptionalRequestInput {
  reason: string;
  justification: string;
  estimatedAmount?: number | null;
  currency?: string | null;
  supportingAttachmentIds: string[];
}

export const ExceptionalRequestStatusValues = ['Submitted', 'UnderReview', 'Approved', 'Rejected', 'Withdrawn'] as const;
export type ExceptionalRequestStatus = (typeof ExceptionalRequestStatusValues)[number];

export interface ExchangeRateDto {
  id: string;
  fromCurrency?: string | null;
  toCurrency?: string | null;
  rate: number;
  effectiveDate: string;
  source?: string | null;
}

export interface ExclusionDto {
  id: string;
  code?: string | null;
  nameEn?: string | null;
  nameAr?: string | null;
  descriptionEn?: string | null;
  descriptionAr?: string | null;
  excludedCategory: EmergencyCategory;
}

export const FamilyRelationshipValues = ['Spouse', 'Son', 'Daughter', 'Father', 'Mother', 'Brother', 'Sister', 'Other'] as const;
export type FamilyRelationship = (typeof FamilyRelationshipValues)[number];

export interface FinancialApprovalInput {
  status: FinancialApprovalStatus;
  reference?: string | null;
  note?: string | null;
}

export const FinancialApprovalStatusValues = ['Pending', 'Approved', 'Rejected'] as const;
export type FinancialApprovalStatus = (typeof FinancialApprovalStatusValues)[number];

export const FitToFlyDecisionValues = ['Pending', 'FitToFly', 'FitToFlyWithMedicalEscort', 'NotFitToFly'] as const;
export type FitToFlyDecision = (typeof FitToFlyDecisionValues)[number];

export interface FollowedCitizenDto {
  citizenId: string;
  fullNameEn?: string | null;
  fullNameAr?: string | null;
  relationship?: string | null;
}

export const GenderValues = ['Male', 'Female'] as const;
export type Gender = (typeof GenderValues)[number];

export interface GopDto {
  id: string;
  reference?: string | null;
  caseId: string;
  caseReference?: string | null;
  insuranceCompanyId: string;
  insurerName?: string | null;
  hospitalId: string;
  hospitalName?: string | null;
  status: GopStatus;
  requestedAmount?: number | null;
  approvedAmount?: number | null;
  currency?: string | null;
  coveredServices?: string | null;
  requestedAt: string;
  issueDate?: string | null;
  validFrom?: string | null;
  validUntil?: string | null;
  issuedByName?: string | null;
  rejectionReason?: string | null;
  externalReference?: string | null;
  documentAttachmentId?: string | null;
  isDemonstration: boolean;
}

export const GopStatusValues = ['NotRequired', 'Requested', 'UnderReview', 'Approved', 'Issued', 'Rejected', 'Cancelled', 'Expired'] as const;
export type GopStatus = (typeof GopStatusValues)[number];

export interface GovernanceDashboardDto {
  totalCases: number;
  activeCases: number;
  resolvedOrClosed: number;
  criticalCases: number;
  evacuations: number;
  evacuationsCompleted: number;
  evacuationsActive: number;
  exceptionalPending: number;
  exceptionalApproved: number;
  exceptionalRejected: number;
  slaCompliancePercent: number;
  slaBreaches: number;
  averageAcknowledgementSeconds?: number | null;
  averageResolutionHours?: number | null;
  gopIssuedByCurrency: CurrencyAmountDto[];
  gopPendingByCurrency: CurrencyAmountDto[];
  financialExposureInReportingCurrency?: number | null;
  reportingCurrency?: string | null;
  exchangeRateNote?: string | null;
  byCountry: KeyValueDto[];
  byInsurer: KeyValueDto[];
  byCategory: KeyValueDto[];
  byStatus: KeyValueDto[];
  insurerPerformance: InsurerPerformanceDto[];
  hospitalResponse: HospitalResponseDto[];
  slaCompliance: SlaComplianceDto[];
  trend: TrendPointDto[];
  generatedAt: string;
}

export interface HospitalAdmissionDto {
  id: string;
  hospitalId: string;
  hospitalName?: string | null;
  status: HospitalAdmissionStatus;
  requestedAt?: string | null;
  respondedAt?: string | null;
  admittedAt?: string | null;
  dischargedAt?: string | null;
  ward?: string | null;
  attendingPhysician?: string | null;
  externalReference?: string | null;
  declineReason?: string | null;
}

export const HospitalAdmissionStatusValues = ['Proposed', 'Requested', 'Accepted', 'Declined', 'Admitted', 'Discharged', 'Cancelled'] as const;
export type HospitalAdmissionStatus = (typeof HospitalAdmissionStatusValues)[number];

export interface HospitalDto {
  id: string;
  code?: string | null;
  nameEn?: string | null;
  nameAr?: string | null;
  countryCode?: string | null;
  city?: string | null;
  address?: string | null;
  phone?: string | null;
  latitude: number;
  longitude: number;
  isPartner: boolean;
  acceptsGop: boolean;
  hasEmergencyDepartment: boolean;
  isReceivingFacilityInKingdom: boolean;
  specialties?: string | null;
  distanceKm?: number | null;
  isFictional: boolean;
}

export interface HospitalResponseDto {
  hospitalNameEn?: string | null;
  countryCode?: string | null;
  requests: number;
  accepted: number;
  declined: number;
  averageResponseMinutes?: number | null;
}

export interface HospitalResponseInput {
  ward?: string | null;
  attendingPhysician?: string | null;
  externalReference?: string | null;
  notes?: string | null;
}

export interface IdentifyPatientInput {
  nationalId: string;
}

export interface InsuranceCardDto {
  status?: string | null;
  citizenNameEn?: string | null;
  citizenNameAr?: string | null;
  nationalIdMasked?: string | null;
  certificateNumber?: string | null;
  policyCode?: string | null;
  policyNameEn?: string | null;
  policyNameAr?: string | null;
  insurerNameEn?: string | null;
  insurerNameAr?: string | null;
  insurerPhone?: string | null;
  validFrom?: string | null;
  validTo?: string | null;
  destinationCountryCode?: string | null;
  destinationNameEn?: string | null;
  destinationNameAr?: string | null;
  statusReason?: string | null;
  overallLimit?: number | null;
  currency?: string | null;
  disclaimer?: string | null;
  disclaimerAr?: string | null;
}

export interface InsuranceCompanyDto {
  id: string;
  organizationId: string;
  code?: string | null;
  nameEn?: string | null;
  nameAr?: string | null;
  licenseNumber?: string | null;
  isActive: boolean;
  poolShare: number;
  operationsPhone?: string | null;
  operationsEmail?: string | null;
  isFictional: boolean;
}

export interface InsuranceDashboardDto {
  insurerNameEn?: string | null;
  insurerNameAr?: string | null;
  awaitingAcknowledgement: number;
  awaitingDecision: number;
  accepted: number;
  gopPending: number;
  gopIssued: number;
  activeEvacuations: number;
  slaBreaches: number;
  gopIssuedByCurrency: CurrencyAmountDto[];
  byCountry: KeyValueDto[];
}

export const InsurancePolicyStatusValues = ['Draft', 'Active', 'Retired'] as const;
export type InsurancePolicyStatus = (typeof InsurancePolicyStatusValues)[number];

export const InsuranceReferralStatusValues = ['NotReferred', 'Referred', 'Acknowledged', 'Accepted', 'Rejected'] as const;
export type InsuranceReferralStatus = (typeof InsuranceReferralStatusValues)[number];

export const InsurerAllocationStrategyValues = ['SingleInsurer', 'RoundRobin', 'WeightedPool'] as const;
export type InsurerAllocationStrategy = (typeof InsurerAllocationStrategyValues)[number];

export interface InsurerDecisionInput {
  externalReference?: string | null;
  note?: string | null;
}

export interface InsurerPerformanceDto {
  insuranceCompanyId: string;
  nameEn?: string | null;
  nameAr?: string | null;
  referred: number;
  accepted: number;
  rejected: number;
  pending: number;
  averageAcknowledgementMinutes?: number | null;
  acknowledgementSlaBreaches: number;
  gopsIssued: number;
}

export interface InsurerRejectInput {
  reason: string;
}

export const IntegrationDirectionValues = ['Inbound', 'Outbound'] as const;
export type IntegrationDirection = (typeof IntegrationDirectionValues)[number];

export interface IntegrationEventDto {
  id: string;
  provider?: string | null;
  direction: IntegrationDirection;
  operation?: string | null;
  status: IntegrationEventStatus;
  idempotencyKey?: string | null;
  externalReference?: string | null;
  caseId?: string | null;
  caseReference?: string | null;
  attempts: number;
  httpStatus?: number | null;
  elapsedMilliseconds?: number | null;
  payloadSummary?: string | null;
  error?: string | null;
  createdAt: string;
  completedAt?: string | null;
  correlationId?: string | null;
}

export const IntegrationEventStatusValues = ['Pending', 'Succeeded', 'Retrying', 'Failed', 'Duplicate', 'Rejected'] as const;
export type IntegrationEventStatus = (typeof IntegrationEventStatusValues)[number];

export interface IssueGopInput {
  approvedAmount?: number | null;
  currency?: string | null;
  validityDays: number;
  coveredServices?: string | null;
  externalReference?: string | null;
}

export interface KeyValueDto {
  key?: string | null;
  labelEn?: string | null;
  labelAr?: string | null;
  value: number;
}

export interface LocationPreferenceInput {
  preference: LocationSharingPreference;
}

export const LocationSharingPreferenceValues = ['OnEmergencyOnly', 'DuringActiveCase', 'Never'] as const;
export type LocationSharingPreference = (typeof LocationSharingPreferenceValues)[number];

export interface MarkMessagesInput {
  conversationType: ConversationType;
  status: string;
}

export interface MedicalClearanceDto {
  id: string;
  decision: FitToFlyDecision;
  clinicianName?: string | null;
  clinicianLicense?: string | null;
  clinicianOrganization?: string | null;
  assessedAt: string;
  conditions?: string | null;
  notes?: string | null;
}

export interface MeDto {
  userId: string;
  userName?: string | null;
  name?: string | null;
  email?: string | null;
  roles: string[];
  grantedPermissions: string[];
  organizationId?: string | null;
  organizationNameEn?: string | null;
  organizationNameAr?: string | null;
  organizationType?: string | null;
  insuranceCompanyId?: string | null;
  jurisdictionCountries: string[];
  citizenId?: string | null;
  primaryWorkspace?: string | null;
  demoMode: boolean;
  demoBanner?: string | null;
}

export const MessageDeliveryStatusValues = ['Sent', 'Delivered', 'Read'] as const;
export type MessageDeliveryStatus = (typeof MessageDeliveryStatusValues)[number];

export interface MessageDto {
  id: string;
  conversationId: string;
  caseId: string;
  senderUserId?: string | null;
  senderName?: string | null;
  senderKind: ParticipantKind;
  type: MessageType;
  body?: string | null;
  attachment?: AttachmentDto | null;
  clientMessageId?: string | null;
  sentAt: string;
  deliveredAt?: string | null;
  readAt?: string | null;
  status: MessageDeliveryStatus;
  isMine: boolean;
}

export const MessageTypeValues = ['Text', 'Voice', 'Image', 'Document', 'System'] as const;
export type MessageType = (typeof MessageTypeValues)[number];

export const NotificationChannelValues = ['InApp', 'Push', 'Sms', 'WhatsApp', 'Email'] as const;
export type NotificationChannel = (typeof NotificationChannelValues)[number];

export interface NotificationDeliveryDto {
  id: string;
  channel: NotificationChannel;
  recipientMasked?: string | null;
  language?: string | null;
  subject?: string | null;
  body?: string | null;
  templateCode?: string | null;
  caseId?: string | null;
  status: DeliveryStatus;
  provider?: string | null;
  externalMessageId?: string | null;
  attempts: number;
  creationTime: string;
  sentAt?: string | null;
  deliveredAt?: string | null;
  lastError?: string | null;
}

export interface NotificationDto {
  id: string;
  templateCode?: string | null;
  titleEn?: string | null;
  titleAr?: string | null;
  bodyEn?: string | null;
  bodyAr?: string | null;
  caseId?: string | null;
  caseReference?: string | null;
  link?: string | null;
  severity?: string | null;
  isRead: boolean;
  creationTime: string;
}

export interface NotificationListDto {
  totalCount: number;
  unreadCount: number;
  items: NotificationDto[];
}

export interface NotificationTemplateDto {
  id: string;
  code?: string | null;
  titleEn?: string | null;
  titleAr?: string | null;
  bodyEn?: string | null;
  bodyAr?: string | null;
  externalChannels?: string | null;
  severity?: string | null;
  isActive: boolean;
}

export interface OfficerDto {
  userId: string;
  name?: string | null;
  userName?: string | null;
  role?: string | null;
  activeCases: number;
}

export interface OperationalUpdateInput {
  textEn: string;
  textAr?: string | null;
  visibility: CaseVisibility;
}

export interface OperationsDashboardDto {
  newSosRequests: number;
  activeCases: number;
  criticalCases: number;
  pendingAssignment: number;
  awaitingInsuranceResponse: number;
  awaitingGop: number;
  activeEvacuations: number;
  slaBreaches: number;
  openEscalations: number;
  resolvedCases: number;
  averageAcknowledgementSeconds?: number | null;
  averageFirstContactSeconds?: number | null;
  byCountry: KeyValueDto[];
  byInsurer: KeyValueDto[];
  byCategory: KeyValueDto[];
  byPriority: KeyValueDto[];
  byStatus: KeyValueDto[];
  trend: TrendPointDto[];
  mapCases: CaseSummaryDto[];
  generatedAt: string;
}

export interface OptionalReasonInput {
  reason?: string | null;
}

export interface OrganizationDto {
  id: string;
  code?: string | null;
  nameEn?: string | null;
  nameAr?: string | null;
  type: OrganizationType;
  countryCode?: string | null;
  city?: string | null;
  phone?: string | null;
  email?: string | null;
  isFictional: boolean;
  isActive: boolean;
  jurisdiction: string[];
  memberCount: number;
}

export const OrganizationTypeValues = ['OperationsCenter', 'InsuranceCompany', 'AssistanceProvider', 'Embassy', 'EvacuationProvider', 'Hospital', 'Regulator', 'GovernmentAuthority', 'PlatformAdministration'] as const;
export type OrganizationType = (typeof OrganizationTypeValues)[number];

export interface OutboxMessageDto {
  id: string;
  eventType?: string | null;
  occurredAt: string;
  processedAt?: string | null;
  nextAttemptAt: string;
  attempts: number;
  lastError?: string | null;
  deadLettered: boolean;
  caseId?: string | null;
}

export const ParticipantKindValues = ['Citizen', 'Operations', 'Partner', 'Embassy', 'System'] as const;
export type ParticipantKind = (typeof ParticipantKindValues)[number];

export interface PermissionMatrixDto {
  allPermissions: string[];
  roles: RolePermissionsDto[];
}

export interface PlatformSettingsDto {
  slaAccelerationFactor: number;
  insurerAllocationStrategy: InsurerAllocationStrategy;
  defaultInsurerCode?: string | null;
  coverageReturnGraceHours: number;
  coverageAutoActivation: boolean;
  crashConfirmationSeconds: number;
  crashAutoCreateOnTimeout: boolean;
  attachmentMaxSizeMb: number;
  retentionClosedCaseLocationDays: number;
  retentionCaseYears: number;
  exceptionalFundingModel?: string | null;
  reportingCurrency?: string | null;
}

export interface PolicyDto {
  id: string;
  code?: string | null;
  nameEn?: string | null;
  nameAr?: string | null;
  descriptionEn?: string | null;
  descriptionAr?: string | null;
  status: InsurancePolicyStatus;
  overallLimit: number;
  currency?: string | null;
  maxTripDays: number;
  terminationRule: CoverageTerminationRule;
  returnGraceHours: number;
  minimumAgeYears: number;
  isDemonstration: boolean;
  benefits: BenefitDto[];
  exclusions: ExclusionDto[];
}

export interface ProviderBehaviorDto {
  provider?: string | null;
  code?: string | null;
  behavior: SimulatedBehavior;
  delaySeconds: number;
  autoRespond?: string | null;
}

export interface ReasonInput {
  reason: string;
}

export interface RecordClearanceInput {
  decision: FitToFlyDecision;
  clinicianName: string;
  clinicianLicense?: string | null;
  clinicianOrganization?: string | null;
  assessedAt?: string | null;
  conditions?: string | null;
  notes?: string | null;
  documentAttachmentId?: string | null;
}

export interface ReferInput {
  insuranceCompanyId?: string | null;
  note?: string | null;
}

export interface RegisterDeviceInput {
  deviceId: string;
  platform: DevicePlatform;
  pushToken?: string | null;
  appVersion?: string | null;
}

export interface RegisterTravelInput {
  destinationCountryCode: string;
  destinationCity?: string | null;
  departureDate: string;
  plannedReturnDate?: string | null;
  notes?: string | null;
}

export interface RequestDocumentsInput {
  documents: string;
  fromCitizen: boolean;
}

export interface RequestEvacuationInput {
  reason: string;
  plannedMode: TransportMode;
  medicalEscortRequired: boolean;
  departureLocation?: string | null;
  destination?: string | null;
}

export interface RequestGopInput {
  hospitalId?: string | null;
  requestedAmount?: number | null;
  currency: string;
  coveredServices?: string | null;
}

export interface RequestInformationInput {
  information: string;
}

export interface ResolveInput {
  summary: string;
}

export interface RolePermissionsDto {
  role?: string | null;
  permissions: string[];
  userCount: number;
}

export interface SegmentProgressInput {
  status: EvacuationSegmentStatus;
}

export interface SelectHospitalInput {
  hospitalId: string;
  notes?: string | null;
  sendAdmissionRequest: boolean;
}

export interface SendMessageInput {
  conversationType: ConversationType;
  body?: string | null;
  attachmentId?: string | null;
  clientMessageId?: string | null;
}

export interface SimulateBorderEventInput {
  citizenId: string;
  direction: string;
  countryCode: string;
  occurredAt?: string | null;
  portOfEntry?: string | null;
  travelReference?: string | null;
  reuseEventId?: string | null;
  deliveryCount: number;
}

export interface SimulateCrashInput {
  citizenId: string;
  latitude?: number | null;
  longitude?: number | null;
  countryCode?: string | null;
}

export const SimulatedBehaviorValues = ['Success', 'Reject', 'Delay', 'TemporaryFailure', 'PermanentFailure', 'Manual'] as const;
export type SimulatedBehavior = (typeof SimulatedBehaviorValues)[number];

export interface SimulateEvacuationUpdateInput {
  caseId: string;
  milestone: EvacuationMilestone;
  note?: string | null;
}

export interface SimulateHospitalResponseInput {
  caseId: string;
  action: string;
  reason?: string | null;
}

export interface SimulateInsurerResponseInput {
  caseId: string;
  action: string;
  reason?: string | null;
  amount?: number | null;
  currency?: string | null;
}

export interface SimulatorCitizenDto {
  id: string;
  fullNameEn?: string | null;
  fullNameAr?: string | null;
  nationalIdMasked?: string | null;
  userName?: string | null;
  coverageStatus?: string | null;
  currentCountry?: string | null;
  activeCases: number;
}

export interface SimulatorStatusDto {
  demoMode: boolean;
  mockServicesReachable: boolean;
  mockServicesError?: string | null;
  slaAccelerationFactor: number;
  pendingOutbox: number;
  deadLetteredOutbox: number;
  pendingDeliveries: number;
  behaviors: ProviderBehaviorDto[];
}

export const SlaActionValues = ['RequestPersistence', 'CriticalAcknowledgement', 'Acknowledgement', 'InitialCitizenContact', 'InsuranceReferral', 'InsuranceAcknowledgement', 'CriticalCaseUpdate', 'RegularCaseUpdate', 'EvacuationUpdate'] as const;
export type SlaAction = (typeof SlaActionValues)[number];

export interface SlaComplianceDto {
  policyCode?: string | null;
  nameEn?: string | null;
  nameAr?: string | null;
  targetSeconds: number;
  met: number;
  breached: number;
  open: number;
  compliancePercent: number;
  averageElapsedSeconds?: number | null;
}

export interface SlaInstanceDto {
  id: string;
  policyCode?: string | null;
  policyNameEn?: string | null;
  policyNameAr?: string | null;
  action?: string | null;
  iteration: number;
  startedAt: string;
  warningAt: string;
  dueAt: string;
  status?: string | null;
  metAt?: string | null;
  breachedAt?: string | null;
  elapsedSeconds?: number | null;
  accelerationFactor: number;
}

export interface SlaPolicyDto {
  id: string;
  code?: string | null;
  nameEn?: string | null;
  nameAr?: string | null;
  action: SlaAction;
  appliesToPriority: CasePriority;
  excludesPriority: CasePriority;
  targetSeconds: number;
  warningPercent: number;
  isRecurring: boolean;
  notifySupervisor: boolean;
  notifyInsurer: boolean;
  isActive: boolean;
}

export interface SosResultDto {
  caseId: string;
  referenceNumber?: string | null;
  wasDuplicateSubmission: boolean;
  persistedAt: string;
  status: EmergencyCaseStatus;
  localEmergencyNumber?: string | null;
  guidanceEn?: string | null;
  guidanceAr?: string | null;
}

export interface StateTransitionDto {
  id: string;
  machine: CaseStateMachine;
  fromState?: string | null;
  toState?: string | null;
  reason?: string | null;
  actorName?: string | null;
  occurredAt: string;
  correlationId?: string | null;
}

export interface TimelineEventDto {
  id: string;
  eventType?: string | null;
  visibility: CaseVisibility;
  titleEn?: string | null;
  titleAr?: string | null;
  descriptionEn?: string | null;
  descriptionAr?: string | null;
  occurredAt: string;
  actorName?: string | null;
}

export const TransportModeValues = ['CommercialFlight', 'CommercialFlightWithEscort', 'AirAmbulance', 'GroundAmbulance', 'Other'] as const;
export type TransportMode = (typeof TransportModeValues)[number];

export interface TransportProviderDto {
  id: string;
  code?: string | null;
  nameEn?: string | null;
  nameAr?: string | null;
  type: TransportProviderType;
  countriesServed?: string | null;
  phone?: string | null;
  isActive: boolean;
  isFictional: boolean;
}

export const TransportProviderTypeValues = ['AirAmbulance', 'GroundAmbulance', 'MedicalEscort', 'MultiModal'] as const;
export type TransportProviderType = (typeof TransportProviderTypeValues)[number];

export interface TravelRecordDto {
  id: string;
  destinationCountryCode?: string | null;
  destinationNameEn?: string | null;
  destinationNameAr?: string | null;
  destinationCity?: string | null;
  departedAt: string;
  returnedAt?: string | null;
  plannedReturnDate?: string | null;
  status: TravelRecordStatus;
  source: TravelRecordSource;
  travelReference?: string | null;
}

export const TravelRecordSourceValues = ['BorderEvent', 'SelfRegistered'] as const;
export type TravelRecordSource = (typeof TravelRecordSourceValues)[number];

export const TravelRecordStatusValues = ['Abroad', 'Returned'] as const;
export type TravelRecordStatus = (typeof TravelRecordStatusValues)[number];

export const TreatmentStatusValues = ['Pending', 'HospitalIdentified', 'Accepted', 'Admitted', 'UnderTreatment', 'Discharged'] as const;
export type TreatmentStatus = (typeof TreatmentStatusValues)[number];

export interface TreatmentStatusInput {
  status: TreatmentStatus;
  note?: string | null;
}

export interface TrendPointDto {
  date: string;
  newCases: number;
  resolved: number;
  slaBreaches: number;
}

export interface UpdateCaseDetailsInput {
  category: EmergencyCategory;
  description?: string | null;
  city?: string | null;
  locationText?: string | null;
  alternativePhone?: string | null;
  reportedHospitalName?: string | null;
  patientPassportNumber?: string | null;
  externalInsurerReference?: string | null;
  externalAssistanceReference?: string | null;
  concurrencyStamp?: string | null;
}

export interface UpdateInsuranceCompanyInput {
  isActive: boolean;
  poolShare: number;
  operationsPhone?: string | null;
  operationsEmail?: string | null;
}

export interface UpdateLocationInput {
  latitude?: number | null;
  longitude?: number | null;
  accuracyMeters?: number | null;
  text?: string | null;
  city?: string | null;
}

export interface UpdateNotificationTemplateInput {
  titleEn: string;
  titleAr: string;
  bodyEn: string;
  bodyAr: string;
  externalChannels?: string | null;
  isActive: boolean;
}

export interface UpdatePlatformSettingsInput {
  slaAccelerationFactor: number;
  insurerAllocationStrategy: InsurerAllocationStrategy;
  defaultInsurerCode?: string | null;
  coverageReturnGraceHours: number;
  coverageAutoActivation: boolean;
  crashConfirmationSeconds: number;
  crashAutoCreateOnTimeout: boolean;
  attachmentMaxSizeMb: number;
  retentionClosedCaseLocationDays: number;
  retentionCaseYears: number;
  exceptionalFundingModel?: string | null;
  reportingCurrency?: string | null;
}

export interface UpdatePolicyInput {
  nameEn: string;
  nameAr: string;
  descriptionEn?: string | null;
  descriptionAr?: string | null;
  status: InsurancePolicyStatus;
  overallLimit: number;
  currency: string;
  maxTripDays: number;
  terminationRule: CoverageTerminationRule;
  returnGraceHours: number;
  minimumAgeYears: number;
}

export interface UpdateProfileInput {
  phoneNumber?: string | null;
  email?: string | null;
  preferredLanguage?: string | null;
  bloodType?: string | null;
  medicalNotes?: string | null;
}

export interface UpdateSlaPolicyInput {
  targetSeconds: number;
  warningPercent: number;
  isRecurring: boolean;
  notifyInsurer: boolean;
  isActive: boolean;
}

export interface UpdateUserInput {
  name: string;
  email: string;
  phoneNumber?: string | null;
  isActive: boolean;
  roles: string[];
  organizationId?: string | null;
}

export interface UserDto {
  id: string;
  userName?: string | null;
  name?: string | null;
  email?: string | null;
  phoneNumber?: string | null;
  isActive: boolean;
  roles: string[];
  organizationId?: string | null;
  organizationName?: string | null;
  isLockedOut: boolean;
}

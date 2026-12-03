import { Injectable, inject } from '@angular/core';
import { Observable, firstValueFrom, map, of, switchMap, tap } from 'rxjs';
import { CasesApi, EmbassyApi, ExceptionalApi, OperationsApi } from '../../core/api/cases.api';
import { DocumentsApi, ReferenceApi } from '../../core/api/common.api';
import {
  AttachmentCategoryValues,
  CasePriorityValues,
  CaseDetailDto,
  EmergencyCategoryValues,
  FitToFlyDecision,
  GopDto,
  HospitalDto,
  TransportModeValues,
  TreatmentStatusValues,
  UpdateCaseDetailsInput,
  RequestGopInput
} from '../../core/api/models';
import { EvacuationApi, PartnerApi } from '../../core/api/partner.api';
import { I18nService } from '../../core/i18n/i18n.service';
import { ToastService } from '../../core/ui/toast.service';
import { DialogService } from '../../shared/dialog/dialog.service';
import { FormFieldDef, FormOption } from '../../shared/dialog/form-dialog.component';
import { CaseContext } from './case-context.service';

export const CONTACT_CHANNELS = ['Phone', 'WhatsApp', 'Sms', 'Email', 'InApp', 'InPerson'] as const;
export const ASSISTANCE_TYPES = [
  'HospitalVisit',
  'FamilyLiaison',
  'TravelDocuments',
  'Translation',
  'LegalAssistance',
  'RepatriationCoordination',
  'FinancialAssistance',
  'Other'
] as const;
export const PENDING_GOP = ['Requested', 'UnderReview', 'Approved'];

/** Opens the dialog for an allowed action, calls the API and refreshes the case. */
@Injectable()
export class CaseActionRunner {
  private readonly ctx = inject(CaseContext);
  private readonly dialogs = inject(DialogService);
  private readonly i18n = inject(I18nService);
  private readonly toasts = inject(ToastService);
  private readonly cases = inject(CasesApi);
  private readonly ops = inject(OperationsApi);
  private readonly partner = inject(PartnerApi);
  private readonly evac = inject(EvacuationApi);
  private readonly ref = inject(ReferenceApi);
  private readonly docs = inject(DocumentsApi);
  private readonly exceptional = inject(ExceptionalApi);
  private readonly embassy = inject(EmbassyApi);

  private t(key: string, params?: Record<string, unknown>): string {
    return this.i18n.t(key, params);
  }

  private enumOptions(enumName: string, values: readonly string[]): FormOption[] {
    return values.map((v) => ({ value: v, label: this.i18n.enumLabel(enumName, v) }));
  }

  private done(messageKey = 'actions.done'): void {
    this.toasts.success(this.t(messageKey));
  }

  /** Runs a dialog-backed action. Returns true when something changed. */
  async run(key: string): Promise<boolean> {
    const c = this.ctx.detail();
    if (!c) return false;
    const id = c.id;
    const reasonField = (label = this.t('fields.reason'), required = true): FormFieldDef => ({
      key: 'reason',
      label,
      type: 'textarea',
      required,
      minLength: required ? 3 : undefined,
      maxLength: 1000
    });
    const applyDetail = (o: Observable<CaseDetailDto>) => o.pipe(tap((d) => this.ctx.apply(d)));
    const thenReload = <T>(o: Observable<T>) => o.pipe(switchMap((r) => this.reload$().pipe(map(() => r))));

    switch (key) {
      case 'acknowledge': {
        const d = await firstValueFrom(this.ops.acknowledge(id));
        this.ctx.apply(d);
        this.done('actions.acknowledged');
        return true;
      }
      case 'verifyCoverage': {
        const d = await firstValueFrom(this.ops.verifyCoverage(id));
        this.ctx.apply(d);
        this.done('actions.coverageVerified');
        return true;
      }
      case 'notifyEmbassy': {
        const ok = await this.dialogs.confirm({ title: this.t('actions.notifyEmbassy'), message: this.t('actions.notifyEmbassyConfirm'), icon: 'building' });
        if (!ok) return false;
        this.ctx.apply(await firstValueFrom(this.ops.notifyEmbassy(id)));
        this.done();
        return true;
      }
      case 'assign':
        return this.form({
          title: this.t('actions.assign'),
          description: c.assignedOfficerName ? this.t('actions.currentlyAssigned', { name: c.assignedOfficerName }) : undefined,
          icon: 'user',
          testId: 'assign-dialog',
          fields: [
            {
              key: 'officerUserId',
              label: this.t('fields.officer'),
              type: 'select',
              required: true,
              optionsLoader: () =>
                this.cases.officers().pipe(
                  map((list) =>
                    list.map((o) => ({
                      value: o.userId,
                      label: `${o.name ?? o.userName}`,
                      hint: `${this.i18n.enumLabel('Role', o.role)} · ${this.t('fields.activeCasesN', { n: o.activeCases })}`
                    }))
                  )
                )
            },
            { key: 'reason', label: this.t('fields.reasonOptional'), type: 'textarea', maxLength: 500 }
          ],
          submit: (v) => applyDetail(this.ops.assign(id, { officerUserId: v['officerUserId'], reason: v['reason'] })),
          successMessage: this.t('actions.assigned')
        });
      case 'changePriority':
        return this.form({
          title: this.t('actions.changePriority'),
          icon: 'flag',
          fields: [
            { key: 'priority', label: this.t('fields.priority'), type: 'select', required: true, value: c.priority, options: this.enumOptions('CasePriority', CasePriorityValues) },
            reasonField()
          ],
          submit: (v) => applyDetail(this.ops.changePriority(id, { priority: v['priority'], reason: v['reason'] }))
        });
      case 'escalate':
        return this.form({
          title: this.t('actions.escalate'),
          icon: 'alert',
          tone: 'danger',
          fields: [reasonField()],
          submit: (v) => thenReload(this.ops.escalate(id, { reason: v['reason'] })),
          successMessage: this.t('actions.escalated')
        });
      case 'update':
        return this.form({
          title: this.t('actions.update'),
          icon: 'edit',
          wide: true,
          fields: [
            { key: 'category', label: this.t('fields.category'), type: 'select', required: true, value: c.category, options: this.enumOptions('EmergencyCategory', EmergencyCategoryValues) },
            { key: 'city', label: this.t('fields.city'), type: 'text', value: c.city ?? '', maxLength: 128 },
            { key: 'description', label: this.t('fields.description'), type: 'textarea', value: c.description ?? '', maxLength: 4000 },
            { key: 'locationText', label: this.t('fields.locationText'), type: 'text', value: c.locationText ?? '', maxLength: 512 },
            { key: 'alternativePhone', label: this.t('fields.alternativePhone'), type: 'text', value: c.alternativePhone ?? '', dir: 'ltr' },
            { key: 'reportedHospitalName', label: this.t('fields.reportedHospital'), type: 'text', value: c.reportedHospitalName ?? '' },
            { key: 'patientPassportNumber', label: this.t('fields.passport'), type: 'text', value: c.patientPassportNumber ?? '', dir: 'ltr' },
            { key: 'externalInsurerReference', label: this.t('fields.externalInsurerRef'), type: 'text', value: c.externalInsurerReference ?? '', dir: 'ltr' },
            { key: 'externalAssistanceReference', label: this.t('fields.externalAssistanceRef'), type: 'text', value: c.externalAssistanceReference ?? '', dir: 'ltr' }
          ],
          submit: (v) => applyDetail(this.ops.updateDetails(id, { ...v, category: v['category'], concurrencyStamp: c.concurrencyStamp } as UpdateCaseDetailsInput))
        });
      case 'updateLocation':
        return this.form({
          title: this.t('actions.updateLocation'),
          icon: 'mapPin',
          fields: [
            { key: 'latitude', label: this.t('fields.latitude'), type: 'number', value: c.latitude ?? '', min: -90, max: 90, step: 0.000001, dir: 'ltr' },
            { key: 'longitude', label: this.t('fields.longitude'), type: 'number', value: c.longitude ?? '', min: -180, max: 180, step: 0.000001, dir: 'ltr' },
            { key: 'accuracyMeters', label: this.t('fields.accuracy'), type: 'number', value: c.locationAccuracyMeters ?? '', min: 0 },
            { key: 'city', label: this.t('fields.city'), type: 'text', value: c.city ?? '' },
            { key: 'text', label: this.t('fields.locationText'), type: 'textarea', value: c.locationText ?? '', full: true }
          ],
          submit: (v) => applyDetail(this.ops.updateLocation(id, v as never))
        });
      case 'contactCitizen':
        return this.form({
          title: this.t('actions.contactCitizen'),
          icon: 'phone',
          fields: [
            { key: 'channel', label: this.t('fields.channel'), type: 'select', required: true, value: 'Phone', options: this.enumOptions('ContactChannel', CONTACT_CHANNELS) },
            { key: 'summary', label: this.t('fields.summary'), type: 'textarea', required: true, minLength: 3, maxLength: 2000 },
            { key: 'shareWithCitizen', label: this.t('fields.shareWithCitizen'), type: 'checkbox', value: false }
          ],
          submit: (v) => applyDetail(this.ops.recordCitizenContact(id, v as never))
        });
      case 'requestDocuments':
        return this.form({
          title: this.t('actions.requestDocuments'),
          icon: 'file',
          fields: [
            { key: 'documents', label: this.t('fields.documentsRequested'), type: 'textarea', required: true, minLength: 3, placeholder: this.t('fields.documentsPlaceholder') },
            { key: 'fromCitizen', label: this.t('fields.fromCitizen'), type: 'checkbox', value: true }
          ],
          submit: (v) => applyDetail(this.ops.requestDocuments(id, v as never))
        });
      case 'addNote':
        return this.form({
          title: this.t('actions.addNote'),
          icon: 'note',
          fields: [
            { key: 'text', label: this.t('fields.note'), type: 'textarea', required: true, maxLength: 4000, rows: 4 },
            {
              key: 'visibility',
              label: this.t('fields.visibility'),
              type: 'select',
              required: true,
              value: 'Internal',
              options: this.enumOptions('CaseVisibility', ['Internal', 'Partner', 'Citizen'])
            }
          ],
          submit: (v) => thenReload(this.ops.addNote(id, { text: v['text'], visibility: v['visibility'] }))
        });
      case 'setCoverageDecision':
        return this.form({
          title: this.t('actions.setCoverageDecision'),
          icon: 'scale',
          fields: [
            {
              key: 'decision',
              label: this.t('fields.decision'),
              type: 'select',
              required: true,
              options: this.enumOptions('CoverageVerificationStatus', ['Eligible', 'Ineligible', 'UnderReview', 'ExceptionalApproval'])
            },
            reasonField()
          ],
          submit: (v) => applyDetail(this.ops.setCoverageDecision(id, { decision: v['decision'], reason: v['reason'] }))
        });
      case 'refer':
        return this.form({
          title: this.t('actions.refer'),
          icon: 'arrowRight',
          notice: this.t('actions.referNotice'),
          fields: [
            {
              key: 'insuranceCompanyId',
              label: this.t('fields.insurer'),
              type: 'select',
              emptyOption: this.t('fields.automaticAllocation'),
              optionsLoader: () => this.ref.insurers().pipe(map((l) => l.filter((i) => i.isActive).map((i) => ({ value: i.id, label: this.i18n.bi(i, 'name') }))))
            },
            { key: 'note', label: this.t('fields.noteOptional'), type: 'textarea', maxLength: 1000 }
          ],
          submit: (v) => applyDetail(this.ops.referToInsurer(id, { insuranceCompanyId: v['insuranceCompanyId'] || null, note: v['note'] })),
          successMessage: this.t('actions.referred')
        });
      case 'identifyPatient':
        return this.form({
          title: this.t('actions.identifyPatient'),
          icon: 'idCard',
          fields: [
            {
              key: 'nationalId',
              label: this.t('fields.nationalId'),
              type: 'text',
              required: true,
              pattern: '^[0-9]{10}$',
              patternMessage: this.t('validation.nationalId'),
              dir: 'ltr',
              maxLength: 10
            }
          ],
          submit: (v) => applyDetail(this.ops.identifyPatient(id, { nationalId: v['nationalId'] }))
        });
      case 'publishUpdate':
        return this.form({
          title: this.t('actions.publishUpdate'),
          icon: 'message',
          fields: [
            { key: 'textEn', label: this.t('fields.textEn'), type: 'textarea', required: true, dir: 'ltr', maxLength: 2000 },
            { key: 'textAr', label: this.t('fields.textAr'), type: 'textarea', dir: 'rtl', maxLength: 2000 },
            {
              key: 'visibility',
              label: this.t('fields.visibility'),
              type: 'select',
              required: true,
              value: 'Citizen',
              options: this.enumOptions('CaseVisibility', ['Citizen', 'Partner', 'Internal'])
            }
          ],
          submit: (v) => applyDetail(this.ops.publishUpdate(id, v as never)),
          successMessage: this.t('actions.updatePublished')
        });
      case 'resolve':
        return this.form({
          title: this.t('actions.resolve'),
          icon: 'checkDouble',
          fields: [{ key: 'summary', label: this.t('fields.resolutionSummary'), type: 'textarea', required: true, minLength: 3, maxLength: 4000 }],
          submit: (v) => applyDetail(this.ops.resolve(id, { summary: v['summary'] }))
        });
      case 'close':
        return this.form({
          title: this.t('actions.close'),
          icon: 'lock',
          fields: [reasonField(this.t('fields.reasonOptional'), false)],
          submit: (v) => applyDetail(this.ops.close(id, { reason: v['reason'] }))
        });
      case 'reopen':
        return this.form({
          title: this.t('actions.reopen'),
          icon: 'refresh',
          fields: [reasonField()],
          submit: (v) => applyDetail(this.ops.reopen(id, { reason: v['reason'] }))
        });
      case 'cancel':
        return this.form({
          title: this.t('actions.cancel'),
          description: this.t('actions.cancelWarning'),
          icon: 'x',
          tone: 'danger',
          submitLabel: this.t('actions.cancelConfirm'),
          fields: [reasonField()],
          submit: (v) => applyDetail(this.ops.cancel(id, { reason: v['reason'] }))
        });
      case 'requestExceptional':
        return this.form({
          title: this.t('actions.requestExceptional'),
          icon: 'scale',
          wide: true,
          notice: this.t('exceptional.fundingNotice'),
          noticeTone: 'warning',
          fields: [
            { key: 'reason', label: this.t('fields.reason'), type: 'textarea', required: true, minLength: 3 },
            { key: 'justification', label: this.t('fields.justification'), type: 'textarea', required: true, minLength: 3 },
            { key: 'estimatedAmount', label: this.t('fields.estimatedAmount'), type: 'number', min: 0 },
            { key: 'currency', label: this.t('fields.currency'), type: 'text', value: await this.defaultCurrency(c), maxLength: 3, dir: 'ltr' },
            {
              key: 'supportingAttachmentIds',
              label: this.t('fields.supportingDocuments'),
              type: 'multiselect',
              optionsLoader: () =>
                this.docs.list(id).pipe(map((l) => l.map((a) => ({ value: a.id, label: `${a.fileName} (${this.i18n.enumLabel('AttachmentCategory', a.category)})` }))))
            }
          ],
          submit: (v) => thenReload(this.exceptional.submit(id, v as never)),
          successMessage: this.t('exceptional.submitted')
        });
      // ── Insurer / assistance ──
      case 'insurerAcknowledge':
        return this.form({
          title: this.t('actions.insurerAcknowledge'),
          icon: 'check',
          fields: [
            { key: 'externalReference', label: this.t('fields.externalReference'), type: 'text', dir: 'ltr', value: c.externalInsurerReference ?? '' },
            { key: 'note', label: this.t('fields.noteOptional'), type: 'textarea' }
          ],
          submit: (v) => applyDetail(this.partner.acknowledgeReferral(id, v as never))
        });
      case 'insurerAccept':
        return this.form({
          title: this.t('actions.insurerAccept'),
          icon: 'shieldCheck',
          fields: [
            { key: 'externalReference', label: this.t('fields.externalReference'), type: 'text', dir: 'ltr', value: c.externalInsurerReference ?? '' },
            { key: 'note', label: this.t('fields.noteOptional'), type: 'textarea' }
          ],
          submit: (v) => applyDetail(this.partner.acceptReferral(id, v as never))
        });
      case 'insurerReject':
        return this.form({
          title: this.t('actions.insurerReject'),
          icon: 'x',
          tone: 'danger',
          fields: [reasonField()],
          submit: (v) => applyDetail(this.partner.rejectReferral(id, { reason: v['reason'] }))
        });
      case 'requestInformation':
        return this.form({
          title: this.t('actions.requestInformation'),
          icon: 'info',
          fields: [{ key: 'information', label: this.t('fields.informationRequested'), type: 'textarea', required: true, minLength: 3 }],
          submit: (v) => applyDetail(this.partner.requestInformation(id, { information: v['information'] }))
        });
      case 'assignAssistance':
        return this.form({
          title: this.t('actions.assignAssistance'),
          icon: 'users',
          fields: [
            {
              key: 'assistanceOrganizationId',
              label: this.t('fields.assistanceProvider'),
              type: 'select',
              required: true,
              optionsLoader: () => this.ref.assistanceProviders().pipe(map((l) => l.map((o) => ({ value: o.id, label: this.i18n.bi(o, 'name') }))))
            },
            { key: 'externalReference', label: this.t('fields.externalReference'), type: 'text', dir: 'ltr' }
          ],
          submit: (v) => applyDetail(this.partner.assignAssistanceProvider(id, v as never))
        });
      case 'updateExternalReference':
        return this.form({
          title: this.t('actions.updateExternalReference'),
          icon: 'link',
          fields: [
            { key: 'externalReference', label: this.t('fields.externalReference'), type: 'text', required: true, dir: 'ltr', value: c.externalInsurerReference ?? '' },
            { key: 'note', label: this.t('fields.noteOptional'), type: 'textarea' }
          ],
          submit: (v) => applyDetail(this.partner.setExternalReference(id, v as never))
        });
      case 'selectHospital':
        return this.form({
          title: this.t('actions.selectHospital'),
          icon: 'hospital',
          wide: true,
          description: c.latitude != null ? this.t('hospital.nearbyHint') : this.t('hospital.countryHint'),
          fields: [
            { key: 'hospitalId', label: this.t('fields.hospital'), type: 'select', required: true, optionsLoader: () => this.hospitalOptions(c) },
            { key: 'notes', label: this.t('fields.noteOptional'), type: 'textarea' },
            { key: 'sendAdmissionRequest', label: this.t('fields.sendAdmissionRequest'), type: 'checkbox', value: true }
          ],
          submit: (v) => applyDetail(this.partner.selectHospital(id, v as never))
        });
      case 'recordHospitalResponse':
        return this.form({
          title: this.t('actions.recordHospitalResponse'),
          icon: 'hospital',
          fields: [
            {
              key: 'decision',
              label: this.t('fields.hospitalDecision'),
              type: 'select',
              required: true,
              value: 'accept',
              options: [
                { value: 'accept', label: this.t('hospital.accepted') },
                { value: 'decline', label: this.t('hospital.declined') }
              ]
            },
            { key: 'ward', label: this.t('fields.ward'), type: 'text', visibleWhen: (x) => x['decision'] === 'accept' },
            { key: 'attendingPhysician', label: this.t('fields.attendingPhysician'), type: 'text', visibleWhen: (x) => x['decision'] === 'accept' },
            { key: 'externalReference', label: this.t('fields.externalReference'), type: 'text', dir: 'ltr', visibleWhen: (x) => x['decision'] === 'accept' },
            { key: 'notes', label: this.t('fields.noteOptional'), type: 'textarea', visibleWhen: (x) => x['decision'] === 'accept' },
            { key: 'reason', label: this.t('fields.declineReason'), type: 'textarea', required: true, minLength: 3, visibleWhen: (x) => x['decision'] === 'decline' }
          ],
          submit: (v) =>
            v['decision'] === 'decline'
              ? applyDetail(this.partner.recordHospitalDecline(id, { reason: v['reason'] }))
              : applyDetail(
                  this.partner.recordHospitalAcceptance(id, {
                    ward: v['ward'],
                    attendingPhysician: v['attendingPhysician'],
                    externalReference: v['externalReference'],
                    notes: v['notes']
                  })
                )
        });
      case 'updateTreatment':
        return this.form({
          title: this.t('actions.updateTreatment'),
          icon: 'heart',
          fields: [
            { key: 'status', label: this.t('fields.treatmentStatus'), type: 'select', required: true, value: c.treatmentStatus, options: this.enumOptions('TreatmentStatus', TreatmentStatusValues) },
            { key: 'note', label: this.t('fields.noteOptional'), type: 'textarea' }
          ],
          submit: (v) => applyDetail(this.partner.updateTreatmentStatus(id, { status: v['status'], note: v['note'] }))
        });
      case 'requestGop':
        return this.form({
          title: this.t('actions.requestGop'),
          icon: 'receipt',
          fields: [
            {
              key: 'hospitalId',
              label: this.t('fields.hospital'),
              type: 'select',
              value: c.hospital?.id ?? '',
              emptyOption: this.t('fields.currentHospital'),
              optionsLoader: () => this.hospitalOptions(c)
            },
            { key: 'requestedAmount', label: this.t('fields.requestedAmount'), type: 'number', min: 0, required: true },
            { key: 'currency', label: this.t('fields.currency'), type: 'text', required: true, value: await this.defaultCurrency(c), maxLength: 3, dir: 'ltr', pattern: '^[A-Za-z]{3}$' },
            { key: 'coveredServices', label: this.t('fields.coveredServices'), type: 'textarea' }
          ],
          submit: (v) => thenReload(this.partner.requestGop(id, { ...v, hospitalId: v['hospitalId'] || null, currency: String(v['currency']).toUpperCase() } as RequestGopInput)),
          successMessage: this.t('gop.requested')
        });
      case 'issueGop': {
        const pending = (c.gops ?? []).filter((g) => PENDING_GOP.includes(g.status));
        const first: GopDto | undefined = pending[0];
        return this.form({
          title: this.t('actions.issueGop'),
          icon: 'receipt',
          notice: this.t('gop.issueNotice'),
          noticeTone: 'brand',
          fields: [
            { key: 'gopId', label: this.t('fields.gop'), type: 'select', required: true, value: first?.id ?? '', options: pending.map((g) => this.gopOption(g)) },
            { key: 'approvedAmount', label: this.t('fields.approvedAmount'), type: 'number', min: 0, value: first?.requestedAmount ?? '' },
            { key: 'currency', label: this.t('fields.currency'), type: 'text', value: first?.currency ?? '', maxLength: 3, dir: 'ltr' },
            { key: 'validityDays', label: this.t('fields.validityDays'), type: 'number', required: true, min: 1, max: 365, value: 30 },
            { key: 'coveredServices', label: this.t('fields.coveredServices'), type: 'textarea', value: first?.coveredServices ?? '' },
            { key: 'externalReference', label: this.t('fields.externalReference'), type: 'text', dir: 'ltr' }
          ],
          submit: (v) =>
            thenReload(
              this.partner.issueGop(v['gopId'], {
                approvedAmount: v['approvedAmount'],
                currency: v['currency'] ? String(v['currency']).toUpperCase() : null,
                validityDays: v['validityDays'],
                coveredServices: v['coveredServices'],
                externalReference: v['externalReference']
              })
            ),
          successMessage: this.t('gop.issued')
        });
      }
      case 'rejectGop': {
        const pending = (c.gops ?? []).filter((g) => PENDING_GOP.includes(g.status));
        return this.form({
          title: this.t('actions.rejectGop'),
          icon: 'x',
          tone: 'danger',
          fields: [
            { key: 'gopId', label: this.t('fields.gop'), type: 'select', required: true, value: pending[0]?.id ?? '', options: pending.map((g) => this.gopOption(g)) },
            reasonField()
          ],
          submit: (v) => thenReload(this.partner.rejectGop(v['gopId'], { reason: v['reason'] }))
        });
      }
      // ── Evacuation ──
      case 'requestEvacuation':
        return this.form({
          title: this.t('actions.requestEvacuation'),
          icon: 'plane',
          wide: true,
          fields: [
            { key: 'reason', label: this.t('fields.clinicalReason'), type: 'textarea', required: true, minLength: 3 },
            { key: 'plannedMode', label: this.t('fields.plannedMode'), type: 'select', required: true, value: 'AirAmbulance', options: this.enumOptions('TransportMode', TransportModeValues) },
            { key: 'departureLocation', label: this.t('fields.departureLocation'), type: 'text', value: [c.hospital?.nameEn ?? c.reportedHospitalName, c.city].filter(Boolean).join(', ') },
            { key: 'destination', label: this.t('fields.destination'), type: 'text', value: 'Riyadh, Saudi Arabia' },
            { key: 'medicalEscortRequired', label: this.t('fields.medicalEscortRequired'), type: 'checkbox', value: true }
          ],
          submit: (v) => thenReload(this.evac.request(id, v as never)),
          successMessage: this.t('evacuation.requested')
        });
      case 'recordClearance':
        return this.form(this.clearanceForm(id));
      case 'financialApproval':
        return this.form({
          title: this.t('actions.financialApproval'),
          icon: 'currency',
          fields: [
            {
              key: 'status',
              label: this.t('fields.decision'),
              type: 'select',
              required: true,
              value: 'Approved',
              options: this.enumOptions('FinancialApprovalStatus', ['Approved', 'Rejected'])
            },
            { key: 'reference', label: this.t('fields.financialReference'), type: 'text', dir: 'ltr' },
            { key: 'note', label: this.t('fields.noteOptional'), type: 'textarea' }
          ],
          submit: (v) => thenReload(this.evac.recordFinancialApproval(id, v as never))
        });
      // ── Embassy ──
      case 'recordAssistance':
        return this.form({
          title: this.t('actions.recordAssistance'),
          icon: 'hand',
          fields: [
            { key: 'assistanceType', label: this.t('fields.assistanceType'), type: 'select', required: true, options: this.enumOptions('AssistanceType', ASSISTANCE_TYPES) },
            { key: 'performedAt', label: this.t('fields.performedAt'), type: 'datetime' },
            { key: 'details', label: this.t('fields.details'), type: 'textarea', required: true, minLength: 3 },
            { key: 'shareWithCitizen', label: this.t('fields.shareWithCitizen'), type: 'checkbox', value: false }
          ],
          submit: (v) => thenReload(this.embassy.recordAssistance(id, v as never)),
          successMessage: this.t('embassy.assistanceRecorded')
        });
      default:
        return false;
    }
  }

  /** Clearance form (medical.reviewer only) – the platform records the clinician's decision; it never decides. */
  clearanceForm(caseId: string) {
    return {
      title: this.t('actions.recordClearance'),
      icon: 'stethoscope',
      wide: true,
      notice: this.t('evacuation.clinicianNotice'),
      noticeTone: 'warning' as const,
      testId: 'clearance-dialog',
      fields: [
        {
          key: 'decision',
          label: this.t('fields.fitToFly'),
          type: 'select' as const,
          required: true,
          options: this.enumOptions('FitToFlyDecision', ['FitToFly', 'FitToFlyWithMedicalEscort', 'NotFitToFly'] satisfies FitToFlyDecision[])
        },
        { key: 'clinicianName', label: this.t('fields.clinicianName'), type: 'text' as const, required: true, maxLength: 256 },
        { key: 'clinicianLicense', label: this.t('fields.clinicianLicense'), type: 'text' as const, dir: 'ltr' as const },
        { key: 'clinicianOrganization', label: this.t('fields.clinicianOrganization'), type: 'text' as const },
        { key: 'assessedAt', label: this.t('fields.assessedAt'), type: 'datetime' as const },
        { key: 'conditions', label: this.t('fields.conditions'), type: 'textarea' as const },
        { key: 'notes', label: this.t('fields.notes'), type: 'textarea' as const }
      ],
      submit: (v: Record<string, any>) => this.evac.recordClearance(caseId, v as never).pipe(switchMap(() => this.reload$())),
      successMessage: this.t('evacuation.clearanceRecorded')
    };
  }

  private gopOption(g: GopDto): FormOption {
    return {
      value: g.id,
      label: `${g.reference ?? g.id.slice(0, 8)} · ${this.i18n.enumLabel('GopStatus', g.status)}`,
      hint: g.requestedAmount != null ? this.i18n.formatMoney(g.requestedAmount, g.currency) : undefined
    };
  }

  private hospitalOptions(c: CaseDetailDto): Observable<FormOption[]> {
    const toOptions = (list: HospitalDto[]) =>
      list.map((h) => ({
        value: h.id,
        label: `${this.i18n.bi(h, 'name')} · ${h.city ?? ''}${h.distanceKm != null ? ` · ${this.i18n.formatNumber(h.distanceKm, 1)} km` : ''}`,
        hint: [h.isPartner ? this.t('hospital.partner') : null, h.acceptsGop ? this.t('hospital.acceptsGop') : null].filter(Boolean).join(', ') || undefined
      }));
    if (c.latitude != null && c.longitude != null) {
      return this.ref.nearbyHospitals({ Latitude: c.latitude, Longitude: c.longitude, RadiusKm: 150, Max: 20 }).pipe(
        switchMap((near) => (near.length ? of(near) : this.ref.hospitals({ countryCode: c.countryCode ?? undefined }))),
        map(toOptions)
      );
    }
    return this.ref.hospitals({ countryCode: c.countryCode ?? undefined }).pipe(map(toOptions));
  }

  private async defaultCurrency(c: CaseDetailDto): Promise<string> {
    try {
      const countries = await firstValueFrom(this.ref.countries());
      return countries.find((x) => x.code === c.countryCode)?.defaultCurrency ?? 'SAR';
    } catch {
      return 'SAR';
    }
  }

  private reload$(): Observable<void> {
    return new Observable<void>((sub) => {
      void this.ctx.reload().then(() => {
        sub.next();
        sub.complete();
      });
    });
  }

  private async form(config: Parameters<DialogService['form']>[0]): Promise<boolean> {
    const result = await this.dialogs.form(config);
    if (result !== undefined && !config.successMessage) this.done();
    return result !== undefined;
  }

  /** GOP register helpers for insurers (not part of allowedActions but gated by the same permission). */
  async markGopUnderReview(gop: GopDto): Promise<void> {
    await firstValueFrom(this.partner.markGopUnderReview(gop.id));
    await this.ctx.reload();
    this.done();
  }

  async cancelGop(gop: GopDto): Promise<boolean> {
    return this.form({
      title: this.t('gop.cancel'),
      icon: 'x',
      tone: 'danger',
      fields: [{ key: 'reason', label: this.t('fields.reason'), type: 'textarea', required: true, minLength: 3 }],
      submit: (v) => this.partner.cancelGop(gop.id, { reason: v['reason'] }).pipe(switchMap(() => this.reload$()))
    });
  }

  /** Category options for uploads (embassy users never get medical categories). */
  uploadCategories(isEmbassy: boolean): FormOption[] {
    const values = AttachmentCategoryValues.filter((v) => v !== 'GuaranteeOfPayment' && v !== 'MedicalClearance');
    return this.enumOptions(
      'AttachmentCategory',
      isEmbassy ? values.filter((v) => v !== 'MedicalReport') : values
    );
  }
}

/**
 * Maps server `allowedActions` (UI hints – the backend re-validates) to action-bar buttons.
 * Pure module (unit tested): only actions present in `allowedActions` ever produce a button.
 */
export type ActionGroup = 'primary' | 'secondary' | 'danger' | 'tab';
export type ActionTone = 'primary' | 'default' | 'danger' | 'warning' | 'soft';

export interface ActionDef {
  key: string;
  /** i18n key */
  label: string;
  icon: string;
  group: ActionGroup;
  tone: ActionTone;
  /** Tab to open instead of a dialog (for in-tab features). */
  tab?: CaseTab;
}

export type CaseTab = 'overview' | 'timeline' | 'communication' | 'documents' | 'notes' | 'evacuation' | 'sla';

export const ACTION_DEFS: readonly ActionDef[] = [
  // Operations – primary workflow
  { key: 'acknowledge', label: 'actions.acknowledge', icon: 'check', group: 'primary', tone: 'primary' },
  { key: 'assign', label: 'actions.assign', icon: 'user', group: 'primary', tone: 'primary' },
  { key: 'insurerAcknowledge', label: 'actions.insurerAcknowledge', icon: 'check', group: 'primary', tone: 'primary' },
  { key: 'insurerAccept', label: 'actions.insurerAccept', icon: 'shieldCheck', group: 'primary', tone: 'primary' },
  { key: 'issueGop', label: 'actions.issueGop', icon: 'receipt', group: 'primary', tone: 'primary' },
  { key: 'recordClearance', label: 'actions.recordClearance', icon: 'stethoscope', group: 'primary', tone: 'primary' },
  { key: 'financialApproval', label: 'actions.financialApproval', icon: 'currency', group: 'primary', tone: 'primary' },
  { key: 'recordAssistance', label: 'actions.recordAssistance', icon: 'hand', group: 'primary', tone: 'primary' },
  { key: 'verifyCoverage', label: 'actions.verifyCoverage', icon: 'shieldCheck', group: 'primary', tone: 'soft' },
  { key: 'refer', label: 'actions.refer', icon: 'arrowRight', group: 'primary', tone: 'soft' },
  { key: 'resolve', label: 'actions.resolve', icon: 'checkDouble', group: 'primary', tone: 'soft' },
  { key: 'close', label: 'actions.close', icon: 'lock', group: 'primary', tone: 'soft' },
  { key: 'reopen', label: 'actions.reopen', icon: 'refresh', group: 'primary', tone: 'soft' },
  { key: 'manageEvacuation', label: 'actions.manageEvacuation', icon: 'plane', group: 'primary', tone: 'soft', tab: 'evacuation' },
  // Secondary
  { key: 'changePriority', label: 'actions.changePriority', icon: 'flag', group: 'secondary', tone: 'default' },
  { key: 'contactCitizen', label: 'actions.contactCitizen', icon: 'phone', group: 'secondary', tone: 'default' },
  { key: 'requestDocuments', label: 'actions.requestDocuments', icon: 'file', group: 'secondary', tone: 'default' },
  { key: 'setCoverageDecision', label: 'actions.setCoverageDecision', icon: 'scale', group: 'secondary', tone: 'default' },
  { key: 'notifyEmbassy', label: 'actions.notifyEmbassy', icon: 'building', group: 'secondary', tone: 'default' },
  { key: 'identifyPatient', label: 'actions.identifyPatient', icon: 'idCard', group: 'secondary', tone: 'default' },
  { key: 'update', label: 'actions.update', icon: 'edit', group: 'secondary', tone: 'default' },
  { key: 'updateLocation', label: 'actions.updateLocation', icon: 'mapPin', group: 'secondary', tone: 'default' },
  { key: 'selectHospital', label: 'actions.selectHospital', icon: 'hospital', group: 'secondary', tone: 'default' },
  { key: 'recordHospitalResponse', label: 'actions.recordHospitalResponse', icon: 'hospital', group: 'secondary', tone: 'default' },
  { key: 'updateTreatment', label: 'actions.updateTreatment', icon: 'heart', group: 'secondary', tone: 'default' },
  { key: 'requestGop', label: 'actions.requestGop', icon: 'receipt', group: 'secondary', tone: 'default' },
  { key: 'publishUpdate', label: 'actions.publishUpdate', icon: 'message', group: 'secondary', tone: 'default' },
  { key: 'requestInformation', label: 'actions.requestInformation', icon: 'info', group: 'secondary', tone: 'default' },
  { key: 'assignAssistance', label: 'actions.assignAssistance', icon: 'users', group: 'secondary', tone: 'default' },
  { key: 'updateExternalReference', label: 'actions.updateExternalReference', icon: 'link', group: 'secondary', tone: 'default' },
  { key: 'requestEvacuation', label: 'actions.requestEvacuation', icon: 'plane', group: 'secondary', tone: 'default' },
  { key: 'requestExceptional', label: 'actions.requestExceptional', icon: 'scale', group: 'secondary', tone: 'default' },
  { key: 'escalate', label: 'actions.escalate', icon: 'alert', group: 'secondary', tone: 'warning' },
  { key: 'addNote', label: 'actions.addNote', icon: 'note', group: 'secondary', tone: 'default' },
  // Destructive
  { key: 'insurerReject', label: 'actions.insurerReject', icon: 'x', group: 'danger', tone: 'danger' },
  { key: 'rejectGop', label: 'actions.rejectGop', icon: 'x', group: 'danger', tone: 'danger' },
  { key: 'cancel', label: 'actions.cancel', icon: 'x', group: 'danger', tone: 'danger' },
  // In-tab features (enable UI inside tabs; no bar button)
  { key: 'message', label: 'actions.message', icon: 'message', group: 'tab', tone: 'default', tab: 'communication' },
  { key: 'uploadDocument', label: 'actions.uploadDocument', icon: 'upload', group: 'tab', tone: 'default', tab: 'documents' }
];

const DEF_BY_KEY = new Map(ACTION_DEFS.map((d, i) => [d.key, { def: d, order: i }]));

export interface ActionBar {
  primary: ActionDef[];
  secondary: ActionDef[];
  danger: ActionDef[];
}

/** Builds the action bar for a case: only allowed actions, known keys, stable order, at most `maxPrimary` inline. */
export function buildActionBar(allowedActions: readonly string[] | null | undefined, maxPrimary = 4): ActionBar {
  const allowed = new Set(allowedActions ?? []);
  const defs = [...allowed]
    .map((k) => DEF_BY_KEY.get(k))
    .filter((x): x is { def: ActionDef; order: number } => !!x)
    .sort((a, b) => a.order - b.order)
    .map((x) => x.def)
    .filter((d) => d.group !== 'tab');
  const primary = defs.filter((d) => d.group === 'primary');
  const overflow = primary.slice(maxPrimary);
  return {
    primary: primary.slice(0, maxPrimary),
    secondary: [...overflow, ...defs.filter((d) => d.group === 'secondary')],
    danger: defs.filter((d) => d.group === 'danger')
  };
}

export function actionDef(key: string): ActionDef | undefined {
  return DEF_BY_KEY.get(key)?.def;
}

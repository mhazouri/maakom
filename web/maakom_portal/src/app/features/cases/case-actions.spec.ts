import { ACTION_DEFS, actionDef, buildActionBar } from './case-actions';

describe('buildActionBar', () => {
  it('only shows actions the server allowed (backend remains the authority)', () => {
    const bar = buildActionBar(['acknowledge', 'cancel']);
    expect(bar.primary.map((a) => a.key)).toEqual(['acknowledge']);
    expect(bar.secondary).toEqual([]);
    expect(bar.danger.map((a) => a.key)).toEqual(['cancel']);
  });

  it('ignores unknown keys and in-tab features', () => {
    const bar = buildActionBar(['message', 'uploadDocument', 'launchRockets']);
    expect([...bar.primary, ...bar.secondary, ...bar.danger]).toEqual([]);
  });

  it('keeps a stable order and moves primary overflow into the secondary menu', () => {
    const bar = buildActionBar(['close', 'resolve', 'refer', 'verifyCoverage', 'assign', 'acknowledge', 'escalate'], 4);
    expect(bar.primary.map((a) => a.key)).toEqual(['acknowledge', 'assign', 'verifyCoverage', 'refer']);
    expect(bar.secondary.map((a) => a.key)).toEqual(['resolve', 'close', 'escalate']);
  });

  it('handles null/empty input', () => {
    expect(buildActionBar(null)).toEqual({ primary: [], secondary: [], danger: [] });
    expect(buildActionBar([])).toEqual({ primary: [], secondary: [], danger: [] });
  });

  it('defines every action the backend can return exactly once', () => {
    const backend = ['acknowledge', 'assign', 'escalate', 'update', 'changePriority', 'contactCitizen', 'requestDocuments', 'updateLocation',
      'addNote', 'verifyCoverage', 'setCoverageDecision', 'refer', 'notifyEmbassy', 'identifyPatient', 'requestExceptional', 'resolve', 'close',
      'reopen', 'cancel', 'insurerAcknowledge', 'insurerAccept', 'insurerReject', 'requestInformation', 'assignAssistance', 'issueGop',
      'rejectGop', 'updateExternalReference', 'selectHospital', 'recordHospitalResponse', 'updateTreatment', 'publishUpdate', 'requestGop',
      'requestEvacuation', 'manageEvacuation', 'recordClearance', 'financialApproval', 'recordAssistance', 'message', 'uploadDocument'];
    for (const key of backend) expect(actionDef(key), key).toBeDefined();
    expect(new Set(ACTION_DEFS.map((d) => d.key)).size).toBe(ACTION_DEFS.length);
  });
});

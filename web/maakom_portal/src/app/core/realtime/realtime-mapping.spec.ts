import { mapRealtimeEvent } from './realtime.service';

describe('mapRealtimeEvent', () => {
  it('maps caseChanged and tolerates PascalCase payloads', () => {
    const e = mapRealtimeEvent('caseChanged', { CaseId: 'c1', ReferenceNumber: 'MAK-1', IsNew: true, Status: 'New', Priority: 'Critical' });
    expect(e).toEqual({
      type: 'caseChanged',
      payload: { caseId: 'c1', referenceNumber: 'MAK-1', changeType: '', isNew: true, status: 'New', priority: 'Critical', countryCode: '', occurredAt: '' }
    });
  });

  it('maps message status ids and notification defaults', () => {
    expect(mapRealtimeEvent('messageStatus', { caseId: 'c', conversationId: 'v', messageIds: ['a', 'b'], status: 'Read' })?.payload)
      .toEqual({ caseId: 'c', conversationId: 'v', messageIds: ['a', 'b'], status: 'Read' });
    const n = mapRealtimeEvent('notification', { id: 'n1', titleEn: 'T', caseId: '' });
    expect(n?.type).toBe('notification');
    expect((n?.payload as { severity: string; caseId: string | null }).severity).toBe('info');
    expect((n?.payload as { caseId: string | null }).caseId).toBeNull();
  });

  it('rejects unknown events and malformed payloads', () => {
    expect(mapRealtimeEvent('somethingElse', { a: 1 })).toBeNull();
    expect(mapRealtimeEvent('caseChanged', null)).toBeNull();
    expect(mapRealtimeEvent('caseChanged', 'text')).toBeNull();
  });
});

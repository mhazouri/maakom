import 'dart:typed_data';

import '../models/models.dart';
import 'api_client.dart';

/// Typed access to the citizen-facing endpoints (see docs/api/FRONTEND_CONTRACT.md §5).
class MaakomApi {
  MaakomApi(this.client);
  final ApiClient client;

  Json _m(dynamic v) => v is Map ? Map<String, dynamic>.from(v) : <String, dynamic>{};

  // ---- identity & profile
  Future<MeDto> me() async => MeDto.fromJson(_m(await client.get('/api/app/me')));
  Future<CitizenProfile> profile() async => CitizenProfile.fromJson(_m(await client.get('/api/app/citizen/profile')));
  Future<CitizenProfile> updateProfile({String? phoneNumber, String? email, String? preferredLanguage, String? bloodType, String? medicalNotes}) async =>
      CitizenProfile.fromJson(_m(await client.put('/api/app/citizen/profile', body: {
        'phoneNumber': phoneNumber,
        'email': (email ?? '').trim().isEmpty ? null : email!.trim(),
        'preferredLanguage': preferredLanguage,
        'bloodType': (bloodType ?? '').isEmpty ? null : bloodType,
        'medicalNotes': medicalNotes,
      })));

  Future<Dependent> createDependent(Json input) async => Dependent.fromJson(_m(await client.post('/api/app/citizen/dependent', body: input)));
  Future<Dependent> updateDependent(String id, Json input) async => Dependent.fromJson(_m(await client.put('/api/app/citizen/$id/dependent', body: input)));
  Future<void> deleteDependent(String id) => client.delete('/api/app/citizen/$id/dependent');

  Future<EmergencyContact> createContact(Json input) async =>
      EmergencyContact.fromJson(_m(await client.post('/api/app/citizen/emergency-contact', body: input)));
  Future<EmergencyContact> updateContact(String id, Json input) async =>
      EmergencyContact.fromJson(_m(await client.put('/api/app/citizen/$id/emergency-contact', body: input)));
  Future<void> deleteContact(String id) => client.delete('/api/app/citizen/$id/emergency-contact');

  Future<CitizenProfile> setLocationPreference(String preference) async =>
      CitizenProfile.fromJson(_m(await client.post('/api/app/citizen/set-location-preference', body: {'preference': preference})));
  Future<CitizenProfile> setCrashConsent(bool consent) async =>
      CitizenProfile.fromJson(_m(await client.post('/api/app/citizen/set-crash-detection-consent', body: {'consent': consent})));
  Future<DeviceCapability> registerDevice({required String deviceId, required String platform, String? appVersion}) async =>
      DeviceCapability.fromJson(_m(await client.post('/api/app/citizen/register-device', body: {'deviceId': deviceId, 'platform': platform, 'appVersion': appVersion})));

  // ---- insurance & travel
  Future<InsuranceCard> insuranceCard() async => InsuranceCard.fromJson(_m(await client.get('/api/app/citizen/insurance-card')));
  Future<Policy?> policy() async {
    final v = await client.get('/api/app/citizen/policy');
    return v == null ? null : Policy.fromJson(_m(v));
  }

  Future<List<TravelRecord>> trips() async => parseList(await client.get('/api/app/citizen/trips'), TravelRecord.fromJson);
  Future<TravelRecord> registerTrip({required String countryCode, String? city, required DateTime departure, DateTime? plannedReturn, String? notes}) async =>
      TravelRecord.fromJson(_m(await client.post('/api/app/citizen/register-trip', body: {
        'destinationCountryCode': countryCode,
        'destinationCity': (city ?? '').trim().isEmpty ? null : city!.trim(),
        'departureDate': departure.toUtc().toIso8601String(),
        'plannedReturnDate': plannedReturn?.toUtc().toIso8601String(),
        'notes': (notes ?? '').trim().isEmpty ? null : notes!.trim(),
      })));

  // ---- cases
  Future<List<CaseSummary>> myCases({int skip = 0, int max = 50}) async {
    final v = _m(await client.get('/api/app/citizen/my-cases', query: {'SkipCount': skip, 'MaxResultCount': max}));
    return parseList(v['items'], CaseSummary.fromJson);
  }

  Future<CaseSummary?> activeCase() async {
    final v = await client.get('/api/app/citizen/active-case');
    return v == null ? null : CaseSummary.fromJson(_m(v));
  }

  Future<Json> caseDetailRaw(String id) async => _m(await client.get('/api/app/case/$id'));
  Future<List<TimelineEvent>> timeline(String id) async => parseList(await client.get('/api/app/case/$id/timeline'), TimelineEvent.fromJson);
  Future<SosResult> sos(Json payload) async => SosResult.fromJson(_m(await client.post('/api/app/case/sos', body: payload)));
  Future<CaseDetail> cancelCase(String id, String reason) async =>
      CaseDetail.fromJson(_m(await client.post('/api/app/case-operations/$id/cancel', body: {'reason': reason})));

  // ---- messaging
  /// Unread operations messages for the citizen conversation of a case.
  Future<int> unreadMessages(String caseId) async {
    final v = await client.get('/api/app/messaging/$caseId/conversations');
    if (v is! List) return 0;
    for (final c in v.whereType<Map>()) {
      if (c['type'] == 'CitizenOperations') return parseInt(c['unreadCount']);
    }
    return 0;
  }

  Future<List<ChatMessage>> messages(String caseId, {String conversationType = 'CitizenOperations'}) async =>
      parseList(await client.get('/api/app/messaging/$caseId/messages', query: {'conversationType': conversationType}), ChatMessage.fromJson);
  Future<ChatMessage> sendText(String caseId, {required String body, required String clientMessageId}) async => ChatMessage.fromJson(_m(await client
      .post('/api/app/messaging/$caseId/send', body: {'conversationType': 'CitizenOperations', 'body': body, 'clientMessageId': clientMessageId})));
  Future<ChatMessage> sendMedia(String caseId,
          {required Uint8List bytes, required String fileName, required String contentType, required String type, String? body, required String clientMessageId}) async =>
      ChatMessage.fromJson(_m(await client.multipart('/api/app/messaging/$caseId/send-media', bytes: bytes, fileName: fileName, contentType: contentType, fields: {
        'ConversationType': 'CitizenOperations',
        'Type': type,
        if (body != null && body.trim().isNotEmpty) 'Body': body.trim(),
        'ClientMessageId': clientMessageId,
      })));
  Future<int> markMessages(String caseId, {String status = 'Read'}) async {
    final v = await client.post('/api/app/messaging/$caseId/mark', body: {'conversationType': 'CitizenOperations', 'status': status});
    return v is num ? v.toInt() : 0;
  }

  // ---- documents
  Future<List<Attachment>> documents(String caseId) async => parseList(await client.get('/api/app/document/$caseId'), Attachment.fromJson);
  Future<Attachment> uploadDocument(String caseId,
          {required Uint8List bytes, required String fileName, required String contentType, required String category, String? description}) async =>
      Attachment.fromJson(_m(await client.multipart('/api/app/document/$caseId/upload', bytes: bytes, fileName: fileName, contentType: contentType, fields: {
        'Category': category,
        'Visibility': 'Citizen',
        if (description != null && description.trim().isNotEmpty) 'Description': description.trim(),
      })));
  Future<Uint8List> download(String attachmentId) => client.getBytes('/api/app/document/$attachmentId/download');

  // ---- notifications
  Future<NotificationList> notifications({int skip = 0, int max = 50, bool unreadOnly = false}) async => NotificationList.fromJson(
      _m(await client.get('/api/app/notification', query: {'skipCount': skip, 'maxResultCount': max, if (unreadOnly) 'unreadOnly': true})));
  Future<void> markNotificationRead(String id) => client.post('/api/app/notification/$id/mark-read');
  Future<void> markAllNotificationsRead() => client.post('/api/app/notification/mark-all-read');

  // ---- reference data
  Future<List<Country>> countries() async => parseList(await client.get('/api/app/reference-data/countries'), Country.fromJson);
  Future<List<Embassy>> embassies({String? countryCode}) async =>
      parseList(await client.get('/api/app/reference-data/embassies', query: {'countryCode': countryCode}), Embassy.fromJson);
  Future<List<Hospital>> nearbyHospitals(double lat, double lng, {double radiusKm = 50, int max = 20}) async => parseList(
      await client.get('/api/app/reference-data/nearby-hospitals', query: {'Latitude': lat, 'Longitude': lng, 'RadiusKm': radiusKm, 'Max': max}),
      Hospital.fromJson);
  Future<List<Hospital>> hospitals({String? countryCode}) async =>
      parseList(await client.get('/api/app/reference-data/hospitals', query: {'countryCode': countryCode}), Hospital.fromJson);
  Future<List<ContentArticle>> content({String? type}) async =>
      parseList(await client.get('/api/app/reference-data/content', query: {'type': type}), ContentArticle.fromJson);

  // ---- crash detection (simulated)
  Future<List<CrashEvent>> pendingCrashEvents() async => parseList(await client.get('/api/app/crash-event/pending'), CrashEvent.fromJson);
  Future<CrashEvent> crashEvent(String id) async => CrashEvent.fromJson(_m(await client.get('/api/app/crash-event/$id')));
  Future<CrashEvent> confirmCrash(String id, {String? description, double? lat, double? lng}) async => CrashEvent.fromJson(
      _m(await client.post('/api/app/crash-event/$id/confirm', body: {'description': description, 'latitude': lat, 'longitude': lng})));
  Future<CrashEvent> cancelCrash(String id) async => CrashEvent.fromJson(_m(await client.post('/api/app/crash-event/$id/cancel')));
}

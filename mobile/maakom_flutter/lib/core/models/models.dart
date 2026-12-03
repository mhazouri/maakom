// DTOs of the MA'AKOM API used by the citizen app (see docs/api/openapi.json). Enums are transported as strings and
// kept as strings here; display labels live in l10n/strings.dart.

typedef Json = Map<String, dynamic>;

DateTime? parseDate(dynamic v) => v is String && v.isNotEmpty ? DateTime.tryParse(v) : null;
double? parseDouble(dynamic v) => v is num ? v.toDouble() : (v is String ? double.tryParse(v) : null);
int parseInt(dynamic v, [int fallback = 0]) => v is num ? v.toInt() : fallback;
String? str(dynamic v) => v is String ? v : v?.toString();
bool parseBool(dynamic v) => v == true;
List<T> parseList<T>(dynamic v, T Function(Json) f) => v is List ? v.whereType<Map>().map((e) => f(Map<String, dynamic>.from(e))).toList() : <T>[];
List<String> parseStrings(dynamic v) => v is List ? v.map((e) => e.toString()).toList() : const [];

/// Picks the Arabic or English variant, falling back to the other one.
String pick(bool arabic, String? ar, String? en) {
  final a = (ar ?? '').trim();
  final e = (en ?? '').trim();
  if (arabic) return a.isNotEmpty ? a : e;
  return e.isNotEmpty ? e : a;
}

class MeDto {
  MeDto({required this.userId, this.userName, this.name, this.citizenId, this.roles = const [], this.demoMode = true, this.demoBanner, this.primaryWorkspace});
  final String userId;
  final String? userName;
  final String? name;
  final String? citizenId;
  final List<String> roles;
  final bool demoMode;
  final String? demoBanner;
  final String? primaryWorkspace;

  factory MeDto.fromJson(Json j) => MeDto(
        userId: str(j['userId']) ?? '',
        userName: str(j['userName']),
        name: str(j['name']),
        citizenId: str(j['citizenId']),
        roles: parseStrings(j['roles']),
        demoMode: j['demoMode'] != false,
        demoBanner: str(j['demoBanner']),
        primaryWorkspace: str(j['primaryWorkspace']),
      );
}

class TravelRecord {
  TravelRecord({required this.id, this.countryCode, this.nameEn, this.nameAr, this.city, this.departedAt, this.returnedAt, this.plannedReturnDate, this.status, this.source, this.travelReference});
  final String id;
  final String? countryCode;
  final String? nameEn;
  final String? nameAr;
  final String? city;
  final DateTime? departedAt;
  final DateTime? returnedAt;
  final DateTime? plannedReturnDate;
  final String? status; // Abroad | Returned
  final String? source; // BorderEvent | SelfRegistered
  final String? travelReference;

  bool get isAbroad => status == 'Abroad';
  String name(bool ar) => pick(ar, nameAr, nameEn);

  factory TravelRecord.fromJson(Json j) => TravelRecord(
        id: str(j['id']) ?? '',
        countryCode: str(j['destinationCountryCode']),
        nameEn: str(j['destinationNameEn']),
        nameAr: str(j['destinationNameAr']),
        city: str(j['destinationCity']),
        departedAt: parseDate(j['departedAt']),
        returnedAt: parseDate(j['returnedAt']),
        plannedReturnDate: parseDate(j['plannedReturnDate']),
        status: str(j['status']),
        source: str(j['source']),
        travelReference: str(j['travelReference']),
      );
}

class Dependent {
  Dependent({required this.id, this.fullNameEn, this.fullNameAr, this.relationship = 'Other', this.dateOfBirth, this.canFollowCases = false, this.hasAccount = false});
  final String id;
  final String? fullNameEn;
  final String? fullNameAr;
  final String relationship;
  final DateTime? dateOfBirth;
  final bool canFollowCases;
  final bool hasAccount;
  String name(bool ar) => pick(ar, fullNameAr, fullNameEn);

  factory Dependent.fromJson(Json j) => Dependent(
        id: str(j['id']) ?? '',
        fullNameEn: str(j['fullNameEn']),
        fullNameAr: str(j['fullNameAr']),
        relationship: str(j['relationship']) ?? 'Other',
        dateOfBirth: parseDate(j['dateOfBirth']),
        canFollowCases: parseBool(j['canFollowCases']),
        hasAccount: parseBool(j['hasAccount']),
      );
}

class EmergencyContact {
  EmergencyContact({required this.id, this.name, this.relationship, this.phoneNumber, this.isPrimary = false});
  final String id;
  final String? name;
  final String? relationship;
  final String? phoneNumber;
  final bool isPrimary;

  factory EmergencyContact.fromJson(Json j) => EmergencyContact(
        id: str(j['id']) ?? '',
        name: str(j['name']),
        relationship: str(j['relationship']),
        phoneNumber: str(j['phoneNumber']),
        isPrimary: parseBool(j['isPrimary']),
      );
}

class FollowedCitizen {
  FollowedCitizen({required this.citizenId, this.fullNameEn, this.fullNameAr, this.relationship});
  final String citizenId;
  final String? fullNameEn;
  final String? fullNameAr;
  final String? relationship;
  String name(bool ar) => pick(ar, fullNameAr, fullNameEn);

  factory FollowedCitizen.fromJson(Json j) =>
      FollowedCitizen(citizenId: str(j['citizenId']) ?? '', fullNameEn: str(j['fullNameEn']), fullNameAr: str(j['fullNameAr']), relationship: str(j['relationship']));
}

class CitizenProfile {
  CitizenProfile({
    required this.id,
    this.nationalIdMasked,
    this.fullNameEn,
    this.fullNameAr,
    this.dateOfBirth,
    this.gender,
    this.phoneNumber,
    this.email,
    this.passportNumber,
    this.bloodType,
    this.medicalNotes,
    this.preferredLanguage,
    this.locationSharing = 'OnEmergencyOnly',
    this.locationSharingUpdatedAt,
    this.crashDetectionConsent = false,
    this.identityVerified = false,
    this.identityVerificationProvider,
    this.isSynthetic = true,
    this.currentTrip,
    this.dependents = const [],
    this.emergencyContacts = const [],
    this.followedCitizens = const [],
  });

  final String id;
  final String? nationalIdMasked;
  final String? fullNameEn;
  final String? fullNameAr;
  final DateTime? dateOfBirth;
  final String? gender;
  final String? phoneNumber;
  final String? email;
  final String? passportNumber;
  final String? bloodType;
  final String? medicalNotes;
  final String? preferredLanguage;
  final String locationSharing; // OnEmergencyOnly | DuringActiveCase | Never
  final DateTime? locationSharingUpdatedAt;
  final bool crashDetectionConsent;
  final bool identityVerified;
  final String? identityVerificationProvider;
  final bool isSynthetic;
  final TravelRecord? currentTrip;
  final List<Dependent> dependents;
  final List<EmergencyContact> emergencyContacts;
  final List<FollowedCitizen> followedCitizens;

  String name(bool ar) => pick(ar, fullNameAr, fullNameEn);
  String firstName(bool ar) => name(ar).split(' ').first;

  factory CitizenProfile.fromJson(Json j) => CitizenProfile(
        id: str(j['id']) ?? '',
        nationalIdMasked: str(j['nationalIdMasked']),
        fullNameEn: str(j['fullNameEn']),
        fullNameAr: str(j['fullNameAr']),
        dateOfBirth: parseDate(j['dateOfBirth']),
        gender: str(j['gender']),
        phoneNumber: str(j['phoneNumber']),
        email: str(j['email']),
        passportNumber: str(j['passportNumber']),
        bloodType: str(j['bloodType']),
        medicalNotes: str(j['medicalNotes']),
        preferredLanguage: str(j['preferredLanguage']),
        locationSharing: str(j['locationSharing']) ?? 'OnEmergencyOnly',
        locationSharingUpdatedAt: parseDate(j['locationSharingUpdatedAt']),
        crashDetectionConsent: parseBool(j['crashDetectionConsent']),
        identityVerified: parseBool(j['identityVerified']),
        identityVerificationProvider: str(j['identityVerificationProvider']),
        isSynthetic: j['isSynthetic'] != false,
        currentTrip: j['currentTrip'] is Map ? TravelRecord.fromJson(Map<String, dynamic>.from(j['currentTrip'] as Map)) : null,
        dependents: parseList(j['dependents'], Dependent.fromJson),
        emergencyContacts: parseList(j['emergencyContacts'], EmergencyContact.fromJson),
        followedCitizens: parseList(j['followedCitizens'], FollowedCitizen.fromJson),
      );
}

class InsuranceCard {
  InsuranceCard({
    this.status = 'Inactive',
    this.citizenNameEn,
    this.citizenNameAr,
    this.nationalIdMasked,
    this.certificateNumber,
    this.policyCode,
    this.policyNameEn,
    this.policyNameAr,
    this.insurerNameEn,
    this.insurerNameAr,
    this.insurerPhone,
    this.validFrom,
    this.validTo,
    this.destinationCountryCode,
    this.destinationNameEn,
    this.destinationNameAr,
    this.statusReason,
    this.overallLimit,
    this.currency,
    this.disclaimer,
    this.disclaimerAr,
  });

  final String status; // Inactive | PendingVerification | Active | Expired | Terminated
  final String? citizenNameEn;
  final String? citizenNameAr;
  final String? nationalIdMasked;
  final String? certificateNumber;
  final String? policyCode;
  final String? policyNameEn;
  final String? policyNameAr;
  final String? insurerNameEn;
  final String? insurerNameAr;
  final String? insurerPhone;
  final DateTime? validFrom;
  final DateTime? validTo;
  final String? destinationCountryCode;
  final String? destinationNameEn;
  final String? destinationNameAr;
  final String? statusReason;
  final double? overallLimit;
  final String? currency;
  final String? disclaimer;
  final String? disclaimerAr;

  bool get isActive => status == 'Active';
  bool get isPending => status == 'PendingVerification';

  factory InsuranceCard.fromJson(Json j) => InsuranceCard(
        status: str(j['status']) ?? 'Inactive',
        citizenNameEn: str(j['citizenNameEn']),
        citizenNameAr: str(j['citizenNameAr']),
        nationalIdMasked: str(j['nationalIdMasked']),
        certificateNumber: str(j['certificateNumber']),
        policyCode: str(j['policyCode']),
        policyNameEn: str(j['policyNameEn']),
        policyNameAr: str(j['policyNameAr']),
        insurerNameEn: str(j['insurerNameEn']),
        insurerNameAr: str(j['insurerNameAr']),
        insurerPhone: str(j['insurerPhone']),
        validFrom: parseDate(j['validFrom']),
        validTo: parseDate(j['validTo']),
        destinationCountryCode: str(j['destinationCountryCode']),
        destinationNameEn: str(j['destinationNameEn']),
        destinationNameAr: str(j['destinationNameAr']),
        statusReason: str(j['statusReason']),
        overallLimit: parseDouble(j['overallLimit']),
        currency: str(j['currency']),
        disclaimer: str(j['disclaimer']),
        disclaimerAr: str(j['disclaimerAr']),
      );
}

class Benefit {
  Benefit({required this.id, this.code, this.nameEn, this.nameAr, this.descriptionEn, this.descriptionAr, this.limitAmount, this.currency});
  final String id;
  final String? code;
  final String? nameEn;
  final String? nameAr;
  final String? descriptionEn;
  final String? descriptionAr;
  final double? limitAmount;
  final String? currency;
  factory Benefit.fromJson(Json j) => Benefit(
      id: str(j['id']) ?? '',
      code: str(j['code']),
      nameEn: str(j['nameEn']),
      nameAr: str(j['nameAr']),
      descriptionEn: str(j['descriptionEn']),
      descriptionAr: str(j['descriptionAr']),
      limitAmount: parseDouble(j['limitAmount']),
      currency: str(j['currency']));
}

class Exclusion {
  Exclusion({required this.id, this.code, this.nameEn, this.nameAr, this.descriptionEn, this.descriptionAr, this.excludedCategory});
  final String id;
  final String? code;
  final String? nameEn;
  final String? nameAr;
  final String? descriptionEn;
  final String? descriptionAr;
  final String? excludedCategory;
  factory Exclusion.fromJson(Json j) => Exclusion(
      id: str(j['id']) ?? '',
      code: str(j['code']),
      nameEn: str(j['nameEn']),
      nameAr: str(j['nameAr']),
      descriptionEn: str(j['descriptionEn']),
      descriptionAr: str(j['descriptionAr']),
      excludedCategory: str(j['excludedCategory']));
}

class Policy {
  Policy({required this.id, this.code, this.nameEn, this.nameAr, this.descriptionEn, this.descriptionAr, this.status, this.overallLimit, this.currency, this.maxTripDays = 0, this.terminationRule, this.returnGraceHours = 0, this.minimumAgeYears = 0, this.isDemonstration = true, this.benefits = const [], this.exclusions = const []});
  final String id;
  final String? code;
  final String? nameEn;
  final String? nameAr;
  final String? descriptionEn;
  final String? descriptionAr;
  final String? status;
  final double? overallLimit;
  final String? currency;
  final int maxTripDays;
  final String? terminationRule;
  final int returnGraceHours;
  final int minimumAgeYears;
  final bool isDemonstration;
  final List<Benefit> benefits;
  final List<Exclusion> exclusions;
  factory Policy.fromJson(Json j) => Policy(
        id: str(j['id']) ?? '',
        code: str(j['code']),
        nameEn: str(j['nameEn']),
        nameAr: str(j['nameAr']),
        descriptionEn: str(j['descriptionEn']),
        descriptionAr: str(j['descriptionAr']),
        status: str(j['status']),
        overallLimit: parseDouble(j['overallLimit']),
        currency: str(j['currency']),
        maxTripDays: parseInt(j['maxTripDays']),
        terminationRule: str(j['terminationRule']),
        returnGraceHours: parseInt(j['returnGraceHours']),
        minimumAgeYears: parseInt(j['minimumAgeYears']),
        isDemonstration: j['isDemonstration'] != false,
        benefits: parseList(j['benefits'], Benefit.fromJson),
        exclusions: parseList(j['exclusions'], Exclusion.fromJson),
      );
}

class CaseSummary {
  CaseSummary({
    required this.id,
    this.referenceNumber,
    this.source,
    this.patientDisplayName,
    this.category = 'Other',
    this.priority = 'Medium',
    this.status = 'New',
    this.coverageStatus = 'Pending',
    this.referralStatus = 'NotReferred',
    this.gopStatus = 'NotRequired',
    this.treatmentStatus = 'Pending',
    this.evacuationStatus = 'NotRequired',
    this.countryCode,
    this.countryNameEn,
    this.countryNameAr,
    this.city,
    this.reportedAt,
    this.acknowledgedAt,
    this.assignedOfficerName,
    this.insuranceCompanyName,
    this.hospitalName,
    this.lastUpdatedAt,
    this.latitude,
    this.longitude,
  });

  final String id;
  final String? referenceNumber;
  final String? source;
  final String? patientDisplayName;
  final String category;
  final String priority;
  final String status;
  final String coverageStatus;
  final String referralStatus;
  final String gopStatus;
  final String treatmentStatus;
  final String evacuationStatus;
  final String? countryCode;
  final String? countryNameEn;
  final String? countryNameAr;
  final String? city;
  final DateTime? reportedAt;
  final DateTime? acknowledgedAt;
  final String? assignedOfficerName;
  final String? insuranceCompanyName;
  final String? hospitalName;
  final DateTime? lastUpdatedAt;
  final double? latitude;
  final double? longitude;

  bool get isActive => !const {'Resolved', 'Closed', 'Cancelled'}.contains(status);
  String countryName(bool ar) => pick(ar, countryNameAr, countryNameEn);

  factory CaseSummary.fromJson(Json j) => CaseSummary(
        id: str(j['id']) ?? '',
        referenceNumber: str(j['referenceNumber']),
        source: str(j['source']),
        patientDisplayName: str(j['patientDisplayName']),
        category: str(j['category']) ?? 'Other',
        priority: str(j['priority']) ?? 'Medium',
        status: str(j['status']) ?? 'New',
        coverageStatus: str(j['coverageStatus']) ?? 'Pending',
        referralStatus: str(j['referralStatus']) ?? 'NotReferred',
        gopStatus: str(j['gopStatus']) ?? 'NotRequired',
        treatmentStatus: str(j['treatmentStatus']) ?? 'Pending',
        evacuationStatus: str(j['evacuationStatus']) ?? 'NotRequired',
        countryCode: str(j['countryCode']),
        countryNameEn: str(j['countryNameEn']),
        countryNameAr: str(j['countryNameAr']),
        city: str(j['city']),
        reportedAt: parseDate(j['reportedAt']),
        acknowledgedAt: parseDate(j['acknowledgedAt']),
        assignedOfficerName: str(j['assignedOfficerName']),
        insuranceCompanyName: str(j['insuranceCompanyName']),
        hospitalName: str(j['hospitalName']),
        lastUpdatedAt: parseDate(j['lastUpdatedAt']),
        latitude: parseDouble(j['latitude']),
        longitude: parseDouble(j['longitude']),
      );
}

class Hospital {
  Hospital({required this.id, this.nameEn, this.nameAr, this.countryCode, this.city, this.address, this.phone, this.latitude, this.longitude, this.isPartner = false, this.acceptsGop = false, this.hasEmergencyDepartment = false, this.specialties, this.distanceKm, this.isFictional = true});
  final String id;
  final String? nameEn;
  final String? nameAr;
  final String? countryCode;
  final String? city;
  final String? address;
  final String? phone;
  final double? latitude;
  final double? longitude;
  final bool isPartner;
  final bool acceptsGop;
  final bool hasEmergencyDepartment;
  final String? specialties;
  final double? distanceKm;
  final bool isFictional;
  String name(bool ar) => pick(ar, nameAr, nameEn);

  factory Hospital.fromJson(Json j) => Hospital(
        id: str(j['id']) ?? '',
        nameEn: str(j['nameEn']),
        nameAr: str(j['nameAr']),
        countryCode: str(j['countryCode']),
        city: str(j['city']),
        address: str(j['address']),
        phone: str(j['phone']),
        latitude: parseDouble(j['latitude']),
        longitude: parseDouble(j['longitude']),
        isPartner: parseBool(j['isPartner']),
        acceptsGop: parseBool(j['acceptsGop']),
        hasEmergencyDepartment: parseBool(j['hasEmergencyDepartment']),
        specialties: str(j['specialties']),
        distanceKm: parseDouble(j['distanceKm']),
        isFictional: j['isFictional'] != false,
      );
}

class Admission {
  Admission({this.hospitalName, this.status, this.ward, this.attendingPhysician, this.admittedAt, this.dischargedAt, this.declineReason});
  final String? hospitalName;
  final String? status;
  final String? ward;
  final String? attendingPhysician;
  final DateTime? admittedAt;
  final DateTime? dischargedAt;
  final String? declineReason;
  factory Admission.fromJson(Json j) => Admission(
      hospitalName: str(j['hospitalName']),
      status: str(j['status']),
      ward: str(j['ward']),
      attendingPhysician: str(j['attendingPhysician']),
      admittedAt: parseDate(j['admittedAt']),
      dischargedAt: parseDate(j['dischargedAt']),
      declineReason: str(j['declineReason']));
}

class Gop {
  Gop({required this.id, this.reference, this.status = 'Requested', this.insurerName, this.hospitalName, this.approvedAmount, this.currency, this.validUntil, this.issueDate, this.coveredServices});
  final String id;
  final String? reference;
  final String status;
  final String? insurerName;
  final String? hospitalName;
  final double? approvedAmount;
  final String? currency;
  final DateTime? validUntil;
  final DateTime? issueDate;
  final String? coveredServices;
  factory Gop.fromJson(Json j) => Gop(
      id: str(j['id']) ?? '',
      reference: str(j['reference']),
      status: str(j['status']) ?? 'Requested',
      insurerName: str(j['insurerName']),
      hospitalName: str(j['hospitalName']),
      approvedAmount: parseDouble(j['approvedAmount']),
      currency: str(j['currency']),
      validUntil: parseDate(j['validUntil']),
      issueDate: parseDate(j['issueDate']),
      coveredServices: str(j['coveredServices']));
}

class CoverageBrief {
  CoverageBrief({this.certificateNumber, this.status, this.policyNameEn, this.policyNameAr, this.insurerNameEn, this.insurerNameAr, this.validFrom, this.validTo});
  final String? certificateNumber;
  final String? status;
  final String? policyNameEn;
  final String? policyNameAr;
  final String? insurerNameEn;
  final String? insurerNameAr;
  final DateTime? validFrom;
  final DateTime? validTo;
  factory CoverageBrief.fromJson(Json j) => CoverageBrief(
      certificateNumber: str(j['certificateNumber']),
      status: str(j['status']),
      policyNameEn: str(j['policyNameEn']),
      policyNameAr: str(j['policyNameAr']),
      insurerNameEn: str(j['insurerNameEn']),
      insurerNameAr: str(j['insurerNameAr']),
      validFrom: parseDate(j['validFrom']),
      validTo: parseDate(j['validTo']));
}

class EvacuationSegment {
  EvacuationSegment({required this.id, this.sequence = 0, this.mode = 'Other', this.fromLocation, this.fromCountryCode, this.toLocation, this.toCountryCode, this.scheduledDeparture, this.scheduledArrival, this.actualDeparture, this.actualArrival, this.transportReference, this.medicalEscort = false, this.status = 'Planned'});
  final String id;
  final int sequence;
  final String mode;
  final String? fromLocation;
  final String? fromCountryCode;
  final String? toLocation;
  final String? toCountryCode;
  final DateTime? scheduledDeparture;
  final DateTime? scheduledArrival;
  final DateTime? actualDeparture;
  final DateTime? actualArrival;
  final String? transportReference;
  final bool medicalEscort;
  final String status;
  factory EvacuationSegment.fromJson(Json j) => EvacuationSegment(
        id: str(j['id']) ?? '',
        sequence: parseInt(j['sequence']),
        mode: str(j['mode']) ?? 'Other',
        fromLocation: str(j['fromLocation']),
        fromCountryCode: str(j['fromCountryCode']),
        toLocation: str(j['toLocation']),
        toCountryCode: str(j['toCountryCode']),
        scheduledDeparture: parseDate(j['scheduledDeparture']),
        scheduledArrival: parseDate(j['scheduledArrival']),
        actualDeparture: parseDate(j['actualDeparture']),
        actualArrival: parseDate(j['actualArrival']),
        transportReference: str(j['transportReference']),
        medicalEscort: parseBool(j['medicalEscort']),
        status: str(j['status']) ?? 'Planned',
      );
}

class MedicalClearance {
  MedicalClearance({required this.id, this.decision = 'Pending', this.clinicianName, this.clinicianOrganization, this.assessedAt, this.conditions, this.notes});
  final String id;
  final String decision;
  final String? clinicianName;
  final String? clinicianOrganization;
  final DateTime? assessedAt;
  final String? conditions;
  final String? notes;
  factory MedicalClearance.fromJson(Json j) => MedicalClearance(
      id: str(j['id']) ?? '',
      decision: str(j['decision']) ?? 'Pending',
      clinicianName: str(j['clinicianName']),
      clinicianOrganization: str(j['clinicianOrganization']),
      assessedAt: parseDate(j['assessedAt']),
      conditions: str(j['conditions']),
      notes: str(j['notes']));
}

class Evacuation {
  Evacuation({
    required this.id,
    this.status = 'Requested',
    this.milestone = 'Requested',
    this.plannedMode = 'Other',
    this.reason,
    this.medicalEscortRequired = false,
    this.transportProviderName,
    this.providerReference,
    this.receivingHospitalName,
    this.receivingHospitalConfirmed = false,
    this.departureLocation,
    this.departureCountryCode,
    this.destination,
    this.fitToFly = 'Pending',
    this.financialApproval = 'Pending',
    this.requestedAt,
    this.estimatedDeparture,
    this.estimatedArrival,
    this.actualDeparture,
    this.actualArrival,
    this.completedAt,
    this.latestUpdate,
    this.latestUpdateAt,
    this.cancellationReason,
    this.segments = const [],
    this.clearances = const [],
  });

  final String id;
  final String status;
  final String milestone;
  final String plannedMode;
  final String? reason;
  final bool medicalEscortRequired;
  final String? transportProviderName;
  final String? providerReference;
  final String? receivingHospitalName;
  final bool receivingHospitalConfirmed;
  final String? departureLocation;
  final String? departureCountryCode;
  final String? destination;
  final String fitToFly;
  final String financialApproval;
  final DateTime? requestedAt;
  final DateTime? estimatedDeparture;
  final DateTime? estimatedArrival;
  final DateTime? actualDeparture;
  final DateTime? actualArrival;
  final DateTime? completedAt;
  final String? latestUpdate;
  final DateTime? latestUpdateAt;
  final String? cancellationReason;
  final List<EvacuationSegment> segments;
  final List<MedicalClearance> clearances;

  factory Evacuation.fromJson(Json j) => Evacuation(
        id: str(j['id']) ?? '',
        status: str(j['status']) ?? 'Requested',
        milestone: str(j['milestone']) ?? 'Requested',
        plannedMode: str(j['plannedMode']) ?? 'Other',
        reason: str(j['reason']),
        medicalEscortRequired: parseBool(j['medicalEscortRequired']),
        transportProviderName: str(j['transportProviderName']),
        providerReference: str(j['providerReference']),
        receivingHospitalName: str(j['receivingHospitalName']),
        receivingHospitalConfirmed: parseBool(j['receivingHospitalConfirmed']),
        departureLocation: str(j['departureLocation']),
        departureCountryCode: str(j['departureCountryCode']),
        destination: str(j['destination']),
        fitToFly: str(j['fitToFly']) ?? 'Pending',
        financialApproval: str(j['financialApproval']) ?? 'Pending',
        requestedAt: parseDate(j['requestedAt']),
        estimatedDeparture: parseDate(j['estimatedDeparture']),
        estimatedArrival: parseDate(j['estimatedArrival']),
        actualDeparture: parseDate(j['actualDeparture']),
        actualArrival: parseDate(j['actualArrival']),
        completedAt: parseDate(j['completedAt']),
        latestUpdate: str(j['latestUpdate']),
        latestUpdateAt: parseDate(j['latestUpdateAt']),
        cancellationReason: str(j['cancellationReason']),
        segments: parseList(j['segments'], EvacuationSegment.fromJson)..sort((a, b) => a.sequence.compareTo(b.sequence)),
        clearances: parseList(j['clearances'], MedicalClearance.fromJson),
      );
}

class CaseDetail {
  CaseDetail({required this.summary, required this.raw, this.description, this.locationText, this.alternativePhone, this.reportedHospitalName, this.coverage, this.coverageDecisionReason, this.hospital, this.admission, this.gops = const [], this.evacuation, this.embassyName, this.resolutionSummary, this.cancellationReason, this.localTimeZone, this.localEmergencyNumber, this.allowedActions = const [], this.viewLevel, this.assistanceProviderName});

  final CaseSummary summary;
  final Json raw;
  final String? description;
  final String? locationText;
  final String? alternativePhone;
  final String? reportedHospitalName;
  final CoverageBrief? coverage;
  final String? coverageDecisionReason;
  final Hospital? hospital;
  final Admission? admission;
  final List<Gop> gops;
  final Evacuation? evacuation;
  final String? embassyName;
  final String? resolutionSummary;
  final String? cancellationReason;
  final String? localTimeZone;
  final String? localEmergencyNumber;
  final List<String> allowedActions;
  final String? viewLevel;
  final String? assistanceProviderName;

  String get id => summary.id;
  bool can(String action) => allowedActions.contains(action);

  factory CaseDetail.fromJson(Json j) {
    Json? m(String k) => j[k] is Map ? Map<String, dynamic>.from(j[k] as Map) : null;
    return CaseDetail(
      summary: CaseSummary.fromJson(j),
      raw: j,
      description: str(j['description']),
      locationText: str(j['locationText']),
      alternativePhone: str(j['alternativePhone']),
      reportedHospitalName: str(j['reportedHospitalName']),
      coverage: m('coverage') == null ? null : CoverageBrief.fromJson(m('coverage')!),
      coverageDecisionReason: str(j['coverageDecisionReason']),
      hospital: m('hospital') == null ? null : Hospital.fromJson(m('hospital')!),
      admission: m('admission') == null ? null : Admission.fromJson(m('admission')!),
      gops: parseList(j['gops'], Gop.fromJson),
      evacuation: m('evacuation') == null ? null : Evacuation.fromJson(m('evacuation')!),
      embassyName: str(j['embassyName']),
      resolutionSummary: str(j['resolutionSummary']),
      cancellationReason: str(j['cancellationReason']),
      localTimeZone: str(j['localTimeZone']),
      localEmergencyNumber: str(j['localEmergencyNumber']),
      allowedActions: parseStrings(j['allowedActions']),
      viewLevel: str(j['viewLevel']),
      assistanceProviderName: str(j['assistanceProviderName']),
    );
  }
}

class TimelineEvent {
  TimelineEvent({required this.id, this.eventType, this.titleEn, this.titleAr, this.descriptionEn, this.descriptionAr, this.occurredAt, this.actorName});
  final String id;
  final String? eventType;
  final String? titleEn;
  final String? titleAr;
  final String? descriptionEn;
  final String? descriptionAr;
  final DateTime? occurredAt;
  final String? actorName;
  factory TimelineEvent.fromJson(Json j) => TimelineEvent(
      id: str(j['id']) ?? '',
      eventType: str(j['eventType']),
      titleEn: str(j['titleEn']),
      titleAr: str(j['titleAr']),
      descriptionEn: str(j['descriptionEn']),
      descriptionAr: str(j['descriptionAr']),
      occurredAt: parseDate(j['occurredAt']),
      actorName: str(j['actorName']));
}

class Attachment {
  Attachment({required this.id, this.caseId, this.fileName, this.contentType, this.sizeBytes = 0, this.category = 'Other', this.isMedical = false, this.visibility, this.uploadedByName, this.description, this.creationTime});
  final String id;
  final String? caseId;
  final String? fileName;
  final String? contentType;
  final int sizeBytes;
  final String category;
  final bool isMedical;
  final String? visibility;
  final String? uploadedByName;
  final String? description;
  final DateTime? creationTime;

  bool get isImage => (contentType ?? '').startsWith('image/');
  bool get isAudio => (contentType ?? '').startsWith('audio/') || (contentType ?? '') == 'video/webm' && category == 'VoiceRecording';

  factory Attachment.fromJson(Json j) => Attachment(
        id: str(j['id']) ?? '',
        caseId: str(j['caseId']),
        fileName: str(j['fileName']),
        contentType: str(j['contentType']),
        sizeBytes: parseInt(j['sizeBytes']),
        category: str(j['category']) ?? 'Other',
        isMedical: parseBool(j['isMedical']),
        visibility: str(j['visibility']),
        uploadedByName: str(j['uploadedByName']),
        description: str(j['description']),
        creationTime: parseDate(j['creationTime']),
      );
}

class ChatMessage {
  ChatMessage({required this.id, this.conversationId, this.caseId, this.senderName, this.senderKind = 'System', this.type = 'Text', this.body, this.attachment, this.clientMessageId, this.sentAt, this.deliveredAt, this.readAt, this.status = 'Sent', this.isMine = false});
  final String id;
  final String? conversationId;
  final String? caseId;
  final String? senderName;
  final String senderKind;
  final String type; // Text | Voice | Image | Document | System
  final String? body;
  final Attachment? attachment;
  final String? clientMessageId;
  final DateTime? sentAt;
  final DateTime? deliveredAt;
  final DateTime? readAt;
  final String status; // Sent | Delivered | Read
  final bool isMine;

  factory ChatMessage.fromJson(Json j) => ChatMessage(
        id: str(j['id']) ?? '',
        conversationId: str(j['conversationId']),
        caseId: str(j['caseId']),
        senderName: str(j['senderName']),
        senderKind: str(j['senderKind']) ?? 'System',
        type: str(j['type']) ?? 'Text',
        body: str(j['body']),
        attachment: j['attachment'] is Map ? Attachment.fromJson(Map<String, dynamic>.from(j['attachment'] as Map)) : null,
        clientMessageId: str(j['clientMessageId']),
        sentAt: parseDate(j['sentAt']),
        deliveredAt: parseDate(j['deliveredAt']),
        readAt: parseDate(j['readAt']),
        status: str(j['status']) ?? 'Sent',
        isMine: parseBool(j['isMine']),
      );
}

class NotificationItem {
  NotificationItem({required this.id, this.titleEn, this.titleAr, this.bodyEn, this.bodyAr, this.caseId, this.caseReference, this.link, this.severity, this.isRead = false, this.creationTime});
  final String id;
  final String? titleEn;
  final String? titleAr;
  final String? bodyEn;
  final String? bodyAr;
  final String? caseId;
  final String? caseReference;
  final String? link;
  final String? severity;
  final bool isRead;
  final DateTime? creationTime;
  factory NotificationItem.fromJson(Json j) => NotificationItem(
        id: str(j['id']) ?? '',
        titleEn: str(j['titleEn']),
        titleAr: str(j['titleAr']),
        bodyEn: str(j['bodyEn']),
        bodyAr: str(j['bodyAr']),
        caseId: str(j['caseId']),
        caseReference: str(j['caseReference']),
        link: str(j['link']),
        severity: str(j['severity']),
        isRead: parseBool(j['isRead']),
        creationTime: parseDate(j['creationTime']),
      );
}

class NotificationList {
  NotificationList({this.totalCount = 0, this.unreadCount = 0, this.items = const []});
  final int totalCount;
  final int unreadCount;
  final List<NotificationItem> items;
  factory NotificationList.fromJson(Json j) =>
      NotificationList(totalCount: parseInt(j['totalCount']), unreadCount: parseInt(j['unreadCount']), items: parseList(j['items'], NotificationItem.fromJson));
}

class Country {
  Country({required this.code, this.nameEn, this.nameAr, this.timeZone, this.emergencyNumber, this.ambulanceNumber, this.policeNumber, this.travelAdvisoryEn, this.travelAdvisoryAr});
  final String code;
  final String? nameEn;
  final String? nameAr;
  final String? timeZone;
  final String? emergencyNumber;
  final String? ambulanceNumber;
  final String? policeNumber;
  final String? travelAdvisoryEn;
  final String? travelAdvisoryAr;
  String name(bool ar) => pick(ar, nameAr, nameEn);
  factory Country.fromJson(Json j) => Country(
        code: str(j['code']) ?? '',
        nameEn: str(j['nameEn']),
        nameAr: str(j['nameAr']),
        timeZone: str(j['timeZone']),
        emergencyNumber: str(j['emergencyNumber']),
        ambulanceNumber: str(j['ambulanceNumber']),
        policeNumber: str(j['policeNumber']),
        travelAdvisoryEn: str(j['travelAdvisoryEn']),
        travelAdvisoryAr: str(j['travelAdvisoryAr']),
      );
  Json toJson() => {
        'code': code,
        'nameEn': nameEn,
        'nameAr': nameAr,
        'timeZone': timeZone,
        'emergencyNumber': emergencyNumber,
        'ambulanceNumber': ambulanceNumber,
        'policeNumber': policeNumber,
        'travelAdvisoryEn': travelAdvisoryEn,
        'travelAdvisoryAr': travelAdvisoryAr,
      };
}

class Embassy {
  Embassy({required this.id, this.nameEn, this.nameAr, this.countryCode, this.city, this.address, this.phone, this.emergencyPhone, this.email, this.workingHours, this.latitude, this.longitude, this.isConsulate = false, this.isFictionalContact = true, this.jurisdiction = const []});
  final String id;
  final String? nameEn;
  final String? nameAr;
  final String? countryCode;
  final String? city;
  final String? address;
  final String? phone;
  final String? emergencyPhone;
  final String? email;
  final String? workingHours;
  final double? latitude;
  final double? longitude;
  final bool isConsulate;
  final bool isFictionalContact;
  final List<String> jurisdiction;
  String name(bool ar) => pick(ar, nameAr, nameEn);
  factory Embassy.fromJson(Json j) => Embassy(
        id: str(j['id']) ?? '',
        nameEn: str(j['nameEn']),
        nameAr: str(j['nameAr']),
        countryCode: str(j['countryCode']),
        city: str(j['city']),
        address: str(j['address']),
        phone: str(j['phone']),
        emergencyPhone: str(j['emergencyPhone']),
        email: str(j['email']),
        workingHours: str(j['workingHours']),
        latitude: parseDouble(j['latitude']),
        longitude: parseDouble(j['longitude']),
        isConsulate: parseBool(j['isConsulate']),
        isFictionalContact: j['isFictionalContact'] != false,
        jurisdiction: parseStrings(j['jurisdiction']),
      );
}

class ContentArticle {
  ContentArticle({required this.id, this.type = 'Awareness', this.titleEn, this.titleAr, this.bodyEn, this.bodyAr, this.icon, this.sortOrder = 0});
  final String id;
  final String type; // Awareness | Faq
  final String? titleEn;
  final String? titleAr;
  final String? bodyEn;
  final String? bodyAr;
  final String? icon;
  final int sortOrder;
  factory ContentArticle.fromJson(Json j) => ContentArticle(
      id: str(j['id']) ?? '',
      type: str(j['type']) ?? 'Awareness',
      titleEn: str(j['titleEn']),
      titleAr: str(j['titleAr']),
      bodyEn: str(j['bodyEn']),
      bodyAr: str(j['bodyAr']),
      icon: str(j['icon']),
      sortOrder: parseInt(j['sortOrder']));
}

class CrashEvent {
  CrashEvent({required this.id, this.status, this.detectedAt, this.confirmationDeadline, this.caseId, this.caseReference, this.isSimulated = true, this.countryCode});
  final String id;
  final String? status;
  final DateTime? detectedAt;
  final DateTime? confirmationDeadline;
  final String? caseId;
  final String? caseReference;
  final bool isSimulated;
  final String? countryCode;
  factory CrashEvent.fromJson(Json j) => CrashEvent(
        id: str(j['id']) ?? '',
        status: str(j['status']),
        detectedAt: parseDate(j['detectedAt']),
        confirmationDeadline: parseDate(j['confirmationDeadline']),
        caseId: str(j['caseId']),
        caseReference: str(j['caseReference']),
        isSimulated: j['isSimulated'] != false,
        countryCode: str(j['countryCode']),
      );
}

class DeviceCapability {
  DeviceCapability({this.platform, this.crashDetectionSupported = false, this.requiresEntitlement = false, this.mechanism, this.limitations});
  final String? platform;
  final bool crashDetectionSupported;
  final bool requiresEntitlement;
  final String? mechanism;
  final String? limitations;
  factory DeviceCapability.fromJson(Json j) => DeviceCapability(
      platform: str(j['platform']),
      crashDetectionSupported: parseBool(j['crashDetectionSupported']),
      requiresEntitlement: parseBool(j['requiresEntitlement']),
      mechanism: str(j['mechanism']),
      limitations: str(j['limitations']));
}

class SosResult {
  SosResult({required this.caseId, this.referenceNumber, this.wasDuplicateSubmission = false, this.persistedAt, this.status = 'New', this.localEmergencyNumber, this.guidanceEn, this.guidanceAr});
  final String caseId;
  final String? referenceNumber;
  final bool wasDuplicateSubmission;
  final DateTime? persistedAt;
  final String status;
  final String? localEmergencyNumber;
  final String? guidanceEn;
  final String? guidanceAr;
  factory SosResult.fromJson(Json j) => SosResult(
        caseId: str(j['caseId']) ?? '',
        referenceNumber: str(j['referenceNumber']),
        wasDuplicateSubmission: parseBool(j['wasDuplicateSubmission']),
        persistedAt: parseDate(j['persistedAt']),
        status: str(j['status']) ?? 'New',
        localEmergencyNumber: str(j['localEmergencyNumber']),
        guidanceEn: str(j['guidanceEn']),
        guidanceAr: str(j['guidanceAr']),
      );
  Json toJson() => {
        'caseId': caseId,
        'referenceNumber': referenceNumber,
        'wasDuplicateSubmission': wasDuplicateSubmission,
        'persistedAt': persistedAt?.toUtc().toIso8601String(),
        'status': status,
        'localEmergencyNumber': localEmergencyNumber,
        'guidanceEn': guidanceEn,
        'guidanceAr': guidanceAr,
      };
}

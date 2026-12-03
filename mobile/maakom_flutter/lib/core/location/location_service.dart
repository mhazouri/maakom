import 'package:geolocator/geolocator.dart';

enum LocationFailure { disabledByPreference, serviceDisabled, denied, deniedForever, timeout, unavailable }

class LocationFix {
  LocationFix(this.latitude, this.longitude, this.accuracy);
  final double latitude;
  final double longitude;
  final double accuracy;
}

class LocationResult {
  LocationResult.ok(this.fix) : failure = null;
  LocationResult.failed(this.failure) : fix = null;
  final LocationFix? fix;
  final LocationFailure? failure;
  bool get ok => fix != null;
}

/// One-shot location capture, only on explicit user action (SOS, crash confirmation, nearby hospitals).
/// Respects the citizen's sharing preference: `Never` disables GPS entirely.
class LocationService {
  Future<LocationResult> capture({required String preference, Duration timeout = const Duration(seconds: 12)}) async {
    if (preference == 'Never') return LocationResult.failed(LocationFailure.disabledByPreference);
    try {
      if (!await Geolocator.isLocationServiceEnabled()) return LocationResult.failed(LocationFailure.serviceDisabled);
      var permission = await Geolocator.checkPermission();
      if (permission == LocationPermission.denied) permission = await Geolocator.requestPermission();
      if (permission == LocationPermission.denied) return LocationResult.failed(LocationFailure.denied);
      if (permission == LocationPermission.deniedForever) return LocationResult.failed(LocationFailure.deniedForever);
      final p = await Geolocator.getCurrentPosition(locationSettings: LocationSettings(accuracy: LocationAccuracy.high, timeLimit: timeout));
      return LocationResult.ok(LocationFix(p.latitude, p.longitude, p.accuracy));
    } on LocationServiceDisabledException {
      return LocationResult.failed(LocationFailure.serviceDisabled);
    } on PermissionDeniedException {
      return LocationResult.failed(LocationFailure.denied);
    } catch (e) {
      final s = e.toString().toLowerCase();
      if (s.contains('timeout')) return LocationResult.failed(LocationFailure.timeout);
      return LocationResult.failed(LocationFailure.unavailable);
    }
  }

  Future<LocationPermission?> permissionStatus() async {
    try {
      return await Geolocator.checkPermission();
    } catch (_) {
      return null;
    }
  }

  Future<LocationPermission?> requestPermission() async {
    try {
      return await Geolocator.requestPermission();
    } catch (_) {
      return null;
    }
  }

  Future<bool> openSettings() async {
    try {
      return await Geolocator.openAppSettings();
    } catch (_) {
      return false;
    }
  }
}

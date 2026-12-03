# Automatic Crash Detection – architecture and platform limitations

**Status:** experimental capability, outside the mandatory MVP. The demonstration uses **simulated signals only**. No accelerometer
heuristic is implemented or presented as accident detection, and crash detection is not claimed to work on any device.

## Implemented architecture
- `ICrashDetectionProvider` (capability model per platform + signal validation) – `SimulatedCrashDetectionProvider` accepts only
  signals whose source is `Simulator`.
- Device capability model: `CitizenDevice` (platform, crash-detection support, mechanism) – reported to the app by
  `POST /api/app/citizen/register-device`, which returns the honest limitations text below.
- Consent model: `Citizen.CrashDetectionConsent` (+ timestamp), set/revoked in the app; the simulator refuses to raise events for
  citizens without consent.
- `CrashEvent` aggregate: PendingConfirmation → Confirmed (creates an emergency case, source `CrashDetection`) | Cancelled (no case)
  | TimedOut (configurable: creates a critical case after the confirmation window, default 60 s, mirroring device behaviour).
- Real-time prompt to the citizen app via SignalR `crashDetected`; confirm/cancel endpoints; timeout worker.
- Simulated generator: Integration Simulator → "Crash event" (`POST /api/app/simulator/trigger-crash`).

## Platform facts (official documentation)
| Platform | What exists | Requirement / limitation |
|---|---|---|
| iOS | Apple **SafetyKit** – `SACrashDetectionManager` delivers Crash Detection events to an authorised app ([SafetyKit](https://developer.apple.com/documentation/safetykit), [SACrashDetectionManager](https://developer.apple.com/documentation/safetykit/sacrashdetectionmanager)) | Requires the entitlement `com.apple.developer.severe-vehicular-crash-event` granted by Apple after a Crash Detection Entitlement Request ([Entitlements](https://developer.apple.com/documentation/bundleresources/entitlements)); not all devices support it – check [`isAvailable`](https://developer.apple.com/documentation/safetykit/sacrashdetectionmanager/isavailable); the user must authorise the app ([`authorizationStatus`](https://developer.apple.com/documentation/safetykit/sacrashdetectionmanager/authorizationstatus)). Not requested for this demo. |
| Android | Car Crash Detection is a feature of Google's Personal Safety app on supported Pixel devices ([Pixel help](https://support.google.com/pixelphone/answer/7055029?hl=en)) | No documented public API for third-party apps was found; Google notes it may not detect all accidents and is not available everywhere. |
| Web | – | Browsers expose no crash-detection capability. |

## Path to a real capability
1. Apply for the Apple entitlement and implement a native iOS plugin bridging `SACrashDetectionManager` events to the app, which
   would call a (new) authenticated endpoint to raise a `CrashEvent` with source `SafetyKit`.
2. Explore OEM / Google partnerships for Android; do not rely on raw sensors for safety-critical detection.
3. Clinical/legal review of auto-escalation on timeout, false-positive handling and consent wording.

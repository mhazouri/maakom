# ADR-0008 – Front ends

**Status:** Accepted

## Decision
- **Administrative portals**: one Angular 22 application with role-based workspaces (operations, insurance/assistance, embassy,
  evacuation, governance, administration, integration simulator). Custom design system; open-source libraries only
  (angular-oauth2-oidc, @microsoft/signalr, Chart.js, Leaflet). Runtime i18n (ar/en) with RTL.
- **Citizen**: Flutter app for Android/iOS, also compiled to Flutter Web for browser evaluation (Arabic default, RTL), offline-first
  SOS queue, SignalR real time.
Both read runtime configuration so the same build runs behind the single-origin proxy and in local development.

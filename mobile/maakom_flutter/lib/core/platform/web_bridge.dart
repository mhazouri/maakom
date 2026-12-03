/// Thin, platform-safe facade over the few browser APIs the app needs.
/// On Android/iOS every function is a no-op (or returns a neutral value).
library;

export 'web_bridge_stub.dart' if (dart.library.js_interop) 'web_bridge_web.dart';

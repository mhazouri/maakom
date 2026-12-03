import 'dart:typed_data';

String? sessionGet(String key) => null;
void sessionSet(String key, String? value) {}
String? localGet(String key) => null;
void localSet(String key, String? value) {}
Uri documentBaseUri() => Uri.base;
void replaceUrl(String url) {}
void redirectTo(String url) {}
String createObjectUrl(Uint8List bytes, String mime) => '';
void revokeObjectUrl(String url) {}
void openInNewTab(String url) {}
void downloadBytes(Uint8List bytes, String fileName, String mime) {}
bool get isSecureContext => true;

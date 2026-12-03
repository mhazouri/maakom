import 'dart:js_interop';
import 'dart:typed_data';

import 'package:web/web.dart' as web;

String? sessionGet(String key) {
  try {
    return web.window.sessionStorage.getItem(key);
  } catch (_) {
    return null;
  }
}

void sessionSet(String key, String? value) {
  try {
    if (value == null) {
      web.window.sessionStorage.removeItem(key);
    } else {
      web.window.sessionStorage.setItem(key, value);
    }
  } catch (_) {}
}

String? localGet(String key) {
  try {
    return web.window.localStorage.getItem(key);
  } catch (_) {
    return null;
  }
}

void localSet(String key, String? value) {
  try {
    if (value == null) {
      web.window.localStorage.removeItem(key);
    } else {
      web.window.localStorage.setItem(key, value);
    }
  } catch (_) {}
}

/// Honors `<base href>` (e.g. `/citizen/`), unlike [Uri.base] which is the current page URL.
Uri documentBaseUri() => Uri.parse(web.document.baseURI);

void replaceUrl(String url) => web.window.history.replaceState(null, '', url);

void redirectTo(String url) => web.window.location.assign(url);

String createObjectUrl(Uint8List bytes, String mime) {
  final blob = web.Blob(<JSAny>[bytes.toJS].toJS, web.BlobPropertyBag(type: mime));
  return web.URL.createObjectURL(blob);
}

void revokeObjectUrl(String url) => web.URL.revokeObjectURL(url);

void openInNewTab(String url) => web.window.open(url, '_blank');

void downloadBytes(Uint8List bytes, String fileName, String mime) {
  final url = createObjectUrl(bytes, mime);
  final anchor = web.HTMLAnchorElement()
    ..href = url
    ..download = fileName;
  web.document.body?.append(anchor);
  anchor.click();
  anchor.remove();
}

bool get isSecureContext => web.window.isSecureContext;

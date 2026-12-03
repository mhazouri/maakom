import 'dart:async';
import 'dart:io' as io;

import 'package:file_picker/file_picker.dart';
import 'package:flutter/foundation.dart';
import 'package:http/http.dart' as http;
import 'package:image_picker/image_picker.dart';
import 'package:path_provider/path_provider.dart';
import 'package:record/record.dart';

import '../platform/web_bridge.dart' as web_bridge;

class PickedMedia {
  PickedMedia({required this.bytes, required this.fileName, required this.contentType});
  final Uint8List bytes;
  final String fileName;
  final String contentType;
}

const maxUploadBytes = 10 * 1024 * 1024;

/// Content type from the file's magic bytes (the server re-checks signatures).
String? sniffMime(Uint8List b) {
  bool at(int offset, String ascii) {
    if (b.length < offset + ascii.length) return false;
    for (var i = 0; i < ascii.length; i++) {
      if (b[offset + i] != ascii.codeUnitAt(i)) return false;
    }
    return true;
  }

  if (b.length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return 'image/jpeg';
  if (b.length >= 8 && b[0] == 0x89 && at(1, 'PNG')) return 'image/png';
  if (at(0, 'RIFF') && at(8, 'WEBP')) return 'image/webp';
  if (at(0, 'RIFF') && at(8, 'WAVE')) return 'audio/wav';
  if (at(0, '%PDF-')) return 'application/pdf';
  if (b.length >= 4 && b[0] == 0x1A && b[1] == 0x45 && b[2] == 0xDF && b[3] == 0xA3) return 'audio/webm';
  if (at(0, 'OggS')) return 'audio/ogg';
  if (at(0, 'ID3')) return 'audio/mpeg';
  if (at(4, 'ftyp')) {
    if (at(8, 'heic') || at(8, 'heix') || at(8, 'mif1')) return 'image/heic';
    return 'audio/mp4';
  }
  return null;
}

String extensionFor(String mime) => switch (mime) {
      'image/jpeg' => '.jpg',
      'image/png' => '.png',
      'image/webp' => '.webp',
      'image/heic' => '.heic',
      'application/pdf' => '.pdf',
      'audio/webm' => '.webm',
      'audio/ogg' => '.ogg',
      'audio/mp4' => '.m4a',
      'audio/aac' => '.aac',
      'audio/mpeg' => '.mp3',
      'audio/wav' => '.wav',
      _ => '.bin',
    };

String _withExtension(String name, String mime) {
  final ext = extensionFor(mime);
  final dot = name.lastIndexOf('.');
  final base = dot > 0 ? name.substring(0, dot) : name;
  return '$base$ext';
}

class MediaService {
  final ImagePicker _images = ImagePicker();

  Future<PickedMedia?> pickImage({required bool camera}) async {
    final x = await _images.pickImage(source: camera ? ImageSource.camera : ImageSource.gallery, maxWidth: 2048, maxHeight: 2048, imageQuality: 85);
    if (x == null) return null;
    final bytes = await x.readAsBytes();
    final mime = sniffMime(bytes) ?? x.mimeType ?? 'image/jpeg';
    return PickedMedia(bytes: bytes, fileName: _withExtension(x.name.isEmpty ? 'photo' : x.name, mime), contentType: mime);
  }

  Future<PickedMedia?> pickDocument() async {
    final f = await FilePicker.pickFile(
      type: FileType.custom,
      allowedExtensions: const ['pdf', 'jpg', 'jpeg', 'png', 'webp', 'heic'],
    );
    if (f == null) return null;
    final bytes = await f.readAsBytes();
    if (bytes.isEmpty) return null;
    final mime = sniffMime(bytes) ?? 'application/pdf';
    return PickedMedia(bytes: bytes, fileName: _withExtension(f.name, mime), contentType: mime);
  }

  /// Saves a downloaded file. Web: browser download. Mobile: app documents folder; returns the path.
  Future<String?> save(Uint8List bytes, String fileName, String mime) async {
    if (kIsWeb) {
      web_bridge.downloadBytes(bytes, fileName, mime);
      return null;
    }
    final dir = await getApplicationDocumentsDirectory();
    final folder = io.Directory('${dir.path}/maakom');
    if (!await folder.exists()) await folder.create(recursive: true);
    final file = io.File('${folder.path}/$fileName');
    await file.writeAsBytes(bytes, flush: true);
    return file.path;
  }

  /// A playable source for audio bytes (blob URL on the web, temp file on mobile).
  Future<String> playableUrl(Uint8List bytes, String mime, String cacheKey) async {
    if (kIsWeb) return web_bridge.createObjectUrl(bytes, mime);
    final dir = await getTemporaryDirectory();
    final file = io.File('${dir.path}/maakom_$cacheKey${extensionFor(mime)}');
    if (!await file.exists()) await file.writeAsBytes(bytes, flush: true);
    return file.path;
  }
}

/// Voice-note recorder: AAC/M4A on Android & iOS; on the web the first format the browser's MediaRecorder supports
/// (Opus/WebM on Chrome & Firefox, AAC/MP4 on Safari, WAV as last resort).
class VoiceRecorder {
  final AudioRecorder _recorder = AudioRecorder();
  AudioEncoder _encoder = AudioEncoder.aacLc;
  DateTime? _startedAt;

  Stream<Amplitude> amplitude() => _recorder.onAmplitudeChanged(const Duration(milliseconds: 200));

  Future<bool> hasPermission() async {
    try {
      return await _recorder.hasPermission();
    } catch (_) {
      return false;
    }
  }

  Future<void> start() async {
    if (kIsWeb) {
      _encoder = AudioEncoder.wav;
      for (final e in const [AudioEncoder.opus, AudioEncoder.aacLc, AudioEncoder.wav]) {
        if (await _recorder.isEncoderSupported(e)) {
          _encoder = e;
          break;
        }
      }
    } else {
      _encoder = AudioEncoder.aacLc;
    }
    final path = kIsWeb ? '' : '${(await getTemporaryDirectory()).path}/voice_${DateTime.now().millisecondsSinceEpoch}.m4a';
    await _recorder.start(RecordConfig(encoder: _encoder, numChannels: 1, sampleRate: 44100, bitRate: 64000), path: path);
    _startedAt = DateTime.now();
  }

  Duration get elapsed => _startedAt == null ? Duration.zero : DateTime.now().difference(_startedAt!);

  Future<PickedMedia?> stop() async {
    final out = await _recorder.stop();
    _startedAt = null;
    if (out == null || out.isEmpty) return null;
    final Uint8List bytes;
    if (kIsWeb) {
      bytes = (await http.get(Uri.parse(out))).bodyBytes;
      web_bridge.revokeObjectUrl(out);
    } else {
      final f = io.File(out);
      bytes = await f.readAsBytes();
      unawaited(f.delete().then((_) => null, onError: (_) => null));
    }
    if (bytes.isEmpty) return null;
    final fallback = switch (_encoder) { AudioEncoder.opus => 'audio/webm', AudioEncoder.wav => 'audio/wav', _ => 'audio/mp4' };
    final mime = sniffMime(bytes) ?? fallback;
    return PickedMedia(bytes: bytes, fileName: 'voice-note${extensionFor(mime)}', contentType: mime);
  }

  Future<void> cancel() async {
    try {
      await _recorder.cancel();
    } catch (_) {}
    _startedAt = null;
  }

  Future<void> dispose() => _recorder.dispose();
}

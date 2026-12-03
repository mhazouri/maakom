import 'dart:async';

import 'package:audioplayers/audioplayers.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/state/app_state.dart';
import '../../core/util/format.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

/// In-memory cache of authorised downloads (bytes are fetched with the bearer header, never via public URLs).
final Map<String, Uint8List> _bytesCache = {};

Future<Uint8List> loadAttachment(BuildContext context, String id) async {
  final cached = _bytesCache[id];
  if (cached != null) return cached;
  final bytes = await context.read<AppState>().api.download(id);
  _bytesCache[id] = bytes;
  return bytes;
}

class AuthImage extends StatefulWidget {
  const AuthImage({super.key, required this.attachment, this.height = 180});
  final Attachment attachment;
  final double height;

  @override
  State<AuthImage> createState() => _AuthImageState();
}

class _AuthImageState extends State<AuthImage> {
  late Future<Uint8List> _future = loadAttachment(context, widget.attachment.id);

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return FutureBuilder<Uint8List>(
      future: _future,
      builder: (context, snap) {
        if (snap.connectionState != ConnectionState.done) {
          return SizedBox(height: widget.height, width: widget.height, child: const Center(child: CircularProgressIndicator(strokeWidth: 2)));
        }
        if (snap.hasError) {
          return SizedBox(
            height: 60,
            child: TextButton.icon(
              onPressed: () => setState(() => _future = loadAttachment(context, widget.attachment.id)),
              icon: const Icon(Icons.broken_image_outlined),
              label: Text(s.retry),
            ),
          );
        }
        return Semantics(
          image: true,
          label: widget.attachment.description ?? widget.attachment.fileName ?? s.photo,
          child: GestureDetector(
            onTap: () => showDialog<void>(
              context: context,
              builder: (ctx) => Dialog(
                insetPadding: const EdgeInsets.all(12),
                child: Column(mainAxisSize: MainAxisSize.min, children: [
                  Flexible(child: InteractiveViewer(child: Image.memory(snap.data!, fit: BoxFit.contain))),
                  TextButton(onPressed: () => Navigator.pop(ctx), child: Text(s.close)),
                ]),
              ),
            ),
            child: ClipRRect(
              borderRadius: BorderRadius.circular(12),
              child: Image.memory(snap.data!, height: widget.height, fit: BoxFit.cover, errorBuilder: (_, _, _) => const Icon(Icons.broken_image_outlined)),
            ),
          ),
        );
      },
    );
  }
}

/// Voice-note playback from an authorised download.
class VoicePlayer extends StatefulWidget {
  const VoicePlayer({super.key, required this.attachment, this.color = Brand.primary});
  final Attachment attachment;
  final Color color;

  @override
  State<VoicePlayer> createState() => _VoicePlayerState();
}

class _VoicePlayerState extends State<VoicePlayer> {
  final AudioPlayer _player = AudioPlayer();
  final List<StreamSubscription<dynamic>> _subs = [];
  PlayerState _state = PlayerState.stopped;
  Duration _pos = Duration.zero;
  Duration _dur = Duration.zero;
  bool _loading = false;
  bool _prepared = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    _subs.add(_player.onPlayerStateChanged.listen((s) => mounted ? setState(() => _state = s) : null));
    _subs.add(_player.onPositionChanged.listen((p) => mounted ? setState(() => _pos = p) : null));
    _subs.add(_player.onDurationChanged.listen((d) => mounted ? setState(() => _dur = d) : null));
  }

  @override
  void dispose() {
    for (final s in _subs) {
      s.cancel();
    }
    _player.dispose();
    super.dispose();
  }

  Future<void> _toggle() async {
    if (_state == PlayerState.playing) {
      await _player.pause();
      return;
    }
    if (_prepared) {
      await _player.resume();
      return;
    }
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final app = context.read<AppState>();
      final bytes = await loadAttachment(context, widget.attachment.id);
      final url = await app.media.playableUrl(bytes, widget.attachment.contentType ?? 'audio/mp4', widget.attachment.id);
      await _player.play(kIsWeb ? UrlSource(url) : DeviceFileSource(url));
      _prepared = true;
    } catch (e) {
      _error = e.toString();
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  String _fmt(Duration d) => '${d.inMinutes}:${(d.inSeconds % 60).toString().padLeft(2, '0')}';

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final playing = _state == PlayerState.playing;
    final progress = _dur.inMilliseconds == 0 ? 0.0 : (_pos.inMilliseconds / _dur.inMilliseconds).clamp(0.0, 1.0);
    return Row(mainAxisSize: MainAxisSize.min, children: [
      IconButton(
        tooltip: playing ? s.pause : s.play,
        onPressed: _loading ? null : _toggle,
        icon: _loading
            ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2))
            : Icon(playing ? Icons.pause_circle_filled_rounded : Icons.play_circle_fill_rounded, color: widget.color, size: 34),
      ),
      SizedBox(
        width: 120,
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
          LinearProgressIndicator(value: progress, color: widget.color, backgroundColor: widget.color.withValues(alpha: 0.2)),
          const SizedBox(height: 4),
          Text(_error != null ? s.errorTitle : '${s.voiceMessage} ${_dur == Duration.zero ? '' : _fmt(_dur)}', style: const TextStyle(fontSize: 12)),
        ]),
      ),
    ]);
  }
}

/// Document attachment: open (web: browser download) or save (mobile: app documents folder).
class DocumentChip extends StatelessWidget {
  const DocumentChip({super.key, required this.attachment});
  final Attachment attachment;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return InkWell(
      borderRadius: BorderRadius.circular(10),
      onTap: () => openAttachment(context, attachment),
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 6),
        child: Row(mainAxisSize: MainAxisSize.min, children: [
          const Icon(Icons.description_rounded, color: Brand.primary, size: 30),
          const SizedBox(width: 8),
          Flexible(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(attachment.fileName ?? s.document, maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600)),
              Text('${s.attachmentCategory(attachment.category)} · ${Fmt.bytes(attachment.sizeBytes)}', style: const TextStyle(fontSize: 12, color: Brand.muted)),
            ]),
          ),
          const SizedBox(width: 6),
          const Icon(Icons.download_rounded, color: Brand.primary),
        ]),
      ),
    );
  }
}

Future<void> openAttachment(BuildContext context, Attachment a) async {
  final s = S.of(context);
  final app = context.read<AppState>();
  try {
    final bytes = await loadAttachment(context, a.id);
    if (!context.mounted) return;
    if (a.isImage) {
      await showDialog<void>(
        context: context,
        builder: (ctx) => Dialog(
          child: Column(mainAxisSize: MainAxisSize.min, children: [
            Flexible(child: InteractiveViewer(child: Image.memory(bytes))),
            TextButton(onPressed: () => Navigator.pop(ctx), child: Text(s.close)),
          ]),
        ),
      );
      return;
    }
    final path = await app.media.save(bytes, a.fileName ?? 'document', a.contentType ?? 'application/octet-stream');
    if (context.mounted && path != null) showSnack(context, '${s.downloadedTo}: $path');
  } catch (e) {
    if (context.mounted) showSnack(context, errorText(context, e), error: true);
  }
}

import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';
import 'package:uuid/uuid.dart';

import '../../core/media/media_service.dart';
import '../../core/models/models.dart';
import '../../core/realtime/realtime_service.dart';
import '../../core/state/app_state.dart';
import '../../core/util/format.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';
import 'media_widgets.dart';

enum _OutState { sending, failed }

/// Optimistic outgoing message, retried with the same `clientMessageId` (server-side idempotency).
class _Outgoing {
  _Outgoing({required this.id, required this.type, this.body, this.media}) : createdAt = DateTime.now();
  final String id;
  final String type; // Text | Voice | Image | Document
  final String? body;
  final PickedMedia? media;
  final DateTime createdAt;
  _OutState state = _OutState.sending;
  String? error;
}

/// Communication centre: conversation with the operations centre (`CitizenOperations`).
class ChatScreen extends StatefulWidget {
  const ChatScreen({super.key, required this.caseId});
  final String caseId;

  @override
  State<ChatScreen> createState() => _ChatScreenState();
}

class _ChatScreenState extends State<ChatScreen> {
  final _text = TextEditingController();
  final List<ChatMessage> _messages = [];
  final List<_Outgoing> _outgoing = [];
  CaseDetail? _case;
  Object? _error;
  bool _loading = true;
  StreamSubscription<RealtimeEvent>? _sub;
  VoiceRecorder? _recorder;
  bool _recording = false;
  Timer? _recTimer;

  @override
  void initState() {
    super.initState();
    final app = context.read<AppState>();
    _sub = app.realtime.stream.listen((e) {
      if ((e.name == 'messagePosted' || e.name == 'messageStatus') && e.caseId == widget.caseId) _load(silent: true);
      if (e.name == 'caseChanged' && e.caseId == widget.caseId) _loadCase();
      if (e.name == 'resynced') _load(silent: true);
    });
    _loadCase();
    _load();
  }

  @override
  void dispose() {
    _sub?.cancel();
    _text.dispose();
    _recTimer?.cancel();
    _recorder?.cancel();
    _recorder?.dispose();
    super.dispose();
  }

  Future<void> _loadCase() async {
    try {
      final raw = await context.read<AppState>().api.caseDetailRaw(widget.caseId);
      if (mounted) setState(() => _case = CaseDetail.fromJson(raw));
    } catch (_) {}
  }

  Future<void> _load({bool silent = false}) async {
    final api = context.read<AppState>().api;
    if (!silent) setState(() => _loading = true);
    try {
      final list = await api.messages(widget.caseId);
      if (!mounted) return;
      setState(() {
        _messages
          ..clear()
          ..addAll(list);
        _outgoing.removeWhere((o) => list.any((m) => m.clientMessageId == o.id));
        _error = null;
        _loading = false;
      });
      if (list.any((m) => !m.isMine && m.readAt == null && m.senderKind != 'Citizen')) {
        unawaited(api.markMessages(widget.caseId, status: 'Read').then((_) {}, onError: (_) {}));
      }
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _error = e;
        _loading = false;
      });
    }
  }

  void _upsert(ChatMessage m) {
    final i = _messages.indexWhere((x) => x.id == m.id);
    if (i >= 0) {
      _messages[i] = m;
    } else {
      _messages.add(m);
    }
  }

  Future<void> _send(_Outgoing o) async {
    final api = context.read<AppState>().api;
    setState(() {
      o.state = _OutState.sending;
      o.error = null;
    });
    try {
      final msg = o.media == null
          ? await api.sendText(widget.caseId, body: o.body!, clientMessageId: o.id)
          : await api.sendMedia(widget.caseId,
              bytes: o.media!.bytes, fileName: o.media!.fileName, contentType: o.media!.contentType, type: o.type, body: o.body, clientMessageId: o.id);
      if (!mounted) return;
      setState(() {
        _outgoing.remove(o);
        _upsert(msg);
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        o.state = _OutState.failed;
        o.error = errorText(context, e);
      });
    }
  }

  void _sendText() {
    final body = _text.text.trim();
    if (body.isEmpty) return;
    _text.clear();
    final o = _Outgoing(id: const Uuid().v4(), type: 'Text', body: body);
    setState(() => _outgoing.add(o));
    _send(o);
  }

  void _sendMedia(PickedMedia media, String type) {
    final s = S.of(context);
    if (media.bytes.length > maxUploadBytes) {
      showSnack(context, s.fileTooLarge, error: true);
      return;
    }
    final o = _Outgoing(id: const Uuid().v4(), type: type, media: media);
    setState(() => _outgoing.add(o));
    _send(o);
  }

  Future<void> _attach() async {
    final s = S.of(context);
    final media = context.read<AppState>().media;
    final choice = await showModalBottomSheet<String>(
      context: context,
      showDragHandle: true,
      builder: (ctx) => SafeArea(
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          if (!kIsWeb) ListTile(leading: const Icon(Icons.photo_camera_rounded), title: Text(s.takePhoto), onTap: () => Navigator.pop(ctx, 'camera')),
          ListTile(leading: const Icon(Icons.photo_library_rounded), title: Text(s.choosePhoto), onTap: () => Navigator.pop(ctx, 'gallery')),
          ListTile(leading: const Icon(Icons.description_rounded), title: Text(s.chooseDocument), onTap: () => Navigator.pop(ctx, 'document')),
          ListTile(leading: const Icon(Icons.mic_rounded), title: Text(s.recordVoice), onTap: () => Navigator.pop(ctx, 'voice')),
        ]),
      ),
    );
    if (!mounted || choice == null) return;
    try {
      switch (choice) {
        case 'camera':
        case 'gallery':
          final m = await media.pickImage(camera: choice == 'camera');
          if (m != null) _sendMedia(m, 'Image');
        case 'document':
          final m = await media.pickDocument();
          if (m != null) _sendMedia(m, m.contentType.startsWith('image/') ? 'Image' : 'Document');
        case 'voice':
          await _startRecording();
      }
    } catch (e) {
      if (mounted) showSnack(context, errorText(context, e), error: true);
    }
  }

  Future<void> _startRecording() async {
    final s = S.of(context);
    final rec = _recorder ??= VoiceRecorder();
    if (!await rec.hasPermission()) {
      if (mounted) showSnack(context, s.micDenied, error: true);
      return;
    }
    try {
      await rec.start();
      if (!mounted) return;
      setState(() => _recording = true);
      _recTimer = Timer.periodic(const Duration(seconds: 1), (_) => mounted ? setState(() {}) : null);
    } catch (e) {
      if (mounted) showSnack(context, errorText(context, e), error: true);
    }
  }

  Future<void> _stopRecording({required bool send}) async {
    _recTimer?.cancel();
    final rec = _recorder;
    if (rec == null) return;
    setState(() => _recording = false);
    if (!send) {
      await rec.cancel();
      return;
    }
    try {
      final m = await rec.stop();
      if (m != null) _sendMedia(m, 'Voice');
    } catch (e) {
      if (mounted) showSnack(context, errorText(context, e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final canWrite = _case?.can('message') ?? false;
    final entries = <Object>[..._messages, ..._outgoing];
    entries.sort((a, b) => _time(a).compareTo(_time(b)));
    final reversed = entries.reversed.toList();
    return Scaffold(
      appBar: AppBar(
        leading: IconButton(icon: const BackButtonIcon(), tooltip: s.back, onPressed: () => context.canPop() ? context.pop() : context.go('/cases/${widget.caseId}')),
        title: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(s.chatTitle),
          if (_case?.summary.referenceNumber != null)
            Text(_case!.summary.referenceNumber!, textDirection: TextDirection.ltr, style: const TextStyle(fontSize: 12, color: Brand.muted, fontWeight: FontWeight.w400)),
        ]),
        actions: [IconButton(onPressed: () => _load(), tooltip: s.refresh, icon: const Icon(Icons.refresh_rounded))],
      ),
      body: Column(children: [
        Expanded(
          child: _loading && _messages.isEmpty
              ? StateView.loading()
              : _error != null && _messages.isEmpty
                  ? StateView.error(_error!, onRetry: _load)
                  : entries.isEmpty
                      ? StateView.empty(s.noMessages, icon: Icons.forum_outlined)
                      : ListView.builder(
                          reverse: true,
                          padding: const EdgeInsets.all(12),
                          itemCount: reversed.length,
                          itemBuilder: (context, i) {
                            final e = reversed[i];
                            return e is ChatMessage ? _Bubble(message: e) : _OutgoingBubble(o: e as _Outgoing, onRetry: () => _send(e));
                          },
                        ),
        ),
        if (_case != null && !canWrite)
          Container(
            width: double.infinity,
            color: Brand.neutralTint,
            padding: const EdgeInsets.all(14),
            child: SafeArea(
              top: false,
              child: Text(_case!.summary.isActive ? s.readOnlyFollower : s.caseClosedReadOnly, textAlign: TextAlign.center, style: const TextStyle(color: Brand.muted)),
            ),
          )
        else if (_case != null)
          _recording ? _RecordingBar(elapsed: _recorder?.elapsed ?? Duration.zero, onDiscard: () => _stopRecording(send: false), onSend: () => _stopRecording(send: true)) : _Composer(controller: _text, onSend: _sendText, onAttach: _attach, onMic: _startRecording),
      ]),
    );
  }

  DateTime _time(Object e) => e is ChatMessage ? (e.sentAt ?? DateTime(0)) : (e as _Outgoing).createdAt.toUtc();
}

class _Composer extends StatelessWidget {
  const _Composer({required this.controller, required this.onSend, required this.onAttach, required this.onMic});
  final TextEditingController controller;
  final VoidCallback onSend;
  final VoidCallback onAttach;
  final VoidCallback onMic;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Material(
      color: Brand.white,
      elevation: 6,
      child: SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(6, 6, 6, 6),
          child: Row(children: [
            IconButton(tooltip: s.attach, onPressed: onAttach, icon: const Icon(Icons.attach_file_rounded)),
            Expanded(
              child: TextField(
                controller: controller,
                minLines: 1,
                maxLines: 4,
                maxLength: 4000,
                textInputAction: TextInputAction.send,
                onSubmitted: (_) => onSend(),
                decoration: InputDecoration(hintText: s.typeMessage, counterText: '', isDense: true),
              ),
            ),
            IconButton(tooltip: s.recordVoice, onPressed: onMic, icon: const Icon(Icons.mic_none_rounded)),
            IconButton.filled(tooltip: s.send, onPressed: onSend, icon: const Icon(Icons.send_rounded)),
          ]),
        ),
      ),
    );
  }
}

class _RecordingBar extends StatelessWidget {
  const _RecordingBar({required this.elapsed, required this.onDiscard, required this.onSend});
  final Duration elapsed;
  final VoidCallback onDiscard;
  final VoidCallback onSend;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final t = '${elapsed.inMinutes}:${(elapsed.inSeconds % 60).toString().padLeft(2, '0')}';
    return Material(
      color: Brand.emergencyTint,
      child: SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.all(8),
          child: Row(children: [
            const Icon(Icons.fiber_manual_record_rounded, color: Brand.emergency),
            const SizedBox(width: 6),
            Semantics(liveRegion: true, child: Text('${s.recording} $t', style: const TextStyle(fontWeight: FontWeight.w600, color: Brand.emergencyDark))),
            const Spacer(),
            TextButton(onPressed: onDiscard, child: Text(s.discard)),
            FilledButton.icon(onPressed: onSend, icon: const Icon(Icons.send_rounded), label: Text(s.stopAndSend)),
          ]),
        ),
      ),
    );
  }
}

class _Bubble extends StatelessWidget {
  const _Bubble({required this.message});
  final ChatMessage message;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final m = message;
    if (m.type == 'System' || m.senderKind == 'System') {
      return Center(
        child: Container(
          margin: const EdgeInsets.symmetric(vertical: 6),
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
          decoration: BoxDecoration(color: Brand.neutralTint, borderRadius: BorderRadius.circular(12)),
          child: Text(m.body ?? '', style: const TextStyle(color: Brand.muted, fontSize: 12.5)),
        ),
      );
    }
    final mine = m.isMine;
    final (IconData tick, Color tickColor, String tickLabel) = switch (m.status) {
      'Read' => (Icons.done_all_rounded, const Color(0xFF7FE0B5), s.msgRead),
      'Delivered' => (Icons.done_all_rounded, Brand.white.withValues(alpha: 0.75), s.msgDelivered),
      _ => (Icons.check_rounded, Brand.white.withValues(alpha: 0.75), s.msgSent),
    };
    final fg = mine ? Brand.white : Brand.ink;
    return Align(
      alignment: mine ? AlignmentDirectional.centerEnd : AlignmentDirectional.centerStart,
      child: ConstrainedBox(
        constraints: BoxConstraints(maxWidth: MediaQuery.sizeOf(context).width * 0.8 > 520 ? 520 : MediaQuery.sizeOf(context).width * 0.8),
        child: Container(
          margin: const EdgeInsets.symmetric(vertical: 4),
          padding: const EdgeInsets.fromLTRB(12, 8, 12, 6),
          decoration: BoxDecoration(
            color: mine ? Brand.primary : Brand.white,
            border: mine ? null : Border.all(color: Brand.line),
            borderRadius: BorderRadiusDirectional.only(
              topStart: const Radius.circular(16),
              topEnd: const Radius.circular(16),
              bottomStart: Radius.circular(mine ? 16 : 4),
              bottomEnd: Radius.circular(mine ? 4 : 16),
            ),
          ),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            if (!mine) Text(m.senderName ?? s.chatTitle, style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: Brand.secondary)),
            if (m.attachment != null) ...[
              const SizedBox(height: 4),
              if (m.type == 'Image' || m.attachment!.isImage)
                AuthImage(attachment: m.attachment!)
              else if (m.type == 'Voice' || m.attachment!.isAudio)
                Theme(data: Theme.of(context).copyWith(iconTheme: IconThemeData(color: fg)), child: VoicePlayer(attachment: m.attachment!, color: mine ? Brand.white : Brand.primary))
              else
                DocumentTheme(mine: mine, child: DocumentChip(attachment: m.attachment!)),
            ],
            if ((m.body ?? '').isNotEmpty) Padding(padding: const EdgeInsets.only(top: 2), child: SelectableText(m.body!, style: TextStyle(color: fg, height: 1.4))),
            const SizedBox(height: 2),
            Row(mainAxisSize: MainAxisSize.min, children: [
              Text(Fmt.time(m.sentAt, s), style: TextStyle(fontSize: 11, color: mine ? Brand.white.withValues(alpha: 0.75) : Brand.muted)),
              if (mine) ...[const SizedBox(width: 4), Icon(tick, size: 15, color: tickColor, semanticLabel: tickLabel)],
            ]),
          ]),
        ),
      ),
    );
  }
}

class DocumentTheme extends StatelessWidget {
  const DocumentTheme({super.key, required this.mine, required this.child});
  final bool mine;
  final Widget child;
  @override
  Widget build(BuildContext context) => Container(
        padding: const EdgeInsets.symmetric(horizontal: 8),
        decoration: BoxDecoration(color: Brand.white, borderRadius: BorderRadius.circular(10)),
        child: child,
      );
}

class _OutgoingBubble extends StatelessWidget {
  const _OutgoingBubble({required this.o, required this.onRetry});
  final _Outgoing o;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final failed = o.state == _OutState.failed;
    final label = switch (o.type) { 'Voice' => s.voiceMessage, 'Image' => s.photo, 'Document' => s.document, _ => o.body ?? '' };
    return Align(
      alignment: AlignmentDirectional.centerEnd,
      child: GestureDetector(
        onTap: failed ? onRetry : null,
        child: Container(
          margin: const EdgeInsets.symmetric(vertical: 4),
          padding: const EdgeInsets.fromLTRB(12, 8, 12, 6),
          constraints: const BoxConstraints(maxWidth: 420),
          decoration: BoxDecoration(
            color: failed ? Brand.emergencyTint : Brand.primary.withValues(alpha: 0.75),
            borderRadius: BorderRadius.circular(16),
            border: failed ? Border.all(color: Brand.emergency) : null,
          ),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            if (o.media != null && o.type == 'Image')
              ClipRRect(borderRadius: BorderRadius.circular(10), child: Image.memory(o.media!.bytes, height: 140, fit: BoxFit.cover))
            else if (o.media != null)
              Row(mainAxisSize: MainAxisSize.min, children: [
                Icon(o.type == 'Voice' ? Icons.mic_rounded : Icons.description_rounded, color: failed ? Brand.emergencyDark : Brand.white),
                const SizedBox(width: 6),
                Text(label, style: TextStyle(color: failed ? Brand.emergencyDark : Brand.white)),
              ]),
            if (o.media == null) Text(label, style: TextStyle(color: failed ? Brand.emergencyDark : Brand.white)),
            const SizedBox(height: 2),
            Row(mainAxisSize: MainAxisSize.min, children: [
              Icon(failed ? Icons.error_outline_rounded : Icons.schedule_rounded, size: 14, color: failed ? Brand.emergency : Brand.white),
              const SizedBox(width: 4),
              Text(failed ? s.failedTapRetry : s.sendingMsg, style: TextStyle(fontSize: 11, color: failed ? Brand.emergencyDark : Brand.white)),
            ]),
          ]),
        ),
      ),
    );
  }
}

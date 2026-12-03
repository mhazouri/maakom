import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../core/media/media_service.dart';
import '../../core/models/models.dart';
import '../../core/state/app_state.dart';
import '../../core/util/format.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';
import '../chat/media_widgets.dart';

/// Case documents visible to the citizen, with upload (medical reports, identity, photos, recordings).
class DocumentsScreen extends StatefulWidget {
  const DocumentsScreen({super.key, required this.caseId});
  final String caseId;

  @override
  State<DocumentsScreen> createState() => _DocumentsScreenState();
}

class _DocumentsScreenState extends State<DocumentsScreen> {
  late Future<(List<Attachment>, bool)> _future = _load();

  Future<(List<Attachment>, bool)> _load() async {
    final api = context.read<AppState>().api;
    final docs = await api.documents(widget.caseId);
    var canUpload = false;
    try {
      canUpload = CaseDetail.fromJson(await api.caseDetailRaw(widget.caseId)).can('uploadDocument');
    } catch (_) {}
    return (docs, canUpload);
  }

  Future<void> _refresh() async {
    setState(() => _future = _load());
    await _future;
  }

  Future<void> _upload() async {
    final uploaded = await showModalBottomSheet<bool>(
      context: context,
      isScrollControlled: true,
      showDragHandle: true,
      builder: (ctx) => _UploadSheet(caseId: widget.caseId),
    );
    if (uploaded == true && mounted) {
      showSnack(context, S.of(context).uploaded);
      await _refresh();
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return FutureBuilder<(List<Attachment>, bool)>(
      future: _future,
      builder: (context, snap) {
        final canUpload = snap.data?.$2 ?? false;
        return Scaffold(
          appBar: AppBar(
            title: Text(s.documentsTitle),
            leading: IconButton(icon: const BackButtonIcon(), tooltip: s.back, onPressed: () => context.canPop() ? context.pop() : context.go('/cases/${widget.caseId}')),
            actions: [IconButton(onPressed: _refresh, tooltip: s.refresh, icon: const Icon(Icons.refresh_rounded))],
          ),
          floatingActionButton: canUpload ? FloatingActionButton.extended(onPressed: _upload, icon: const Icon(Icons.upload_file_rounded), label: Text(s.upload)) : null,
          body: RefreshIndicator(
            onRefresh: _refresh,
            child: Builder(builder: (context) {
              if (snap.connectionState != ConnectionState.done) return ListView(children: [StateView.loading()]);
              if (snap.hasError) return ListView(children: [StateView.error(snap.error!, onRetry: _refresh)]);
              final docs = snap.data!.$1;
              if (docs.isEmpty) return ListView(children: [StateView.empty(s.noDocuments, icon: Icons.folder_open_rounded)]);
              return ListView.separated(
                padding: const EdgeInsets.fromLTRB(16, 16, 16, 96),
                itemCount: docs.length,
                separatorBuilder: (_, _) => const SizedBox(height: 8),
                itemBuilder: (context, i) {
                  final d = docs[i];
                  return Card(
                    child: ListTile(
                      minVerticalPadding: 12,
                      leading: Icon(d.isImage ? Icons.image_rounded : (d.isAudio ? Icons.graphic_eq_rounded : Icons.description_rounded), color: Brand.primary, size: 30),
                      title: Text(d.fileName ?? s.document, maxLines: 1, overflow: TextOverflow.ellipsis),
                      subtitle: Text([
                        s.attachmentCategory(d.category),
                        Fmt.bytes(d.sizeBytes),
                        Fmt.dateTime(d.creationTime, s),
                        if (d.uploadedByName != null) d.uploadedByName!,
                        if ((d.description ?? '').isNotEmpty) d.description!,
                      ].join(' · ')),
                      trailing: d.isAudio ? VoicePlayer(attachment: d) : IconButton(tooltip: s.open, icon: const Icon(Icons.download_rounded), onPressed: () => openAttachment(context, d)),
                      onTap: d.isAudio ? null : () => openAttachment(context, d),
                    ),
                  );
                },
              );
            }),
          ),
        );
      },
    );
  }
}

class _UploadSheet extends StatefulWidget {
  const _UploadSheet({required this.caseId});
  final String caseId;

  @override
  State<_UploadSheet> createState() => _UploadSheetState();
}

class _UploadSheetState extends State<_UploadSheet> {
  String _category = 'MedicalReport';
  final _description = TextEditingController();
  PickedMedia? _file;
  bool _busy = false;
  String? _error;

  @override
  void dispose() {
    _description.dispose();
    super.dispose();
  }

  Future<void> _pick({bool image = false}) async {
    final media = context.read<AppState>().media;
    try {
      final f = image ? await media.pickImage(camera: false) : await media.pickDocument();
      if (f != null) {
        setState(() {
          _file = f;
          _error = f.bytes.length > maxUploadBytes ? S.of(context).fileTooLarge : null;
          if (image && _category == 'MedicalReport') _category = 'Photo';
        });
      }
    } catch (e) {
      setState(() => _error = errorText(context, e));
    }
  }

  Future<void> _submit() async {
    final f = _file;
    if (f == null) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await context.read<AppState>().api.uploadDocument(widget.caseId,
          bytes: f.bytes, fileName: f.fileName, contentType: f.contentType, category: _category, description: _description.text);
      if (mounted) Navigator.pop(context, true);
    } catch (e) {
      if (mounted) {
        setState(() {
          _busy = false;
          _error = errorText(context, e);
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Padding(
      padding: EdgeInsets.fromLTRB(20, 0, 20, 20 + MediaQuery.viewInsetsOf(context).bottom),
      child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text(s.uploadDocument, style: Theme.of(context).textTheme.titleLarge),
        const SizedBox(height: 12),
        DropdownButtonFormField<String>(
          initialValue: _category,
          decoration: InputDecoration(labelText: s.categoryLabel),
          items: [for (final c in S.uploadCategories) DropdownMenuItem(value: c, child: Text(s.attachmentCategory(c)))],
          onChanged: (v) => setState(() => _category = v ?? _category),
        ),
        const SizedBox(height: 12),
        TextField(controller: _description, maxLength: 500, decoration: InputDecoration(labelText: '${s.descriptionLabel} (${s.optional})')),
        Row(children: [
          Expanded(child: OutlinedButton.icon(onPressed: _busy ? null : () => _pick(), icon: const Icon(Icons.description_rounded), label: Text(s.chooseFile))),
          const SizedBox(width: 8),
          Expanded(child: OutlinedButton.icon(onPressed: _busy ? null : () => _pick(image: true), icon: const Icon(Icons.photo_library_rounded), label: Text(s.choosePhoto))),
        ]),
        if (_file != null) Padding(padding: const EdgeInsets.only(top: 8), child: Text('${_file!.fileName} · ${Fmt.bytes(_file!.bytes.length)}')),
        if (_error != null) Padding(padding: const EdgeInsets.only(top: 8), child: Text(_error!, style: const TextStyle(color: Brand.emergencyDark))),
        const SizedBox(height: 16),
        FilledButton.icon(
          onPressed: _busy || _file == null || _file!.bytes.length > maxUploadBytes ? null : _submit,
          icon: _busy ? const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2)) : const Icon(Icons.cloud_upload_rounded),
          label: Text(s.upload),
        ),
      ]),
    );
  }
}

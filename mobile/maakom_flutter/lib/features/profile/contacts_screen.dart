import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/state/app_state.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

/// Emergency contacts (CRUD).
class ContactsScreen extends StatefulWidget {
  const ContactsScreen({super.key});

  @override
  State<ContactsScreen> createState() => _ContactsScreenState();
}

class _ContactsScreenState extends State<ContactsScreen> {
  bool _loading = true;
  Object? _error;

  @override
  void initState() {
    super.initState();
    _reload();
  }

  Future<void> _reload() async {
    final app = context.read<AppState>();
    setState(() => _loading = true);
    try {
      app.setProfile(await app.api.profile());
      _error = null;
    } catch (e) {
      _error = e;
    }
    if (mounted) setState(() => _loading = false);
  }

  Future<void> _edit([EmergencyContact? c]) async {
    final saved = await showModalBottomSheet<bool>(context: context, isScrollControlled: true, showDragHandle: true, builder: (_) => _ContactSheet(existing: c));
    if (saved == true) await _reload();
  }

  Future<void> _delete(EmergencyContact c) async {
    final s = S.of(context);
    if (!await confirmDialog(context, title: s.deleteConfirm, body: c.name, destructive: true, confirmLabel: s.delete)) return;
    if (!mounted) return;
    try {
      await context.read<AppState>().api.deleteContact(c.id);
      await _reload();
    } catch (e) {
      if (mounted) showSnack(context, errorText(context, e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final p = context.watch<AppState>().profile;
    return Scaffold(
      appBar: AppBar(title: Text(s.contactsTitle)),
      floatingActionButton: FloatingActionButton.extended(onPressed: () => _edit(), icon: const Icon(Icons.add_ic_call_rounded), label: Text(s.addContact)),
      body: p == null
          ? (_error != null ? StateView.error(_error!, onRetry: _reload) : StateView.loading())
          : RefreshIndicator(
              onRefresh: _reload,
              child: ListView(padding: const EdgeInsets.fromLTRB(16, 16, 16, 96), children: [
                if (_loading) const LinearProgressIndicator(),
                if (p.emergencyContacts.isEmpty) StateView.empty(s.noContacts, icon: Icons.contact_phone_outlined),
                for (final c in p.emergencyContacts)
                  Padding(
                    padding: const EdgeInsets.only(bottom: 10),
                    child: Card(
                      child: ListTile(
                        minVerticalPadding: 12,
                        leading: Icon(c.isPrimary ? Icons.star_rounded : Icons.person_rounded, color: c.isPrimary ? Brand.gold : Brand.primary),
                        title: Text(c.name ?? '—', style: const TextStyle(fontWeight: FontWeight.w700)),
                        subtitle: Text('${c.relationship ?? ''} · ${c.phoneNumber ?? ''}${c.isPrimary ? ' · ${s.primary}' : ''}'),
                        trailing: Row(mainAxisSize: MainAxisSize.min, children: [
                          IconButton(tooltip: s.edit, onPressed: () => _edit(c), icon: const Icon(Icons.edit_rounded)),
                          IconButton(tooltip: s.delete, onPressed: () => _delete(c), icon: const Icon(Icons.delete_outline_rounded, color: Brand.emergency)),
                        ]),
                      ),
                    ),
                  ),
              ]),
            ),
    );
  }
}

class _ContactSheet extends StatefulWidget {
  const _ContactSheet({this.existing});
  final EmergencyContact? existing;
  @override
  State<_ContactSheet> createState() => _ContactSheetState();
}

class _ContactSheetState extends State<_ContactSheet> {
  final _form = GlobalKey<FormState>();
  late final _name = TextEditingController(text: widget.existing?.name ?? '');
  late final _rel = TextEditingController(text: widget.existing?.relationship ?? '');
  late final _phone = TextEditingController(text: widget.existing?.phoneNumber ?? '');
  late bool _primary = widget.existing?.isPrimary ?? false;
  bool _busy = false;
  String? _error;

  @override
  void dispose() {
    _name.dispose();
    _rel.dispose();
    _phone.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    if (!_form.currentState!.validate()) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    final api = context.read<AppState>().api;
    final body = {'name': _name.text.trim(), 'relationship': _rel.text.trim(), 'phoneNumber': _phone.text.trim(), 'isPrimary': _primary};
    try {
      if (widget.existing == null) {
        await api.createContact(body);
      } else {
        await api.updateContact(widget.existing!.id, body);
      }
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
    String? req(String? v) => (v ?? '').trim().isEmpty ? s.required : null;
    return Padding(
      padding: EdgeInsets.fromLTRB(20, 0, 20, 20 + MediaQuery.viewInsetsOf(context).bottom),
      child: Form(
        key: _form,
        child: SingleChildScrollView(
          child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Text(widget.existing == null ? s.addContact : s.editContact, style: Theme.of(context).textTheme.titleLarge),
            const SizedBox(height: 12),
            TextFormField(controller: _name, maxLength: 128, decoration: InputDecoration(labelText: s.name), validator: req),
            TextFormField(controller: _rel, maxLength: 64, decoration: InputDecoration(labelText: s.relationship), validator: req),
            TextFormField(
              controller: _phone,
              maxLength: 32,
              keyboardType: TextInputType.phone,
              textDirection: TextDirection.ltr,
              decoration: InputDecoration(labelText: s.phoneNumber),
              validator: req,
            ),
            SwitchListTile(contentPadding: EdgeInsets.zero, value: _primary, onChanged: (v) => setState(() => _primary = v), title: Text(s.primary)),
            if (_error != null) Padding(padding: const EdgeInsets.only(bottom: 8), child: Text(_error!, style: const TextStyle(color: Brand.emergencyDark))),
            FilledButton(onPressed: _busy ? null : _save, child: _busy ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2)) : Text(s.save)),
          ]),
        ),
      ),
    );
  }
}

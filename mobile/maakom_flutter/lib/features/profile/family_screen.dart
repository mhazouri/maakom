import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/state/app_state.dart';
import '../../core/util/format.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

/// Family members / dependents (CRUD) incl. the "can follow my cases" authorisation, and the people this citizen follows.
class FamilyScreen extends StatefulWidget {
  const FamilyScreen({super.key});

  @override
  State<FamilyScreen> createState() => _FamilyScreenState();
}

class _FamilyScreenState extends State<FamilyScreen> {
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

  Future<void> _edit([Dependent? d]) async {
    final saved = await showModalBottomSheet<bool>(context: context, isScrollControlled: true, showDragHandle: true, builder: (_) => _DependentSheet(existing: d));
    if (saved == true) await _reload();
  }

  Future<void> _delete(Dependent d) async {
    final s = S.of(context);
    if (!await confirmDialog(context, title: s.deleteConfirm, body: d.name(s.ar), destructive: true, confirmLabel: s.delete)) return;
    if (!mounted) return;
    try {
      await context.read<AppState>().api.deleteDependent(d.id);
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
      appBar: AppBar(title: Text(s.familyTitle)),
      floatingActionButton: FloatingActionButton.extended(onPressed: () => _edit(), icon: const Icon(Icons.person_add_alt_1_rounded), label: Text(s.addFamilyMember)),
      body: p == null
          ? (_error != null ? StateView.error(_error!, onRetry: _reload) : StateView.loading())
          : RefreshIndicator(
              onRefresh: _reload,
              child: ListView(padding: const EdgeInsets.fromLTRB(16, 16, 16, 96), children: [
                if (_loading) const LinearProgressIndicator(),
                if (p.dependents.isEmpty) StateView.empty(s.noDependents, icon: Icons.family_restroom_rounded),
                for (final d in p.dependents)
                  Padding(
                    padding: const EdgeInsets.only(bottom: 10),
                    child: Card(
                      child: Padding(
                        padding: const EdgeInsets.all(12),
                        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                          Row(children: [
                            CircleAvatar(backgroundColor: Brand.primaryTint, child: Text(d.name(s.ar).isEmpty ? '?' : d.name(s.ar).characters.first, style: const TextStyle(color: Brand.primary))),
                            const SizedBox(width: 12),
                            Expanded(
                              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                                Text(d.name(s.ar), style: const TextStyle(fontWeight: FontWeight.w700)),
                                Text('${s.relation(d.relationship)}${d.dateOfBirth == null ? '' : ' · ${Fmt.date(d.dateOfBirth, s)}'}', style: const TextStyle(color: Brand.muted)),
                              ]),
                            ),
                            IconButton(tooltip: s.edit, onPressed: () => _edit(d), icon: const Icon(Icons.edit_rounded)),
                            IconButton(tooltip: s.delete, onPressed: () => _delete(d), icon: const Icon(Icons.delete_outline_rounded, color: Brand.emergency)),
                          ]),
                          const SizedBox(height: 6),
                          Wrap(spacing: 6, runSpacing: 6, children: [
                            StatusChip(
                              label: d.canFollowCases ? s.canFollow : '${s.canFollow}: ${s.no}',
                              color: d.canFollowCases ? Brand.secondary : Brand.neutral,
                              icon: d.canFollowCases ? Icons.visibility_rounded : Icons.visibility_off_rounded,
                            ),
                            if (d.hasAccount) StatusChip(label: s.hasAccount, color: Brand.info, icon: Icons.phone_iphone_rounded),
                          ]),
                        ]),
                      ),
                    ),
                  ),
                if (p.followedCitizens.isNotEmpty) ...[
                  const SizedBox(height: 12),
                  SectionCard(
                    title: s.youFollow,
                    icon: Icons.visibility_rounded,
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(s.youFollowHint, style: const TextStyle(color: Brand.muted)),
                      for (final f in p.followedCitizens)
                        ListTile(contentPadding: EdgeInsets.zero, leading: const Icon(Icons.person_pin_rounded), title: Text(f.name(s.ar)), subtitle: f.relationship == null ? null : Text(f.relationship!)),
                    ]),
                  ),
                ],
              ]),
            ),
    );
  }
}

class _DependentSheet extends StatefulWidget {
  const _DependentSheet({this.existing});
  final Dependent? existing;
  @override
  State<_DependentSheet> createState() => _DependentSheetState();
}

class _DependentSheetState extends State<_DependentSheet> {
  final _form = GlobalKey<FormState>();
  late final _en = TextEditingController(text: widget.existing?.fullNameEn ?? '');
  late final _ar = TextEditingController(text: widget.existing?.fullNameAr ?? '');
  final _nid = TextEditingController();
  late String _relationship = widget.existing?.relationship ?? 'Spouse';
  late DateTime? _dob = widget.existing?.dateOfBirth;
  late bool _canFollow = widget.existing?.canFollowCases ?? false;
  bool _busy = false;
  String? _error;

  @override
  void dispose() {
    _en.dispose();
    _ar.dispose();
    _nid.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    if (!_form.currentState!.validate()) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    final api = context.read<AppState>().api;
    final body = {
      'fullNameEn': _en.text.trim(),
      'fullNameAr': _ar.text.trim(),
      'relationship': _relationship,
      'dateOfBirth': _dob == null ? null : '${_dob!.year.toString().padLeft(4, '0')}-${_dob!.month.toString().padLeft(2, '0')}-${_dob!.day.toString().padLeft(2, '0')}',
      'nationalId': _nid.text.trim().isEmpty ? null : _nid.text.trim(),
      'canFollowCases': _canFollow,
    };
    try {
      if (widget.existing == null) {
        await api.createDependent(body);
      } else {
        await api.updateDependent(widget.existing!.id, body);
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
    return Padding(
      padding: EdgeInsets.fromLTRB(20, 0, 20, 20 + MediaQuery.viewInsetsOf(context).bottom),
      child: Form(
        key: _form,
        child: SingleChildScrollView(
          child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Text(widget.existing == null ? s.addFamilyMember : s.editFamilyMember, style: Theme.of(context).textTheme.titleLarge),
            const SizedBox(height: 12),
            TextFormField(controller: _ar, maxLength: 128, decoration: InputDecoration(labelText: s.nameAr), validator: (v) => (v ?? '').trim().isEmpty ? s.required : null),
            TextFormField(
              controller: _en,
              maxLength: 128,
              textDirection: TextDirection.ltr,
              decoration: InputDecoration(labelText: s.nameEn),
              validator: (v) => (v ?? '').trim().isEmpty ? s.required : null,
            ),
            DropdownButtonFormField<String>(
              initialValue: _relationship,
              decoration: InputDecoration(labelText: s.relationship),
              items: [for (final r in S.relationships) DropdownMenuItem(value: r, child: Text(s.relation(r)))],
              onChanged: (v) => setState(() => _relationship = v ?? _relationship),
            ),
            ListTile(
              contentPadding: EdgeInsets.zero,
              leading: const Icon(Icons.cake_rounded),
              title: Text('${s.dateOfBirth} (${s.optional})'),
              subtitle: Text(_dob == null ? '—' : Fmt.date(_dob, s)),
              onTap: () async {
                final d = await showDatePicker(context: context, initialDate: _dob ?? DateTime(1990), firstDate: DateTime(1900), lastDate: DateTime.now());
                if (d != null) setState(() => _dob = d);
              },
            ),
            if (widget.existing == null)
              TextFormField(
                controller: _nid,
                maxLength: 10,
                keyboardType: TextInputType.number,
                textDirection: TextDirection.ltr,
                decoration: InputDecoration(labelText: s.nationalIdOptional),
                validator: (v) => (v ?? '').trim().isEmpty || RegExp(r'^\d{10}$').hasMatch(v!.trim()) ? null : s.nationalIdOptional,
              ),
            SwitchListTile(
              contentPadding: EdgeInsets.zero,
              value: _canFollow,
              onChanged: (v) => setState(() => _canFollow = v),
              title: Text(s.canFollow),
              subtitle: Text(s.canFollowHint),
            ),
            if (_error != null) Padding(padding: const EdgeInsets.only(bottom: 8), child: Text(_error!, style: const TextStyle(color: Brand.emergencyDark))),
            FilledButton(onPressed: _busy ? null : _save, child: _busy ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2)) : Text(s.save)),
          ]),
        ),
      ),
    );
  }
}

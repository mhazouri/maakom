import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/state/app_state.dart';
import '../../core/util/format.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

const bloodTypes = ['A+', 'A-', 'B+', 'B-', 'AB+', 'AB-', 'O+', 'O-'];

/// Profile: identity (read-only, from the national identity provider – simulated), contact and medical information.
class ProfileScreen extends StatefulWidget {
  const ProfileScreen({super.key});

  @override
  State<ProfileScreen> createState() => _ProfileScreenState();
}

class _ProfileScreenState extends State<ProfileScreen> {
  final _form = GlobalKey<FormState>();
  final _phone = TextEditingController();
  final _email = TextEditingController();
  final _notes = TextEditingController();
  String? _blood;
  String? _lang;
  bool _busy = false;
  bool _initialised = false;
  Object? _error;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    final app = context.read<AppState>();
    try {
      final p = await app.api.profile();
      app.setProfile(p);
      _fill(p);
    } catch (e) {
      if (app.profile != null) {
        _fill(app.profile!);
      } else if (mounted) {
        setState(() => _error = e);
      }
    }
  }

  void _fill(CitizenProfile p) {
    if (!mounted) return;
    setState(() {
      _phone.text = p.phoneNumber ?? '';
      _email.text = p.email ?? '';
      _notes.text = p.medicalNotes ?? '';
      _blood = bloodTypes.contains(p.bloodType) ? p.bloodType : null;
      _lang = (p.preferredLanguage == 'en' || p.preferredLanguage == 'ar') ? p.preferredLanguage : null;
      _initialised = true;
      _error = null;
    });
  }

  @override
  void dispose() {
    _phone.dispose();
    _email.dispose();
    _notes.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    if (!_form.currentState!.validate()) return;
    final s = S.of(context);
    final app = context.read<AppState>();
    setState(() => _busy = true);
    try {
      final p = await app.api.updateProfile(phoneNumber: _phone.text.trim(), email: _email.text.trim(), preferredLanguage: _lang, bloodType: _blood, medicalNotes: _notes.text.trim());
      app.setProfile(p);
      if (mounted) showSnack(context, s.saved);
    } catch (e) {
      if (mounted) showSnack(context, errorText(context, e), error: true);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final p = context.watch<AppState>().profile;
    return Scaffold(
      appBar: AppBar(title: Text(s.profileTitle)),
      body: !_initialised || p == null
          ? (_error != null ? StateView.error(_error!, onRetry: _load) : StateView.loading())
          : Form(
              key: _form,
              child: ListView(padding: const EdgeInsets.all(16), children: [
                Center(
                  child: ConstrainedBox(
                    constraints: const BoxConstraints(maxWidth: 680),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                      SectionCard(
                        title: s.personalInfo,
                        icon: Icons.badge_rounded,
                        trailing: p.identityVerified ? StatusChip(label: s.identityVerified, color: Brand.secondary, icon: Icons.verified_rounded) : null,
                        child: Column(children: [
                          InfoRow(label: s.name, value: p.name(s.ar), icon: Icons.person_rounded),
                          InfoRow(label: s.nationalId, value: p.nationalIdMasked, icon: Icons.credit_card_rounded),
                          InfoRow(label: s.dateOfBirth, value: Fmt.date(p.dateOfBirth, s), icon: Icons.cake_rounded),
                          InfoRow(label: s.passport, value: p.passportNumber, icon: Icons.menu_book_rounded),
                          if (p.identityVerificationProvider != null) InfoRow(label: s.identityVerified, value: p.identityVerificationProvider, icon: Icons.fingerprint_rounded),
                          if (p.isSynthetic) Align(alignment: AlignmentDirectional.centerStart, child: StatusChip(label: s.syntheticProfile, color: Brand.warningText)),
                        ]),
                      ),
                      const SizedBox(height: 12),
                      SectionCard(
                        title: s.contactInfo,
                        icon: Icons.contact_phone_rounded,
                        child: Column(children: [
                          TextFormField(
                            controller: _phone,
                            keyboardType: TextInputType.phone,
                            maxLength: 32,
                            decoration: InputDecoration(labelText: s.phoneNumber, prefixIcon: const Icon(Icons.phone_rounded)),
                          ),
                          TextFormField(
                            controller: _email,
                            keyboardType: TextInputType.emailAddress,
                            maxLength: 256,
                            validator: (v) => (v ?? '').trim().isEmpty || RegExp(r'^[^@\s]+@[^@\s]+\.[^@\s]+$').hasMatch(v!.trim()) ? null : s.email,
                            decoration: InputDecoration(labelText: s.email, prefixIcon: const Icon(Icons.email_rounded)),
                          ),
                          DropdownButtonFormField<String?>(
                            initialValue: _lang,
                            decoration: InputDecoration(labelText: s.preferredLanguage, prefixIcon: const Icon(Icons.translate_rounded)),
                            items: [DropdownMenuItem(value: 'ar', child: Text(s.arabic)), DropdownMenuItem(value: 'en', child: Text(s.english))],
                            onChanged: (v) => setState(() => _lang = v),
                          ),
                        ]),
                      ),
                      const SizedBox(height: 12),
                      SectionCard(
                        title: s.medicalInfo,
                        icon: Icons.medical_information_rounded,
                        child: Column(children: [
                          DropdownButtonFormField<String?>(
                            initialValue: _blood,
                            decoration: InputDecoration(labelText: s.bloodType, prefixIcon: const Icon(Icons.bloodtype_rounded)),
                            items: [
                              DropdownMenuItem(value: null, child: Text(s.notAvailable)),
                              for (final b in bloodTypes) DropdownMenuItem(value: b, child: Text(b, textDirection: TextDirection.ltr)),
                            ],
                            onChanged: (v) => setState(() => _blood = v),
                          ),
                          const SizedBox(height: 12),
                          TextFormField(
                            controller: _notes,
                            maxLength: 1000,
                            minLines: 2,
                            maxLines: 5,
                            decoration: InputDecoration(labelText: s.medicalNotes, alignLabelWithHint: true),
                          ),
                        ]),
                      ),
                      const SizedBox(height: 16),
                      FilledButton.icon(
                        onPressed: _busy ? null : _save,
                        icon: _busy ? const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2)) : const Icon(Icons.save_rounded),
                        label: Text(s.save),
                      ),
                    ]),
                  ),
                ),
              ]),
            ),
    );
  }
}

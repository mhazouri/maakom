import 'package:flutter/widgets.dart';

import '../theme/app_theme.dart';

/// Typed bilingual strings. Arabic is the default language; every entry carries both languages side by side so
/// translations cannot drift apart. Use `S.of(context)`.
class S {
  const S(this.ar);
  final bool ar;

  static S of(BuildContext context) => S(Localizations.localeOf(context).languageCode == 'ar');
  static const locales = [Locale('ar'), Locale('en')];

  String t(String en, String arabic) => ar ? arabic : en;
  String get lang => ar ? 'ar' : 'en';

  // ---------------------------------------------------------------- brand & general
  String get appName => t(Brand.nameEn, Brand.nameAr);
  String get tagline => t('With you, wherever you are.', 'معك أينما كنت');
  String get demoBanner => t('Demonstration – synthetic data', 'بيئة تجريبية – بيانات افتراضية');
  String get demoBannerLong => t('Demonstration environment with synthetic data. Not an operational service and not endorsed by any authority.',
      'بيئة تجريبية ببيانات افتراضية. ليست خدمة تشغيلية ولا تمثل اعتماداً من أي جهة رسمية.');
  String get loading => t('Loading…', 'جارٍ التحميل…');
  String get retry => t('Try again', 'إعادة المحاولة');
  String get cancel => t('Cancel', 'إلغاء');
  String get close => t('Close', 'إغلاق');
  String get save => t('Save', 'حفظ');
  String get saved => t('Saved', 'تم الحفظ');
  String get delete => t('Delete', 'حذف');
  String get edit => t('Edit', 'تعديل');
  String get add => t('Add', 'إضافة');
  String get confirm => t('Confirm', 'تأكيد');
  String get continueLabel => t('Continue', 'متابعة');
  String get back => t('Back', 'رجوع');
  String get next => t('Next', 'التالي');
  String get skip => t('Skip', 'تخطي');
  String get done => t('Done', 'تم');
  String get yes => t('Yes', 'نعم');
  String get no => t('No', 'لا');
  String get optional => t('Optional', 'اختياري');
  String get required => t('Required', 'مطلوب');
  String get notAvailable => t('Not available', 'غير متوفر');
  String get none => t('None', 'لا يوجد');
  String get errorTitle => t('Something went wrong', 'حدث خطأ');
  String get emptyTitle => t('Nothing here yet', 'لا يوجد شيء بعد');
  String get offlineCached => t('Offline – showing the last saved copy', 'غير متصل – تُعرض آخر نسخة محفوظة');
  String savedAt(String when) => t('Saved $when', 'محفوظة $when');
  String get refresh => t('Refresh', 'تحديث');
  String get language => t('Language', 'اللغة');
  String get arabic => 'العربية';
  String get english => 'English';
  String get switchLanguage => t('العربية', 'English');
  String get call => t('Call', 'اتصال');
  String get copy => t('Copy', 'نسخ');
  String get copied => t('Copied', 'تم النسخ');
  String get openInMaps => t('Open in maps', 'فتح في الخرائط');
  String get fictionalData => t('Fictional – demonstration data', 'افتراضي – بيانات تجريبية');
  String get liveConnected => t('Live updates on', 'التحديثات المباشرة مفعّلة');
  String get liveReconnecting => t('Reconnecting live updates…', 'جارٍ إعادة الاتصال بالتحديثات المباشرة…');
  String get liveOffline => t('Live updates paused', 'التحديثات المباشرة متوقفة');

  // ---------------------------------------------------------------- demo call dialog
  String get callsDisabledTitle => t('Calls are disabled in the demonstration', 'الاتصال معطّل في النسخة التجريبية');
  String callsDisabledBody(String number) => t(
      'In a real emergency you would now dial $number. This demonstration never places phone calls.',
      'في حالة طوارئ حقيقية ستتصل الآن بالرقم $number. هذه النسخة التجريبية لا تُجري أي مكالمات.');

  // ---------------------------------------------------------------- onboarding
  String get chooseLanguage => t('Choose your language', 'اختر لغتك');
  String get chooseLanguageHint => t('You can change it at any time from settings.', 'يمكنك تغييرها في أي وقت من الإعدادات.');
  String get onb1Title => t('Emergency help abroad', 'مساعدة طارئة خارج المملكة');
  String get onb1Body => t(
      'Request medical help from the ${Brand.nameEn} operations centre in seconds, wherever you travel. Your request, location and updates stay together in one place.',
      'اطلب المساعدة الطبية من مركز عمليات معكم خلال ثوانٍ أينما سافرت، مع حفظ طلبك وموقعك وتحديثاته في مكان واحد.');
  String get onb2Title => t('Coverage starts when you depart', 'التغطية تبدأ عند مغادرتك');
  String get onb2Body => t(
      'In this demonstration your emergency travel medical coverage is activated automatically when a departure from the Kingdom is recorded, and ends on your return.',
      'في هذه النسخة التجريبية تُفعَّل تغطيتك الطبية للطوارئ تلقائياً عند تسجيل مغادرتك المملكة، وتنتهي عند عودتك.');
  String get onb3Title => t('SOS does not send an ambulance', 'زر الطوارئ لا يرسل سيارة إسعاف');
  String get onb3Body => t(
      '${Brand.nameEn} coordinates care, insurance and evacuation. If your life is in danger, always call local emergency services first.',
      'معكم تنسّق الرعاية والتأمين والإخلاء الطبي. إذا كانت حياتك في خطر اتصل دائماً بخدمات الطوارئ المحلية أولاً.');
  String get getStarted => t('Get started', 'ابدأ الآن');
  String get privacyTitle => t('Privacy & permissions', 'الخصوصية والأذونات');
  String get privacyIntro => t('You decide what ${Brand.nameEn} may use. You can change these choices later in Settings.',
      'أنت من يقرر ما يمكن لمعكم استخدامه. يمكنك تغيير هذه الخيارات لاحقاً من الإعدادات.');
  String get permLocationTitle => t('Location', 'الموقع');
  String get permLocationBody => t('Used only when you send an emergency request (default). You can also allow sharing during an active case, or never share it.',
      'يُستخدم فقط عند إرسال طلب طارئ (الإعداد الافتراضي). يمكنك أيضاً السماح بالمشاركة أثناء الحالة النشطة أو عدم المشاركة إطلاقاً.');
  String get permNotificationsTitle => t('Notifications', 'الإشعارات');
  String get permNotificationsBody => t(
      'Case updates and messages appear live inside the app and in your inbox. Push notifications are not configured in this demonstration.',
      'تظهر تحديثات الحالة والرسائل مباشرة داخل التطبيق وفي صندوق الإشعارات. الإشعارات الفورية غير مفعّلة في هذه النسخة التجريبية.');
  String get permMicrophoneTitle => t('Microphone', 'الميكروفون');
  String get permMicrophoneBody => t('Asked only when you record a voice message for the operations centre.', 'يُطلب فقط عند تسجيل رسالة صوتية لمركز العمليات.');
  String get allowLocationNow => t('Allow location access now', 'السماح بالوصول إلى الموقع الآن');
  String get permissionGranted => t('Permission granted', 'تم منح الإذن');
  String get permissionDenied => t('Permission not granted', 'لم يتم منح الإذن');
  String get iUnderstand => t('I understand – continue', 'فهمت – متابعة');

  // ---------------------------------------------------------------- sign-in
  String get signIn => t('Sign in', 'تسجيل الدخول');
  String get signInTitle => t('Sign in to ${Brand.nameEn}', 'تسجيل الدخول إلى معكم');
  String get signInBody => t(
      'You will continue on the secure ${Brand.nameEn} sign-in page. Two methods are available there:',
      'ستنتقل إلى صفحة الدخول الآمنة لمعكم. تتوفر فيها طريقتان:');
  String get signInMethodPassword => t('Username and password', 'اسم المستخدم وكلمة المرور');
  String get signInMethodNafath => t('National ID (Nafath – simulated)', 'الهوية الوطنية (نفاذ – محاكاة)');
  String get signInDemoAccounts => t('Demonstration accounts: citizen.demo, citizen.france, citizen.uk, citizen.family … (password shown on the sign-in page of the demo environment).',
      'حسابات تجريبية: citizen.demo و citizen.france و citizen.uk و citizen.family … (كلمة المرور معروضة في صفحة الدخول للبيئة التجريبية).');
  String get signingIn => t('Signing in…', 'جارٍ تسجيل الدخول…');
  String get signInFailed => t('Sign-in did not complete', 'لم يكتمل تسجيل الدخول');
  String get signOut => t('Sign out', 'تسجيل الخروج');
  String get signOutConfirm => t('Sign out of ${Brand.nameEn} on this device?', 'تسجيل الخروج من معكم على هذا الجهاز؟');
  String get sessionExpired => t('Your session has ended. Please sign in again.', 'انتهت جلستك. يرجى تسجيل الدخول مجدداً.');
  String get notCitizenAccount => t('This app is for citizens. Please use a citizen account.', 'هذا التطبيق مخصص للمواطنين. يرجى استخدام حساب مواطن.');

  // ---------------------------------------------------------------- navigation
  String get navHome => t('Home', 'الرئيسية');
  String get navCases => t('My cases', 'حالاتي');
  String get navInbox => t('Inbox', 'الإشعارات');
  String get navMore => t('More', 'المزيد');

  // ---------------------------------------------------------------- home
  String greeting(String name) {
    final h = DateTime.now().hour;
    if (ar) return h < 12 ? 'صباح الخير، $name' : 'مساء الخير، $name';
    return h < 12 ? 'Good morning, $name' : (h < 18 ? 'Good afternoon, $name' : 'Good evening, $name');
  }

  String currentlyIn(String country) => t('Currently in $country', 'أنت حالياً في $country');
  String get inKingdom => t('No trip abroad recorded', 'لا توجد رحلة خارج المملكة مسجّلة');
  String since(String date) => t('since $date', 'منذ $date');
  String get sosButton => t('SOS', 'طوارئ');
  String get sosButtonSub => t('Request emergency help', 'اطلب مساعدة طارئة');
  String get sosSemantics => t('SOS – request emergency medical help from ${Brand.nameEn}', 'زر الطوارئ – اطلب مساعدة طبية طارئة من معكم');
  String get activeCase => t('Active emergency case', 'حالة طارئة نشطة');
  String get openCase => t('Open case', 'فتح الحالة');
  String lastUpdate(String when) => t('Updated $when', 'آخر تحديث $when');
  String localEmergency(String number) => t('Local emergency $number', 'الطوارئ المحلية $number');
  String get quickLinks => t('Services', 'الخدمات');
  String get nearbyHospitals => t('Nearby hospitals', 'المستشفيات القريبة');
  String get embassies => t('Embassies & consulates', 'السفارات والقنصليات');
  String get benefits => t('Benefits & exclusions', 'المزايا والاستثناءات');
  String get emergencyNumbers => t('Emergency numbers', 'أرقام الطوارئ');
  String get safetyTips => t('Safety & FAQ', 'نصائح السلامة والأسئلة');
  String get registerTrip => t('Register a trip', 'تسجيل رحلة');
  String get extraInsurance => t('Extra travel insurance', 'تأمين سفر إضافي');
  String get embassyNearYou => t('Embassy in your country', 'السفارة في البلد الحالي');

  // ---------------------------------------------------------------- insurance
  String get insuranceCard => t('Insurance card', 'بطاقة التأمين');
  String get digitalCard => t('Digital insurance card', 'بطاقة التأمين الرقمية');
  String get certificate => t('Certificate no.', 'رقم الشهادة');
  String get policy => t('Policy', 'الوثيقة');
  String get insurer => t('Insurer', 'شركة التأمين');
  String get insurerPhone => t('Insurer phone', 'هاتف شركة التأمين');
  String get validity => t('Validity', 'الصلاحية');
  String get validFrom => t('Valid from', 'سارية من');
  String get validTo => t('Valid to', 'سارية حتى');
  String get untilReturn => t('Until return to the Kingdom', 'حتى العودة إلى المملكة');
  String get destination => t('Destination', 'الوجهة');
  String get insuredPerson => t('Insured person', 'المؤمَّن له');
  String get nationalId => t('National ID', 'رقم الهوية');
  String get overallLimit => t('Overall limit', 'الحد الأقصى للتغطية');
  String get tapToFlip => t('Tap to flip', 'اضغط لقلب البطاقة');
  String get insuranceInactiveHint => t('Coverage activates automatically when your departure from the Kingdom is recorded (demonstration).',
      'تُفعّل التغطية تلقائياً عند تسجيل مغادرتك المملكة (نسخة تجريبية).');
  String get insurancePendingHint => t('Your coverage is being verified. You can still request emergency help.', 'جارٍ التحقق من تغطيتك. لا يزال بإمكانك طلب المساعدة الطارئة.');
  String get policyDisclaimer => t('Demonstration policy – not an approved national insurance.', 'وثيقة تجريبية – ليست تأميناً وطنياً معتمداً.');
  String get benefitsTitle => t('Benefits', 'المزايا');
  String get exclusionsTitle => t('Exclusions', 'الاستثناءات');
  String get noPolicy => t('No policy is linked to your account yet.', 'لا توجد وثيقة مرتبطة بحسابك بعد.');
  String limit(String v) => t('Limit $v', 'الحد $v');
  String maxTripDays(int d) => t('Maximum trip length: $d days', 'أقصى مدة للرحلة: $d يوماً');
  String get endsOnReturn => t('Coverage ends when you return to the Kingdom', 'تنتهي التغطية عند عودتك إلى المملكة');
  String coverageStatus(String s) => switch (s) {
        'Active' => t('Active', 'سارية'),
        'PendingVerification' => t('Pending verification', 'قيد التحقق'),
        'Expired' => t('Expired', 'منتهية'),
        'Terminated' => t('Terminated', 'ملغاة'),
        _ => t('Inactive', 'غير مفعّلة'),
      };

  // ---------------------------------------------------------------- SOS
  String get sosTitle => t('Emergency request', 'طلب مساعدة طارئة');
  String lifeDangerGuidance(String number) => t(
      'If your life is in danger, call local emergency services on $number first. ${Brand.nameEn} does not dispatch ambulances.',
      'إذا كانت حياتك في خطر، اتصل أولاً بخدمات الطوارئ المحلية على الرقم $number. منصة معكم لا ترسل سيارات الإسعاف.');
  String callLocal(String number) => t('Call $number', 'اتصل بـ $number');
  String get lifeThreatening => t('This is life-threatening', 'الحالة تهدد الحياة');
  String get lifeThreateningHint => t('Marks your request as critical for the operations centre.', 'يجعل طلبك حرجاً لدى مركز العمليات.');
  String get whatHappened => t('What happened?', 'ماذا حدث؟');
  String get whoNeedsHelp => t('Who needs help?', 'من يحتاج المساعدة؟');
  String get me => t('Me', 'أنا');
  String get descriptionOptional => t('Describe the situation (optional)', 'صف الحالة (اختياري)');
  String get yourLocation => t('Your location', 'موقعك');
  String get locationCapturing => t('Getting your location…', 'جارٍ تحديد موقعك…');
  String locationCaptured(String acc) => t('Location captured (±$acc m)', 'تم تحديد الموقع (±$acc م)');
  String get locationDisabledPref => t('Location sharing is set to "Never". Describe where you are instead.', 'مشاركة الموقع مضبوطة على "أبداً". صف مكانك بدلاً من ذلك.');
  String get locationUnavailable => t('Location unavailable. Describe where you are.', 'تعذّر تحديد الموقع. صف مكانك.');
  String get locationDenied => t('Location permission was not granted. Describe where you are.', 'لم يتم منح إذن الموقع. صف مكانك.');
  String get locationServiceOff => t('Location services are switched off. Describe where you are.', 'خدمات الموقع متوقفة. صف مكانك.');
  String get manualLocation => t('Where are you? (address, landmark, hotel)', 'أين أنت؟ (عنوان، معلم، فندق)');
  String get retryLocation => t('Try location again', 'إعادة تحديد الموقع');
  String get moreDetails => t('More details (optional)', 'تفاصيل إضافية (اختياري)');
  String get hospitalNameOptional => t('Hospital you are at or heading to', 'المستشفى الموجود فيه أو المتجه إليه');
  String get alternativePhone => t('Alternative phone number', 'رقم هاتف بديل');
  String get sendSos => t('Send emergency request', 'إرسال طلب الطوارئ');
  String get confirmSosTitle => t('Send the emergency request now?', 'إرسال طلب الطوارئ الآن؟');
  String get confirmSosBody => t('The ${Brand.nameEn} operations centre will be alerted. Remember: no ambulance is dispatched by ${Brand.nameEn}.',
      'سيتم تنبيه مركز عمليات معكم. تذكّر: معكم لا ترسل سيارات الإسعاف.');
  String get confirmSend => t('Yes, send now', 'نعم، أرسل الآن');
  String get sosPendingTitle => t('Saved on this device', 'محفوظ على هذا الجهاز');
  String get sosPendingBody => t('NOT yet received by the operations centre. It will be sent as soon as a connection is available.',
      'لم يستلمه مركز العمليات بعد. سيتم إرساله فور توفر الاتصال.');
  String get sosSendingTitle => t('Sending…', 'جارٍ الإرسال…');
  String get sosSendingBody => t('Contacting the ${Brand.nameEn} operations centre. Not yet confirmed.', 'جارٍ التواصل مع مركز عمليات معكم. لم يتم التأكيد بعد.');
  String get sosFailedTitle => t('Failed – will retry', 'فشل الإرسال – ستتم إعادة المحاولة');
  String sosFailedBody(int attempts, String next) => t('Attempt $attempts did not reach the operations centre. Next automatic attempt $next.',
      'المحاولة $attempts لم تصل إلى مركز العمليات. المحاولة التلقائية التالية $next.');
  String get sosRejectedTitle => t('Not accepted – action needed', 'لم يُقبل الطلب – يلزم إجراء');
  String get sosReceivedTitle => t('Received by ${Brand.nameEn}', 'تم الاستلام في معكم');
  String sosReference(String ref) => t('Reference $ref', 'رقم المرجع $ref');
  String get sendNow => t('Send now', 'أرسل الآن');
  String get cancelRequest => t('Cancel request', 'إلغاء الطلب');
  String get cancelLocalConfirm => t('Remove this request from your device? It has NOT reached the operations centre.', 'حذف هذا الطلب من جهازك؟ لم يصل إلى مركز العمليات.');
  String get cancelInFlight => t('This request is being sent right now. If it is received, cancel it from the case page.', 'يتم إرسال هذا الطلب الآن. إذا تم استلامه يمكنك إلغاؤه من صفحة الحالة.');
  String get localRequestRemoved => t('The request was removed from this device.', 'تم حذف الطلب من هذا الجهاز.');
  String get duplicateSubmission => t('Already received earlier – same reference.', 'تم استلامه سابقاً – بنفس رقم المرجع.');
  String get savedLocallyError => t('Could not save the request on this device. Call local emergency services.', 'تعذّر حفظ الطلب على هذا الجهاز. اتصل بخدمات الطوارئ المحلية.');
  String category(String c) => switch (c) {
        'Accident' => t('Accident', 'حادث'),
        'Cardiac' => t('Heart / chest pain', 'القلب / ألم الصدر'),
        'Respiratory' => t('Breathing', 'صعوبة التنفس'),
        'Trauma' => t('Injury / trauma', 'إصابة'),
        'AcuteIllness' => t('Sudden illness', 'مرض مفاجئ'),
        'Neurological' => t('Stroke / seizure', 'جلطة / تشنج'),
        'Maternity' => t('Pregnancy', 'حمل وولادة'),
        'MentalHealth' => t('Mental health', 'الصحة النفسية'),
        'Infectious' => t('Infection / fever', 'عدوى / حمّى'),
        'Burns' => t('Burns', 'حروق'),
        'Poisoning' => t('Poisoning', 'تسمم'),
        _ => t('Other', 'أخرى'),
      };
  static const categories = ['Accident', 'Cardiac', 'Respiratory', 'Trauma', 'AcuteIllness', 'Neurological', 'Maternity', 'MentalHealth', 'Infectious', 'Burns', 'Poisoning', 'Other'];

  // ---------------------------------------------------------------- cases
  String get caseTitle => t('Emergency case', 'الحالة الطارئة');
  String get reference => t('Reference', 'رقم المرجع');
  String get status => t('Status', 'الحالة');
  String get priority => t('Priority', 'الأولوية');
  String get categoryLabel => t('Category', 'نوع الحالة');
  String get patient => t('Patient', 'المريض');
  String get reportedAt => t('Reported', 'وقت البلاغ');
  String get lastUpdated => t('Last update', 'آخر تحديث');
  String get riyadhTime => t('Riyadh operations time', 'توقيت عمليات الرياض');
  String get assignedOfficer => t('Assigned officer', 'الموظف المختص');
  String get notAssignedYet => t('Not assigned yet', 'لم يُعيَّن بعد');
  String get coverageDecision => t('Coverage decision', 'قرار التغطية');
  String get gopStatus => t('Guarantee of payment', 'خطاب ضمان الدفع');
  String get treatmentStatusLabel => t('Treatment', 'العلاج');
  String get hospital => t('Hospital', 'المستشفى');
  String get ward => t('Ward', 'القسم');
  String get physician => t('Attending physician', 'الطبيب المعالج');
  String get evacuation => t('Medical evacuation', 'الإخلاء الطبي');
  String get timeline => t('Timeline', 'السجل الزمني');
  String get noTimeline => t('No updates yet.', 'لا توجد تحديثات بعد.');
  String get chat => t('Messages', 'المحادثة');
  String get documents => t('Documents', 'المستندات');
  String get trackEvacuation => t('Evacuation tracking', 'متابعة الإخلاء');
  String get contactEmbassy => t('Embassy', 'السفارة');
  String get cancelCase => t('Cancel my request', 'إلغاء طلبي');
  String get cancelCaseTitle => t('Cancel this emergency request?', 'إلغاء طلب الطوارئ هذا؟');
  String get cancelCaseHint => t('Only if it was sent by mistake or you no longer need help.', 'فقط إذا أُرسل بالخطأ أو لم تعد بحاجة للمساعدة.');
  String get cancelReason => t('Reason', 'السبب');
  String get cancelReasonDefault => t('Sent by mistake', 'أُرسل بالخطأ');
  String get caseCancelled => t('Your request was cancelled.', 'تم إلغاء طلبك.');
  String get noCases => t('You have no emergency cases.', 'لا توجد لديك حالات طارئة.');
  String get familyCase => t('Family member', 'أحد أفراد العائلة');
  String get readOnlyFollower => t('You are following this case as a family member (read-only).', 'تتابع هذه الحالة كفرد من العائلة (للاطلاع فقط).');
  String get caseClosedReadOnly => t('This case is no longer active. Messaging is closed.', 'هذه الحالة لم تعد نشطة. تم إغلاق المراسلة.');
  String get duplicateWarning => t('The operations centre may link this request to a similar recent one.', 'قد يربط مركز العمليات هذا الطلب بطلب مشابه حديث.');
  String get resolution => t('Resolution', 'ملخص الحل');
  String get progress => t('Progress', 'مراحل الحالة');
  String caseStatus(String s) => switch (s) {
        'New' => t('Received – awaiting review', 'تم الاستلام – بانتظار المراجعة'),
        'Acknowledged' => t('Acknowledged by operations', 'تم التأكيد من مركز العمليات'),
        'Assigned' => t('Officer assigned', 'تم تعيين موظف مختص'),
        'InProgress' => t('Assistance in progress', 'جارٍ تقديم المساعدة'),
        'Resolved' => t('Resolved', 'تم الحل'),
        'Closed' => t('Closed', 'مغلقة'),
        'Cancelled' => t('Cancelled', 'ملغاة'),
        _ => s,
      };
  String caseStatusShort(String s) => switch (s) {
        'New' => t('Received', 'مستلمة'),
        'Acknowledged' => t('Acknowledged', 'مؤكدة'),
        'Assigned' => t('Assigned', 'معيّنة'),
        'InProgress' => t('In progress', 'قيد المعالجة'),
        'Resolved' => t('Resolved', 'محلولة'),
        'Closed' => t('Closed', 'مغلقة'),
        'Cancelled' => t('Cancelled', 'ملغاة'),
        _ => s,
      };
  String priorityLabel(String p) => switch (p) {
        'Critical' => t('Critical', 'حرجة'),
        'High' => t('High', 'عالية'),
        'Medium' => t('Medium', 'متوسطة'),
        'Low' => t('Low', 'منخفضة'),
        _ => p,
      };
  String coverageVerification(String s) => switch (s) {
        'Eligible' => t('Eligible – covered', 'مؤهل – مشمول بالتغطية'),
        'Ineligible' => t('Not covered', 'غير مشمول بالتغطية'),
        'UnderReview' => t('Under review', 'قيد المراجعة'),
        'ExceptionalApproval' => t('Exceptional approval', 'موافقة استثنائية'),
        _ => t('Being verified', 'جارٍ التحقق'),
      };
  String referralStatus(String s) => switch (s) {
        'Referred' => t('Referred to insurer', 'أُحيلت لشركة التأمين'),
        'Acknowledged' => t('Insurer acknowledged', 'استلمتها شركة التأمين'),
        'Accepted' => t('Insurer accepted', 'قبلتها شركة التأمين'),
        'Rejected' => t('Insurer declined', 'رفضتها شركة التأمين'),
        _ => t('Not referred', 'لم تُحَل'),
      };
  String gop(String s) => switch (s) {
        'Requested' => t('Requested', 'مطلوب'),
        'UnderReview' => t('Under review', 'قيد المراجعة'),
        'Approved' => t('Approved', 'معتمد'),
        'Issued' => t('Issued to hospital', 'صدر للمستشفى'),
        'Rejected' => t('Rejected', 'مرفوض'),
        'Cancelled' => t('Cancelled', 'ملغى'),
        'Expired' => t('Expired', 'منتهي'),
        _ => t('Not required', 'غير مطلوب'),
      };
  String treatment(String s) => switch (s) {
        'HospitalIdentified' => t('Hospital identified', 'تم تحديد المستشفى'),
        'Accepted' => t('Accepted by hospital', 'قبلها المستشفى'),
        'Admitted' => t('Admitted', 'تم التنويم'),
        'UnderTreatment' => t('Under treatment', 'تحت العلاج'),
        'Discharged' => t('Discharged', 'تم الخروج'),
        _ => t('Pending', 'قيد الانتظار'),
      };
  String evacuationStatus(String s) => switch (s) {
        'Requested' => t('Requested', 'مطلوب'),
        'MedicalReview' => t('Medical review', 'مراجعة طبية'),
        'Approved' => t('Approved', 'معتمد'),
        'Scheduled' => t('Scheduled', 'مجدول'),
        'InTransit' => t('In transit', 'قيد النقل'),
        'Arrived' => t('Arrived in the Kingdom', 'وصل إلى المملكة'),
        'Completed' => t('Completed', 'مكتمل'),
        'Cancelled' => t('Cancelled', 'ملغى'),
        _ => t('Not required', 'غير مطلوب'),
      };

  // ---------------------------------------------------------------- evacuation
  String get evacuationTitle => t('Medical evacuation', 'الإخلاء الطبي');
  String get noEvacuation => t('No medical evacuation has been requested for this case.', 'لم يُطلب إخلاء طبي لهذه الحالة.');
  String get medicalClearance => t('Medical clearance', 'التصريح الطبي');
  String get transportProvider => t('Transport provider', 'مزوّد النقل');
  String get departureLocation => t('Departure', 'نقطة المغادرة');
  String get receivingHospital => t('Receiving hospital', 'المستشفى المستقبِل');
  String get confirmedLabel => t('Confirmed', 'مؤكد');
  String get notConfirmed => t('Not confirmed yet', 'لم يتأكد بعد');
  String get estimatedDeparture => t('Estimated departure', 'المغادرة المتوقعة');
  String get estimatedArrival => t('Estimated arrival', 'الوصول المتوقع');
  String get actualDeparture => t('Actual departure', 'المغادرة الفعلية');
  String get actualArrival => t('Actual arrival', 'الوصول الفعلي');
  String get latestUpdateLabel => t('Latest update', 'آخر مستجد');
  String get segments => t('Journey segments', 'مراحل الرحلة');
  String get noSegments => t('Journey not planned yet.', 'لم يتم تخطيط الرحلة بعد.');
  String get scheduled => t('Scheduled', 'مجدول');
  String get actual => t('Actual', 'فعلي');
  String get medicalEscort => t('Medical escort', 'مرافق طبي');
  String get transportMode => t('Mode', 'وسيلة النقل');
  String get milestones => t('Milestones', 'المراحل');
  String get familyCanView => t('Authorised family members can follow this evacuation (read-only).', 'يمكن لأفراد العائلة المخوّلين متابعة هذا الإخلاء (للاطلاع فقط).');
  String fitToFly(String s) => switch (s) {
        'FitToFly' => t('Fit to fly', 'لائق للسفر جواً'),
        'FitToFlyWithMedicalEscort' => t('Fit to fly with medical escort', 'لائق للسفر بمرافق طبي'),
        'NotFitToFly' => t('Not fit to fly', 'غير لائق للسفر جواً'),
        _ => t('Assessment pending', 'التقييم قيد الانتظار'),
      };
  String mode(String m) => switch (m) {
        'CommercialFlight' => t('Commercial flight', 'رحلة تجارية'),
        'CommercialFlightWithEscort' => t('Commercial flight with escort', 'رحلة تجارية بمرافق'),
        'AirAmbulance' => t('Air ambulance', 'إسعاف جوي'),
        'GroundAmbulance' => t('Ground ambulance', 'إسعاف بري'),
        _ => t('Other', 'أخرى'),
      };
  String segmentStatus(String s) => switch (s) {
        'InProgress' => t('In progress', 'جارٍ'),
        'Completed' => t('Completed', 'مكتمل'),
        'Cancelled' => t('Cancelled', 'ملغى'),
        _ => t('Planned', 'مخطط'),
      };
  static const milestoneOrder = [
    'Requested', 'MedicalAssessment', 'FitToFlyRecorded', 'FinancialApproval', 'ProviderSelected', 'ReceivingHospitalConfirmed', 'TransportPlanning',
    'SegmentsScheduled', 'PatientPickedUp', 'TransferredToDeparture', 'InTransit', 'ArrivedInSaudiArabia', 'ReceivingHospitalHandover', 'Completed'
  ];
  String milestone(String m) => switch (m) {
        'Requested' => t('Evacuation requested', 'طلب الإخلاء'),
        'MedicalAssessment' => t('Medical assessment', 'التقييم الطبي'),
        'FitToFlyRecorded' => t('Fitness to fly recorded', 'تسجيل اللياقة للسفر'),
        'FinancialApproval' => t('Financial approval', 'الموافقة المالية'),
        'ProviderSelected' => t('Transport provider selected', 'اختيار مزوّد النقل'),
        'ReceivingHospitalConfirmed' => t('Receiving hospital confirmed', 'تأكيد المستشفى المستقبِل'),
        'TransportPlanning' => t('Transport planning', 'تخطيط النقل'),
        'SegmentsScheduled' => t('Journey scheduled', 'جدولة الرحلة'),
        'PatientPickedUp' => t('Patient picked up', 'استلام المريض'),
        'TransferredToDeparture' => t('Transferred to departure point', 'النقل إلى نقطة المغادرة'),
        'InTransit' => t('In transit', 'في الطريق'),
        'ArrivedInSaudiArabia' => t('Arrived in Saudi Arabia', 'الوصول إلى المملكة'),
        'ReceivingHospitalHandover' => t('Handover to receiving hospital', 'التسليم للمستشفى المستقبِل'),
        'Completed' => t('Evacuation completed', 'اكتمال الإخلاء'),
        _ => m,
      };

  // ---------------------------------------------------------------- chat
  String get chatTitle => t('Operations centre', 'مركز العمليات');
  String get typeMessage => t('Write a message…', 'اكتب رسالة…');
  String get send => t('Send', 'إرسال');
  String get attach => t('Attach', 'إرفاق');
  String get takePhoto => t('Take a photo', 'التقاط صورة');
  String get choosePhoto => t('Choose a photo', 'اختيار صورة');
  String get chooseDocument => t('Medical document (PDF / image)', 'مستند طبي (PDF / صورة)');
  String get recordVoice => t('Record a voice message', 'تسجيل رسالة صوتية');
  String get recording => t('Recording…', 'جارٍ التسجيل…');
  String get stopAndSend => t('Stop & send', 'إيقاف وإرسال');
  String get discard => t('Discard', 'تجاهل');
  String get micDenied => t('Microphone permission was not granted.', 'لم يتم منح إذن الميكروفون.');
  String get noMessages => t('No messages yet. The operations centre will contact you here.', 'لا توجد رسائل بعد. سيتواصل معك مركز العمليات هنا.');
  String get sendingMsg => t('Sending…', 'جارٍ الإرسال…');
  String get failedTapRetry => t('Not sent – tap to retry', 'لم تُرسل – اضغط لإعادة المحاولة');
  String get msgSent => t('Sent', 'أُرسلت');
  String get msgDelivered => t('Delivered', 'وصلت');
  String get msgRead => t('Read', 'قُرئت');
  String get voiceMessage => t('Voice message', 'رسالة صوتية');
  String get photo => t('Photo', 'صورة');
  String get document => t('Document', 'مستند');
  String get play => t('Play', 'تشغيل');
  String get pause => t('Pause', 'إيقاف مؤقت');
  String get fileTooLarge => t('The file is larger than 10 MB.', 'حجم الملف أكبر من 10 ميجابايت.');
  String get cameraWebNote => t('On the web, the camera may open as a file chooser.', 'على المتصفح قد تظهر الكاميرا كنافذة اختيار ملف.');

  // ---------------------------------------------------------------- documents
  String get documentsTitle => t('Case documents', 'مستندات الحالة');
  String get noDocuments => t('No documents yet.', 'لا توجد مستندات بعد.');
  String get upload => t('Upload', 'رفع');
  String get uploadDocument => t('Upload a document', 'رفع مستند');
  String get uploaded => t('Uploaded', 'تم الرفع');
  String get downloadedTo => t('Saved to', 'تم الحفظ في');
  String get open => t('Open', 'فتح');
  String get descriptionLabel => t('Description', 'الوصف');
  String get chooseFile => t('Choose file', 'اختيار ملف');
  String attachmentCategory(String c) => switch (c) {
        'MedicalReport' => t('Medical report', 'تقرير طبي'),
        'Identity' => t('Identity document', 'وثيقة هوية'),
        'Photo' => t('Photo', 'صورة'),
        'VoiceRecording' => t('Voice recording', 'تسجيل صوتي'),
        'GuaranteeOfPayment' => t('Guarantee of payment', 'خطاب ضمان'),
        'MedicalClearance' => t('Medical clearance', 'تصريح طبي'),
        'Supporting' => t('Supporting document', 'مستند داعم'),
        _ => t('Other', 'أخرى'),
      };
  static const uploadCategories = ['MedicalReport', 'Identity', 'Photo', 'VoiceRecording', 'Supporting', 'Other'];

  // ---------------------------------------------------------------- hospitals / embassies / numbers
  String get hospitalsTitle => t('Nearby hospitals', 'المستشفيات القريبة');
  String get findingHospitals => t('Finding hospitals near you…', 'جارٍ البحث عن مستشفيات قريبة…');
  String get noHospitals => t('No hospitals found nearby.', 'لم يتم العثور على مستشفيات قريبة.');
  String kmAway(String km) => t('$km km away', 'على بعد $km كم');
  String get emergencyDept => t('Emergency department', 'قسم طوارئ');
  String get partnerHospital => t('Partner', 'مستشفى شريك');
  String get acceptsGop => t('Accepts GOP', 'يقبل خطاب الضمان');
  String get useCountryList => t('Show hospitals by country', 'عرض المستشفيات حسب الدولة');
  String get country => t('Country', 'الدولة');
  String get allCountries => t('All countries', 'جميع الدول');
  String get embassiesTitle => t('Embassies & consulates', 'السفارات والقنصليات');
  String get consulate => t('Consulate', 'قنصلية');
  String get embassyLabel => t('Embassy', 'سفارة');
  String get emergencyPhone => t('Emergency phone', 'هاتف الطوارئ');
  String get phone => t('Phone', 'الهاتف');
  String get email => t('Email', 'البريد الإلكتروني');
  String get workingHours => t('Working hours', 'ساعات العمل');
  String get address => t('Address', 'العنوان');
  String get placeholderContact => t('Placeholder contact details – demonstration only. Do not use in a real emergency.',
      'بيانات اتصال افتراضية – للعرض فقط. لا تستخدمها في حالة طوارئ حقيقية.');
  String get noEmbassies => t('No embassy listed for this country.', 'لا توجد سفارة مدرجة لهذه الدولة.');
  String get numbersTitle => t('Emergency numbers', 'أرقام الطوارئ');
  String get general => t('General', 'عام');
  String get ambulance => t('Ambulance', 'الإسعاف');
  String get police => t('Police', 'الشرطة');
  String get search => t('Search', 'بحث');
  String get yourCurrentCountry => t('Your current country', 'البلد الحالي');

  // ---------------------------------------------------------------- trips
  String get tripsTitle => t('My trips', 'رحلاتي');
  String get noTrips => t('No trips recorded.', 'لا توجد رحلات مسجلة.');
  String get registerTripTitle => t('Register a trip (optional)', 'تسجيل رحلة (اختياري)');
  String get registerTripHint => t('Departures are normally recorded automatically at the border (demonstration). Register a trip yourself if you are already abroad.',
      'تُسجَّل المغادرة عادة تلقائياً عند المنفذ الحدودي (نسخة تجريبية). سجّل رحلتك بنفسك إذا كنت خارج المملكة بالفعل.');
  String get city => t('City', 'المدينة');
  String get departureDate => t('Departure date', 'تاريخ المغادرة');
  String get plannedReturn => t('Planned return', 'العودة المتوقعة');
  String get notes => t('Notes', 'ملاحظات');
  String get tripRegistered => t('Trip registered', 'تم تسجيل الرحلة');
  String get abroad => t('Abroad', 'خارج المملكة');
  String get returned => t('Returned', 'عاد');
  String get viaBorder => t('Recorded at the border', 'مسجّلة عند المنفذ');
  String get selfRegistered => t('Self-registered', 'مسجّلة ذاتياً');
  String get chooseCountry => t('Choose a country', 'اختر الدولة');

  // ---------------------------------------------------------------- profile & family
  String get profileTitle => t('My profile', 'ملفي الشخصي');
  String get personalInfo => t('Personal information', 'المعلومات الشخصية');
  String get contactInfo => t('Contact information', 'معلومات الاتصال');
  String get medicalInfo => t('Medical information', 'المعلومات الطبية');
  String get bloodType => t('Blood type', 'فصيلة الدم');
  String get medicalNotes => t('Medical notes (allergies, conditions, medication)', 'ملاحظات طبية (حساسية، أمراض، أدوية)');
  String get phoneNumber => t('Phone number', 'رقم الهاتف');
  String get passport => t('Passport', 'جواز السفر');
  String get dateOfBirth => t('Date of birth', 'تاريخ الميلاد');
  String get identityVerified => t('Identity verified', 'تم التحقق من الهوية');
  String get preferredLanguage => t('Preferred language', 'اللغة المفضلة');
  String get syntheticProfile => t('Synthetic demonstration profile', 'ملف تجريبي افتراضي');
  String get familyTitle => t('Family members', 'أفراد العائلة');
  String get noDependents => t('No family members added.', 'لم تتم إضافة أفراد من العائلة.');
  String get addFamilyMember => t('Add family member', 'إضافة فرد من العائلة');
  String get editFamilyMember => t('Edit family member', 'تعديل فرد من العائلة');
  String get nameEn => t('Full name (English)', 'الاسم الكامل (بالإنجليزية)');
  String get nameAr => t('Full name (Arabic)', 'الاسم الكامل (بالعربية)');
  String get relationship => t('Relationship', 'صلة القرابة');
  String get nationalIdOptional => t('National ID (optional, 10 digits)', 'رقم الهوية (اختياري، 10 أرقام)');
  String get canFollow => t('Can follow my cases', 'يمكنه متابعة حالاتي');
  String get canFollowHint => t('If this person has a ${Brand.nameEn} account, they can view your emergency cases (read-only).',
      'إذا كان لدى هذا الشخص حساب في معكم، يمكنه الاطلاع على حالاتك الطارئة (للاطلاع فقط).');
  String get hasAccount => t('Has a ${Brand.nameEn} account', 'لديه حساب في معكم');
  String get youFollow => t('You follow', 'تتابع');
  String get youFollowHint => t('Their cases appear in "My cases".', 'تظهر حالاتهم في "حالاتي".');
  String get deleteConfirm => t('Delete this entry?', 'حذف هذا العنصر؟');
  String get contactsTitle => t('Emergency contacts', 'جهات الاتصال للطوارئ');
  String get noContacts => t('No emergency contacts.', 'لا توجد جهات اتصال للطوارئ.');
  String get addContact => t('Add contact', 'إضافة جهة اتصال');
  String get editContact => t('Edit contact', 'تعديل جهة الاتصال');
  String get name => t('Name', 'الاسم');
  String get primary => t('Primary contact', 'جهة الاتصال الرئيسية');
  String relation(String r) => switch (r) {
        'Spouse' => t('Spouse', 'زوج / زوجة'),
        'Son' => t('Son', 'ابن'),
        'Daughter' => t('Daughter', 'ابنة'),
        'Father' => t('Father', 'أب'),
        'Mother' => t('Mother', 'أم'),
        'Brother' => t('Brother', 'أخ'),
        'Sister' => t('Sister', 'أخت'),
        _ => t('Other', 'أخرى'),
      };
  static const relationships = ['Spouse', 'Son', 'Daughter', 'Father', 'Mother', 'Brother', 'Sister', 'Other'];

  // ---------------------------------------------------------------- settings
  String get settingsTitle => t('Settings', 'الإعدادات');
  String get locationSharing => t('Location sharing', 'مشاركة الموقع');
  String locationPref(String p) => switch (p) {
        'DuringActiveCase' => t('During an active case', 'أثناء وجود حالة نشطة'),
        'Never' => t('Never', 'أبداً'),
        _ => t('Only when I send an emergency request', 'فقط عند إرسال طلب طارئ'),
      };
  String locationPrefHint(String p) => switch (p) {
        'DuringActiveCase' => t('Opt-in: the operations centre may use your location while a case is open.', 'اختياري: يمكن لمركز العمليات استخدام موقعك طوال فترة الحالة المفتوحة.'),
        'Never' => t('GPS is never used. You will describe your location manually.', 'لن يُستخدم GPS إطلاقاً. ستصف موقعك يدوياً.'),
        _ => t('Default. Your location is captured once, at the moment you send an SOS.', 'الإعداد الافتراضي. يُحدد موقعك مرة واحدة لحظة إرسال طلب الطوارئ.'),
      };
  static const locationPrefs = ['OnEmergencyOnly', 'DuringActiveCase', 'Never'];
  String get revokeLocation => t('Revoke location sharing', 'إلغاء مشاركة الموقع');
  String get devicePermission => t('Device permission', 'إذن الجهاز');
  String get requestPermission => t('Request permission', 'طلب الإذن');
  String get openSettings => t('Open device settings', 'فتح إعدادات الجهاز');
  String updatedAt(String when) => t('Updated $when', 'تم التحديث $when');
  String get crashTitle => t('Crash detection (simulated)', 'اكتشاف الحوادث (محاكاة)');
  String get crashConsent => t('I consent to crash-detection alerts', 'أوافق على تنبيهات اكتشاف الحوادث');
  String get crashConsentHint => t('When a crash event is reported for you (simulated in this demonstration), ${Brand.nameEn} asks if you are OK before alerting the operations centre.',
      'عند الإبلاغ عن حادث لك (محاكاة في هذه النسخة)، تسألك معكم إن كنت بخير قبل تنبيه مركز العمليات.');
  String get deviceCapability => t('This device', 'هذا الجهاز');
  String get checkDevice => t('Register this device & check capability', 'تسجيل هذا الجهاز والتحقق من الإمكانات');
  String get supportedLabel => t('Supported', 'مدعوم');
  String get notSupported => t('Not supported', 'غير مدعوم');
  String get requiresEntitlement => t('Requires a platform entitlement', 'يتطلب صلاحية خاصة من المنصة');
  String get mechanism => t('Mechanism', 'الآلية');
  String get limitations => t('Limitations', 'القيود');
  String get platformLimitsTitle => t('Platform limitations (honest summary)', 'قيود المنصات (ملخص صريح)');
  String get limitIos => t('iOS: automatic crash detection by third-party apps requires Apple\'s SafetyKit entitlement, which this demonstration does not have.',
      'iOS: يتطلب الاكتشاف التلقائي للحوادث من تطبيقات الطرف الثالث صلاحية SafetyKit من Apple، وهي غير متوفرة لهذه النسخة التجريبية.');
  String get limitAndroid => t('Android: there is no universal crash-detection API; manufacturer features are not available to apps.',
      'Android: لا توجد واجهة برمجية موحّدة لاكتشاف الحوادث، وميزات الشركات المصنّعة غير متاحة للتطبيقات.');
  String get limitWeb => t('Web browser: no crash detection is possible.', 'متصفح الويب: لا يمكن اكتشاف الحوادث.');
  String get limitDemo => t('This app does not use motion sensors. Crash events are triggered by the integration simulator only.',
      'لا يستخدم هذا التطبيق مستشعرات الحركة. يتم إطلاق أحداث الحوادث من محاكي التكامل فقط.');
  String get about => t('About this demonstration', 'عن هذه النسخة التجريبية');
  String get aboutBody => t(
      '${Brand.nameEn} is a demonstration of a proposed medical-emergency and evacuation platform for citizens travelling abroad. All people, policies, insurers, hospitals and contacts are synthetic or fictional. It is not an operational service and does not imply endorsement by any government entity.',
      'معكم نموذج تجريبي لمنصة مقترحة للطوارئ الطبية والإخلاء للمواطنين المسافرين. جميع الأشخاص والوثائق وشركات التأمين والمستشفيات وبيانات الاتصال افتراضية. ليست خدمة تشغيلية ولا تعني اعتماداً من أي جهة حكومية.');
  String get version => t('Version', 'الإصدار');

  // ---------------------------------------------------------------- notifications
  String get notificationsTitle => t('Notifications', 'الإشعارات');
  String get noNotifications => t('No notifications.', 'لا توجد إشعارات.');
  String get markAllRead => t('Mark all as read', 'تعليم الكل كمقروء');
  String get unread => t('Unread', 'غير مقروء');

  // ---------------------------------------------------------------- content
  String get awareness => t('Safety tips', 'نصائح السلامة');
  String get faq => t('FAQ', 'الأسئلة الشائعة');
  String get noContent => t('No content available.', 'لا يوجد محتوى.');

  // ---------------------------------------------------------------- future feature
  String get futureTitle => t('Optional additional travel insurance', 'تأمين سفر إضافي اختياري');
  String get futureBadge => t('Coming in a future phase', 'قادم في مرحلة مستقبلية');
  String get futureBody => t(
      'Optional add-on cover such as baggage loss and trip cancellation is planned for a future phase. It is not part of this demonstration: nothing can be purchased and no payments are taken.',
      'من المخطط إضافة تغطيات اختيارية مثل فقدان الأمتعة وإلغاء الرحلة في مرحلة مستقبلية. هذه الميزة ليست جزءاً من النسخة التجريبية: لا يمكن الشراء ولا يتم تحصيل أي مدفوعات.');
  String get futureBaggage => t('Baggage loss or delay', 'فقدان الأمتعة أو تأخرها');
  String get futureCancellation => t('Trip cancellation or interruption', 'إلغاء الرحلة أو قطعها');
  String get futureNoPayments => t('No payments in this demonstration', 'لا مدفوعات في هذه النسخة التجريبية');

  // ---------------------------------------------------------------- crash alert
  String get crashAlertTitle => t('Possible crash detected', 'تم رصد حادث محتمل');
  String get areYouOk => t('Are you OK?', 'هل أنت بخير؟');
  String crashCountdown(int s) => t('If you do not respond within $s seconds, the operations centre may be alerted.', 'إذا لم تستجب خلال $s ثانية، قد يتم تنبيه مركز العمليات.');
  String get needHelp => t('I need help', 'أحتاج مساعدة');
  String get imOk => t('I\'m OK – cancel', 'أنا بخير – إلغاء');
  String get crashSimulated => t('Simulated event (integration simulator)', 'حدث محاكى (محاكي التكامل)');
  String get crashDeadlinePassed => t('The response time has passed. The operations centre may have been alerted.', 'انتهى وقت الاستجابة. قد يكون مركز العمليات قد تم تنبيهه.');
  String get crashCancelled => t('Glad you are OK. The alert was cancelled.', 'سعداء بأنك بخير. تم إلغاء التنبيه.');
  String get crashConfirmed => t('Help requested. Opening your case…', 'تم طلب المساعدة. جارٍ فتح حالتك…');

  // ---------------------------------------------------------------- relative time
  String relative(DateTime when) {
    final d = DateTime.now().difference(when);
    if (d.isNegative) {
      final f = when.difference(DateTime.now());
      if (f.inMinutes < 1) return t('in a few seconds', 'خلال ثوانٍ');
      if (f.inMinutes < 60) return t('in ${f.inMinutes} min', 'خلال ${f.inMinutes} دقيقة');
      if (f.inHours < 24) return t('in ${f.inHours} h', 'خلال ${f.inHours} ساعة');
      return t('in ${f.inDays} days', 'خلال ${f.inDays} يوم');
    }
    if (d.inSeconds < 45) return t('just now', 'الآن');
    if (d.inMinutes < 60) return t('${d.inMinutes} min ago', 'قبل ${d.inMinutes} دقيقة');
    if (d.inHours < 24) return t('${d.inHours} h ago', 'قبل ${d.inHours} ساعة');
    if (d.inDays < 30) return t('${d.inDays} days ago', 'قبل ${d.inDays} يوم');
    return t('${(d.inDays / 30).floor()} months ago', 'قبل ${(d.inDays / 30).floor()} شهر');
  }
}

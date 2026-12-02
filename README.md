<div dir="rtl">

# EdgeHop 🖱️⇄📱

**ماوس وكيبورد واحد لكل أجهزتك — لاسلكي.** حط الموبايل جنب اللاب، وحرّك الماوس لآخر الشاشة من الناحية اللي فيها الموبايل: المؤشر يعدّي على شاشة الموبايل فورًا، تدوس وتسحب وتعمل سكرول وتكتب بكيبورد اللاب، وترجع تاني بنفس السهولة. وكمان بين أكتر من لاب (ويندوز ↔ ويندوز) في الاتجاهين، وأكتر من موبايل.

| ويندوز | أندرويد |
|---|---|
| ![Windows](docs/images/windows-app.png) | ![Cursor on Android](docs/images/android-cursor.png) |

## المميزات

- **تنقل من الحافة**: رتّب الأجهزة بالسحب والإفلات (يمين/يسار/فوق/تحت)، والمؤشر يعدّي لوحده. يدعم سلاسل زي لاب ← لاب ← موبايل.
- **في الاتجاهين**: أي لاب يتحكم في أي لاب أو موبايل. والموبايل نفسه يقدر يتحكم في الكمبيوتر كـ **تاتش باد + كيبورد** (أو بكيبورد بلوتوث متوصل بالموبايل).
- **على الموبايل**: مؤشر حقيقي فوق كل التطبيقات، كليك = لمسة، ضغطة طويلة، **سحب حي** (Android 8+)، سكرول بعجلة الماوس، كليك يمين = رجوع.
- **الكيبورد بيحترم لغة اللاب**: لو كاتب عربي على اللاب، يوصل عربي على الموبايل. Ctrl+A/C/V/X، الأسهم، Backspace، Enter… وكمان Esc = رجوع، زرار Windows = الشاشة الرئيسية، Alt+Tab = التطبيقات الأخيرة، PrtSc = سكرين شوت، أزرار الصوت والميديا.
- **حافظة مشتركة**: انسخ على اللاب والصق على الموبايل (والعكس بزرار أو بـ "مشاركة ← EdgeHop").
- **سريع وخفيف**: تطبيق أندرويد **‎~60 KB** من غير أي مكتبات، وبرنامج ويندوز بمثبّت واحد فيه كل اللي محتاجه (مش محتاج تنزّل ‎.NET). الحركة بتتجمع وبتتبعت في رسالة واحدة لو الشبكة اتأخرت (مفيش تراكم ولا لاج)، وWi-Fi lock بوضع low-latency على الموبايل.
- **مشفّر**: AES-256-GCM لكل رسالة، ومفاتيح جلسة جديدة كل اتصال، وكود اقتران (PBKDF2 100k). مفيش سيرفر ولا إنترنت — كله على الواي فاي بتاعك.
- **ثبات الاتصال**: اكتشاف تلقائي على الشبكة، Ping كل ثانية، وإعادة اتصال تلقائية. لو الاتصال وقع وإنت بتتحكم في جهاز تاني، الماوس يرجع لك فورًا.

## التشغيل السريع

### 1) على الويندوز
1. نزّل **`EdgeHop-Setup.exe`** من [Releases](../../releases) وثبّته. المثبّت فيه كل حاجة البرنامج محتاجها (‎.NET جوّه البرنامج نفسه، مش محتاج تنزّل أي حاجة تانية)، وهو اللي بيضيف قواعد **الجدار الناري** لوحده.
2. EdgeHop بيشتغل دايمًا **كمسئول (Administrator)** عشان يقدر يتحكم حتى في البرامج اللي شغالة كأدمن ومفيش حاجة تعطّله:
   - **مع الويندوز**: المثبّت بيعمل مهمة في Task Scheduler اسمها `EdgeHop` بتشغّله كأدمن أول ما تدخل على حسابك **من غير رسالة UAC**. تقدر تقفلها أو تفتحها من "يشتغل مع الويندوز" في البرنامج.
   - **لو شغّلته بإيدك** (من قايمة ابدأ مثلًا): هتظهر رسالة UAC، دوس "نعم".
3. انسخ **كود الاقتران** اللي ظاهر (أو اكتب كود من عندك).

> عايز من غير تثبيت؟ فيه نسخة محمولة `EdgeHop-win-x64.exe` (ملف واحد، بيطلب صلاحية أدمن كل مرة، ولو الأجهزة مش ظاهرة دوس زرار **"اسمح لـ EdgeHop في الجدار الناري"**). إلغاء التثبيت من "إضافة/إزالة البرامج" بيشيل المهمة وقواعد الجدار الناري، وإعداداتك في `%APPDATA%\EdgeHop` بتفضل زي ما هي.

### 2) على الموبايل (أندرويد 7 أو أحدث)
1. نزّل `EdgeHop-android.apk` وثبّته.
2. افتحه، واكتب **نفس الكود**، ودوس حفظ.
3. دوس **"فعّل خدمة EdgeHop"** وفعّلها من إمكانية الوصول (Accessibility).
   - أندرويد 13+: لو الخيار رمادي ومكتوب "إعداد مقيد": معلومات التطبيق ← ⋮ ← **السماح بالإعدادات المقيدة**، وبعدين فعّل الخدمة.

### 3) رتّب الأجهزة
الموبايل هيظهر لوحده في برنامج الويندوز (لازم يكونوا على نفس الواي فاي). اسحبه للجنب اللي هو فيه فعلًا (مثلًا **يمين**) — خلاص. الطرف التاني بيعرف مكانه تلقائي.

> مش ظاهر؟ اكتب IP الموبايل (ظاهر في التطبيق) في خانة "اتصال يدوي" على الويندوز، وتأكد إن الشبكة مش "عامة" بتمنع الأجهزة تشوف بعض.

## الاستخدام

| على الموبايل | بيعمل إيه |
|---|---|
| كليك شمال | لمسة |
| كليك شمال مع الاستمرار | ضغطة طويلة |
| سحب بالكليك الشمال | سحب/سكرول بإصبع (حي على أندرويد 8+) |
| عجلة الماوس | سكرول |
| كليك يمين / زرار الرجوع الجانبي | رجوع |
| كليك الوسط | الشاشة الرئيسية |
| زرار التقديم الجانبي | التطبيقات الأخيرة |
| Esc · Win · Alt+Tab · Win+N · PrtSc | رجوع · رئيسية · الأخيرة · الإشعارات · سكرين شوت |

- **Ctrl + Alt + Home**: يرجّع الماوس للكمبيوتر فورًا من أي مكان.
- **Alt + Shift** وإنت بتتحكم في الموبايل: يبدّل لغة الكتابة اللي بتتبعت.
- **الموبايل كتاتش باد للكمبيوتر**: من التطبيق ← "استخدم الموبايل كتاتش باد". إصبع = تحريك، لمسة = كليك، لمسة بإصبعين = كليك يمين، إصبعين = سكرول، لمستين والثانية تسحب = سحب.

## إزاي شغال

<div dir="ltr">

```
 Windows laptop                                        Android phone
 ┌───────────────────────────┐   TCP 47801, AES-GCM   ┌──────────────────────────────┐
 │ WH_MOUSE_LL / KEYBOARD_LL │ ─────────────────────▶ │ AccessibilityService          │
 │  hook thread (no UI)      │   MOVE/BUTTON/KEY/...  │  • overlay pointer (GPU)      │
 │ edge hit → block local    │                        │  • dispatchGesture: tap/drag  │
 │ input, stream deltas      │ ◀───────────────────── │  • InputMethod (13+) / a11y   │
 │ SendInput when targeted   │   LEAVE (edge, pos)    │    text editing (7–12)        │
 └───────────────────────────┘                        └──────────────────────────────┘
          ▲  UDP 47800 broadcast beacons (discovery, same pairing-code fingerprint)  ▲
```

</div>

- البروتوكول موصوف بالتفصيل في [docs/PROTOCOL.md](docs/PROTOCOL.md) — نفس البروتوكول بالظبط في C# وKotlin.
- الجهاز اللي الماوس الحقيقي متوصل بيه هو **المتحكم**: بيقفل الإدخال المحلي ويبعت الحركة النسبية. الجهاز **الهدف** بيحرّك المؤشر بتاعه، ولما يعدّي حافة بيقول للمتحكم يروح فين (ده اللي بيخلي السلاسل لاب ← لاب ← موبايل تشتغل).
- مفيش تنقل وإنت ماسك زرار الماوس، ومنع اختياري للأركان، و"دفعة" صغيرة على الحافة عشان الـ scrollbar ما يرميكش على الجهاز التاني بالغلط.

## القيود المعروفة (بصراحة)

- **iPhone مش مدعوم**: iOS مش بيسمح لأي تطبيق يتحكم في الشاشة.
- **لمس الموبايل نفسه مش بيعدّي للكمبيوتر من الحافة** (أندرويد مش بيسمح لتطبيق يقرأ اللمس في التطبيقات التانية). البديل: وضع التاتش باد.
- شاشة القفل وشاشة UAC على الويندوز مش ممكن التحكم فيهم (ويندوز بيعزلهم عن أي برنامج، حتى لو شغال كأدمن).
- لازم الأجهزة تكون على نفس الشبكة المحلية.

## البناء من المصدر

<div dir="ltr">

```powershell
# Windows (.NET 10 SDK)
dotnet build windows/EdgeHop.sln -c Release

# Windows installer: publishes the self-contained exe and compiles installer/EdgeHop.iss
# (fetches Inno Setup 6.7.1 from NuGet into installer/tools/, nothing installed system-wide)
# -> dist/release/EdgeHop-Setup.exe + dist/release/EdgeHop-win-x64.exe
powershell -ExecutionPolicy Bypass -File installer/build.ps1

# Android (JDK 17+, Android SDK 36)
cd android
./gradlew assembleRelease
```

`windows/EdgeHop.Probe` is a scriptable fake device used for testing any EdgeHop peer, e.g.
`EdgeHop.Probe 192.168.1.30 MY-CODE enter L 32768 move 20 0 30 click text "hello" bench 5`.
Set `EDGEHOP_LOG=C:\path\log.txt` to get a diagnostics log from the Windows app.
`EdgeHop.exe --register [--no-autostart]` adds the firewall rules and the `EdgeHop` logon task;
`EdgeHop.exe --unregister` stops running copies and removes both (the installer runs these).

</div>

## اللي اتجرّب فعلًا

| السيناريو | النتيجة |
|---|---|
| ويندوز 11 (150% DPI) ← أندرويد 8 و7: عبور الحافة، حركة، كليك، رجوع من الحافة | ✅ |
| كيبورد اللاب (عربي) ← الموبايل، Shift، Ctrl+C، End، Backspace | ✅ |
| سحب حي + سكرول بالعجلة لأعلى ولأسفل على أندرويد 8 | ✅ |
| الموبايل كتاتش باد ← يحرّك ماوس الويندوز | ✅ |
| الويندوز كهدف (دخول من الحافة، حركة، خروج للجهاز اللي جه منه) | ✅ |
| زمن الاستجابة: ‎~0.4ms على نفس الجهاز، ‎~3ms عبر شبكة المحاكي | ✅ |
| كتابة أندرويد 13+ عبر InputMethod الخاص بخدمة الوصول | ⚠️ مكتوبة بالـ API الرسمي ومحتاجة تجربة على موبايل حقيقي |

---

مشروع مستقل، مش تابع لـ Microsoft ولا لبرنامج "Mouse without Borders" بتاعها. رخصة [MIT](LICENSE).

</div>

## English summary

EdgeHop shares one mouse and keyboard across Windows PCs and Android phones over your LAN. Push the
pointer past a screen edge and it appears on the device that sits there; on Android it becomes a real
system-wide pointer (accessibility overlay + gesture injection) with live drag, wheel scrolling,
layout-aware typing (the PC's active keyboard layout is used, so Arabic typed on the laptop arrives as
Arabic), shared clipboard, and a touchpad mode for the reverse direction. Links are AES-256-GCM
encrypted with per-session keys derived from a shared pairing code. The Android app is ~60 KB with zero
dependencies. On Windows, `EdgeHop-Setup.exe` installs a self-contained build (no .NET needed) that
always runs as administrator, starts at logon through a Task Scheduler task (no UAC prompt), and sets
up its firewall rules; a portable single exe is also published.
See [docs/PROTOCOL.md](docs/PROTOCOL.md) for the wire protocol.

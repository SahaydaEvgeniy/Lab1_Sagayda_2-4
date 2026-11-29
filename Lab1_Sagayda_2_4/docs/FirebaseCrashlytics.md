# Лабораторна №5: Firebase Crashlytics (Android)

## Конфігурація

У Firebase Console створено Android-застосунок із package name
`com.companyname.lab1_sagayda_2_4`. Файл його клієнтської конфігурації потрібно
покласти в `Platforms/Android/google-services.json`. Проєкт включає його як
GoogleServicesJson лише для Android. Файл виключено з Git; після клонування
його потрібно додати вручну. Без нього локальні функції лишаються доступними,
але Crashlytics не ініціалізується. Не використовуйте замість нього ключ
службового облікового запису Google Cloud.

Додано Plugin.Firebase.Core 4.2.0 та Plugin.Firebase.Crashlytics 4.0.0 лише для
Android. Мінімальна підтримувана версія Android підвищена з API 21 до API 23
відповідно до вимог плагіна. На Windows пакети не підключаються.
Ресурс `com.google.firebase.crashlytics.mapping_file_id` налаштований згідно
з документацією плагіна; Java mapping-файл обфускації не завантажується.

## Реалізація

MainActivity ініціалізує singleton CrashReportingService після base.OnCreate.
Після успішної ініціалізації ввімкнено автоматичний збір crash-звітів.
Додаються тільки технічний ключ `lab=5` і фіксоване повідомлення про запуск.
ПІБ, група, оцінки, номер квитка, ключ AES та файли локальних логів до Firebase
кодом застосунку не передаються. Сам SDK збирає технічні дані crash-звіту.
Google Analytics цим кроком не підключається.

Кнопка «Тестовий краш Firebase (Android)» доступна лише в Android Debug-збірці
після ініціалізації. Після підтвердження вона запускає нативний Java Thread,
який викидає RuntimeException із маркером `LAB5-FIREBASE-TEST-CRASH`.
Це дозволяє нативному SDK отримати реальний fatal crash, який не перехоплюється
try/catch команди C#. Java-клас і виклик тестового крашу виключені з Release.

Існуючі кнопки тестування .NET Task і .NET Thread залишаються перевірками локальних
глобальних обробників. Їх не слід плутати з окремим нативним Firebase-тестом.
Ця інтеграція не обіцяє автоматично збирати всі типи .NET-винятків як нативні fatal;
керовані винятки надалі записуються в локальний журнал.

## Перевірка й скріншот перед комітом

1. У Firebase Console завершіть майстер додавання застосунку кнопками Next /
   Continue to console. Gradle-код із майстра не потрібно вставляти в MAUI.
2. У Visual Studio залиште Debug і виберіть Android-емулятор Pixel 7.
   Запустіть через Ctrl+F5, без відлагоджувача. Мережа емулятора має бути доступна.
3. Відкрийте Налаштування. Очікується текст «Firebase Crashlytics увімкнено».
   У журналі застосунку має бути `Firebase Crashlytics initialized`.
4. Натисніть саме «Тестовий краш Firebase (Android)» і підтвердьте дію.
   Застосунок навмисно закриється.
5. Відкрийте застосунок знову його іконкою в емуляторі та залиште відкритим
   із доступом до інтернету. Повторний запуск потрібний для надсилання звіту.
6. У Firebase Console відкрийте Crashlytics (через меню продуктів / Run /
   DevOps & Engagement залежно від версії інтерфейсу) для нашого Android-застосунку.
7. Дочекайтеся події `LAB5-FIREBASE-TEST-CRASH`, оновлюючи сторінку.
   Якщо через приблизно 5 хвилин звіту немає, перевірте device logs.
8. Для звіту збережіть скріншот списку crash-подій і відкритих деталей тестового
   crash-звіту зі стеком, версією застосунку та даними пристрою.

Не вважайте етап перевіреним лише на підставі успішної збірки чи локального FTL:
потрібно побачити подію саме в Firebase Console. Перевірка Windows залишається
окремою і не надсилає звітів Firebase.

Назва коміту після отримання звіту: `Integrate Firebase Crashlytics on Android`.

## Якщо звіт не надходить

Із PowerShell для одного підключеного емулятора:

```powershell
& 'C:\Program Files (x86)\Android\android-sdk\platform-tools\adb.exe' shell setprop log.tag.FirebaseCrashlytics DEBUG
& 'C:\Program Files (x86)\Android\android-sdk\platform-tools\adb.exe' logcat -s FirebaseCrashlytics
```

Повторіть тест і повторний запуск. У device log очікується підтвердження
завантаження звіту (`Crashlytics report upload complete` або HTTP 204).
Це перевірка хмарного сервісу, локальний StudentSyncApi запускати не потрібно.

Джерела:
- https://github.com/TobiasBuchholz/Plugin.Firebase/blob/development/README.md
- https://github.com/TobiasBuchholz/Plugin.Firebase/blob/development/docs/crashlytics.md
- https://firebase.google.com/docs/crashlytics/android/test-implementation

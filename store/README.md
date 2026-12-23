# Релиз: App Store, Google Play и desktop

Актуально на 2026-12-23 (1.2.0). Здесь — как устроен релиз, какие ключи нужны и что остаётся
сделать руками в консолях сторов. Исходные тексты витрины (копирайт) — в umbrella-репо:
`docs/marketing/netbench-store-listing.md`; то, что реально выгружается, — в `fastlane/metadata`.

```
fastlane/
├── Fastfile, Appfile          лейны выгрузки (bundle exec fastlane lanes)
├── .env.example               образец локальных ключей → fastlane/.env (в .gitignore)
├── metadata/ios/<язык>/       App Store (iPhone): name, subtitle, description, keywords, release_notes, URL…
│   └── review_information/    заметки для App Review
├── metadata/macos/<язык>/     Mac App Store: description, keywords, promotional_text, URL (name/subtitle — общие с iOS)
│   └── review_information/    заметки для App Review (macOS)
├── metadata/android/<язык>/   Google Play: title, short/full description,
│   └── images/                icon, featureGraphic, phoneScreenshots/
├── screenshots/ios/<язык>/    скриншоты iPhone 6.9" (1320×2868)
└── screenshots/macos/<язык>/  скриншоты Mac (2880×1800)
CHANGELOG.md                   заметки версии → GitHub Release и desktop-обновление
scripts/pack-desktop.sh        desktop-установщики (Native AOT + Velopack)
scripts/pack-mac-appstore.sh   универсальный .pkg для Mac App Store (из fastlane mac beta)
.github/workflows/release.yml  релиз по тегу vX.Y.Z
```

Языки: App Store (iPhone и Mac) — `en-US`, `ru`; Google Play — `en-US`, `ru-RU`.

## Как выпустить версию

1. Поднять `NetBenchVersion` в `NetBench/Directory.Build.props`.
2. Раздел `## vX.Y.Z` в `CHANGELOG.md` (заметки GitHub Release и desktop-обновления).
3. «Что нового» для сторов — `fastlane/metadata/ios/{en-US,ru}/release_notes.txt` (в Play уходит
   тот же текст, лимит 500 символов). Проверка лимитов: `bundle exec fastlane check`.
4. Если менялся мобильный UI — перегенерировать скриншоты (ниже) и закоммитить.
5. `git tag vX.Y.Z && git push origin vX.Y.Z` — workflow **Release**:
   - IPA → TestFlight, тексты и скриншоты → App Store Connect (версия создаётся, на ревью не уходит);
   - универсальный .pkg → App Store Connect (Mac App Store), тексты и скриншоты macOS-версии;
   - AAB → внутреннее тестирование Play, листинг и скриншоты → Play;
   - установщики Windows/macOS/Linux → черновик GitHub Release `vX.Y.Z` с заметками из CHANGELOG.
6. На ревью: `bundle exec fastlane ios submit` и `… mac submit` — последний обработанный билд версии, выпуск
   автоматически после одобрения (или руками в App Store Connect: билд у версии и «Add for Review»). В Play —
   продвинуть релиз из internal (`upload_to_play_store track:internal track_promote_to:alpha version_code:N`
   с `skip_upload_*`); production закрыт, пока Play не выдал аккаунту доступ после закрытого теста
   (API отвечает «Precondition check failed»). На GitHub — опубликовать черновик релиза (`gh release edit vX.Y.Z
   --draft=false`; после публикации установленные desktop-копии обновятся сами).

Build number считает fastlane: следующий после последнего в TestFlight / максимального versionCode
во всех треках Play. Задать вручную — `NETBENCH_BUILD_NUMBER` или `build_number:` у лейна.

Ручной запуск workflow (Actions → Release → Run workflow) — та же цепочка для текущей версии с выбором
платформ. Листинг Play общий для всех треков: `-f android_listing=false` выгружает только сборку, а тексты и
скриншоты — `bundle exec fastlane android metadata`, когда версия выходит в production. Релиз части платформ — только так, без тега: `gh workflow run release.yml --ref main -f ios=false
-f android=false` — desktop и Mac App Store. Тег при этом создаст публикация черновика; workflow увидит, что релиз
уже вышел, и ничего не соберёт. Локально — те же лейны: `bundle exec fastlane ios beta`, `… android internal`, `… ios metadata`,
`… android metadata` (ключи — из `fastlane/.env`).

Ruby для fastlane — версия из `.ruby-version` (на Mac: `brew install ruby`). Гемы — в `vendor/bundle`
репозитория (в .gitignore): в системный каталог Homebrew Ruby bundler писать не может.

```bash
export PATH=/opt/homebrew/opt/ruby/bin:$PATH
bundle config set --local path vendor/bundle
bundle install
```

Первый AAB для ручной загрузки в Play (versionCode задаётся явно: без ключа Play лейн не узнает
последний загруженный): `NETBENCH_BUILD_NUMBER=1 bundle exec fastlane android build` →
`NetBench/NetBench.Android/bin/Release/net11.0-android/publish/net.plumix.netbench-Signed.aab`.

## Ключи для fastlane и CI

Один раз завести и положить в GitHub → Settings → Secrets and variables → Actions:

| Секрет | Откуда |
|---|---|
| `ASC_KEY_ID`, `ASC_ISSUER_ID`, `ASC_KEY_P8_BASE64` | App Store Connect → Users and Access → Integrations → App Store Connect API → ключ с ролью **App Manager**; `base64 -i AuthKey_XXXX.p8`. Тот же ключ нотаризует macOS-сборку. |
| `IOS_DIST_CERT_P12_BASE64`, `IOS_DIST_CERT_PASSWORD` | Связка ключей → «Apple Distribution: …» → экспорт в .p12 с паролем; `base64 -i dist.p12`. Профиль App Store fastlane создаёт сам через API. Этим же сертификатом подписывается .app для Mac App Store. |
| `MAC_INSTALLER_P12_BASE64`, `MAC_INSTALLER_P12_PASSWORD` | «3rd Party Mac Developer Installer: …» (тип Mac Installer Distribution) — подпись .pkg для Mac App Store. Заведён 2026-11-21 через API, действует до 2027-11-21; ключ — в связке ключей. |
| `PLAY_JSON_KEY` | Заведён: GCP-проект `plumix-netbench`, сервисный аккаунт `netbench-play@plumix-netbench.iam.gserviceaccount.com` (Android Publisher API включён), ключ — `~/.android-keys/netbench-play-service-account.json`; в Play Console приглашён с правами на NetBench: просмотр, выпуск рабочей и тестовых версий, тестировщики, страница приложения (без финансов). Право на рабочую версию нужно и для листинга: Play сам отправляет изменения карточки на проверку, и без него фиксация правки падает с «The caller does not have permission». В секрет — содержимое файла целиком. |
| `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEY_ALIAS`, `ANDROID_KEYSTORE_PASSWORD` | upload-ключ (ниже), `base64 -i netbench-upload.jks`. |
| `MACOS_DEVELOPER_ID_P12_BASE64`, `MACOS_DEVELOPER_ID_P12_PASSWORD` | «Developer ID Application: …» (и «Developer ID Installer: …», если есть — тогда собирается подписанный .pkg) → экспорт в один .p12. Без секрета macOS-сборка неподписанная. |

Переменная репозитория `PLAY_RELEASE_STATUS` — `draft` (по умолчанию: пока в Play нет ни одного
опубликованного релиза, API принимает только черновики), после первой публикации — `completed`.

Локально те же значения — в `fastlane/.env` (образец — `fastlane/.env.example`); сертификаты Apple
берутся из связки ключей, upload-ключ Android — из `~/.android-keys`.

## Одноразовые шаги в консолях

Fastlane не умеет (или API не даёт) — сделать руками до первого релиза:

- **Google Play:** первый AAB загрузить вручную (Play Console → Testing → Internal testing → Create
  release; файл — из артефакта `netbench-android-aab` прогона CI или `bundle exec fastlane android build`):
  API работает только с приложением, у которого уже есть хоть одна сборка (сделано: versionCode 1 в internal;
  versionCode 2 — `fastlane android closed` в закрытое тестирование). Изменения листинга API Play сразу
  отправляет на проверку, поэтому `fastlane android metadata` падает с «The caller does not have permission»,
  пока у приложения не прошла первая проверка: до этого всё отправляется на проверку только из консоли
  (Обзор публикации). Первую карточку (en-US: тексты, значок, баннер, скриншоты) заполнили в консоли. При первой загрузке —
  включить Play App Signing. Заполнить Data safety, рейтинг контента, целевую аудиторию, «App access»,
  «Ads» (ответы — ниже), контактный e-mail разработчика.
- **App Store Connect:** App Privacy, Age Rating, цена (бесплатно), контакт для App Review (имя,
  телефон, e-mail) — ответы ниже. Заметки для ревью выгружаются из
  `fastlane/metadata/ios/review_information/notes.txt`.

## Подпись

- **Android:** upload-ключ вне репозитория — `~/.android-keys/netbench-upload.jks`, алиас
  `netbench-upload`, пароль в `~/.android-keys/netbench-upload.password`. **Сделайте резервную копию
  обоих файлов** (менеджер паролей) — без upload-ключа обновления придётся вести через сброс ключа
  в Play Console. Ключ приложения хранит Google (Play App Signing).
- **iOS:** сертификат «Apple Distribution» (связка ключей / секрет CI); App Store-профиль для
  `net.plumix.netbench` fastlane скачивает или создаёт сам (`get_provisioning_profile`).
- **macOS desktop:** «Developer ID Application» + нотаризация (Velopack: `--signAppIdentity`,
  `--notaryProfile`), hardened runtime с `NetBench.Desktop/macOS/DeveloperId.entitlements`. Mac App Store — «Apple Distribution» + «3rd Party Mac Developer Installer» (раздел ниже).
  Локально нотаризация: `xcrun notarytool store-credentials netbench-notary --key AuthKey.p8 --key-id … --issuer …`,
  затем `MACOS_NOTARY_PROFILE=netbench-notary`.
- **Windows desktop:** без подписи (SmartScreen покажет предупреждение при первом запуске);
  сертификат можно добавить позже через `--signParams` у `vpk pack`.

## Desktop (Windows, macOS, Linux)

`scripts/pack-desktop.sh <rid>` — Native AOT publish и упаковка [Velopack](https://velopack.io) (`vpk` —
локальный dotnet-tool из `.config/dotnet-tools.json`). Native AOT и vpk собирают только под свою ОС, поэтому
в CI — матрица раннеров:

| RID | Раннер | Что получается |
|---|---|---|
| `win-x64`, `win-arm64` | `windows-latest`, `windows-11-arm` | `NetBench-win-*-Setup.exe`, `-Portable.zip` |
| `osx-arm64`, `osx-x64` | `xcode-27` (x64 — кросс-компиляцией) | `NetBench-osx-*-Portable.zip` (NetBench.app), `-Setup.pkg` |
| `linux-x64`, `linux-arm64` | `ubuntu-22.04`, `ubuntu-22.04-arm` | `NetBench-linux-*.AppImage` (glibc 2.35+) |

Плюс пакеты обновления (`*-full.nupkg`, `*-delta.nupkg`, `releases.<rid>.json`): установленное приложение
(`NetBench.Desktop/Updates/VelopackUpdates.cs`) при запуске проверяет GitHub Releases своего канала (= RID), качает
новую версию в фоне и ставит её после выхода. Черновики и пре-релизы обновлением не считаются.

macOS-сборку (.app с Info.plist и иконкой из каталога ассетов `NetBench.Desktop/macOS/`) делает голова
`net11.0-macos` — ей нужен workload macos, совпадающий с Xcode (27.3), минимальная macOS — 14.0. vpk подписывает
её Developer ID с hardened runtime (`macOS/DeveloperId.entitlements` пустой: AOT не нужен JIT) и нотаризует.
Native AOT локально: Windows — Visual Studio с «Desktop development with C++», Linux — `clang` и `zlib1g-dev`.
Иконки desktop — `scripts/generate_icons.py` (`Assets/netbench.ico`, `Packaging/netbench.png`, `macOS/Assets.xcassets`).

## Mac App Store

Та же запись в App Store Connect и тот же Bundle ID `net.plumix.netbench`, что у iOS (общая покупка; у записи две
платформы). Developer ID-сборка из GitHub Releases — отдельное приложение `net.plumix.netbench.desktop`.

`bundle exec fastlane mac beta` — профиль Mac App Store (создаётся через API), build number = последний Mac-билд + 1,
`scripts/pack-mac-appstore.sh`: `-p:NetBenchAppStore=true` → универсальный (arm64 + x86_64) Native AOT .app в
песочнице (`macOS/AppStore.entitlements`: сеть-клиент, файлы из «Сохранить как»), без Velopack
(`Updates/StoreUpdates.cs` — App Review не пропускает самообновление), подпись «Apple Distribution», .pkg —
«3rd Party Mac Developer Installer»; затем загрузка через altool. Готовый .pkg: `fastlane mac beta pkg:<путь>`.
Тексты и скриншоты macOS-версии — `fastlane mac metadata`. Анкеты App Privacy, возрастной рейтинг, цена и страны —
общие для записи (заполнены для iOS).

Локальная нотаризация desktop-сборки: `xcrun notarytool store-credentials netbench-notary --key <p8> --key-id …
--issuer …` (профиль уже есть в связке ключей), затем `MACOS_NOTARY_PROFILE=netbench-notary`.

## Скриншоты

`bundle exec fastlane screenshots` запускает два генератора. `NetBench.Screenshots` рендерит мобильный UI headless
(Avalonia.Headless + Skia, как на устройстве) и пишет оба мобильных набора:

- App Store — `fastlane/screenshots/ios/<язык>/` 1320×2868 (iPhone 6.9");
- Google Play — `fastlane/metadata/android/<язык>/images/phoneScreenshots/` 1080×1920.

Кадры: список сценариев → новый тест → живой прогон → результат с эталоном → проверка запроса, ru и en, светлая и
тёмная темы. Данные — демо (`NetBench.Screenshots/DemoData.cs`), прогон идёт по-настоящему против
`DemoTarget` — локального прокси, который отвечает за адрес `http://192.168.1.10:8080`; в сеть ничего не
уходит. Данные лежат во временном каталоге (`MobileShell(dataDirectory)`) — данные приложения на машине
не читаются и не пишутся. Подписи кадров — `Program.cs` (`Listing`),
рамка и статус-бар — `StoreFrame.cs`. Генерировать на macOS: моноширинный шрифт приложения системный, и
на Mac он ближе всего к iOS (CI-джоба `screenshots` на Linux — проверка сценариев, её кадры не выгружаются).

`NetBench.Screenshots.Desktop` — настоящее desktop-окно 1100×688 (×2) на тех же демо-данных во временном каталоге
(`DesktopStorage`) с живым прогоном через `DemoTarget`: прогон → отчёт → сравнение с эталоном → редактор, тёмная и
светлая темы, в рамке окна macOS → `fastlane/screenshots/macos/<язык>/` 2880×1800. Подписи — `MacListing` в его
`Program.cs`, рамка — `MacFrame.cs`.

Feature graphic и иконка Play — `scripts/generate_store_graphics.py`, `scripts/generate_icons.py`.

## App Privacy (App Store) и Data safety (Google Play)

Приложение ничего не собирает: нет аналитики, крэш-репортинга, рекламы, аккаунтов
и собственного сервера; сценарии, история и настройки хранятся только на устройстве.

- **App Store → App Privacy:** «Data Not Collected». Tracking — No.
  Манифест `NetBench.iOS/PrivacyInfo.xcprivacy` совпадает: трекинга и собираемых
  данных нет; required-reason API — метки времени файлов (C617.1), время с загрузки
  (35F9.1), свободное место (E174.1) — их использует рантайм .NET.
- **Google Play → Data safety:**
  - Does your app collect or share any of the required user data types? — **No**.
  - Is all of the user data collected by your app encrypted in transit? — не
    применимо (данные не собираются); запросы к целям пользователя могут идти по http
    по его выбору.
  - Do you provide a way for users to request that their data is deleted? — не
    применимо; все данные удаляются вместе с приложением.
- **Export compliance (App Store):** `ITSAppUsesNonExemptEncryption = false` в
  Info.plist — только системный HTTPS, своей криптографии нет.

## Рейтинг контента

- **App Store (Age Rating):** все пункты «None», нет неограниченного доступа к вебу
  (приложение не показывает веб-контент) → 4+.
- **Google Play (IARC):** категория «Utility, Productivity, Communication, or Other»;
  насилия, сексуального контента, языка, контролируемых веществ, азартных игр нет;
  пользователи не общаются и не обмениваются контентом; местоположение не передаётся;
  цифровых покупок нет → Everyone / PEGI 3.
- **Google Play → Target audience:** 18+ (инструмент разработчика), не для детей.
- **Google Play → Ads:** No ads. **News app:** No. **Government app:** No.
- **Google Play → App access:** All functionality is available without special access.

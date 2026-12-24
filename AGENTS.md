# NetBench

HTTP load-testing tool с GUI (аналог k6/hey/wrk) на Avalonia. Demo-приложение для Plumix: параллелизм, Span<T>, структуры, real-time UI. Полная концепция и roadmap — в umbrella-репо: `../docs/product/netbench.md`.

## Команды

Всё выполняется из корня репозитория. Solution — `NetBench/NetBench.slnx`.

```bash
# Сборка desktop-цепочки — основной цикл разработки
dotnet build NetBench/NetBench.Desktop/NetBench.Desktop.csproj

# Тесты
dotnet test NetBench/NetBench.Tests/NetBench.Tests.csproj

# Headless-тесты мобильного UI (Plumix в окне Avalonia.Headless; workloads не нужны)
dotnet test NetBench/NetBench.Mobile.Tests/NetBench.Mobile.Tests.csproj

# Запуск desktop-приложения
dotnet run --project NetBench/NetBench.Desktop/NetBench.Desktop.csproj

# Мобильный (Plumix) флейвор общего проекта — быстрая проверка компиляции
dotnet build NetBench/NetBench/NetBench.csproj -f net11.0-android

# Полная Android-голова (APK)
dotnet build NetBench/NetBench.Android/NetBench.Android.csproj

# E2E-тесты мобильного приложения (Maestro) на загруженном эмуляторе / симуляторе
scripts/e2e.sh android
scripts/e2e.sh ios

# Desktop-голова под macOS (net11.0-macos, нужен workload macos; без него — -p:MacTarget=false)
dotnet build NetBench/NetBench.Desktop/NetBench.Desktop.csproj -f net11.0-macos

# Скриншоты сторов (headless: мобильный UI и desktop-окно для Mac App Store) и лимиты текстов витрины
bundle exec fastlane screenshots
bundle exec fastlane check

# Desktop-установщик под текущую ОС (Native AOT + Velopack) и .pkg для Mac App Store
scripts/pack-desktop.sh osx-arm64
bundle exec fastlane mac beta
```

Общий проект `NetBench` мультитаргетный (`net11.0;net11.0-android;net11.0-ios`) — его restore требует установленных workloads android/ios. В окружении без workloads добавляй `-p:MobileTargets=false` (оставляет только `net11.0`) — так делает CI.

## Структура

Один общий проект: у каждой фичи свои domain/data/presentation-слои, платформенные головы — только bootstrap.

```
NetBench/
├── Directory.Build.props      # общие настройки: Nullable, ImplicitUsings, LangVersion, анализаторы
├── Directory.Packages.props   # central package management; версия Avalonia — $(AvaloniaVersion)
├── NetBench/                  # ЕДИНСТВЕННЫЙ общий проект (мультитаргет, TreatWarningsAsErrors)
│   ├── NetBench.csproj        # net11.0 → Desktop/Browser (Avalonia), net11.0-android/-ios → Mobile (Plumix;
│   │                          #   android-таргет — без пакетов Avalonia, под нативный хост Plumix.Android);
│   │                          #   Desktop\** и Presentation\Desktop компилируются только в net11.0,
│   │                          #   Mobile\** и Presentation\Mobile — только в android/ios (условные Compile/AvaloniaXaml/пакеты)
│   ├── Features/              # clean architecture по фичам
│   │   ├── Scenarios/
│   │   │   ├── Domain/        #   LoadScenario, IScenarioRepository
│   │   │   ├── Data/          #   JsonScenarioRepository (source-generated JSON — trimming/AOT-safe)
│   │   │   └── Presentation/
│   │   │       ├── Desktop/   #     View.axaml + ViewModel (MVVM, CommunityToolkit)
│   │   │       └── Mobile/    #     Plumix-виджеты + Cubit/State (Plumix.Bloc)
│   │   ├── TestRun/
│   │   │   ├── Domain/        #   RequestResult (struct!), TestRunStats, StatisticsAggregator (HDR Histogram)
│   │   │   ├── Data/          #   LoadEngine: HttpClient + Channel<RequestResult> pipeline
│   │   │   └── Presentation/Desktop/
│   │   ├── Report/            #   Domain: RunComparison, RunHistory, ChartScale; Data: тексты отчёта, сравнения и экспорт
│   │   ├── Bench/Presentation/{Desktop,Mobile}   # «Стенд» — экран сценария: запрос, прогон или результат, прогоны
│   │   └── Shell/Presentation/{Desktop,Mobile}   # Mobile: MobileShell — мобильный composition root
│   ├── Desktop/               # внефичевое desktop: App, ViewLocator, Views (MainMenu — меню macOS и
│   │                          #   сочетания Ctrl на Win/Linux, AboutWindow), Composition (Pure.DI),
│   │                          #   Services (Navigation), Controls (LineChart), Themes
│   ├── AppInfo.cs             # версия, build number и ссылки (сайт, политика, исходники) — мобила и desktop
│   ├── Mobile/                # внефичевое mobile:
│   │                          #   Fonts/ (Inter, встроены ресурсами — NetBenchFonts),
│   │                          #   Platform/IPlatformServices (share/экран/ссылки — реализуют головы),
│   │                          #   Licenses/ (тексты OSS-лицензий для LicensePage)
│   └── Assets/
├── NetBench.Tests/            # xUnit-тесты domain/data-слоёв (собираются против net11.0)
├── NetBench.Mobile.Tests/     # headless-тесты мобильной презентации (xunit v3 + Avalonia.Headless.XUnit):
│                              #   компилирует исходники Mobile/Presentation\Mobile под net11.0,
│                              #   Infrastructure/MobileHarness — MobileShell в окне 390×780, тапы по семантике
├── NetBench.Screenshots{,.Desktop}/  # генераторы скриншотов сторов: мобильный UI / desktop-окно (Mac App Store)
└── NetBench.{Desktop,Android,iOS,Browser}/  # головы, только bootstrap:
                               # Desktop/Browser → App;
                               # Android → MainActivity : PlumixActivity (нативный хост Plumix.Android, без Avalonia);
                               # iOS → NetBenchViewController : PlumixViewController (нативный хост Plumix.iOS, без Avalonia);
                               # Desktop: net11.0 (Windows/Linux) + net11.0-macos (.app, macOS/: Info.plist,
                               #   entitlements, иконки), Native AOT в Release, флейвор Mac App Store (NetBenchAppStore)
e2e/                           # (в корне репозитория) Maestro-флоу настоящего приложения на Android/iOS,
                               #   запуск — scripts/e2e.sh, правила — e2e/README.md
```

## Принятые паттерны

- **Clean architecture по фичам:** все слои фичи — в `NetBench/Features/<F>/{Domain,Data,Presentation}`. Domain/Data общие для платформ и не зависят от UI; Presentation делится на `Desktop` и `Mobile`, стейт-менеджеры у каждой платформы свои.
- **Доменные модели — POCO:** никакого `INotifyPropertyChanged` и прочих UI-механик в Domain. Если XAML нужна реактивность — ObservableObject-обёртка в `Presentation/Desktop` с write-through в модель (пример — `ScenarioViewModel`).
- **Платформенное деление в csproj, не в коде:** никаких `#if ANDROID` — desktop- и mobile-половины исключаются из компиляции условными `Compile`/`AvaloniaXaml` Remove по `$(IsMobileTarget)`. Новые платформенные файлы клади в правильную папку (`Desktop\**`, `Mobile\**`, `Presentation\{Desktop,Mobile}`) — csproj подхватит сам.
- **Desktop (MVVM):** CommunityToolkit.Mvvm (`[ObservableProperty]`, `[RelayCommand]`). ViewModels — в `Presentation/Desktop` рядом с View.
- **Mobile (Plumix):** Flutter-подобные виджеты (`Plumix`, `Plumix.Material`), состояние — `Cubit<TState>` + иммутабельные record-состояния (`Plumix.Bloc`); зависимости — через `RepositoryProvider`/`BlocProvider` в `MobileShell`.
- **Мобильный код не знает хоста:** Android-голова идёт без Avalonia, поэтому в `Mobile\**` и `Presentation\Mobile` — никаких
  типов Avalonia: колбэки фоновых потоков (движок нагрузки) возвращаются на поток UI через `EventLoop.ScheduleMicrotask`,
  ассеты — встроенными ресурсами сборки.
- **DI (desktop):** Pure.DI, конфигурация в `NetBench/Desktop/Composition/Composition.cs`. Новые ViewModel регистрируются там; для VM с runtime-аргументом — root вида `Func<TArg, TViewModel>`.
- **Bindings:** compiled bindings включены по умолчанию (`AvaloniaUseCompiledBindingsByDefault`) — в axaml указывай `x:DataType`.
- **«Стенд» (desktop):** у сценария один экран — `BenchViewModel`/`BenchView`. Внутри него черновик
  (`ScenarioEditorViewModel`) и `Result`: идущий прогон (`TestRunViewModel`) или отчёт (`ReportViewModel`) — это не
  страницы, других страниц нет. Новый тест — `ScenarioViewModel` с `IsSaved = false`: в
  репозиторий попадает, только когда его сохранят, запускать можно и так. Конец прогона — событие
  `TestRunViewModel.Completed`, к этому моменту отчёт уже в истории.
- **«Стенд» (mobile):** тоже один экран — `BenchScreen` (`BenchCubit`): идущий прогон (`LiveRunView`) и отчёт
  (`ResultView`) сменяют друг друга на месте, отдельных экранов нет. Тап по сценарию открывает его и никогда не
  запускает нагрузку. Форма запроса — `RequestFormScreen` (новый тест, он же первый экран пустого приложения, и правка),
  заголовки и тело — `PayloadScreen`. Несохранённый тест — сценарий с `IsQuickTest`, он живёт, пока в истории есть его
  прогоны; имя получает при «Сохранить как сценарий» (Id тот же — прогоны остаются с ним). Сценарий с несколькими
  шагами на мобиле запускается, но шаги правятся только на desktop.
- **Сравнение (обе платформы):** на desktop отчёт сравнивается с любым прогоном из `CompareOptions`, на мобиле — только
  с эталоном; сам — только полный с эталоном. Тексты — `ComparisonText`, `ReportFormatting`, `SettingsText` (Report/Data).
  Что считать заметной разницей и чем отличались условия — `RunComparison` (Report/Domain, с тестами): при разных
  условиях разницу показываем, но не оцениваем. Эталон (`IBaselineStore`, `baselines.json`) хранится отдельно от
  истории и вместе с хроникой; строки «Прогонов» и список сравнения берутся из `RunHistory`.
- **Навигация (desktop):** через `INavigationService`. Страница, уход с которой что-то теряет (черновик, идущий
  прогон), реализует `IGuardedPage` и сама задаёт вопрос; действие пользователя, уводящее со страницы, сначала
  ждёт `CanLeaveAsync()`. Закрытие окна идёт через `ShellViewModel.PrepareToCloseAsync`.
- **Тема (desktop):** цвета — только токены `Desktop/Themes/Colors.axaml`. Интерфейс нейтральный: `Data` — данные прогона,
  `Error` — ошибки и потеря данных, других смысловых цветов нет. Подписи — обычным регистром, без карточек; моноширинный
  шрифт (`mono`) — только для адресов, числам — класс `num`. Расчёты графика (шкалы, прореживание) — в `ChartScale`, с тестами.
- **Тема (mobile):** те же правила — цвета только из `NetBenchTheme` (`Data`, `Reference`, `Error` — единственные смысловые),
  текст — `NetBenchText.{Ui,Number,Address}`. Каркас экрана (верхняя и нижняя панели, прокрутка) — `Mobile/Controls/ScreenLayout`,
  диалоги и шторки — `AppDialog` и `BottomSheets`. Крупный системный шрифт не должен резать подписи и главные кнопки.
- **Локализация:** строки генерирует Slang.Net из `Localization/i18n/*.i18n.json`. На мобиле читать
  их в виджетах только через `Translations<Strings>.Of(context)` (в обработчиках — `ReadOf`):
  подписка на `TranslationProvider<Strings>` из `MobileShell` — это то, что перестраивает дерево
  при смене локали. Прямой `Strings.Instance.Root` в `Build` не перерисуется; он допустим вне
  дерева (кубиты). Мост `Strings : ITranslations<Strings>` — в `Mobile/Localization/`,
  чтобы desktop-таргет не тянул `Plumix.Slang`.
- **Сериализация:** только source-generated `System.Text.Json` (`JsonSerializerContext`) — рефлексия ломает trimming на мобильных таргетах.
- **Пакеты:** версии только в `Directory.Packages.props` (CPM), в csproj — `PackageReference` без `Version`. Все Avalonia-пакеты — строго `$(AvaloniaVersion)`.
- **Общие настройки проектов** (Nullable, LangVersion и т.п.) — только в `Directory.Build.props`, не дублировать в csproj.

## Метрики прогона — что значат цифры

- `TestRunStats.CurrentRequestsPerSecond` / `IntervalLatencyP95Ms` — за последний интервал снапшота: живые карточки
  и графики. `RequestsPerSecond` и перцентили — за весь прогон: отчёт, история, экспорт.
- Задержки и перцентили — только по запросам с ответом сервера (`RespondedRequests`); запросы без ответа идут в
  разбивку `TestRunReport.Errors` по `RequestErrorKind` (классификация — `LoadEngine.Classify`) с первым текстом
  исключения. `InvalidRequest` останавливает прогон сразу.
- HTTP-запрос из шага собирает `StepRequest`: пустое тело не отправляется, `Content-Type` из заголовков шага заменяет
  `application/json` по умолчанию, имена заголовков проверяет `HttpHeaderName`. «Проверить» — `LoadEngine.CheckStepsAsync`:
  каждый шаг один раз, в историю не попадает.
- Движок не запускает прогон с Target без абсолютного http(s)-адреса (`ArgumentException`); UI нормализует ввод через
  `TargetUrl.TryNormalize` до запуска.
- Меню приложения macOS ставится в `App.Initialize()`: Avalonia читает его сразу после, иначе подставит «About Avalonia».

## Перф-правила движка (Features/TestRun) — не «рефакторить»

Производительность — смысл этого приложения. Эти решения приняты сознательно:

- `RequestResult` — `readonly struct`, передаётся по `in`. Не превращать в class/record.
- Горячий путь (запись результатов при 10k+ req/s) — без аллокаций: `Span<T>`/`ReadOnlySpan<T>` для парсинга, `ArrayPool` для буферов, никакого LINQ.
- Поток результатов — `Channel<RequestResult>` (bounded, SingleReader); агрегация — lock-free счётчики (`Interlocked`) + HDR Histogram под коротким lock.
- UI получает данные только агрегированными снапшотами (интервал ~250ms), а не по одному результату.
- В проекте `NetBench` включён `TreatWarningsAsErrors` (для всех таргетов).

## Правила разработки

- Новая логика в Domain/Data-слоях — вместе с тестами в `NetBench.Tests`.
- Сценарии desktop на уровне ViewModel — там же через `DesktopApp` (настоящие ViewModel без окна и диспетчера).
  Поведение списков при кликах (выбор в `ListBox`) так не проверить — только в окне Avalonia.Headless.
- Пользовательские сценарии мобилы — в `NetBench.Mobile.Tests` через `MobileHarness`: данные во временном
  каталоге (`MobileShell(dataDirectory)`), кадры — `Pump()`, цели ищутся по подписи/tooltip в дереве
  семантики (то же, что читает TalkBack), прогоны — против `LocalTarget` на loopback. Plumix-биндинги —
  синглтоны процесса, тесты идут последовательно.
- Сквозные сценарии на устройстве — флоу Maestro в `e2e/` (`e2e/README.md`): элементы ищутся по дереву
  доступности, текстовым полям нужен `Semantics(identifier:)` из `Mobile/AutomationIds.cs`. Меняешь подписи
  экранов или идентификаторы — прогони `scripts/e2e.sh` или поправь флоу.
- Слои не смешивать: Presentation не знает про `HttpClient`, гистограммы и файлы; Domain/Data не знают про Avalonia/Plumix.
- Код и комментарии — в стиле существующего кода; UI-тексты — через Slang в ru и en, базовая (запасная)
  культура — en-US.
- **Мобильные лимиты:** прогон с телефона — не больше `MobileLoadLimits` (50 пользователей, 5 минут);
  `BenchCubit` применяет их к любому сценарию. Перед первым прогоном — `RunConsent` (вопрос о разрешении владельца).
- **Платформенное в мобиле** (share sheet, keep-screen-on, открытие ссылок) — через `IPlatformServices`:
  интерфейс в `Mobile/Platform`, реализации в `NetBench.Android`/`NetBench.iOS`, без `#if`.
- CI (GitHub Actions): job `build-and-test` собирает Desktop (`-p:MobileTargets=false`) и гоняет оба тестовых проекта; job `build-mobile` ставит android workload и собирает Plumix-флейвор; `build-android-release` — подписанный (при наличии секретов) Release AAB; `build-ios` — iOS-голова под симулятор и macOS-голова desktop на macOS-раннере; `screenshots` — оба генератора скриншотов.
- Версия и id приложения — `NetBenchVersion`/`NetBenchBuildNumber`/`NetBenchApplicationId` в `Directory.Build.props`.
  Релиз в сторы, подпись, анкеты и заметки для ревью — `store/README.md`; иконки и графика — `scripts/generate_*.py`.

## Релиз и сторы

Порядок релиза, ключи и одноразовые шаги в консолях — `store/README.md`. Коротко:

- Тег `vX.Y.Z` (= `NetBenchVersion`) запускает `.github/workflows/release.yml`: fastlane выгружает IPA в TestFlight
  и AAB во внутреннее тестирование Play, тексты и скриншоты — в оба стора; desktop-установщики Windows/macOS/Linux
  (Native AOT + Velopack, `scripts/pack-desktop.sh`) — в черновик GitHub Release, универсальный .pkg — в
  Mac App Store (`fastlane mac beta`). На ревью — `fastlane ios submit` / `mac submit`.
- Тексты витрины — `fastlane/metadata/{ios,macos,android}/<язык>/`; «Что нового» — только в
  `metadata/ios/*/release_notes.txt` (в Play копируется при выгрузке); заметки GitHub Release — раздел
  версии в `CHANGELOG.md`. Лимиты длины проверяет `bundle exec fastlane check`.
- `NetBench.Screenshots` — генератор скриншотов: компилирует мобильные исходники под net11.0, как
  `NetBench.Mobile.Tests`; демо-данные (`DemoData`) раскладываются во временный каталог для
  `MobileShell(dataDirectory)`, живой прогон идёт через `DemoTarget` (локальный http_proxy). Новый экран в наборе —
  шаг в `Program.cs` (тапы по подписям семантики) и подпись в `Listing`.
- Desktop-голова собирается Native AOT (`PublishAot` в Release) под win-x64/arm64, linux-x64/arm64, osx-arm64/x64
  и обновляется сама из GitHub Releases (`Updates/VelopackUpdates.cs`, канал = RID); `Updates.Start()`
  (внутри — `VelopackApp.Build().Run()`) должен оставаться первой строкой `Main`. Код, который AOT не переварит
  (рефлексия, динамические биндинги), в desktop-половину не добавлять.
- Мобильные головы тоже Native AOT (`PublishAot` в csproj): Android переключается на NativeAOT в Release-сборке и
  `publish` (Debug — CoreCLR), iOS — только в `publish` (`dotnet build` идёт на CoreCLR + R2R; для симулятора AOT
  проверяется `dotnet build -c Release -r iossimulator-arm64 -p:_IsPublishing=true`). Замеры 2026-11-23: AAB/APK
  arm64 16,2 против 29,2 МБ, IPA 20,7 против 35,4 МБ, холодный старт на эмуляторе −23 %. Это касается и общего
  проекта `NetBench`: рефлексию и динамический код в мобильную половину тоже не добавлять.
- Mac App Store — тот же Bundle ID, что у iOS (`-p:NetBenchAppStore=true`): универсальный бинарник, песочница
  (`macOS/AppStore.entitlements`), без Velopack (`Updates/StoreUpdates.cs`). Сборка и выгрузка —
  `scripts/pack-mac-appstore.sh` из `fastlane mac beta`; тексты — `fastlane/metadata/macos/`.
- Перед первым прогоном desktop, как и мобила, спрашивает «тестирую только свои серверы» (`RunConsent`
  в `Features/TestRun/Presentation/Desktop`); данные desktop — в `DesktopStorage` (генератор скриншотов
  подменяет каталог на временный).

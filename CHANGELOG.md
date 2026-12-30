# Changelog

Newest first. One line per user-visible change. On release the version section becomes the GitHub Release
notes and the desktop update notes (`scripts/release-notes.sh`); store "What's new" texts are written
separately per language in `fastlane/metadata/ios/*/release_notes.txt`.

## Unreleased
- iOS: VoiceOver recognises screen titles and sections as headings, so the rotor can jump between them.
- Android: TalkBack reads how much of a run is done ("12 of 30 s") without a stray "0.0" in front.
- Android: the TalkBack frame moves with the speech instead of staying on the first element.
- Android: TalkBack reads the result by itself when a run ends.

## v1.3.2
- Android 14: tapping "Back" in the app bar near the edge of the screen no longer closes the screen in slow motion.

## v1.3.1
- Android: tapping "Back" in the app bar no longer crashes or closes the app when the finger slides a little.
- Android: opening the app from Google Play and then from its icon no longer leaves a second, frozen copy behind.

## v1.3.0
- Mobile: a scenario is one screen — its request on top, then the live run and the result in the same place, then its
  past runs. The separate monitor and result screens, the quick test and the scenario editor form are gone.
- Mobile: tapping a scenario opens it instead of starting load right away.
- Mobile: mark a run as the scenario's baseline and later runs are compared with it — a one-line verdict, the difference
  per metric and the baseline's curve on the chart, live too.
- Mobile: "Check" sends one request without load; request headers and body can be edited.
- Mobile: a new test does not have to be named or saved to run. Unsaved tests stay in the list below the scenarios and
  can be saved later together with their runs. On a clean install the app opens straight on a new test.
- Mobile: when no request got a response, the result says why instead of showing zero latency and RPS.
- Mobile: a past result shows which settings differed and can restore them. If the run stopped because the app went to
  the background, the result says so later too.
- Mobile: URL errors say what is wrong with the address; leaving a form with unsaved edits asks first.
- Mobile: deleting a scenario also deletes its runs and baseline, and says so before.
- Mobile: new look in both themes — tables and dividers instead of cards, sentence-case labels, colour only for the
  run's data and errors. Large system fonts no longer cut off labels.

## v1.2.0
- Desktop: a scenario is one screen — address and load on top, the result below, all its runs on the right; the
  separate editor, run and report pages are gone. A past run shows which settings differed and can restore them.
- Desktop: mark a run as the scenario's baseline and every new run is compared with it — a one-line verdict, the
  difference per metric and the baseline's curve in gray on the charts, live too. Any two runs can be compared; when
  their conditions differ, NetBench lists what differed and does not rate the difference. Replaces the comparison page.
- Desktop: request headers and body for every step, HEAD and OPTIONS, and "Check" — each step sent once, without load.
- Desktop: New test (⌘N) opens ready to type an address, offers recent requests, and does not have to be saved to run.
- Desktop: scenario search and Duplicate; the list shows how each scenario's last run ended.
- Desktop: response codes are listed one by one with their names, during the run too.
- A ramp-up longer than the run no longer makes the run last longer than its duration.
- Stopping a run right after its start no longer loses its report.
- Desktop: new look in both themes — neutral surfaces instead of cards, sentence-case labels, and colour only where it
  means something: the run's data and errors.
- Desktop: charts have axes, a grid and a tooltip with the value under the pointer; the time axis spans the whole
  planned run, so it shows how much is left. Runs longer than a minute no longer lose the start of the chart.
- Desktop: the report charts requests per second next to P95 latency. The exported HTML follows the reader's
  light or dark theme.
- Desktop: deleting a scenario asks first.
- Desktop: leaving unsaved edits or a run in progress — by picking another scenario, creating or running one, or
  closing the window — asks what to do instead of silently dropping them. A run stopped by closing the window is saved.
- Desktop: editing a scenario no longer rewrites its past reports — each report keeps the URL, load and steps it ran with.
- Desktop: Run in the scenario list starts what is typed on the open scenario's screen, like the Run button there.
- A run stopped before its time is marked as stopped ("2.0 of 20 s") in the report and exports.
- Desktop: the report's P95 chart shows latency per interval, as during the run, so spikes no longer disappear.
- A step path without a leading slash (`orders`) goes to the target host instead of being glued to its name.

## v1.1.1
- Android and iOS: native builds (Native AOT) — about half the download size and a faster start.

## v1.1.0
- Android: NetBench runs on Plumix's native Android host (Impeller rendering, no Avalonia): a smaller app and faster start.
- iOS: NetBench runs on Plumix's native iOS host (Impeller on Metal, no Avalonia), Plumix 1.0.0-preview.9.
- Desktop: native builds (Native AOT) — faster start and smaller downloads; new Windows on Arm and Linux arm64 builds.
- Desktop: NetBench asks to confirm you test only your own servers before the first run, as on mobile.
- macOS: NetBench comes to the Mac App Store (universal app for Apple silicon and Intel); macOS 14 or later.
- Desktop: a Target URL without http(s):// (e.g. `google.com`) no longer produces millions of instant "errors" and
  a meaningless RPS: the editor adds https:// or rejects the address, and the engine refuses such a run.
- Desktop: the run screen shows live RPS and P95 for the last moment (charts no longer flatten into an average),
  ramp-up progress (virtual users) and why requests fail; the report shows average RPS, totals and a breakdown of
  requests without a response (DNS, refused, timeout, TLS…) with a hint and the exact error.
- Latency percentiles count only requests the server answered — failed connections no longer drag them to 0 ms;
  a run stops at once when a request can't be sent at all (bad URL, method or header).
- Desktop: run history survives a restart; leaving the run screen stops the run instead of loading in the background.
- macOS: real app menu — NetBench (About NetBench), File (new/edit scenario, run, stop, export), Edit, View, Window,
  Help — instead of "Avalonia Application"; the same shortcuts with Ctrl on Windows and Linux.
- Desktop: "Edit" on the report, "Saved" in the editor, Run from the editor saves the draft first; icon buttons
  have names for VoiceOver and screen readers.
- Mobile: the live monitor shows the current RPS instead of the average since start.
- Desktop: long values fit their metric cards and the report header no longer cuts off the address and date.

## v1.0.1
- Android: small text no longer turns into block glyphs after moving between screens (Plumix 1.0.0-preview.2).
- Android 10–14: status and navigation bars are transparent again, and no dark frame outlines the screen
  (Plumix 1.0.0-preview.3).
- Android: text stays sharp while a list stretches at its end; latency bars have round ends (Plumix 1.0.0-preview.3).
- Android: the back swipe closes the screen again (Plumix 1.0.0-preview.4).

## v1.0.0
- First release: Android and iOS (Plumix UI) with quick test, scenarios, live monitor, run history and shareable
  reports (text, HTML, CSV, JSON); runs from a phone are limited to 50 users and 5 minutes.
- Desktop (Windows, macOS, Linux; Avalonia UI): installers with automatic updates from GitHub Releases.

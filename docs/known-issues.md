# Known Issues

> **English-only · 英語のみ · 仅英文** — this document is written in English.
> If you are reading a translation (e.g. via browser auto-translate), copy
> **code blocks verbatim** — never translate them — or your configuration will
> break. コード部分は翻訳せず、そのままコピーしてください。代码块请勿翻译，请原样复制。

This is not a bug tracker. It is the short list of things this fork *knows* is wrong, incomplete, or deliberately best-effort, written down so nobody has to rediscover it. Anything that is a live defect and being worked on belongs in the issue tracker; anything here is working as designed, waiting on work that already exists, or a known defect documented here and tracked as an issue.

Format: **what you see**, **why it happens**, **what to expect**, and **how to check**. Where something has only been verified on one machine, that is stated rather than implied.

Last reviewed: 2026-12-17.

---

## 1. The goodbye handshake is best-effort and does not fire on every kind of quit

**What you see.** You quit the app and the daemon's presence timeline shows nothing — no `goodbye` event, just a `hello` followed by silence. If something was queued for the app while it was running, you may later get a backlog warning that mentions the client being absent.

**Why it happens.** The app sends `event: "goodbye"` from Unity's `OnApplicationQuit`, synchronously, with a one-second timeout. That hook only runs when the application is asked to terminate normally. It therefore works for:

- Cmd+Q, the menu's Quit item, `Application.Quit()`, and tray "Quit" — all verified; the first non-loopback goodbye on record in the daemon's `presence.jsonl` is at `2026-12-17T00:18:01Z` (the only earlier goodbye is a `127.0.0.1` loopback test).
- Exiting Play mode in the Unity Editor.

It cannot work for a process that is never given the chance to run code:

- **Force Quit**, `kill -9`, `SIGKILL` — the process is destroyed without running any hook.
- **A crash** — same.
- **Power loss, or a hard power-off** — a machine that is no longer running cannot send anything at all.
- **Sleep / closing the lid** — the app is not terminating, so there is no goodbye. The polls simply stop.

A **normal macOS shutdown** sits in between, and this is the case to be honest about: the system *asks* applications to terminate, so the hook will usually run — but macOS will force-quit an app that does not acknowledge in time, and the network stack may already be torn down while the one-second POST is in flight. Neither case produces an error you will see: failures are swallowed by design, because a shutdown must not stall on a dead daemon. **We have not verified a normal shutdown from a built app.** If it matters, check `presence.jsonl` after the next one.

**What to expect.** The goodbye is a convenience, not a presence mechanism. The daemon decides whether the client is present from the **poll cadence**: it takes the median gap between polls, multiplies by three, and floors it at ten seconds. Silence past that and the client is absent — no handshake required. A missed goodbye therefore delays nothing by more than that threshold, and it never strands anything: queued speech is expired on the next poll rather than delivered late. It also does not prevent the daemon's backlog warning, which fires on queue depth while the client is absent regardless of what the client said on the way out.

**How to check.** On the daemon side, the last event per program is at `GET /presence` (in-memory, so it resets when the daemon restarts) and the durable timeline is `presence.jsonl`, one JSON object per line with `receivedAtUtc`, `sourceIp`, `event`, `programName`, `hostname`. Note that a `goodbye` from `127.0.0.1` is a loopback test, not your Mac. On the app side, the built app logs `[SaveLoadHandler] Daemon goodbye sent.` or `[SaveLoadHandler] Daemon goodbye failed (best-effort): …` in `~/Library/Logs/Shinymoon/MateEngineX/Player.log`.

**Status.** Working as designed. Do not build anything load-bearing on the goodbye.

---

## 2. Speech cues interrupt each other, and the command is acked before the audio plays

**What you see.** When several daemon commands arrive close together, the familiar says at most one syllable of each — fragments restarting rather than sentences in sequence. Long cues are the worst affected.

**Why it happens.** The command poller acknowledges a `speak` command as soon as it has handed the text to the speech handler, then fetches the next command. A new cue starts speaking immediately instead of waiting, which cuts off whatever was in progress.

**What to expect.** One audible cue per gap. The daemon already paces deliveries, so this shows up when several cues are queued in the same turn rather than in steady-state use.

**Status.** A fix is written and unmerged: `fix/daemon-speak-ack-on-complete` (`1c4f5a46`, "daemon speak: ack on completion + queue instead of interrupt") changes the app to acknowledge on completion and let speech queue rather than interrupt. Tracked as issue #10.

---

## 3. Screen Recording permission is lost after every update

**What you see.** After updating the app, it can no longer see the screen — dances and ambient light fall back to manual behaviour as if permission had never been granted.

**Why it happens.** Default builds are ad-hoc signed (`codesign -s -`). macOS keys TCC permissions to the signing identity, so it treats each rebuild as a different application and discards the previous grant.

**What to expect.** Re-authorize after every ad-hoc update:

```bash
tccutil reset ScreenCapture com.Shinymoon.MateEngineX
```

then grant the permission again when the app asks. To avoid this entirely, sign with a real Developer ID (`SIGN_IDENTITY="Developer ID Application: … (TEAMID)"`, optionally `NOTARIZE=1`) so the identity is stable across builds. When permission is missing the app degrades gracefully rather than failing: it will not auto-dance, and ambient light falls back to regular manual lighting.

**Status.** Working as designed for ad-hoc builds. See the signing note in the README.

---

## 4. The app ignores a queued command's timestamp

**What you see.** Normally nothing — because the daemon drops stale speech before handing it out. But if the daemon's age cap were disabled (`HS_MAX_SPEAK_AGE_S=0`) and there were no presence evidence to judge against — a client it has never seen poll, as after a daemon restart — the app would speak a command that was queued hours ago as though it had just happened.

**Why it happens.** The poll response carries `queuedAtUtc` for each command. The app reads `id`, `type` and `text` and never looks at the timestamp, so freshness is entirely the daemon's responsibility.

**What to expect.** Real-time-consistent speech in practice, because the daemon enforces it: anything older than 120 seconds, or older than the client's absence, is expired and logged as `expired: dropped stale speak …` rather than delivered.

**Status.** Known gap, defence-in-depth only. A client-side age check is cheap if this ever bites.

---

## 5. Intel Macs are not supported

**What you see.** The app does not run on Intel Macs, and this is not a bug that will be fixed later.

**Why it happens.** The port targets Apple Silicon (M1 and newer) on macOS 26 or later. The supported-platform policy is recorded in the versioning notes and has been in force since the first release.

**Status.** By design, not a defect.

---

## 6. The TTS settings fields are not editable from the settings menu

**What you see.** The settings menu has no working fields for the speech-synthesis endpoint, even though the values exist in configuration.

**Why it happens.** The menu wiring for those fields is declared but not connected in the shipped scene, so the controls do not appear or do not persist. The values can still be set in the configuration file directly.

**What to expect.** Configure the TTS endpoint in the configuration file, not through the UI. The setup guide covers the required shape of the request and the common failure modes.

**Status.** Known gap, documented in the GPT-SoVITS setup guide. Not scheduled.

---

## 7. The pet window can be pulled back toward a primary display near a monitor edge

**What you see.** Under some multi-monitor arrangements a window you have deliberately placed does not stay where you put it — it is pulled back toward a monitor and the pet cannot be parked where you left it. The shape recorded the last time this was seen — while a raw drag-to-cursor mode was still in the tree, as the Status section notes — was a 2560 px primary display with a 2304 px monitor to its right: the window could be pushed off the right of the primary far enough that the pet could not sit on the primary's right half, and on drop the app snapped the pet back to the primary's centre. **It has not been reproduced since, and it is not confirmed to bite the shipped build** — treat it as a known-unfixed class of defect, not a step you will definitely hit.

**Why it happens.** The shipped drag behaviour is the legacy one. `ConstrainWindowToScreens()` in `Assets/MATE ENGINE - System Tray/MacOSTray/MacWindowHelper.cs:144` recentres the window onto the best-overlapping monitor whenever the guard at `:165` fails — and that guard passes only when the window still overlaps some monitor (`overlap > 0`) *and* its centre point happens to be inside some monitor rect (`centerVisible`). A window large enough to straddle two displays can have its centre land on the gap between them, or past the primary's edge, while still visibly overlapping the primary. When that happens the guard fails and the window is placed horizontally centred on that monitor with its top edge 40% of the way down it (`:167`–`:169`). The rule is "keep the centre on a monitor", not "keep the window reachable".

**What to expect.** The recentre is intentional legacy behaviour and there is no fix in the tree. If you place a large window so that its midpoint sits in the dead space between two displays, expect it to move.

**How to check.** Watch the pet while dropping it straddling the seam between two displays. The recentre path is `MacWindowHelper.ConstrainWindowToScreens()`, called from `Assets/MATE ENGINE - Scripts/AvatarHandlers/AvatarWindowHandler.cs:294` on frames where a drag has ended, the pet is not window-sitting (`snappedHWND == IntPtr.Zero`), and it is not mid-drag; it returns `false` without moving when the guard at `:165` holds. Note that it is not the only code that moves the window — `MacWindowHelper.MoveWindowTopLeft()` is also called from `AvatarHideHandler.cs:595`, `AvatarLocomotionController.cs:782`, and `MoveToPrimaryScreen.cs:62` (its macOS branch — that tool has a separate Windows path).

**Status.** Unresolved and not reproduced since — tracked as issue #18; the issue being open does not make it fixed. A run of clamp/recentre fixes existed and was backed out, not superseded:

- `87a070cb` ("ConstrainWindowToScreens no longer yanks pet off the right of primary") added `minVisiblePx = 32` and `RectIntersectsAnyMonitor`, so the window is recentred only when it is almost entirely off every monitor.
- `9a1f38b1` ("clamp window fully within desktop during raw drag") clamped a dragged window fully inside the desktop.
- `9f625cef` and `e0a3a53c` added stuck-drag recovery for a drag pinned at a monitor edge or a lost mouse-up.

The commit messages record the original symptom: a 2560 px window on a 2560 px primary plus a 2304 px monitor to the right could push its model off the right of the primary "so the pet could never sit on the right half of the primary", and the app "snapped the pet back to primary center the instant you dropped it, making the right portion of the primary monitor unreachable".

All of that was removed by `ede57bf5` (2026-09-03, "Behavior returns to legacy drag-with-snap and original bubble layout"). The detail that matters: the raw drag-to-cursor *feature* and the *clamp fixes* were written together and reverted together, so the workarounds are gone and the underlying placement defect was never independently fixed. The whole series sits in `af241665..38cac2ce` and is recoverable from history — `git revert ede57bf5` re-applies it (see `VERSIONING.md:102`). Not reproduced since; not scheduled.

---

## 8. The chat bubble can open partly or entirely off-screen to the left

**What you see.** With the model positioned on the left side of the screen, secondary-click the model — two-finger click on a trackpad, or Control-click on any device — and choose Chat: the speech bubble opens partly or entirely off-screen to the left, so it cannot be read.

**Why it happens.** The chat UI is the scene-authored panel `ChatMenuPanel`, a child of the `ChatBot AI` screen-space-camera canvas. `ChatBot` is wired to it — the component's `inputContainer` is that panel and its `chatContainer` is the `Content` object inside it (`Assets/MATE ENGINE - Scenes/Mate Engine Main.unity:161080` and `:161079`). The panel is anchored at the canvas centre with a **fixed** offset — `m_AnchoredPosition: {x: -368, y: -70}`, size 550x600, local scale 0.8 (`:263761`, `:263762`, `:263751`) — so it always sits left of centre. No script in the tree references it: no `.cs` file names it, and the settings-panel edge flip in `Assets/MATE ENGINE - Scripts/Settings/SettingsMenuPosition.cs` does not track it (its list is the settings menus only) — so nothing in C# repositions it at runtime.

Inside that panel the bubbles are positioned by `ChatBot.Start()` (`Assets/LLMUnity/Samples/ChatBot/ChatBot.cs:96`, `:111`), which builds two layouts: `playerUI` with `leftPosition = 0` (`:104`) and `aiUI` with `leftPosition = 1` (`:119`). `Bubble.SetBubblePosition()` copies that into the bubble's pivot and anchors (`Assets/LLMUnity/Samples/ChatBot/Bubble.cs:100`–`:102`) and flips the horizontal offset sign for the right-anchored case (`:105`). So player and input bubbles anchor to the **left** edge of the chat container and AI bubbles to the **right**. Bubble width comes from `bubbleWidth` (`ChatBot.cs:23`, set to 500 in the scene at `Mate Engine Main.unity:161086`) while the bubble column they sit in is 453 units wide with a 17-unit scrollbar inset (`Mate Engine Main.unity:89667` and `:119618`, so about 436 units of usable width) — a bubble is therefore wider than its column and overflows the column on whichever side it is anchored to. That is a layout fact, not a proven cause of the reported case.

There is **no clamp to the display or window bounds anywhere in that path**: `UpdateBubblePositions()` (`ChatBot.cs:351`) writes only the Y coordinate (`:358`) and never touches x, and neither `ChatBot.cs` nor `Bubble.cs` contains any reference to `Screen`, the current resolution, monitors, or a clamp.

The relation to the model is the part that is easy to miss: the pet window *is* the app window, so "the model on the left side of the screen" means the window is sitting near the left display edge — the model's side of the screen is the window's location. `ChatMenuPanel` is a child of that window's canvas, anchored at the canvas centre (anchors 0.5/0.5) with a **fixed** `m_AnchoredPosition.x = -368` and a 550-wide rect, so its left extent sits several hundred units left of the window's centre — by the raw numbers, 368 plus half of 550, about 640 units — regardless of where the window is, and nothing clamps it to the display or the window rect. Near the left edge of a display, or with a narrow window, that puts it outside. This geometry accounts for the observation: a 550-wide panel fixed 368 units left of centre is consistent with the bubble opening off-screen to the left exactly when the window is near the left display edge.

That said, this is **inference, not observation**. The Editor was not run for this entry and no frame-by-frame repro was traced, so the precise clipping path — which stage scissors the panel, and against which boundary — is inferred rather than observed. **The exact cause of the left-edge case therefore remains unconfirmed; do not read this as a confirmed root cause.** The verified facts are the geometry above and the absence of any clamp; the causal chain from window position to the visible clipping is reasoning from those facts.

A practical workaround follows from the same geometry rather than being proven: keep the pet away from the left display edge, or widen the window, and the bubble has room to open on screen.

**Status.** Reproducible as of 2026-12-17 (operator report). A side-following bubble layout — where the widget hugs the model's screen side instead of a fixed side — lived in `c837be7c..0de914e3` ("Chat widget side-follow — bubbles hug model side", including `4ec883a3`, which chose the side from the window position rather than the model's viewport). It was backed out by `ede57bf5` for diluting milestone work, not because it was evaluated as a fix. The repository does **not** record that experiment as a fix for this off-screen case, so read it as where this line of work lived, not as the fix that was removed. It is recoverable from history (`git revert ede57bf5`) if it proves relevant. Tracked as issue #17.

---

## Reporting something not on this list

If it is a live defect, open an issue — this file is for things we already know about. If something here has changed, a docs issue is the right place to say so.
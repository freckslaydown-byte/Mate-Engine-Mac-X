# Known Issues

> **English-only · 英語のみ · 仅英文** — this document is written in English.
> If you are reading a translation (e.g. via browser auto-translate), copy
> **code blocks verbatim** — never translate them — or your configuration will
> break. コード部分は翻訳せず、そのままコピーしてください。代码块请勿翻译，请原样复制。

This is not a bug tracker. It is the short list of things this fork *knows* is wrong, incomplete, or deliberately best-effort, written down so nobody has to rediscover it. Anything that is a live defect and being worked on belongs in the issue tracker; anything here is either working as designed or waiting on work that already exists.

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

## Reporting something not on this list

If it is a live defect, open an issue — this file is for things we already know about. If something here has changed, a docs issue is the right place to say so.
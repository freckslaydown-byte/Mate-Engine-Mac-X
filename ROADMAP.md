# Mate Engine Mac-X — Roadmap

**Editing restricted to the project maintainers** — currently `freckslaydown-byte` and SuperClaw. Changes land via a reviewed `docs/*` PR only. See [VERSIONING.md](VERSIONING.md) for the branching / backout strategy this roadmap runs on.

---

## Vision

> **Make Mate Engine a first-class macOS citizen** — a desktop companion that stays current, capable, and trustworthy as the platform, the technology, and the people around it change.

The roadmap is not a fixed goal; it is guided by three pillars:

1. **macOS currency** — track every major macOS release. Fix what breaks, adopt what improves: windowing, permissions, Retina / Apple silicon, AppKit & SwiftUI.
2. **Advancing technology** — keep the AI / voice stack current: on-device LLMs, TTS, input methods. Upgrade deliberately, never blindly.
3. **Changing use cases** — follow how people actually use a desk companion: convenience, companionship, accessibility, and shifting social norms.

**Non-negotiables (ground rules):**

- **Privacy first** — never send screen / mouse / keyboard data anywhere. The daemon handshake sends only program name, hostname, and model info.
- **Honor the lineage** — stay mergeable with upstream [`CJackHwang/Mate-Engine-Mac-X`](https://github.com/CJackHwang/Mate-Engine-Mac-X); credit `BNDSer/Mate-Engine-Mac` and `shinyflvre/Mate-Engine`.
- **Everything revertible** — features land as milestones, corrections land as patches, and each one can be backed out with a single `git revert`.
- **Localization is preserved, never regressed** — the app ships 13 locales (Unity Localization), with Japanese and Chinese (simplified + traditional) as priority audiences. Every user-facing change ships with all maintained locales updated; a feature that breaks an existing translation does not land. README stays trilingual (EN / JA / ZH).

---

## Milestones (from the fork, Aug 2026)

The fork starts at `v1.0.0` (2026-08-02). Every milestone lives on its own branch.

| ID | Milestone | Branch | Status |
|----|-----------|--------|--------|
| M1 | SuperClaw daemon handshake — report program + hostname + model on startup and model change | `feature/daemon-handshake` | **DONE** (2026-09-01) |
| M1a | SuperClaw daemon lifecycle — handshake protocol v2 (`event: "hello"` on startup, `event: "goodbye"` on quit) so a daemon can track presence; extension of M1, not a new milestone | `feature/daemon-lifecycle-goodbye` | **DONE** (2026-09-25) — goodbye is sent best-effort and synchronously from `OnApplicationQuit` (1s timeout; coroutines do not finish during quit); presence only, the app does not act on a departure. Refs #11. Merged at `707522fa` (merge PR #13) |
| M2 | SuperClaw daemon command channel — remote speak via GPT-SoVITS TTS | `feature/daemon-commands-no-ui` | **DONE** (2026-09-03) — shipped from `feature/daemon-commands-no-ui`, which carries none of the backed-out drag commits; the dirty `feature/daemon-commands` branch was retired |
| M3 | macOS dev loop — `update_macos.sh` pull / build / kill / install | `main` | **DONE** (2026-09-02) |
| M4 | Licensing & third-party compliance — NOTICE.txt, license index, folder fixes | `docs/licensing` | **DONE** (2026-09-02) |
| M5 | Roadmap & versioning governance — this file + VERSIONING.md | `docs/roadmap` | **DONE** (2026-09-03) |
| M6 | Land the chat/drag revert (`ede57bf5`) so no milestone branch carries backed-out work | `fix/revert-drag-chat` | **CANCELLED** (2026-09-03) — superseded: `feature/daemon-commands` (the only branch carrying the backed-out work) was deleted, so nothing remains to revert on `main` |
| M7 | First release from this fork — publish `v1.1.0` (`main` = tag + universal build + `MateEngineX-vX.Y.Z-macOS.zip` + DMG + GitHub Release, so README "Download & Usage" becomes true) | `main` (release) | **DONE** (2026-09-05) — `v1.1.0` tagged at `2154a60c` (merge PR #8); `MateEngineX-v1.1.0-macOS.zip` + DMG published to [Releases](https://github.com/freckslaydown-byte/Mate-Engine-Mac-X/releases) |
| M8 | Dance-along — pet hears a song it already "knows" and dances the matching choreography (fingerprint library ↔ VMD-derived Unity dance clips, auto-played in sync) | `feature/dance-along` | **QUEUED** — scoped as backlog items B7–B12 |

### Backlog (proposed, unstarted)

| ID | Proposal | Pillar |
|----|----------|--------|
| B1 | macOS version-currency pass — verify and fix on the current macOS release | macOS currency |
| B2 | AI / voice stack modernization — LLM model upgrade path, TTS quality | Advancing technology |
| B3 | Convenience / companionship review — multi-monitor placement memory, accessibility | Use cases |
| B4 | Upstream sync cadence — periodic merge from upstream master | Lineage |
| B5 | Localization preservation pass — audit all 13 locale tables for completeness, QA the core flows (settings, chat, daemon, window controls) in JA + ZH, and stand up a feedback channel for those audiences | Use cases |
| B6 | Pause all screen observation while the Mac is locked — cursor-pos, window-occlusion probe, and desktop capture (ambient lights) stop when `com.apple.screenIsLocked@` fires; resume on `screenIsUnlocked`; poll `CGSessionCopyCurrentDictionary()` as fallback. No new permissions. Daemon TTS command channel keeps working | macOS currency / privacy |
| B7 | Daemon song library — `song_library.py`: ingest song sources (`yt-dlp` audio, local files) → chromaprint fingerprints (`fpcalc`) → `songs.jsonl` entries keyed by stable song ID | Advancing technology |
| B8 | Daemon audio listening — `audio_ingest.py` HTTP endpoint receiving audio chunks; VAD gate so speech is not fingerprinted; sliding-window fingerprint match against the library; on match append a `dance` command (song ID) to `commands.jsonl` | Advancing technology |
| B9 | Mac-side audio capture — mic capture path streamed to `audio_ingest` (reuse the existing `MacAudioMonitor`/native plugin surface where possible); system-audio capture for "pet hears what plays in the browser" deferred to a follow-up | Advancing technology |
| B10 | Daemon → Custom Dance Player bridge — new `dance` command consumable by the familiar's existing poll loop → `CustomDancePlayer.AvatarDanceHandler.PlayByStableId(...)` (bundle already in `StreamingAssets/CustomDances`); single-instance first, `AvatarDanceSync` reuse later | Advancing technology |
| B11 | VMD → Unity dance bundle pipeline — MMD bone map to VRM humanoid bones + converter to `AnimationClip`; editor-time bundle builder emitting the CustomDances `.unity3d` format (`[Dance].controller` + `.anim` + audio, validated by `MESDK`/VrmValidator); one-time per song | Advancing technology |
| B12 | Dance-along sync + PoC — pass detected song-start offset / BPM with the dance command so playback begins on the downbeat; land the first curated song end-to-end (YouTube source + `.vmd`); document the curation workflow (sources, licenses, format) | Advancing technology / use cases |

### Backed-out changes (logged for history)

| Change | Commits | Backed out | Reason | Lesson |
|--------|---------|------------|--------|--------|
| Chat widget side-follow (bubbles hug model side) | `c837be7c..0de914e3` | `ede57bf5` (2026-09-03) | Diluted milestone work; a behavior change should have been its own fix branch | Experimental UX changes go on `fix/` or `experiment/` branches, never milestone branches |
| Raw drag-to-cursor model placement | `af241665..38cac2ce` | `ede57bf5` (2026-09-03) | Same | Same |

---

## Stay-on-track checklist

Before any change, answer:

1. **Which lane?** A roadmap feature goes to `feature/<milestone>`. A correction to shipped behavior goes to `fix/<slug>`. A "see if it feels better" experiment goes to `experiment/<name>`.
2. **Which pillar?** macOS currency / advancing technology / use cases / lineage. If none of these, defer.
3. **Revertible?** Can it be undone with one `git revert`? If not, split it up.
4. **Documented?** Milestones update this file when they ship. Reverted fixes get logged in the table above.
5. **Localized?** Any user-facing string change updates all 13 locale tables (JA + ZH priority). If a translation can't be provided for a new string, the feature waits — localization is a ship blocker, not a follow-up.

### Issue report template

Use this when opening an issue on the fork's tracker (see Issues & triage in [VERSIONING.md](VERSIONING.md)). Fill in what you can — a well-classified report triages faster.

```markdown
**Summary** <!-- one line: what's wrong -->

**Environment**
- macOS version:
- Chip: Apple Silicon / Intel
- App version (and build if known):
- Unity version (only if building from source):

**Reproduction**
1. <!-- steps -->
2. <!-- ... -->

**Expected** <!-- what should happen -->
**Actual** <!-- what happens instead -->

**Classification guess** <!-- pick one: bug / hotfix / enhancement / localization / macos-version / docs -->
**Localization impact** <!-- which locales are affected, if any -->
**Related roadmap pillar** <!-- macOS currency / advancing technology / use cases / lineage -->
```
# Parakeet TDT 0.6B v3 (int8) as local speech recognition (2026-10-22)

Klacks has a third local speech-to-text engine next to Whisper small and Whisper large-v3-turbo: NVIDIA
Parakeet TDT 0.6B v3 (int8, sherpa-onnx), served by the new service `Klacks.Stt`. It runs on CPU only, needs no
API key, is free (CC-BY-4.0) and needs internet only for the one-time model download (~490 MB archive).
Design: `docs/superpowers/specs/2026-10-22-parakeet-stt-design.md`, plan: `docs/superpowers/plans/2026-10-22-parakeet-stt.md`.

## Where it lives

- **Repo:** `HeribertG/Klacks.Stt` (public, AGPL-3.0), tracked by the super repo as a gitlink — never copied
  into the super repo (same rule as `Klacks.Updater`, whose flat mirror was replaced by a gitlink on 2026-10-22).
  Work happens directly on `main`; image `ghcr.io/heribertg/klacks-stt` (`main` → `:edge`, tag `vX.Y.Z` →
  `:X.Y.Z` + `:latest`). Compose pins `KLACKS_STT_TAG`, the pinned version lives in `Klacks.Api/deploy/stt-version`.
- **Runtime:** NuGet `org.k2fsa.sherpa.onnx` 1.13.8, `ModelType = "nemo_transducer"`,
  `DecodingMethod = "greedy_search"`. Model archive
  `sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8.tar.bz2` (487,170,055 bytes, SHA-256
  `5793d0fd397c5778d2cf2126994d58e9d56b1be7c04d13c7a15bb1b4eafb16bf`), verified before extraction. **Values up to 1.1.1; replaced in 1.2.0, see below.**
- **HTTP contract (Speaches-compatible subset):** `GET /health`, `GET /v1/models`, `POST /v1/models/{id}`
  (download + verify + extract, idempotent), `POST /v1/audio/transcriptions` (multipart `file`/`model`/
  `language`/`prompt` → `{ "text" }`; `prompt` ignored). Model id `parakeet-tdt-0.6b-v3-int8`.

## Behaviour worth knowing

- **Languages:** 25 European languages (bg cs da de el en es et fi fr hr hu it lt lv mt nl pl pt ro ru sk sl
  sv uk). Not covered among the Klacks UI languages: ar he id ja ko ms nb th vi zh. A request with an uncovered
  `language` gets 400 `unsupported_language`; Klacks.Api maps it to `UnsupportedSttLanguageException` and the UI
  shows `klacksy.voice.errors.stt-unsupported-language`. Default engine (`WhisperPluginConstants.GetDefaultAlias`,
  language from `IInstallationLanguageResolver`): native → always Parakeet (Whisper is Docker-only); Docker →
  Parakeet when the installation language is covered (region suffix ignored, blank counts as covered), otherwise
  `large-v3-turbo`. The coverage list exists twice and must stay identical: `ParakeetLanguageCoverage` (Api) and
  `ParakeetLanguages` (Klacks.Stt).
- **Chunking is mandatory:** quality drops on input above ~60 s, so audio longer than 25 s is split at the
  quietest 100 ms window between 20 and 25 s.
- **Limits (security review):** WAV only, 8–48 kHz, 1–8 channels, max 600 s (→ 413); concurrency gate 2 running
  + 4 queued (→ 429); requests with an `Origin` header → 403; `AllowedHosts` `localhost;127.0.0.1;klacks-stt`;
  optional bearer `ApiKey` (not wired yet — the Api stores provider keys encrypted, the updater cannot write them;
  residual risk: other local users on the same PC).
- **Memory:** ~850 MB after load, more on long input; lazy load, unload after idle. Docker limit 2G / 2 CPUs.
- **Spike numbers** (win-arm64, 2 threads): 6.35 s German speech in 0.41 s. Production measurement pending.

## Klacks.Stt 1.2.0: republished archive, second model (2026-12-16)

- **k2-fsa replaced the Parakeet archive under the same name on 2026-12-14.** The fixed checksum of Klacks.Stt up to 1.1.1 no longer matches,
  so **every new installation of the model fails** there (Klacks and Auditus); models already installed keep working. Klacks.Stt **1.2.0**
  (`9eb3006`) pins the new archive. Auditus pins 1.2.0; **Klacks.Api still pins 1.1.1 and needs the bump (`deploy/stt-version` + compose defaults)
  and a release.** Lesson: a checksum protects against a swapped file but also makes us depend on the publisher; an own copy of the archive
  as a release asset would end that (proposed, not decided).
- **The new archive hears as well as Ribbon 1.** The owner's eight sentences through the real service 1.2.0: new Parakeet 3 wrong words of 36,
  Ribbon 1 also 3, old Parakeet 8. This replaces the recommendation "Ribbon 1 is better" of the measurement below.
- **Second model:** `ribbon-1-int8` (OpenWhispr, AGPL-3.0). The transcription form takes the field `model`; one recognition model is loaded at
  a time, a request for the other one swaps it. The new files need `bpe.vocab`.
- **Memory:** with the voice loaded about 1.4 GB (Parakeet) or 1.9 GB (Ribbon 1) with the environment variable `MALLOC_ARENA_MAX=2`
  (Linux); without it glibc keeps much more after long input.

## Klacks.Stt 1.3.0: admin key from a file, version route (Stand 2026-12-19)

- **Tag `v1.3.0` on `ac5a352`, set 2026-12-19; the image build (`Build & Push`, tag and main) is green.** New: `Stt:ApiKeyFile` (env
  `Stt__ApiKeyFile`) reads the admin key from a file, so a host service no longer needs the key in its environment; and `GET /version`
  reports the running version (route `VersionRoute` in `SttEndpoints.cs`). Atrium (the shared PostgreSQL + Stt base of Auditus, Dictor
  and Ratio) raised its Stt floor from 1.2.0 to 1.3.0 because of this (see `atrium/atrium-overview-2026-12-18.md`).
- **Pins unchanged:** Klacks.Api `deploy/stt-version` is still `1.1.1`, so the 1.2.0 bump (new Parakeet archive) is still open for Klacks;
  Auditus pins 1.2.0 (`deploy/stt-version`, commit `9eb3006`) and does not use 1.3.0 yet.

## Same model, different ears (measured 2026-12-16, old archive)

The owner reported near misses in Auditus ("Seltsam im Nebel" became "Ebel", "Neben", "Leben"). Measured with eight sentences of the
owner, six usable (36 words; the other two were cut by the test page), recorded as Auditus records. CPU, 2 threads, about 7 s of sound.

| Recognition | Wrong words of 36 | Time per sentence |
|---|---|---|
| Parakeet v3 int8 of k2-fsa through sherpa-onnx (what Klacks.Stt ships) | 8 | 0.7 s |
| the same files behind the NeMo sound preparation of `onnx-asr` | 4 | 0.7 s |
| Parakeet v3 int8 of `onnx-asr` (other int8 files and NeMo preparation) | 3 | 0.6 s |
| Parakeet v3, full precision, `onnx-asr` | 3 | 1.0 s |
| **OpenWhispr Ribbon 1 int8 (fine-tuned Parakeet v3) through sherpa-onnx** | **3** | **0.6 s** |
| Orukeet int8 (fine-tuned Parakeet v3) through sherpa-onnx | 5 | 0.6 s |
| Whisper large-v3-turbo int8 (speaches) | 2 | 12 to 13 s |

- **The model was not the weak point, the old package of it was** (fixed by the archive of 2026-12-14, see above): the int8 files and the sound preparation of sherpa-onnx each cost words. With
  a clean computer voice every variant is free of errors, so a test with synthetic speech does not show this.
- `FeatureDim` 80 or 128 makes no difference: sherpa-onnx takes the value from the model.
- **Ribbon 1 has the same four files and loads the same way**, so it could replace the model archive without new code. It writes numbers as
  words ("zweiundvierzig Franken fünfzig", where Parakeet wrote "42,50" and lost "Franken"), gives empty text for silence and noise, needs about
  400 MB more memory (1.2 GB loaded, 1.5 GB peak instead of 0.8 and 1.1 GB), and is licensed AGPL-3.0 (Parakeet: CC-BY-4.0).
  Measured with the Python package sherpa-onnx 2.0.4; checked since in Klacks.Stt itself (1.2.0, see above).
- A small local language model does not repair this: OpenWhispr Text Edit 2B left six of six misheard sentences unchanged.
- Wispr Flow cannot be built in: its API was closed to new partners on 2026-12-16. OpenWhispr is an app around local models (Whisper,
  Parakeet, Ribbon 1, Cohere, Orukeet).
- Limits: one speaker, one microphone, six sentences, German only.

## Installation and engine switch

- One plugin card "Local speech recognition (Parakeet / Whisper)", three aliases: `parakeet-v3`, `small`,
  `large-v3-turbo`. The admin picks exactly one engine; installing one stops the other.
- All three share provider GUID `7f3d2a10-0000-4000-8000-57705731a001`; the stored engine value stays
  `custom:{guid}` across switches, the updater upserts `name`/`api_url`/`language_model` per engine.
- The speech settings dropdown (`sttEngine`) has a fixed entry `local` (UI-only value). It is persisted as
  `custom:{guid}` only once an engine is installed; before that the entry offers the install.
- Updater queue reuses `update_history` operation types `WhisperInstall=2` / `WhisperUninstall=3`, alias in
  `TargetVersion`. Order on switch: start the target, wait until ready, install the model, upsert the provider
  row, only then stop the other engine; on failure the newcomer is rolled back. Install timeout 35 min.
- **Docker:** compose service `klacks-stt` (profile `parakeet`, port 8000, volume `stt_models`);
  `whisper-stt` is now behind `profiles: ["whisper"]`. **Precondition:** `COMPOSE_PROFILES` in the server `.env`
  must contain `whisper`, otherwise an existing Whisper disappears on deploy — `deploy.yml` and
  `reset-and-deploy.yml` run `deploy/scripts/ensure-compose-profile.sh`, which adds the profile of every running
  local STT container (gap: a Whisper container that is stopped at deploy time is not detected).
- **Image availability:** compose pulls `klacks-stt:1.0.0` and `native-windows.yml` checks out Klacks.Stt at
  `v1.0.0` (both from `deploy/stt-version`, guarded by `SttImagePinGuardTests`). A new Stt version needs a
  `vX.Y.Z` tag in Klacks.Stt (set by hand — `release.ps1` covers only Api/Ui), a green `build-push`, then the bump
  in `deploy/stt-version` + all four compose defaults. The ghcr package `klacks-stt` must be public for on-prem pulls.
  `scripts/release.ps1` checks the pin (tag `v<pin>` exists in Klacks.Stt, compose defaults equal the pin) and can
  tag Klacks.Stt itself with `-SttVersion X.Y.Z` (logic in `scripts/release-stt.ps1`).
- **Stt updates on-prem without a command line** (owner rule 2026-10-22: customers never touch a terminal or
  `.env`): the customer's compose comes from the Marketplace template and keeps `${KLACKS_STT_TAG:-1.0.0}`
  forever. Therefore `deploy.yml` builds the Api image with `KLACKS_STT_VERSION` from `deploy/stt-version` into the
  label `org.klacks.stt-version`; on every Docker app update the updater (`DockerSttTagSynchronizer`) reads the
  label of the pulled Api image (`docker image inspect`), writes `KLACKS_STT_TAG` to `.env` together with the
  Api/Ui tags and, when `COMPOSE_PROFILES` contains `parakeet` and the tag changed, pulls and recreates
  `klacks-stt`. A missing or invalid label (older Api images) leaves the tag alone; an Stt failure never fails the
  app update. The label has the same trust level as the Api image itself (pulled by tag). Native installs get the
  new `KlacksStt.exe` with the native bundle. Guard: `SttImagePinGuardTests.ApiImage_CarriesThePinnedSttVersionAsLabelForTheUpdater`.
- **Native Windows (office PC):** the package ships `KlacksStt.exe`, registered as service `KlacksStt` on
  `http://localhost:5091`, virtual account `NT SERVICE\KlacksStt`, start type Disabled until an engine is
  installed. The updater registers the service on older installs that lack it (converging registration, the
  service Environment multi-string is written last as completion marker) and pauses it during native bundle
  switches. Whisper stays Docker-only.

## Pitfalls met while building

- `Klacks.sln` must keep CRLF; after a scripted edit add it with `git -c core.autocrlf=false add`, otherwise
  every line shows as changed.
- `WebApplicationFactory` never disposes a host whose `Start()` throws — override `CreateHost` to dispose and
  rethrow, or startup-failure tests leak hosts.
- Licences: Parakeet © NVIDIA CC-BY-4.0 (converted by k2-fsa), sherpa-onnx Apache-2.0; attribution in
  `Klacks.Stt/NOTICE` and on the install card.

# Audio & Settings Configuration Guide (Phase 11)

## Architecture Overview

- **`InvestigationAudioSettingsSO`** (`Assets/InvestigationDesigner/Data/InvestigationAudioSettings.asset`): Persistent `ScriptableObject` storing versioned General Audio, Connection Audio (`Correct`, `Wrong`, `Useless`), and Dialogue/Idle Audio preferences.
- **`InvestigationAudioSettingsService`**: Centralized runtime resolver used by `DetectiveGameManager` and `DialoguePlaybackAdapter` (via `DialogueReactionTrigger`) without creating competing AudioManagers.
- **`InvestigationAudioSettingsValidator`**: Non-fatal validator checking missing clips, invalid volumes, schema version, and disabled categories.

## General Audio Settings

- **Enable Audio**: Global on/off switch for all connection and reaction audio.
- **Mute All**: Silences playback immediately without altering saved volume sliders or `AudioClip` assignments.
- **Sliders**: `Master Volume`, `Voice Volume`, `Sound Effects Volume`, and `Dialogue Volume` (clamped `[0, 1]`).

## Connection Audio & Bulk Assignment

Three independent connection outcome categories exist:
1. **Correct Connection**
2. **Wrong Connection**
3. **Useless / Irrelevant Connection**

### Bulk Assignment Workflow
1. Open `Tools → Investigation Designer → Settings`.
2. In **Bulk Audio Assignment**, select an `AudioClip` and choose a target group:
   - `All Connection Outcomes (Correct + Wrong + Useless)`
   - `Correct + Wrong`
   - `Correct + Useless`
   - `Wrong + Useless`
3. Click **Apply Audio**.
4. The `AudioClip` reference is **copied independently** into each targeted category. Replacing or clicking **Clear Audio** on any individual category afterward never affects the others.

### Individual Assignment & Preview
- Each category has its own **Enable Audio** toggle, **AudioClip** selector, **Volume** slider, **Preview Audio** button, and **Clear Audio** button.
- **Preview Audio** uses an isolated hidden `AudioSource` in the Editor and never triggers `DetectiveGameManager`, `MistakeCounterService`, `ConnectionManager`, or `DialogueReactionCoordinator`.

## Runtime Integration & Legacy Fallback

- `DetectiveGameManager.CheckAndPlayConnectionAudio` classifies the attempt using existing connection validation (`IsConnectionCorrectForActiveBoard`) and `isUseless` clue metadata (`Correct`, `Wrong`, `Useless`), then resolves clip & volume via `InvestigationAudioSettingsService.ResolveConnectionAudio` (one `PlayOneShot` per connection event; never on save loads or connection removal).
- When no `InvestigationAudioSettingsSO` is assigned, `DetectiveGameManager` preserves exact legacy `CorrectAudio` / `WrongAudio` playback.
- `DialoguePlaybackAdapter` resolves reaction and idle audio through `InvestigationAudioSettingsService.ResolveDialogueAudio`, preserving `DialoguePlaybackQueue`, `MistakeCounterService`, story-dialogue protection, and `PlayerPrefs` save keys (`DiscoveredClues_Save`, `DetectiveBoardSaveData`).

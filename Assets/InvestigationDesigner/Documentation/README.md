# Investigation Designer — Detective Rajappan

Investigation Designer is a modular Unity Editor authoring suite and backward-compatible runtime system for **Detective Rajappan** (Unity `6000.3.5f2`). It enables configuring cases, suspects, clues, cross-suspect visibility, deductions, visual investigation graphs, dynamic dialogue reactions, mistake tracking, board layouts, and investigation progression via `ScriptableObject` assets without modifying core gameplay scripts.

## Location & Opening the Window

- **Editor Window**: `Tools → Investigation Designer`
- **Runtime Data & Services**: `Assets/InvestigationDesigner/Runtime/` (`InvestigationDesigner.Runtime.asmdef`)
- **Editor UI & Graph**: `Assets/InvestigationDesigner/Editor/` (`InvestigationDesigner.Editor.asmdef`)
- **Migrated Case Data**: `Assets/InvestigationDesigner/Data/` (`Case_RajappanMurder.asset`)

## Sections Overview

| Section | Purpose |
|---|---|
| **Dashboard** | Active case metrics, default clue visibility policy, and quick navigation |
| **Cases** | Case browser, safe duplication, dependency overview, and explicit scene activation |
| **Suspects** | Suspect profiles, board indices (`0–3`), unlock conditions (`All`/`Any`), and linked clues/deductions |
| **Clues** | Searchable clue browser, prefab drag-and-drop registration, ownership, and cross-suspect visibility |
| **Investigation Graph** | Shader-Graph-inspired visual node editor for clues, suspects, connections, deductions, conditions, dialogue, events, and progression |
| **Deductions** | Deduction rule browser/inspector, validity conditions, Graph sync, and victory threshold config |
| **Dialogue Designer** | Reaction groups, mistake counter config, dialogue arrays (6 selection modes), idle scheduler, and playback debugger |
| **Board Designer** | Board definitions (`0–3+`), `BoardLayoutConfigSO` authoring, and cross-board clue visibility overview |
| **Progression** | Stage definitions, auto/manual transitions, victory configuration, and non-destructive simulator |
| **Validator** | Centralized `CaseDefinitionValidator` diagnostics across Case, Board, Clue, Deduction, Progression, Dialogue, and Runtime Compatibility |

## Basic Workflow for Creating a Case

1. Open `Tools → Investigation Designer → Cases` and click **+ New Case** (or **Duplicate Safely** on an existing case).
2. Configure **Suspects** (`0..N` unique board indices) and register clue prefabs in **Clues**.
3. Author **Deductions** linking clues to target suspects, and visualize/wire flows in **Investigation Graph**.
4. Configure **Board Designer** layouts, **Progression** stages & victory rules, and **Dialogue Designer** reactions/mistake thresholds.
5. Run **Validator** until zero `Error`-level issues remain, then test in a duplicated scene before explicit activation.

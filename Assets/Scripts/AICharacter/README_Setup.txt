DETECTIVE RAJAPPAN — HOUSEHOLD RESIDENT AI STARTER

Important source-file note:
The uploaded Pasted text(4).txt contains DialogueManager.cs, not the existing resident/patrol AI implementation. These scripts are therefore a modular starter implementation based on the behaviour described in chat; they are not a patch against an inspected guard AI script. Back up your project and test in a duplicate scene first.

WHAT THIS PACKAGE DOES
- Residents choose changing destinations from configured routine points, avoiding recent repeats where possible.
- Residents use vision range + field-of-view + a raycast to confirm the player is actually visible.
- Visual identification requires an uninterrupted clear view for a difficulty-dependent duration.
- Room privacy can add suspicion while a resident can see the player inside that room.
- Sound and suspicious interactions make residents investigate; those events do not automatically catch the player.
- Residents have small unexpected pauses/look turns and an optional scene-level event director.
- Simple is the default difficulty.

UNITY SETUP
1. Copy all .cs files into Assets/Scripts/HouseholdAI/.
2. Ensure AI Navigation / NavMesh is baked for the house. Every resident must start on a valid NavMesh.
3. Add StealthDifficultyManager to one active scene object. Leave Starting Difficulty = Simple.
4. On each resident:
   - Add HouseholdResidentAI (it requires NavMeshAgent).
   - Assign the Player transform, or tag the player GameObject "Player".
   - Assign Eyes (optional child transform at head height).
   - Add routine point transforms to Routine Points (empty transforms placed at veranda, kitchen, living room, etc.).
   - Set the visionBlockers LayerMask to layers containing walls/doors/furniture AND the player layer. Make sure the player's collider is hit by the raycast. Trigger colliders are ignored.
   - Tune NavMeshAgent speed/acceleration and stopping distance for a resident, not a guard.
5. Create room zones:
   - Add a BoxCollider (or another collider) to each room volume and enable Is Trigger.
   - Add HouseholdRoomZone to the same GameObject.
   - Set roomName and Privacy (CommonArea / SemiPrivate / Private / Restricted).
   - Ensure the player's collider enters the trigger. If using CharacterController, trigger callbacks should work; otherwise check Rigidbody/physics setup.
6. Optional unexpected turns:
   - Assign Unexpected Look Targets to a resident (window, doorway, veranda).
   - Or add UnexpectedTurnDirector and configure resident/destination events.
7. Subscribe to PlayerCaught if you want to open your existing capture/game-over UI. Do not connect proximity alone to game-over.
8. UI difficulty buttons can call StealthDifficultyManager.Instance.SetDifficulty(0) for Simple, (1) for Normal, and (2) for Hard. If you want persisted selection, call LoadSavedDifficulty() at startup after the manager is initialized.

INTEGRATION NOTES / LIMITATIONS
- This is a starter system, not a fully tested drop-in replacement for your existing AI. The existing AI script was not included in the uploaded text.
- The current capture event occurs when the resident has visually identified the player and reaches confrontation distance. If you prefer a chase/escape window, replace that section with your own capture interaction.
- Room entry alone does not catch the player. Private-room suspicion only rises when the resident has line of sight to the player inside that room.
- Door/drawer/clue scripts can call resident.ReportSuspiciousAction(amount, reactionText).
- Sound emitters can call resident.HearSound(soundPosition, suspicionAmount).
- To avoid false vision failures, use a sensible visionBlockers layer mask and ensure the player collider is on a layer included in it.
- In this initial version, reactionTimer is reserved for extension; visual identification currently changes the resident to Confronting immediately after the configured clear-view duration. Add an explicit delayed transition if desired.

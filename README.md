# Wildlock: The Ruby Vein — Frontier Story Campaign & 2v2 Hero Arena

**Developer:** Amr Mohamed Salah Abdelhalim (`58-12817`)  
**Course:** DMET 909 — Video Game Design (German University in Cairo)  
**Engine:** Unity 6 (`6000.3.24f1`) — Universal Render Pipeline (URP), Cinemachine 3, Input System, TextMeshPro  
**GitHub Repository:** [https://github.com/AmrMohamed05/wildlock](https://github.com/AmrMohamed05/wildlock)  
**Assignment 3 Story Campaign Video:** [Watch on Google Drive](https://drive.google.com/file/d/15zDGjGnHD9iQaRAZ7nJvnbykpivAYjnz/view?usp=sharing)  
**Assignment 3 Game Design Document (PDF):** [`Abdelhalim_Amr_GDD.pdf`](Abdelhalim_Amr_GDD.pdf)  
**Assignment 2 Arena Prototype Video:** [Watch on Google Drive](https://drive.google.com/file/d/12bxyqW55NgxTU67W8LMiNBLiAcNZR6_l/view?usp=sharing)  

---

## Overview

**Wildlock** is a fast-paced 2v2 3D Hero Arena Shooter set in a stylized Wild West frontier town surrounded by a vast red-rock canyon basin. Teams battle over a central **Ruby Mine Cart** that spawns Red Gems every 7 seconds. To win, a team must collect **10 or more Red Gems** and survive a frantic **30-second Showdown Countdown**.

---

##Prototype Features

### 1. Player Actions (5+ Distinct World-Altering Actions)
1. **Object Collection & Extraction (`Walk Over` / `E`):** Collect rotating Red Ruby Gems spawned around the central Mine Cart (or press `E` at the Mine Cart to extract a bonus vein).
2. **Destructible Cover & Explosive Barrels (`Left-Click` Shoot / `G` Dynamite):** Fire the Six-Shooter Revolver or throw lit Dynamite sticks to shatter **Wooden Supply Crates** (dropping hidden Red Gems) and detonate **Black-Powder TNT Barrels** in chain-reaction AoE blasts.
3. **Scripted World Events (`E` / Step Trigger):**
   - Swing open the **Saloon Batwing Doors** (`E`) to ignite interior chandeliers.
   - Unlock the **Sheriff's Armory Vault Gate** automatically upon collecting **5 Gems**.
   - Step onto **Steam-Powered Balcony Jump Pads** to launch onto elevated Saloon and Mine roofs.
   - Trigger the **30-Second Showdown Siren & Cutscene** upon reaching **10 Gems**.
4. **Environmental State Change (`E` / Shoot Generator Switch):** Flip the **Arena Generator & Defense Lever** near the Water Tower to dynamically raise the **Central Sniper Platform**, raise **Motorized Iron Cover Barriers**, and power on the **Overhead Town Floodlights**.
5. **Affecting NPC Behavior & Autonomous Units (`Left-Click` / `E` / `Q` / `H`):**
   - **Enemy Outlaw Bots (`Guard` & `Lu` from Adam Character Pack):** Patrol the town, transition to `AlertChase` when approached or shot, stun when pistol-whipped (`E`) or hit by dynamite, and drop 2 Red Gems when eliminated.
   - **Friendly Duo Partner (`Adam` from Adam Character Pack):** Press `E` near Adam to cycle his tactical AI state (`FollowPlayer`, `DefendMineCart`, `Patrol`).
   - **Deployable Sheriff Auto-Turret (`Q`) & Frontier Healing Totem (`H`):** Spawn autonomous combat and healing units on the battlefield.
6. **Modifying Player Stats, Inventory & HUD:** Collecting Red Gems, **Frontier Health Elixirs (+250 HP)**, and **Six-Shooter Ammo Crates** updates the live HUD, unlocks the 5-gem Armory Gate, and triggers the 10-gem countdown.

### 2. Camera Movements (Cinemachine 3)
- **Third-Person Follow View (`[1]` or `[C]`):** Over-the-shoulder `CinemachineThirdPersonFollow` camera with **Right-Click (`Mouse1`)** smooth ADS zoom.
- **First-Person POV View (`[2]` or `[C]`):** Eye-level `CinemachineCamera` for precision gunslinger aiming.
- **Cinematic / Objective Transition Camera (`[3]` or `[V]`):** Smoothly blends via `CinemachineBrain` onto the Central Mine Cart & Rising Sniper Platform when flipping the Generator Switch, reaching 10 Gems, or pressing `V`/`3`.
- **Tactical Arena & Outer Vista Overview (`[4]`):** High-angle `CinemachineCamera` showcasing the town arena and surrounding non-playable canyon terrain.

### 3. Lighting Behaviors
- **Day/Night Cycle & Time Shift (`[T]` Step / `[Y]` Auto-Cycle):** Smoothly transitions directional sun/moon angle, color temperature, ambient lighting, and atmospheric fog across **High Noon**, **Crimson Sunset**, and **Midnight Overtime**.
- **Player-Controlled Western Lantern & Aim Spotlight (`[F]` Toggle):** Toggleable personal oil lantern (`PointLight` + `SpotLight` cone) attached to the player hero.
- **Environment- & Event-Triggered Lighting:**
  - Entering the **Gold Mine Cavern** or **Saloon Interior** trigger zones dims exterior sunlight and boosts flickering wall torches.
  - Flipping the **Arena Generator Switch** powers on 4 overhead **Town Floodlights**.
  - Reaching **10 Gems** activates pulsing crimson **Showdown Alarm Beacons** around the central Mine Cart.

---

## Controls Summary

| Key / Input | Action |
| :--- | :--- |
| **W, A, S, D** | Move Gunslinger |
| **Left Shift** | Sprint |
| **Space** | Jump |
| **Left-Click** | Fire Six-Shooter Revolver |
| **Right-Click (Hold)** | Precision Aim Down Sights (Cinemachine FOV & Distance Blend) |
| **R** | Reload Revolver (6 Rounds) |
| **E** | Interact (Flip Generator Lever, Open Doors, Command Duo Partner, Mine Cart) |
| **G** | Throw Lit Dynamite Stick (AoE Explosion) |
| **Q** | Deploy Autonomous Sheriff Auto-Turret |
| **H** | Deploy Frontier Healing Totem (+HP Aura) |
| **F** | Toggle Player Western Lantern & Aim Spotlight |
| **C** (or **1 / 2**) | Toggle Cinemachine 3rd-Person / 1st-Person Camera |
| **V** (or **3 / 4**) | Trigger Cinemachine Objective Cutscene / Arena Overview Camera |
| **T** / **Y** | Step Time-of-Day Preset (Noon / Sunset / Midnight) / Toggle Fast Auto-Cycle |
| **M** | Swap Playable Hero Skin (`Guard`, `Lu`, `Adam`, `Kyle`) |
| **Tab** | Show / Hide Live Assignment 2 Verification Checklist |
| **Esc** | Lock / Unlock Mouse Cursor |

---

## Assignment 3 — Story Campaign ("Wildlock: The Ruby Vein")

### Engine, Version & Setup
- **Unity Version:** Unity 6 (`6000.3.24f1`), Universal Render Pipeline (URP), Cinemachine `3.x`, Input System, TextMeshPro (`com.unity.ugui`).
- **Setup from Repository:**
  1. Clone or download ZIP and open the root folder in Unity Hub using Unity `6000.3.24f1`.
  2. Scenes are pre-built and registered in **File > Build Settings** in narrative order:
     1. `Assets/Scenes/A3/MainMenu.unity`
     2. `Assets/Scenes/A3/Level1_SilverHorseshoe.unity`
     3. `Assets/Scenes/A3/Level2_HollowMine.unity`
     4. `Assets/Scenes/A3/Level3_RubyRidge.unity`
     5. `Assets/Scenes/SampleScene.unity` *(Original Assignment 1/2 2v2 arena prototype preserved intact)*
  3. Open `Assets/Scenes/A3/MainMenu.unity` and press **Play**.
  4. *(Optional Rebuild / Validation in Editor)*: Use top menu **Wildlock > Assignment 3 > Build Assignment 3 Scenes** and **Wildlock > Assignment 3 > Validate Story & Self-Test**.

### Story Campaign Play Path
1. **Main Menu (`MainMenu.unity`):** Click **Start Campaign** (or **Level Select** once chapters unlock, **Restart Campaign** to wipe progress, **Quit** to exit).
2. **Chapter I — Silver Horseshoe (`Level1_SilverHorseshoe.unity`):**
   - Watch the opening text crawl & town flyover (`CUT_L1_Intro`, sets `introSeen`).
   - Enter the **Silver Horseshoe Saloon** and press `E` at the bar counter to speak with **Silas Hollis** (`DLG_L1_MeetSilas`, sets `metSilas`).
   - *Optional environmental clues:* Read Lu Vance's Bounty Notice on the signboard (`foundWantedPoster`) and pick up Foreman Vance's Unsent Letter beside the smashed crate (`foundForemanLetter`).
   - Collect **5 Red Rubies** from Lu's gang & wooden crates (`gemsRecovered`).
   - Corner **"Brass" Harlan** behind the stables east of the General Store (`DLG_L1_ConfrontBrass`, sets `brassConfronted`) and make the branching choice:
     - **Choice A `[1]`:** Spare Brass (`spareBrass`) — he agrees to open the lower mine shortcut.
     - **Choice B `[2]`:** Turn Brass in to the deputies (`turnedInBrass`).
   - Ride to the **Mine Road Gate** and press `E` (`CUT_L1_Outro`, sets `act1Complete`) to transition through the branch-aware async loading screen.
3. **Chapter II — The Hollow Mine (`Level2_HollowMine.unity`):**
   - Watch the cave-in cutscene (`CUT_L2_CaveIn`, sets `caveInSeen`), press `F` to toggle your oil lantern, and optionally recover Foreman Vance's Shift Ledger (`foundForemanJournal`).
   - Collect the **Miner's Blasting Bundle** (`ITEM_Dynamite`, sets `hasDynamite`) and detonate the rockslide blocking the main drift (`rubbleCleared`).
   - Beyond the rubble, the path branches by your Chapter I choice:
     - **Spare Branch:** Speak with Brass in the right drift (`DLG_L2_BrassShortcut`, sets `brassShortcutOpened`) to unbolt the lift gate.
     - **Turn-In Branch:** Scavenge the **Brass Detonator & Jailhouse Note** in the flooded left gallery (`ITEM_Detonator`, sets `hasDetonator` & unlocks `JRN_EmptyCell`).
   - Activate the **Shaft Lift Cage** (`CUT_L2_Outro`, sets `act2Complete`) to ascend to Ruby Ridge.
4. **Chapter III — Showdown at Ruby Ridge (`Level3_RubyRidge.unity`):**
   - Arrive under crimson twilight (`CUT_L3_Arrival`, sets `arrivedRidge`). Optionally inspect Lu's Syndicate Contract at the camp table (`foundLuLedger`).
   - Approach the central vein camp (`DLG_L3_MeetLu_Spared` if Brass allied with you, or `DLG_L3_MeetLu_TurnedIn` if solo; sets `metLu`).
   - Collect **10 Red Rubies** at the central Mine Cart and **hold them through the countdown** (`gemsHeld`).
   - Ignite the charges at the Mine Cart (`CUT_L3_Ending`, sets `endingSeen` & `act3Complete`) for the sealing blast, Lu's cliffhanger escape, and return to the Main Menu Epilogue.

### Story Campaign Controls
| Key / Input | Action |
| :--- | :--- |
| **W, A, S, D** / **Shift** / **Space** | Move / Sprint / Jump |
| **Left-Click** / **Right-Click** / **R** / **G** | Shoot Six-Shooter / Aim / Reload / Throw Dynamite |
| **E** | Interact (`NarrativeTrigger` prompts), Advance / Skip Typewriter Dialogue, Close Documents |
| **Space** / **Enter** | Advance Dialogue, Continue on Loading Screen, Skip Cutscene (`Enter`/`Backspace`) |
| **1** / **2** / **Click** | Select Branching Dialogue Choice |
| **F** | Toggle Western Oil Lantern & Spotlight (essential in Hollow Mine darkness) |
| **I** | Open / Close Inventory (lore-tied item inspector) |
| **J** | Open / Close Journal / Codex (Characters, Documents, Lore, Clues) |
| **P** (or **Esc** to close panels) | Open / Close Campaign Pause Menu |

### Complete Story Flags Registry (22 Flags)
| Flag ID | Level | Set By | Narrative Purpose |
| :--- | :--- | :--- | :--- |
| `introSeen` | L1 | `CUT_L1_Intro` | Marks opening crawl complete; enables meeting Silas |
| `metSilas` | L1 | `DLG_L1_MeetSilas` | Unlocks gem hunt, clues, `JRN_Silas`, `JRN_RubyVein` |
| `foundWantedPoster` | L1 | `Trigger_WantedPoster` | Optional clue; unlocks `JRN_LuWanted` |
| `foundForemanLetter` | L1 | `Trigger_ForemanLetter` | Optional clue; grants `ITEM_ForemanLetter` & `JRN_ForemanLetter` |
| `gemsRecovered` | L1 | `LevelStoryDirector` (`playerGems >= 5`) | Unlocks Brass confrontation in Silver Horseshoe |
| `brassConfronted` | L1 | `DLG_L1_ConfrontBrass` | Unlocks Mine Road Gate transition to Chapter II |
| `spareBrass` | L1 | Choice A in `DLG_L1_ConfrontBrass` | Branches Chapter II shortcut, loading recaps, & Brass ally in L3 |
| `turnedInBrass` | L1 | Choice B in `DLG_L1_ConfrontBrass` | Branches Chapter II flooded detonator, jailbreak clue, & solo L3 |
| `act1Complete` | L1 | `Trigger_MineRoadGate` / `CUT_L1_Outro` | Unlocks Chapter II in Level Select |
| `caveInSeen` | L2 | `CUT_L2_CaveIn` | Marks mine arrival; enables dynamite & ledger objectives |
| `foundForemanJournal` | L2 | `Trigger_ForemanJournal` | Optional clue; grants `ITEM_ForemanJournal` & `JRN_ForemanJournal` |
| `hasDynamite` | L2 | `Trigger_DynamitePickup` | Grants `ITEM_Dynamite`; enables blasting the rockslide |
| `rubbleCleared` | L2 | `Trigger_BlastRubble` | Clears central mine blockade; opens fork chamber |
| `brassShortcutOpened` | L2 | `DLG_L2_BrassShortcut` *(Branch A)* | Unlocks shaft lift cage via Brass Harlan |
| `hasDetonator` | L2 | `Trigger_Detonator` *(Branch B)* | Grants `ITEM_Detonator`, unlocks `JRN_EmptyCell` & lift cage |
| `act2Complete` | L2 | `Trigger_ShaftLift` / `CUT_L2_Outro` | Unlocks Chapter III in Level Select |
| `arrivedRidge` | L3 | `CUT_L3_Arrival` | Marks Ruby Ridge arrival; enables camp clues & confrontation |
| `foundLuLedger` | L3 | `Trigger_LuLedger` | Optional clue; unlocks `JRN_LuLedger` |
| `metLu` | L3 | `DLG_L3_MeetLu_Spared` / `_TurnedIn` | Starts climactic 10-gem Gem Grab showdown |
| `gemsHeld` | L3 | `LevelStoryDirector` (`matchWon`) | Unlocks Mother Vein detonation trigger at central mine cart |
| `endingSeen` | L3 | `CUT_L3_Ending` | Unlocks `JRN_MotherVein` & Main Menu Epilogue summary |
| `act3Complete` | L3 | `Trigger_SealMotherVein` | Marks campaign completion (`3/3` chapters unlocked) |

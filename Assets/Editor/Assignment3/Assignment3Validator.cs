#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Wildlock.Story;

namespace Wildlock.Editor
{
    /// <summary>
    /// Automated Step 11 Story Validator for Wildlock Assignment 3.
    /// Verifies dialogue data completeness, flag registry integrity, per-level narrative beats,
    /// full graph reachability across BOTH player choice branches (Spare Brass vs Turn In Brass),
    /// and 50 randomized out-of-order exploration simulations. Writes docs/selftest_report.md.
    /// </summary>
    public static class Assignment3Validator
    {
        private class SimStep
        {
            public string id;
            public string levelId;
            public string[] reqAll;
            public string[] reqAny;
            public string[] blocked;
            public string[] setsFlags;
            public bool isChoice;
            public string[] branchAFlags;
            public string[] branchBFlags;
        }

        [MenuItem("Wildlock/Assignment 3/Validate Story & Self-Test", false, 30)]
        public static void ValidateFromMenu()
        {
            RunValidation(false);
        }

        public static void ValidateFromCommandLine()
        {
            bool ok = RunValidation(true);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        internal static bool RunValidation(bool batchMode)
        {
            return ValidateInternal(batchMode);
        }

        private static bool ValidateInternal(bool batchMode)
        {
            StoryDatabase db = AssetDatabase.LoadAssetAtPath<StoryDatabase>("Assets/Resources/StoryDatabase.asset");
            if (db == null)
            {
                Debug.LogError("[Assignment3Validator] StoryDatabase missing! Run Build Assignment 3 Scenes first.");
                return false;
            }

            List<string> errors = new List<string>();
            StringBuilder report = new StringBuilder();
            report.AppendLine("# Wildlock Assignment 3 — Automated Self-Test Report");
            report.AppendLine();
            report.AppendLine($"Generated: `{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC`");
            report.AppendLine();

            HashSet<string> validFlags = new HashSet<string>(db.allFlags ?? Array.Empty<string>());

            // 1. Validate DialogueData assets
            int dlgChecked = 0;
            if (db.dialogues != null)
            {
                foreach (DialogueData d in db.dialogues)
                {
                    if (d == null) continue;
                    dlgChecked++;
                    if (d.lines == null || d.lines.Length == 0)
                        errors.Add($"Dialogue '{d.id}' has 0 lines.");
                    else
                    {
                        for (int i = 0; i < d.lines.Length; i++)
                        {
                            if (d.lines[i].speaker == null) errors.Add($"Dialogue '{d.id}' line {i} has null speaker.");
                            if (string.IsNullOrWhiteSpace(d.lines[i].text)) errors.Add($"Dialogue '{d.id}' line {i} has empty text.");
                        }
                    }

                    CheckFlag(d.flagToSetWhenFinished, $"Dialogue '{d.id}'.flagToSetWhenFinished", validFlags, errors);
                    if (d.choices != null)
                    {
                        foreach (DialogueChoice c in d.choices)
                            CheckFlag(c.flagToSet, $"Dialogue '{d.id}'.choice('{c.text}')", validFlags, errors);
                    }
                }
            }

            // 2. Validate Objectives, Cutscenes, Items, Journal, Levels
            if (db.objectives != null)
            {
                foreach (ObjectiveData o in db.objectives)
                {
                    if (o == null) continue;
                    foreach (string f in o.requiredFlags ?? Array.Empty<string>()) CheckFlag(f, $"Objective '{o.id}'.reqAll", validFlags, errors);
                    foreach (string f in o.requiredAnyFlags ?? Array.Empty<string>()) CheckFlag(f, $"Objective '{o.id}'.reqAny", validFlags, errors);
                    CheckFlag(o.completeFlag, $"Objective '{o.id}'.completeFlag", validFlags, errors);
                }
            }
            if (db.cutscenes != null)
            {
                foreach (CutsceneData c in db.cutscenes)
                {
                    if (c == null) continue;
                    CheckFlag(c.flagOnFinish, $"Cutscene '{c.id}'.flagOnFinish", validFlags, errors);
                    if (c.shots == null || c.shots.Length == 0) errors.Add($"Cutscene '{c.id}' has 0 shots.");
                }
            }
            if (db.items != null)
            {
                foreach (ItemData it in db.items)
                {
                    if (it == null) continue;
                    CheckFlag(it.flagOnPickup, $"Item '{it.id}'.flagOnPickup", validFlags, errors);
                }
            }
            if (db.journalEntries != null)
            {
                foreach (JournalEntryData j in db.journalEntries)
                {
                    if (j == null) continue;
                    CheckFlag(j.unlockFlag, $"Journal '{j.id}'.unlockFlag", validFlags, errors);
                }
            }

            // 3. Inspect all 3 Level scenes for NarrativeTriggers and build simulation graph
            string[] levelScenePaths =
            {
                "Assets/Scenes/A3/Level1_SilverHorseshoe.unity",
                "Assets/Scenes/A3/Level2_HollowMine.unity",
                "Assets/Scenes/A3/Level3_RubyRidge.unity"
            };
            string[] expectedLevelIds = { "LVL_1", "LVL_2", "LVL_3" };

            List<SimStep> simSteps = new List<SimStep>();
            Dictionary<string, int> beatsPerLevel = new Dictionary<string, int>();

            for (int li = 0; li < levelScenePaths.Length; li++)
            {
                string sp = levelScenePaths[li];
                string lvlId = expectedLevelIds[li];
                if (!File.Exists(sp))
                {
                    errors.Add($"Missing level scene: {sp}");
                    continue;
                }

                Scene sc = EditorSceneManager.OpenScene(sp, OpenSceneMode.Single);
                int momentCount = 0;

                LevelStoryDirector director = UnityEngine.Object.FindAnyObjectByType<LevelStoryDirector>();
                if (director == null)
                {
                    errors.Add($"Scene {sp} missing LevelStoryDirector.");
                }
                else
                {
                    if (director.introCutscene != null)
                    {
                        momentCount++;
                        simSteps.Add(new SimStep
                        {
                            id = $"INTRO_{lvlId}",
                            levelId = lvlId,
                            reqAll = li == 0 ? Array.Empty<string>() : (li == 1 ? new[] { "act1Complete" } : new[] { "act2Complete" }),
                            setsFlags = new[] { director.introCutscene.flagOnFinish }
                        });
                    }
                    if (director.enableLevel1GemBridge)
                    {
                        simSteps.Add(new SimStep
                        {
                            id = "BRIDGE_L1_Gems",
                            levelId = "LVL_1",
                            reqAll = new[] { "metSilas" },
                            setsFlags = new[] { "gemsRecovered" }
                        });
                    }
                    if (director.enableLevel3ShowdownBridge)
                    {
                        simSteps.Add(new SimStep
                        {
                            id = "BRIDGE_L3_Showdown",
                            levelId = "LVL_3",
                            reqAll = new[] { "metLu" },
                            setsFlags = new[] { "gemsHeld" }
                        });
                    }
                }

                NarrativeTrigger[] triggers = UnityEngine.Object.FindObjectsByType<NarrativeTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (NarrativeTrigger nt in triggers)
                {
                    momentCount++;
                    foreach (string f in nt.requiredFlags ?? Array.Empty<string>()) CheckFlag(f, $"{lvlId}/{nt.name}.reqAll", validFlags, errors);
                    foreach (string f in nt.requiredAnyFlags ?? Array.Empty<string>()) CheckFlag(f, $"{lvlId}/{nt.name}.reqAny", validFlags, errors);
                    foreach (string f in nt.blockedFlags ?? Array.Empty<string>()) CheckFlag(f, $"{lvlId}/{nt.name}.blocked", validFlags, errors);
                    CheckFlag(nt.flagOnComplete, $"{lvlId}/{nt.name}.flagOnComplete", validFlags, errors);

                    List<string> reqs = new List<string>(nt.requiredFlags ?? Array.Empty<string>());
                    if (li == 1 && !reqs.Contains("act1Complete")) reqs.Add("act1Complete");
                    if (li == 2 && !reqs.Contains("act2Complete")) reqs.Add("act2Complete");

                    List<string> sets = new List<string>();
                    if (!string.IsNullOrEmpty(nt.flagOnComplete)) sets.Add(nt.flagOnComplete);
                    if (nt.cutscene != null && !string.IsNullOrEmpty(nt.cutscene.flagOnFinish)) sets.Add(nt.cutscene.flagOnFinish);
                    if (nt.itemToGive != null && !string.IsNullOrEmpty(nt.itemToGive.flagOnPickup)) sets.Add(nt.itemToGive.flagOnPickup);
                    if (nt.documentToShow != null && !string.IsNullOrEmpty(nt.documentToShow.unlockFlag)) sets.Add(nt.documentToShow.unlockFlag);
                    if (nt.dialogue != null && !string.IsNullOrEmpty(nt.dialogue.flagToSetWhenFinished)) sets.Add(nt.dialogue.flagToSetWhenFinished);

                    bool hasChoices = nt.dialogue != null && nt.dialogue.choices != null && nt.dialogue.choices.Length >= 2;
                    simSteps.Add(new SimStep
                    {
                        id = $"{lvlId}_{nt.beatId}_{nt.name}",
                        levelId = lvlId,
                        reqAll = reqs.ToArray(),
                        reqAny = nt.requiredAnyFlags ?? Array.Empty<string>(),
                        blocked = nt.blockedFlags ?? Array.Empty<string>(),
                        setsFlags = sets.ToArray(),
                        isChoice = hasChoices,
                        branchAFlags = hasChoices ? new[] { nt.dialogue.choices[0].flagToSet } : Array.Empty<string>(),
                        branchBFlags = hasChoices ? new[] { nt.dialogue.choices[1].flagToSet } : Array.Empty<string>()
                    });
                }

                beatsPerLevel[lvlId] = momentCount;
                if (momentCount < 3) errors.Add($"{lvlId} has only {momentCount} narrative moments (minimum 3 required).");
            }

            // Reload StoryDatabase after OpenScene transitions (which unload unreferenced Objective assets from memory)
            db = AssetDatabase.LoadAssetAtPath<StoryDatabase>("Assets/Resources/StoryDatabase.asset");

            // 4. Simulate Branch A (Spare Brass), Branch B (Turn In Brass), and 50 Random Out-of-Order Shuffles
            bool branchAOk = RunGraphSimulation(db, simSteps, chooseBranchA: true, seed: 0, errors, out int stepsA);
            bool branchBOk = RunGraphSimulation(db, simSteps, chooseBranchA: false, seed: 0, errors, out int stepsB);

            int shufflePasses = 0;
            for (int s = 1; s <= 50; s++)
            {
                bool chooseA = (s % 2 == 0);
                if (RunGraphSimulation(db, simSteps, chooseA, s, errors, out _)) shufflePasses++;
            }

            bool allPassed = errors.Count == 0 && branchAOk && branchBOk && shufflePasses == 50;

            report.AppendLine("## Summary");
            report.AppendLine($"- **Overall Result:** **{(allPassed ? "PASS" : "FAIL")}**");
            report.AppendLine($"- **Dialogues Checked:** {dlgChecked} (all non-empty with valid speakers)");
            report.AppendLine($"- **Registered Flags:** {validFlags.Count}");
            foreach (var kv in beatsPerLevel) report.AppendLine($"- **{kv.Key} Narrative Moments:** {kv.Value} (>= 3 required)");
            report.AppendLine($"- **Branch A (Spare Brass -> Ending):** {(branchAOk ? "PASS" : "FAIL")} ({stepsA} state transitions)");
            report.AppendLine($"- **Branch B (Turn In Brass -> Ending):** {(branchBOk ? "PASS" : "FAIL")} ({stepsB} state transitions)");
            report.AppendLine($"- **Out-of-Order Exploration (50 random shuffles):** {shufflePasses}/50 PASS");
            report.AppendLine();
            report.AppendLine("## Validation Errors");
            if (errors.Count == 0) report.AppendLine("None. Zero deadlocks, zero unregistered flags, zero empty dialogues.");
            else foreach (string e in errors) report.AppendLine($"- FAIL: {e}");
            report.AppendLine();
            report.AppendLine("> Note: Automated simulation verifies the flag state graph and trigger gating across all branches and random orderings; manual live playtesting inside the Unity Editor Play Mode is still required to confirm interactive feel and video capture.");

            Directory.CreateDirectory("docs");
            File.WriteAllText("docs/selftest_report.md", report.ToString(), Encoding.UTF8);

            if (allPassed)
            {
                Debug.Log($"[Assignment3Validator] PASS — {dlgChecked} dialogues, Branch A/B + 50/50 shuffles passed. Report saved to docs/selftest_report.md");
            }
            else
            {
                foreach (string e in errors) Debug.LogError("[Assignment3Validator] " + e);
            }

            if (File.Exists("Assets/Scenes/A3/MainMenu.unity"))
            {
                EditorSceneManager.OpenScene("Assets/Scenes/A3/MainMenu.unity", OpenSceneMode.Single);
            }

            return allPassed;
        }

        private static bool RunGraphSimulation(StoryDatabase db, List<SimStep> steps, bool chooseBranchA, int seed, List<string> errors, out int firedCount)
        {
            HashSet<string> flags = new HashSet<string>();
            HashSet<string> fired = new HashSet<string>();
            List<SimStep> pool = new List<SimStep>(steps);

            if (seed > 0)
            {
                System.Random rng = new System.Random(seed);
                for (int i = pool.Count - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    (pool[i], pool[j]) = (pool[j], pool[i]);
                }
            }

            firedCount = 0;
            bool progressed = true;
            while (progressed)
            {
                progressed = false;
                for (int i = 0; i < pool.Count; i++)
                {
                    SimStep st = pool[i];
                    if (fired.Contains(st.id)) continue;
                    if (!HasAll(flags, st.reqAll) || !HasAny(flags, st.reqAny) || HasAnyBlocked(flags, st.blocked)) continue;

                    fired.Add(st.id);
                    firedCount++;
                    progressed = true;

                    foreach (string f in st.setsFlags ?? Array.Empty<string>())
                        if (!string.IsNullOrEmpty(f)) flags.Add(f);

                    if (st.isChoice)
                    {
                        string[] picked = chooseBranchA ? st.branchAFlags : st.branchBFlags;
                        foreach (string f in picked)
                            if (!string.IsNullOrEmpty(f)) flags.Add(f);
                    }

                    // Check objective invariant once the active level's opening flag is set
                    if (!flags.Contains("endingSeen"))
                    {
                        string activeLevel = flags.Contains("act2Complete") ? "LVL_3" : (flags.Contains("act1Complete") ? "LVL_2" : "LVL_1");
                        bool openingReady = (activeLevel == "LVL_1" && flags.Contains("introSeen")) ||
                                            (activeLevel == "LVL_2" && flags.Contains("caveInSeen")) ||
                                            (activeLevel == "LVL_3" && flags.Contains("arrivedRidge"));
                        if (openingReady)
                        {
                            int activePrimary = CountActivePrimaryObjectives(db, flags, activeLevel);
                            if (activePrimary == 0)
                            {
                                errors.Add($"[Sim {(chooseBranchA ? "Spare" : "TurnIn")} seed={seed}] Zero active primary objectives in {activeLevel} right after '{st.id}'!");
                                return false;
                            }
                        }
                    }
                }
            }

            if (!flags.Contains("endingSeen") || !flags.Contains("act3Complete"))
            {
                errors.Add($"[Sim {(chooseBranchA ? "Spare" : "TurnIn")} seed={seed}] Stuck before ending! Final flags={string.Join(",", flags)}");
                return false;
            }
            return true;
        }

        private static int CountActivePrimaryObjectives(StoryDatabase db, HashSet<string> flags, string levelId)
        {
            int count = 0;
            if (db.objectives == null) return 0;
            foreach (ObjectiveData o in db.objectives)
            {
                if (o == null || o.optional || o.levelId != levelId) continue;
                if (!HasAll(flags, o.requiredFlags)) continue;
                if (!HasAny(flags, o.requiredAnyFlags)) continue;
                if (!string.IsNullOrEmpty(o.completeFlag) && flags.Contains(o.completeFlag)) continue;
                count++;
            }
            return count;
        }

        private static bool HasAll(HashSet<string> f, string[] req)
        {
            if (req == null) return true;
            foreach (string s in req) if (!string.IsNullOrEmpty(s) && !f.Contains(s)) return false;
            return true;
        }

        private static bool HasAny(HashSet<string> f, string[] req)
        {
            if (req == null || req.Length == 0) return true;
            foreach (string s in req) if (!string.IsNullOrEmpty(s) && f.Contains(s)) return true;
            return false;
        }

        private static bool HasAnyBlocked(HashSet<string> f, string[] blk)
        {
            if (blk == null) return false;
            foreach (string s in blk) if (!string.IsNullOrEmpty(s) && f.Contains(s)) return true;
            return false;
        }

        private static void CheckFlag(string flag, string source, HashSet<string> validFlags, List<string> errors)
        {
            if (string.IsNullOrEmpty(flag)) return;
            if (!validFlags.Contains(flag))
                errors.Add($"Unregistered flag '{flag}' referenced at {source}.");
        }
    }
}
#endif

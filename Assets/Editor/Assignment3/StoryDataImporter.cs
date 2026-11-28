#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Wildlock.Story;

namespace Wildlock.Editor
{
    /// <summary>
    /// Converts Assets/StoryData/Source/story.json into ScriptableObject assets inside
    /// Assets/StoryData/Generated/ and registers everything in Assets/Resources/StoryDatabase.asset.
    /// Keeps existing asset GUIDs stable by updating assets in place when they already exist.
    /// </summary>
    public static class StoryDataImporter
    {
        private const string JsonPath = "Assets/StoryData/Source/story.json";
        private const string GenRoot = "Assets/StoryData/Generated";
        private const string DatabasePath = "Assets/Resources/StoryDatabase.asset";

        #region JSON DTO Classes
        [Serializable] private class StoryJsonRoot
        {
            public string[] allFlags;
            public SpeakerJson[] speakers;
            public LevelJson[] levels;
            public ItemJson[] items;
            public JournalJson[] journalEntries;
            public ObjectiveJson[] objectives;
            public DialogueJson[] dialogues;
            public CutsceneJson[] cutscenes;
        }

        [Serializable] private class SpeakerJson { public string id, displayName, portraitFile; public float r, g, b; }
        [Serializable] private class RecapJson { public string requiredFlag, text; }
        [Serializable] private class LevelJson { public string id, sceneName, chapterTitle, unlockFlag, defaultRecap; public int chapterNumber; public RecapJson[] variants; }
        [Serializable] private class ItemJson { public string id, displayName, loreDescription, flagOnPickup; }
        [Serializable] private class JournalJson { public string id, title, category, body, unlockFlag; }
        [Serializable] private class ObjectiveJson { public string id, levelId, text, completeFlag; public int order; public string[] requiredFlags, requiredAnyFlags; public bool optional; }
        [Serializable] private class LineJson { public string speakerId, text; }
        [Serializable] private class ChoiceJson { public string text, flagToSet, nextId; }
        [Serializable] private class DialogueJson { public string id, flagToSetWhenFinished, nextDialogueId; public LineJson[] lines; public ChoiceJson[] choices; }
        [Serializable] private class ShotJson { public string anchorName, speakerId, subtitle; public float duration; }
        [Serializable] private class CutsceneJson { public string id, flagOnFinish; public bool letterbox, isTextCrawl; public ShotJson[] shots; }
        #endregion

        [MenuItem("Wildlock/Assignment 3/Import Story Data", false, 10)]
        public static StoryDatabase ImportAll()
        {
            if (!File.Exists(JsonPath))
            {
                Debug.LogError($"[StoryDataImporter] Missing {JsonPath}");
                return null;
            }

            EnsureFolders();

            string json = File.ReadAllText(JsonPath);
            StoryJsonRoot data = JsonUtility.FromJson<StoryJsonRoot>(json);
            if (data == null)
            {
                Debug.LogError("[StoryDataImporter] Failed to parse story.json");
                return null;
            }

            // 1. Speakers & Portrait Sprite Import Settings
            Dictionary<string, SpeakerData> speakerMap = new Dictionary<string, SpeakerData>();
            List<SpeakerData> speakerList = new List<SpeakerData>();
            if (data.speakers != null)
            {
                foreach (SpeakerJson s in data.speakers)
                {
                    SpeakerData so = GetOrCreateAsset<SpeakerData>($"{GenRoot}/Speakers/{s.id}.asset");
                    so.id = s.id;
                    so.displayName = s.displayName;
                    so.nameColor = new Color(s.r, s.g, s.b, 1f);
                    so.portrait = LoadSpriteEnsureImported(s.portraitFile);
                    EditorUtility.SetDirty(so);
                    speakerMap[s.id] = so;
                    speakerList.Add(so);
                }
            }

            // 2. Levels
            List<LevelData> levelList = new List<LevelData>();
            if (data.levels != null)
            {
                foreach (LevelJson l in data.levels)
                {
                    LevelData so = GetOrCreateAsset<LevelData>($"{GenRoot}/Levels/{l.id}.asset");
                    so.id = l.id;
                    so.sceneName = l.sceneName;
                    so.chapterTitle = l.chapterTitle;
                    so.chapterNumber = l.chapterNumber;
                    so.unlockFlag = l.unlockFlag;
                    so.defaultRecap = l.defaultRecap;
                    if (l.variants != null)
                    {
                        so.variants = new RecapVariant[l.variants.Length];
                        for (int i = 0; i < l.variants.Length; i++)
                        {
                            so.variants[i] = new RecapVariant
                            {
                                requiredFlag = l.variants[i].requiredFlag,
                                text = l.variants[i].text
                            };
                        }
                    }
                    else so.variants = Array.Empty<RecapVariant>();

                    EditorUtility.SetDirty(so);
                    levelList.Add(so);
                }
            }

            // 3. Items
            List<ItemData> itemList = new List<ItemData>();
            if (data.items != null)
            {
                foreach (ItemJson it in data.items)
                {
                    ItemData so = GetOrCreateAsset<ItemData>($"{GenRoot}/Items/{it.id}.asset");
                    so.id = it.id;
                    so.displayName = it.displayName;
                    so.loreDescription = it.loreDescription;
                    so.flagOnPickup = it.flagOnPickup;
                    EditorUtility.SetDirty(so);
                    itemList.Add(so);
                }
            }

            // 4. Journal Entries
            List<JournalEntryData> journalList = new List<JournalEntryData>();
            if (data.journalEntries != null)
            {
                foreach (JournalJson j in data.journalEntries)
                {
                    JournalEntryData so = GetOrCreateAsset<JournalEntryData>($"{GenRoot}/Journal/{j.id}.asset");
                    so.id = j.id;
                    so.title = j.title;
                    so.body = j.body;
                    so.unlockFlag = j.unlockFlag;
                    if (Enum.TryParse(j.category, true, out JournalCategory cat)) so.category = cat;
                    EditorUtility.SetDirty(so);
                    journalList.Add(so);
                }
            }

            // 5. Objectives
            List<ObjectiveData> objList = new List<ObjectiveData>();
            if (data.objectives != null)
            {
                foreach (ObjectiveJson o in data.objectives)
                {
                    ObjectiveData so = GetOrCreateAsset<ObjectiveData>($"{GenRoot}/Objectives/{o.id}.asset");
                    so.id = o.id;
                    so.levelId = o.levelId;
                    so.text = o.text;
                    so.order = o.order;
                    so.requiredFlags = o.requiredFlags ?? Array.Empty<string>();
                    so.requiredAnyFlags = o.requiredAnyFlags ?? Array.Empty<string>();
                    so.completeFlag = o.completeFlag;
                    so.optional = o.optional;
                    EditorUtility.SetDirty(so);
                    objList.Add(so);
                }
            }

            // 6. Dialogues (pass 1 create, pass 2 link nextDialogue / choices)
            Dictionary<string, DialogueData> dlgMap = new Dictionary<string, DialogueData>();
            List<DialogueData> dlgList = new List<DialogueData>();
            if (data.dialogues != null)
            {
                foreach (DialogueJson d in data.dialogues)
                {
                    DialogueData so = GetOrCreateAsset<DialogueData>($"{GenRoot}/Dialogues/{d.id}.asset");
                    so.id = d.id;
                    so.flagToSetWhenFinished = d.flagToSetWhenFinished;
                    dlgMap[d.id] = so;
                    dlgList.Add(so);
                }

                foreach (DialogueJson d in data.dialogues)
                {
                    DialogueData so = dlgMap[d.id];
                    so.nextDialogue = !string.IsNullOrEmpty(d.nextDialogueId) && dlgMap.ContainsKey(d.nextDialogueId)
                        ? dlgMap[d.nextDialogueId]
                        : null;

                    if (d.lines != null)
                    {
                        so.lines = new DialogueLine[d.lines.Length];
                        for (int i = 0; i < d.lines.Length; i++)
                        {
                            speakerMap.TryGetValue(d.lines[i].speakerId ?? "", out SpeakerData spk);
                            so.lines[i] = new DialogueLine { speaker = spk, text = d.lines[i].text };
                        }
                    }
                    else so.lines = Array.Empty<DialogueLine>();

                    if (d.choices != null)
                    {
                        so.choices = new DialogueChoice[d.choices.Length];
                        for (int i = 0; i < d.choices.Length; i++)
                        {
                            dlgMap.TryGetValue(d.choices[i].nextId ?? "", out DialogueData nxt);
                            so.choices[i] = new DialogueChoice
                            {
                                text = d.choices[i].text,
                                flagToSet = d.choices[i].flagToSet,
                                next = nxt
                            };
                        }
                    }
                    else so.choices = Array.Empty<DialogueChoice>();

                    EditorUtility.SetDirty(so);
                }
            }

            // 7. Cutscenes
            List<CutsceneData> cutList = new List<CutsceneData>();
            if (data.cutscenes != null)
            {
                foreach (CutsceneJson c in data.cutscenes)
                {
                    CutsceneData so = GetOrCreateAsset<CutsceneData>($"{GenRoot}/Cutscenes/{c.id}.asset");
                    so.id = c.id;
                    so.letterbox = c.letterbox;
                    so.isTextCrawl = c.isTextCrawl;
                    so.flagOnFinish = c.flagOnFinish;
                    if (c.shots != null)
                    {
                        so.shots = new CutsceneShot[c.shots.Length];
                        for (int i = 0; i < c.shots.Length; i++)
                        {
                            speakerMap.TryGetValue(c.shots[i].speakerId ?? "", out SpeakerData spk);
                            so.shots[i] = new CutsceneShot
                            {
                                anchorName = c.shots[i].anchorName,
                                speaker = spk,
                                subtitle = c.shots[i].subtitle,
                                duration = c.shots[i].duration
                            };
                        }
                    }
                    else so.shots = Array.Empty<CutsceneShot>();

                    EditorUtility.SetDirty(so);
                    cutList.Add(so);
                }
            }

            // 8. Central StoryDatabase in Assets/Resources/
            StoryDatabase db = GetOrCreateAsset<StoryDatabase>(DatabasePath);
            db.allFlags = data.allFlags ?? Array.Empty<string>();
            db.speakers = speakerList.ToArray();
            db.levels = levelList.ToArray();
            db.items = itemList.ToArray();
            db.journalEntries = journalList.ToArray();
            db.objectives = objList.ToArray();
            db.dialogues = dlgList.ToArray();
            db.cutscenes = cutList.ToArray();
            EditorUtility.SetDirty(db);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[StoryDataImporter] Imported {dlgList.Count} dialogues, {objList.Count} objectives, {cutList.Count} cutscenes, {data.allFlags?.Length ?? 0} flags.");
            return db;
        }

        private static Sprite LoadSpriteEnsureImported(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static T GetOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;

            T instance = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(instance, path);
            return instance;
        }

        private static void EnsureFolders()
        {
            EnsureFolder("Assets", "StoryData");
            EnsureFolder("Assets/StoryData", "Generated");
            EnsureFolder("Assets/StoryData/Generated", "Speakers");
            EnsureFolder("Assets/StoryData/Generated", "Levels");
            EnsureFolder("Assets/StoryData/Generated", "Items");
            EnsureFolder("Assets/StoryData/Generated", "Journal");
            EnsureFolder("Assets/StoryData/Generated", "Objectives");
            EnsureFolder("Assets/StoryData/Generated", "Dialogues");
            EnsureFolder("Assets/StoryData/Generated", "Cutscenes");
            EnsureFolder("Assets", "Resources");
        }

        private static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{child}"))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }
    }
}
#endif

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Wildlock.Story;

namespace Wildlock.Editor
{
    /// <summary>
    /// Programmatic Scene, Prefab, Font, and UI Builder for Assignment 3 ("Wildlock: The Ruby Vein").
    /// Leaves SampleScene.unity untouched so Assignment 1 & 2 gameplay remains intact,
    /// while generating MainMenu + Levels 1-3 under Assets/Scenes/A3/ and adding all scenes to Build Settings.
    /// </summary>
    public static class Assignment3Builder
    {
        private const string ScenesDir = "Assets/Scenes/A3";
        private const string GenA3Dir = "Assets/Wildlock_Generated/A3";
        private const string FontsOutDir = "Assets/Wildlock_Generated/A3/Fonts";
        private const string StoryUiPrefabPath = GenA3Dir + "/StoryUI.prefab";
        private const string StorySystemsPrefabPath = "Assets/Resources/StorySystems.prefab";

        [MenuItem("Wildlock/Build Assignment 3 Scenes", false, 2)]
        public static void BuildAllFromMenu()
        {
            BuildAllInternal(false);
        }

        /// <summary>
        /// Batch-mode entry point invoked from CLI: -executeMethod Wildlock.Editor.Assignment3Builder.BuildAllFromCommandLine
        /// </summary>
        public static void BuildAllFromCommandLine()
        {
            bool ok = false;
            try
            {
                ok = BuildAllInternal(true);
            }
            catch (Exception ex)
            {
                Debug.LogError("[Assignment3Builder] Fatal exception: " + ex);
                ok = false;
            }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>
        /// Batch-mode entry point that runs BuildAllInternal followed immediately by Assignment3Validator.
        /// Exits 0 only when both build and validation succeed.
        /// </summary>
        public static void BuildAndValidateFromCommandLine()
        {
            bool ok = false;
            try
            {
                ok = BuildAllInternal(true) && Assignment3Validator.RunValidation(true);
            }
            catch (Exception ex)
            {
                Debug.LogError("[Assignment3Builder] Fatal exception: " + ex);
                ok = false;
            }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static bool BuildAllInternal(bool batchMode)
        {
            // Prevent AdamCharacterPackSetup popup/override from disrupting URP
            SessionState.SetBool("AdamCharacterPack.SetupAsked", true);
            EditorPrefs.SetBool("AdamCharacterPack.SetupDeclined", true);

            EnsureFolders();
            ImportTmpEssentialsIfMissing();
            ConfigureKenneySprites();

            // 1. Generate all Story ScriptableObjects from story.json
            StoryDatabase db = StoryDataImporter.ImportAll();
            if (db == null)
            {
                Debug.LogError("[Assignment3Builder] StoryDataImporter returned null StoryDatabase.");
                return false;
            }

            // 2. Build TMP Fonts (Rye titles, Lora body)
            CreateTmpFontAsset("Assets/Art/Fonts/Rye-Regular.ttf", $"{FontsOutDir}/Rye_SDF.asset", out TMP_FontAsset titleFont);
            CreateTmpFontAsset("Assets/Art/Fonts/Lora-Regular.ttf", $"{FontsOutDir}/Lora_SDF.asset", out TMP_FontAsset bodyFont);
            if (titleFont == null) titleFont = TMP_Settings.defaultFontAsset;
            if (bodyFont == null) bodyFont = TMP_Settings.defaultFontAsset;

            // 3. Build Prefabs
            GameObject uiPrefab = BuildStoryUiPrefab(titleFont, bodyFont);
            BuildStorySystemsPrefab(db, titleFont, bodyFont);

            // 4. Build Scenes
            string menuPath = BuildMainMenuScene(db, titleFont, bodyFont);
            string l1Path = BuildLevel1Scene(db, uiPrefab);
            string l2Path = BuildLevel2Scene(db, uiPrefab);
            string l3Path = BuildLevel3Scene(db, uiPrefab);

            // 5. Update Build Settings
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(menuPath, true),
                new EditorBuildSettingsScene(l1Path, true),
                new EditorBuildSettingsScene(l2Path, true),
                new EditorBuildSettingsScene(l3Path, true),
                new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity", true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // Open MainMenu so user lands cleanly on the Campaign Start when opening Unity
            EditorSceneManager.OpenScene(menuPath, OpenSceneMode.Single);

            Debug.Log("Assignment3Builder: DONE");
            return true;
        }

        #region Asset Setup (TMP, Fonts, Kenney Sprites)
        private static void EnsureFolders()
        {
            EnsureFolder("Assets", "Scenes");
            EnsureFolder("Assets/Scenes", "A3");
            EnsureFolder("Assets", "Wildlock_Generated");
            EnsureFolder("Assets/Wildlock_Generated", "A3");
            EnsureFolder(GenA3Dir, "Fonts");
            EnsureFolder(GenA3Dir, "Materials");
            EnsureFolder("Assets", "Resources");
        }

        private static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{child}"))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static void ImportTmpEssentialsIfMissing()
        {
            if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset")) return;

            string pkgDirect = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";
            if (File.Exists(Path.GetFullPath(pkgDirect)))
            {
                AssetDatabase.ImportPackage(pkgDirect, false);
                AssetDatabase.Refresh();
                Debug.Log("[Assignment3Builder] Imported TMP Essential Resources.");
                return;
            }

            string[] found = Directory.GetFiles("Library/PackageCache", "TMP Essential Resources.unitypackage", SearchOption.AllDirectories);
            if (found.Length > 0)
            {
                AssetDatabase.ImportPackage(found[0], false);
                AssetDatabase.Refresh();
                Debug.Log("[Assignment3Builder] Imported TMP Essential Resources from PackageCache.");
            }
            else
            {
                Debug.LogWarning("[Assignment3Builder] TMP Essential Resources package not found automatically.");
            }
        }

        private static void ConfigureKenneySprites()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/UI/Kenney" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Sprite)
                {
                    ti.textureType = TextureImporterType.Sprite;
                    dirty = true;
                }
                if (ti.spriteImportMode != SpriteImportMode.Single)
                {
                    ti.spriteImportMode = SpriteImportMode.Single;
                    dirty = true;
                }
                if (!path.Contains("minimap_icon") && ti.spriteBorder != new Vector4(12, 12, 12, 12))
                {
                    ti.spriteBorder = new Vector4(12, 12, 12, 12);
                    dirty = true;
                }
                if (dirty) ti.SaveAndReimport();
            }
        }

        private static void CreateTmpFontAsset(string ttfPath, string outAssetPath, out TMP_FontAsset result)
        {
            result = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outAssetPath);
            if (result != null) return;

            // Ensure TMP Settings & default shader are loaded before CreateFontAsset runs in batch mode
            Resources.Load("TMP Settings");
            Shader.Find("TextMeshPro/Mobile/Distance Field");

            TMP_FontAsset fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (sourceFont == null)
            {
                Debug.LogWarning($"[Assignment3Builder] Font not found at {ttfPath}; using LiberationSans SDF fallback.");
                result = fallback;
                return;
            }

            TMP_FontAsset fa = null;
            try
            {
                fa = TMP_FontAsset.CreateFontAsset(sourceFont, 72, 7, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Assignment3Builder] CreateFontAsset failed for {ttfPath}: {ex.Message}. Using fallback.");
                result = fallback;
                return;
            }

            if (fa == null)
            {
                Debug.LogWarning($"[Assignment3Builder] Failed to build TMP_FontAsset for {ttfPath}; using fallback.");
                result = fallback;
                return;
            }

            AssetDatabase.CreateAsset(fa, outAssetPath);
            if (fa.atlasTextures != null)
            {
                foreach (Texture2D tex in fa.atlasTextures)
                {
                    if (tex != null && !AssetDatabase.IsSubAsset(tex))
                    {
                        tex.name = fa.name + " Atlas";
                        AssetDatabase.AddObjectToAsset(tex, fa);
                    }
                }
            }
            if (fa.material != null && !AssetDatabase.IsSubAsset(fa.material))
            {
                fa.material.name = fa.name + " Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
            }
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            result = fa;
        }
        #endregion

        #region UI Construction Helpers
        private static Sprite LoadKenney(string file) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Kenney/" + file);

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return rt;
        }

        private static RectTransform StretchFill(string name, Transform parent, float pad = 0f)
        {
            RectTransform rt = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-pad * 2f, -pad * 2f));
            return rt;
        }

        private static Image AddPanelImage(RectTransform rt, Sprite sprite, Color tint)
        {
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = tint;
            if (sprite != null) img.type = Image.Type.Sliced;
            return img;
        }

        private static TMP_Text AddText(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color,
            TextAlignmentOptions align, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 sizeDelta)
        {
            RectTransform rt = CreateRect(name, parent, anchorMin, anchorMax, pos, sizeDelta);
            TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            if (font != null) tmp.font = font;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        private static Button CreateStyledButton(string name, Transform parent, string label, TMP_FontAsset font, float fontSize,
            Sprite btnSprite, Color tint, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, out TMP_Text labelTmp)
        {
            RectTransform rt = CreateRect(name, parent, anchorMin, anchorMax, pos, size);
            Image img = AddPanelImage(rt, btnSprite, tint);
            Button btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.18f, 1.12f, 0.96f, 1f);
            cb.pressedColor = new Color(0.82f, 0.72f, 0.58f, 1f);
            cb.disabledColor = new Color(0.45f, 0.40f, 0.36f, 0.75f);
            btn.colors = cb;

            labelTmp = AddText("Label", rt, label, font, fontSize, new Color(0.98f, 0.94f, 0.84f),
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-16f, -8f));
            return btn;
        }

        private static Canvas CreateOverlayCanvas(string name, Transform parent, int sortOrder)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;

            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }
        #endregion

        #region StorySystems & StoryUI Prefabs
        private static void BuildStorySystemsPrefab(StoryDatabase db, TMP_FontAsset titleFont, TMP_FontAsset bodyFont)
        {
            GameObject root = new GameObject("StorySystems");

            StoryStateManager stateMgr = root.AddComponent<StoryStateManager>();
            stateMgr.database = db;

            StoryUiSfx sfx = root.AddComponent<StoryUiSfx>();
            sfx.clickClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/click_001.ogg");
            sfx.selectClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/select_002.ogg");
            sfx.confirmClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/confirmation_001.ogg");
            sfx.errorClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/error_001.ogg");
            sfx.openClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/open_002.ogg");
            sfx.scrollClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/scroll_002.ogg");

            root.AddComponent<DialogueManager>();
            root.AddComponent<ObjectiveManager>();
            root.AddComponent<InventoryManager>();
            root.AddComponent<JournalManager>();
            root.AddComponent<CutsceneController>();
            LevelTransitionManager ltm = root.AddComponent<LevelTransitionManager>();

            // Dedicated persistent EventSystem (InputSystemUIInputModule)
            GameObject esGo = new GameObject("StoryEventSystem");
            esGo.transform.SetParent(root.transform, false);
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // Persistent Loading Screen Canvas
            Canvas loadCanvas = CreateOverlayCanvas("LoadingCanvas", root.transform, 120);
            RectTransform loadPanel = StretchFill("LoadingPanel", loadCanvas.transform);
            AddPanelImage(loadPanel, LoadKenney("panel_brown_dark.png"), new Color(0.08f, 0.05f, 0.04f, 0.98f));

            RectTransform card = CreateRect("Card", loadPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1140f, 620f));
            AddPanelImage(card, LoadKenney("panel_border_brown_detail.png"), new Color(0.18f, 0.12f, 0.09f, 0.96f));

            TMP_Text chTitle = AddText("ChapterTitle", card, "Chapter", titleFont, 42f, new Color(0.98f, 0.80f, 0.34f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(1040f, 90f));
            TMP_Text recap = AddText("RecapText", card, "", bodyFont, 25f, new Color(0.95f, 0.90f, 0.82f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 24f), new Vector2(980f, 220f));
            TMP_Text nextObj = AddText("NextObjective", card, "", bodyFont, 21f, new Color(0.85f, 0.72f, 0.42f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 155f), new Vector2(980f, 64f));

            RectTransform barBg = CreateRect("ProgressBg", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 95f), new Vector2(820f, 28f));
            AddPanelImage(barBg, LoadKenney("panel_grey_dark.png"), new Color(0.22f, 0.16f, 0.12f, 1f));
            RectTransform barFillRt = StretchFill("ProgressFill", barBg, 4f);
            Image barFill = barFillRt.gameObject.AddComponent<Image>();
            barFill.sprite = LoadKenney("progress_red.png");
            barFill.type = Image.Type.Filled;
            barFill.fillMethod = Image.FillMethod.Horizontal;
            barFill.fillAmount = 0f;

            TMP_Text contPrompt = AddText("ContinuePrompt", card, "Loading Wildlock...", titleFont, 22f, new Color(0.98f, 0.88f, 0.55f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(820f, 45f));

            LoadingScreen ls = loadCanvas.gameObject.AddComponent<LoadingScreen>();
            ls.panelRoot = loadPanel.gameObject;
            ls.chapterTitleText = chTitle;
            ls.recapText = recap;
            ls.nextObjectiveText = nextObj;
            ls.progressFillImage = barFill;
            ls.continuePromptText = contPrompt;
            loadPanel.gameObject.SetActive(false);

            ltm.loadingScreen = ls;

            PrefabUtility.SaveAsPrefabAsset(root, StorySystemsPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static GameObject BuildStoryUiPrefab(TMP_FontAsset titleFont, TMP_FontAsset bodyFont)
        {
            Sprite panelBrown = LoadKenney("panel_brown.png");
            Sprite panelDark = LoadKenney("panel_brown_dark.png");
            Sprite panelBorder = LoadKenney("panel_border_brown_detail.png");
            Sprite btnBrown = LoadKenney("button_brown.png");
            Sprite btnRed = LoadKenney("button_red.png");
            Sprite btnGrey = LoadKenney("button_grey.png");
            Sprite banner = LoadKenney("banner_classic_curtain.png");
            Sprite barFillSprite = LoadKenney("progress_green.png");
            Sprite roundBrown = LoadKenney("round_brown.png");

            Canvas canvas = CreateOverlayCanvas("StoryUI", null, 20);
            GameObject root = canvas.gameObject;

            // 1. HUD View (Top-Left status + micro-hints)
            RectTransform hudRt = CreateRect("HUDView", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(215f, -92f), new Vector2(390f, 148f));
            AddPanelImage(hudRt, panelDark, new Color(0.14f, 0.09f, 0.07f, 0.88f));
            HUDView hud = hudRt.gameObject.AddComponent<HUDView>();

            RectTransform hpBg = CreateRect("HPBarBg", hudRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -26f), new Vector2(-28f, 22f));
            AddPanelImage(hpBg, LoadKenney("panel_grey_dark.png"), new Color(0.25f, 0.12f, 0.10f, 1f));
            RectTransform hpFillRt = StretchFill("HPFill", hpBg, 3f);
            Image hpFill = hpFillRt.gameObject.AddComponent<Image>();
            hpFill.sprite = barFillSprite;
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hud.healthFillImage = hpFill;
            hud.healthText = AddText("HPText", hpBg, "HP 1000/1000", bodyFont, 14f, Color.white,
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            hud.rubyCountText = AddText("RubyCount", hudRt, "RUBIES 0", titleFont, 20f, new Color(1f, 0.42f, 0.45f),
                TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -58f), new Vector2(-28f, 28f));
            hud.countdownText = AddText("Countdown", hudRt, "", titleFont, 18f, new Color(1f, 0.3f, 0.25f),
                TextAlignmentOptions.Right, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -58f), new Vector2(-28f, 28f));
            hud.weaponAndLanternText = AddText("WeaponLantern", hudRt, "Revolver: 6/6  |  [F] Lantern: ON", bodyFont, 15f, new Color(0.95f, 0.90f, 0.78f),
                TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -90f), new Vector2(-28f, 26f));
            hud.controlsHintText = AddText("ShortcutHints", hudRt, "[I] Bag   [J] Journal   [P] Pause   [C] Cam", bodyFont, 13.5f, new Color(0.84f, 0.74f, 0.52f),
                TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -120f), new Vector2(-28f, 24f));

            // 2. Objective View (Top-Right parchment tracker)
            RectTransform objRt = CreateRect("ObjectiveView", root.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-255f, -118f), new Vector2(470f, 200f));
            AddPanelImage(objRt, panelBrown, new Color(0.16f, 0.11f, 0.08f, 0.90f));
            ObjectiveView objView = objRt.gameObject.AddComponent<ObjectiveView>();
            objView.panelRoot = objRt.gameObject;
            objView.headerText = AddText("ObjHeader", objRt, "CURRENT OBJECTIVES", titleFont, 19f, new Color(0.95f, 0.78f, 0.35f),
                TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -24f), new Vector2(-28f, 28f));
            objView.objectivesBodyText = AddText("ObjBody", objRt, "", bodyFont, 17f, new Color(0.98f, 0.95f, 0.88f),
                TextAlignmentOptions.TopLeft, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, -18f), new Vector2(-28f, -54f));

            // 3. Banner View (Top-Center story toast)
            RectTransform banWrap = CreateRect("BannerView", root.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(680f, 58f));
            RectTransform banPanel = StretchFill("BannerPanel", banWrap);
            AddPanelImage(banPanel, banner, new Color(0.24f, 0.14f, 0.08f, 0.94f));
            BannerView bv = banWrap.gameObject.AddComponent<BannerView>();
            bv.panelRoot = banPanel.gameObject;
            bv.messageText = AddText("BannerMsg", banPanel, "", titleFont, 18f, new Color(1f, 0.90f, 0.45f),
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-24f, -8f));
            banPanel.gameObject.SetActive(false);

            // 4. Interaction Prompt View (Bottom-Center)
            RectTransform promptWrap = CreateRect("InteractionPromptView", root.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 295f), new Vector2(480f, 50f));
            RectTransform promptPanel = StretchFill("PromptPanel", promptWrap);
            AddPanelImage(promptPanel, panelDark, new Color(0.08f, 0.15f, 0.09f, 0.92f));
            InteractionPromptView ipv = promptWrap.gameObject.AddComponent<InteractionPromptView>();
            ipv.panelRoot = promptPanel.gameObject;
            ipv.promptText = AddText("PromptText", promptPanel, "[E] Interact", bodyFont, 20f, new Color(0.55f, 1f, 0.65f),
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-16f, -6f));
            promptPanel.gameObject.SetActive(false);

            // 5. Dialogue View (Bottom Box + Portrait + Choices)
            RectTransform dlgWrap = StretchFill("DialogueView", root.transform);
            RectTransform dlgPanel = CreateRect("DialoguePanel", dlgWrap, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 145f), new Vector2(1260f, 240f));
            AddPanelImage(dlgPanel, panelBorder, new Color(0.15f, 0.10f, 0.07f, 0.95f));

            RectTransform portFrame = CreateRect("PortraitFrame", dlgPanel, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(120f, 0f), new Vector2(184f, 184f));
            AddPanelImage(portFrame, roundBrown, new Color(0.28f, 0.20f, 0.14f, 1f));
            RectTransform portImgRt = StretchFill("PortraitImage", portFrame, 8f);
            Image portImg = portImgRt.gameObject.AddComponent<Image>();
            portImg.preserveAspect = true;

            TMP_Text spkName = AddText("SpeakerName", dlgPanel, "Speaker", titleFont, 24f, new Color(0.96f, 0.78f, 0.34f),
                TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(115f, -34f), new Vector2(-260f, 36f));
            TMP_Text dlgBody = AddText("BodyText", dlgPanel, "", bodyFont, 22f, new Color(0.98f, 0.95f, 0.90f),
                TextAlignmentOptions.TopLeft, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(115f, -14f), new Vector2(-380f, -86f));

            Button nextBtn = CreateStyledButton("NextButton", dlgPanel, "[E] Next >", bodyFont, 18f, btnBrown, new Color(0.55f, 0.36f, 0.20f),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-95f, 36f), new Vector2(150f, 44f), out _);

            RectTransform choicesBox = CreateRect("ChoicesContainer", dlgPanel, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-300f, 118f), new Vector2(600f, 200f));
            Button[] choiceBtns = new Button[3];
            TMP_Text[] choiceLbls = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                choiceBtns[i] = CreateStyledButton($"Choice_{i}", choicesBox, $"Choice {i + 1}", bodyFont, 19f, btnBrown, new Color(0.45f, 0.28f, 0.16f),
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 28f + i * 58f), new Vector2(580f, 50f), out choiceLbls[i]);
            }
            choicesBox.gameObject.SetActive(false);

            DialogueView dv = dlgWrap.gameObject.AddComponent<DialogueView>();
            dv.panelRoot = dlgPanel.gameObject;
            dv.portraitImage = portImg;
            dv.speakerNameText = spkName;
            dv.bodyText = dlgBody;
            dv.continueHintObject = nextBtn.gameObject;
            dv.nextButton = nextBtn;
            dv.choicesContainer = choicesBox.gameObject;
            dv.choiceButtons = choiceBtns;
            dv.choiceButtonLabels = choiceLbls;
            dlgPanel.gameObject.SetActive(false);

            // 6. Document Popup View
            RectTransform docWrap = StretchFill("DocumentView", root.transform);
            RectTransform docPanel = CreateRect("DocPanel", docWrap, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 520f));
            AddPanelImage(docPanel, panelBorder, new Color(0.88f, 0.80f, 0.65f, 0.98f));
            TMP_Text docTitle = AddText("DocTitle", docPanel, "Document", titleFont, 28f, new Color(0.24f, 0.12f, 0.06f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(700f, 60f));
            TMP_Text docBody = AddText("DocBody", docPanel, "", bodyFont, 21f, new Color(0.18f, 0.11f, 0.07f),
                TextAlignmentOptions.TopLeft, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(680f, 300f));
            Button docClose = CreateStyledButton("DocCloseBtn", docPanel, "[E] Put Away", bodyFont, 19f, btnBrown, new Color(0.45f, 0.25f, 0.14f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(220f, 48f), out _);
            DocumentView docView = docWrap.gameObject.AddComponent<DocumentView>();
            docView.panelRoot = docPanel.gameObject;
            docView.titleText = docTitle;
            docView.bodyText = docBody;
            docView.closeButton = docClose;
            docPanel.gameObject.SetActive(false);

            // 7. Inventory View [I]
            RectTransform invWrap = StretchFill("InventoryView", root.transform);
            RectTransform invPanel = CreateRect("InvPanel", invWrap, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 580f));
            AddPanelImage(invPanel, panelBorder, new Color(0.14f, 0.09f, 0.07f, 0.97f));
            AddText("InvHeader", invPanel, "SADDLEBAG INVENTORY [I]", titleFont, 28f, new Color(0.96f, 0.78f, 0.34f),
                TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -38f), new Vector2(-180f, 44f));

            Button[] invBtns = new Button[6];
            TMP_Text[] invLbls = new TMP_Text[6];
            for (int i = 0; i < 6; i++)
            {
                invBtns[i] = CreateStyledButton($"InvSlot_{i}", invPanel, $"Item {i + 1}", bodyFont, 18f, btnBrown, new Color(0.38f, 0.24f, 0.15f),
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(180f, -110f - i * 64f), new Vector2(300f, 54f), out invLbls[i]);
            }
            RectTransform invDescBox = CreateRect("InvDetailBox", invPanel, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-310f, -20f), new Vector2(540f, 400f));
            AddPanelImage(invDescBox, panelDark, new Color(0.20f, 0.14f, 0.10f, 0.9f));
            TMP_Text invDetailTitle = AddText("InvDetailTitle", invDescBox, "", titleFont, 24f, new Color(0.96f, 0.80f, 0.42f),
                TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -26f), new Vector2(-36f, 44f));
            TMP_Text invDetailBody = AddText("InvDetailBody", invDescBox, "", bodyFont, 20f, new Color(0.95f, 0.91f, 0.84f),
                TextAlignmentOptions.TopLeft, Vector2.zero, Vector2.one, new Vector2(0f, -28f), new Vector2(-36f, -92f));
            Button invClose = CreateStyledButton("InvClose", invPanel, "Close", bodyFont, 18f, btnRed, new Color(0.62f, 0.22f, 0.18f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-84f, -38f), new Vector2(120f, 42f), out _);

            InventoryView invView = invWrap.gameObject.AddComponent<InventoryView>();
            invView.panelRoot = invPanel.gameObject;
            invView.itemButtons = invBtns;
            invView.itemButtonLabels = invLbls;
            invView.detailTitleText = invDetailTitle;
            invView.detailBodyText = invDetailBody;
            invView.closeButton = invClose;
            invPanel.gameObject.SetActive(false);

            // 8. Journal View [J]
            RectTransform jrnWrap = StretchFill("JournalView", root.transform);
            RectTransform jrnPanel = CreateRect("JrnPanel", jrnWrap, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1060f, 640f));
            AddPanelImage(jrnPanel, panelBorder, new Color(0.14f, 0.09f, 0.07f, 0.97f));
            AddText("JrnHeader", jrnPanel, "FRONTIER JOURNAL & CODEX [J]", titleFont, 28f, new Color(0.96f, 0.78f, 0.34f),
                TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -38f), new Vector2(-200f, 44f));

            Button jAll = CreateStyledButton("FilterAll", jrnPanel, "All", bodyFont, 16f, btnBrown, new Color(0.42f, 0.28f, 0.16f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(88f, -92f), new Vector2(110f, 36f), out _);
            Button jChar = CreateStyledButton("FilterChar", jrnPanel, "People", bodyFont, 16f, btnBrown, new Color(0.42f, 0.28f, 0.16f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(204f, -92f), new Vector2(110f, 36f), out _);
            Button jLore = CreateStyledButton("FilterLore", jrnPanel, "Lore", bodyFont, 16f, btnBrown, new Color(0.42f, 0.28f, 0.16f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(320f, -92f), new Vector2(110f, 36f), out _);
            Button jDoc = CreateStyledButton("FilterDoc", jrnPanel, "Docs", bodyFont, 16f, btnBrown, new Color(0.42f, 0.28f, 0.16f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(436f, -92f), new Vector2(110f, 36f), out _);

            Button[] jBtns = new Button[10];
            TMP_Text[] jLbls = new TMP_Text[10];
            for (int i = 0; i < 10; i++)
            {
                jBtns[i] = CreateStyledButton($"JrnEntry_{i}", jrnPanel, $"Entry {i + 1}", bodyFont, 15.5f, btnGrey, new Color(0.30f, 0.24f, 0.20f),
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(215f, -142f - i * 47f), new Vector2(370f, 41f), out jLbls[i]);
            }

            RectTransform jDetailBox = CreateRect("JrnDetailBox", jrnPanel, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-330f, -35f), new Vector2(580f, 470f));
            AddPanelImage(jDetailBox, panelDark, new Color(0.20f, 0.14f, 0.10f, 0.92f));
            TMP_Text jCatTxt = AddText("JrnCat", jDetailBox, "", titleFont, 15f, new Color(0.86f, 0.64f, 0.28f),
                TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -20f), new Vector2(-36f, 26f));
            TMP_Text jTitleTxt = AddText("JrnTitle", jDetailBox, "", titleFont, 24f, new Color(0.98f, 0.90f, 0.72f),
                TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -52f), new Vector2(-36f, 40f));
            TMP_Text jBodyTxt = AddText("JrnBody", jDetailBox, "", bodyFont, 20f, new Color(0.94f, 0.90f, 0.82f),
                TextAlignmentOptions.TopLeft, Vector2.zero, Vector2.one, new Vector2(0f, -45f), new Vector2(-36f, -110f));
            Button jClose = CreateStyledButton("JrnClose", jrnPanel, "Close", bodyFont, 18f, btnRed, new Color(0.62f, 0.22f, 0.18f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-84f, -38f), new Vector2(120f, 42f), out _);

            JournalView jv = jrnWrap.gameObject.AddComponent<JournalView>();
            jv.panelRoot = jrnPanel.gameObject;
            jv.allFilterBtn = jAll;
            jv.charFilterBtn = jChar;
            jv.loreFilterBtn = jLore;
            jv.docFilterBtn = jDoc;
            jv.entryButtons = jBtns;
            jv.entryButtonLabels = jLbls;
            jv.entryCategoryText = jCatTxt;
            jv.entryTitleText = jTitleTxt;
            jv.entryBodyText = jBodyTxt;
            jv.closeButton = jClose;
            jrnPanel.gameObject.SetActive(false);

            // 9. Cutscene View (Letterbox + Subtitles + Crawl + Skip)
            RectTransform cutWrap = StretchFill("CutsceneView", root.transform);
            RectTransform cutPanel = StretchFill("CutscenePanel", cutWrap);
            RectTransform topBar = CreateRect("TopLetterbox", cutPanel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -55f), new Vector2(0f, 110f));
            AddPanelImage(topBar, null, new Color(0.03f, 0.02f, 0.02f, 0.94f));
            RectTransform botBar = CreateRect("BottomLetterbox", cutPanel, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 70f), new Vector2(0f, 140f));
            AddPanelImage(botBar, null, new Color(0.03f, 0.02f, 0.02f, 0.94f));
            TMP_Text subTxt = AddText("Subtitle", botBar, "", bodyFont, 24f, new Color(0.98f, 0.95f, 0.88f),
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-280f, -16f));
            TMP_Text crawlTxt = AddText("CrawlText", cutPanel, "", bodyFont, 30f, new Color(0.98f, 0.90f, 0.72f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180f, 420f));
            Button skipBtn = CreateStyledButton("SkipBtn", botBar, "[Enter] Skip", bodyFont, 18f, btnGrey, new Color(0.32f, 0.25f, 0.20f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-105f, 0f), new Vector2(160f, 44f), out _);

            CutsceneView cv = cutWrap.gameObject.AddComponent<CutsceneView>();
            cv.panelRoot = cutPanel.gameObject;
            cv.topBar = topBar.gameObject;
            cv.bottomBar = botBar.gameObject;
            cv.subtitleText = subTxt;
            cv.crawlText = crawlTxt;
            cv.skipButton = skipBtn;
            cutPanel.gameObject.SetActive(false);

            // 10. Pause Menu View [P]
            RectTransform pWrap = StretchFill("PauseMenuView", root.transform);
            RectTransform pPanel = CreateRect("PausePanel", pWrap, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 440f));
            AddPanelImage(pPanel, panelBorder, new Color(0.14f, 0.09f, 0.07f, 0.97f));
            AddText("PauseTitle", pPanel, "PAUSED", titleFont, 34f, new Color(0.96f, 0.78f, 0.34f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(360f, 50f));
            Button pResume = CreateStyledButton("ResumeBtn", pPanel, "Resume Ride", bodyFont, 20f, btnBrown, new Color(0.45f, 0.30f, 0.16f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -125f), new Vector2(320f, 54f), out _);
            Button pRestart = CreateStyledButton("RestartBtn", pPanel, "Restart Chapter", bodyFont, 20f, btnBrown, new Color(0.45f, 0.30f, 0.16f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -195f), new Vector2(320f, 54f), out _);
            Button pMenu = CreateStyledButton("MainMenuBtn", pPanel, "Main Menu", bodyFont, 20f, btnGrey, new Color(0.32f, 0.24f, 0.18f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -265f), new Vector2(320f, 54f), out _);
            Button pQuit = CreateStyledButton("QuitBtn", pPanel, "Quit Game", bodyFont, 20f, btnRed, new Color(0.58f, 0.20f, 0.16f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -335f), new Vector2(320f, 54f), out _);

            PauseMenuView pm = pWrap.gameObject.AddComponent<PauseMenuView>();
            pm.panelRoot = pPanel.gameObject;
            pm.resumeButton = pResume;
            pm.restartLevelButton = pRestart;
            pm.mainMenuButton = pMenu;
            pm.quitButton = pQuit;
            pPanel.gameObject.SetActive(false);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, StoryUiPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }
        #endregion

        #region Main Menu Scene
        private static string BuildMainMenuScene(StoryDatabase db, TMP_FontAsset titleFont, TMP_FontAsset bodyFont)
        {
            string scenePath = $"{ScenesDir}/MainMenu.unity";
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.07f, 0.05f, 1f);
            camGo.AddComponent<AudioListener>();

            AudioClip music = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Music/Music_Western.mp3");
            if (music != null)
            {
                AudioSource src = camGo.AddComponent<AudioSource>();
                src.clip = music;
                src.loop = true;
                src.volume = 0.30f;
                src.Play();
            }

            Sprite panelBorder = LoadKenney("panel_border_brown_detail.png");
            Sprite panelDark = LoadKenney("panel_brown_dark.png");
            Sprite btnBrown = LoadKenney("button_brown.png");
            Sprite btnRed = LoadKenney("button_red.png");
            Sprite btnGrey = LoadKenney("button_grey.png");

            Canvas canvas = CreateOverlayCanvas("MainMenuCanvas", null, 10);
            RectTransform bg = StretchFill("MenuBackground", canvas.transform);
            AddPanelImage(bg, panelDark, new Color(0.12f, 0.08f, 0.06f, 1f));

            RectTransform heroCard = CreateRect("TitleCard", bg, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -175f), new Vector2(1020f, 220f));
            AddPanelImage(heroCard, panelBorder, new Color(0.20f, 0.13f, 0.08f, 0.96f));
            AddText("GameTitle", heroCard, "WILDLOCK", titleFont, 76f, new Color(0.98f, 0.78f, 0.30f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 34f), new Vector2(900f, 100f));
            AddText("GameSubtitle", heroCard, "THE RUBY VEIN  —  STORY CAMPAIGN", titleFont, 26f, new Color(0.95f, 0.88f, 0.72f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -38f), new Vector2(900f, 44f));
            TMP_Text statusTxt = AddText("CampaignStatus", heroCard, "A Wildlock Single-Player Story Campaign", bodyFont, 19f, new Color(0.84f, 0.72f, 0.45f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(900f, 36f));

            Button btnNew = CreateStyledButton("NewGameBtn", bg, "Start Story", titleFont, 24f, btnBrown, new Color(0.56f, 0.36f, 0.18f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 65f), new Vector2(400f, 64f), out _);
            Button btnCont = CreateStyledButton("ContinueBtn", bg, "Continue", titleFont, 24f, btnBrown, new Color(0.46f, 0.30f, 0.16f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -15f), new Vector2(400f, 64f), out _);
            Button btnLvl = CreateStyledButton("LevelSelectBtn", bg, "Chapter Select", titleFont, 24f, btnBrown, new Color(0.46f, 0.30f, 0.16f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -95f), new Vector2(400f, 64f), out _);
            Button btnReset = CreateStyledButton("RestartStoryBtn", bg, "Reset Story Flags", bodyFont, 20f, btnGrey, new Color(0.32f, 0.24f, 0.18f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -172f), new Vector2(400f, 54f), out _);
            Button btnQuit = CreateStyledButton("QuitBtn", bg, "Quit", titleFont, 22f, btnRed, new Color(0.58f, 0.20f, 0.16f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -245f), new Vector2(400f, 58f), out _);

            // Chapter Select Panel
            RectTransform lvlPanel = CreateRect("LevelSelectPanel", bg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(880f, 480f));
            AddPanelImage(lvlPanel, panelBorder, new Color(0.16f, 0.10f, 0.08f, 0.98f));
            AddText("LvlHeader", lvlPanel, "CHAPTER SELECT (NARRATIVE ORDER)", titleFont, 26f, new Color(0.96f, 0.78f, 0.34f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(820f, 44f));

            string[] lvlIds = { "LVL_1", "LVL_2", "LVL_3" };
            MainMenuController.ChapterButtonSlot[] slots = new MainMenuController.ChapterButtonSlot[3];
            for (int i = 0; i < 3; i++)
            {
                RectTransform row = CreateRect($"ChapterRow_{i}", lvlPanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -125f - i * 98f), new Vector2(780f, 82f));
                AddPanelImage(row, panelDark, new Color(0.24f, 0.16f, 0.11f, 0.95f));
                Button cBtn = row.gameObject.AddComponent<Button>();
                TMP_Text cLbl = AddText("Title", row, $"Chapter {i + 1}", titleFont, 20f, new Color(0.98f, 0.94f, 0.84f),
                    TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 14f), new Vector2(-40f, 34f));
                TMP_Text cStat = AddText("Status", row, "LOCKED", bodyFont, 16f, new Color(0.85f, 0.45f, 0.40f),
                    TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -18f), new Vector2(-40f, 28f));

                slots[i] = new MainMenuController.ChapterButtonSlot { levelId = lvlIds[i], button = cBtn, labelText = cLbl, statusText = cStat };
            }
            Button btnCloseLvl = CreateStyledButton("CloseLevelSelect", lvlPanel, "Back", bodyFont, 20f, btnGrey, new Color(0.32f, 0.24f, 0.18f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(220f, 48f), out _);
            lvlPanel.gameObject.SetActive(false);

            AddText("CreditsFooter", bg, "Amr Mohamed Salah Abdelhalim (58-12817)  |  DMET 909 Video Game Design  |  Wildlock Prototype & Story Campaign",
                bodyFont, 15f, new Color(0.75f, 0.68f, 0.56f), TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(1400f, 32f));

            MainMenuController ctrl = bg.gameObject.AddComponent<MainMenuController>();
            ctrl.newGameButton = btnNew;
            ctrl.continueButton = btnCont;
            ctrl.levelSelectToggleButton = btnLvl;
            ctrl.restartStoryButton = btnReset;
            ctrl.quitButton = btnQuit;
            ctrl.levelSelectPanel = lvlPanel.gameObject;
            ctrl.closeLevelSelectButton = btnCloseLvl;
            ctrl.campaignStatusText = statusTxt;
            ctrl.chapterSlots = slots;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            return scenePath;
        }
        #endregion

        #region Level Copy & Placement Helpers
        private static Scene OpenFreshLevelCopy(string destPath)
        {
            if (File.Exists(destPath)) AssetDatabase.DeleteAsset(destPath);
            AssetDatabase.CopyAsset("Assets/Scenes/SampleScene.unity", destPath);
            Scene sc = EditorSceneManager.OpenScene(destPath, OpenSceneMode.Single);

            // Destroy any EventSystem inside the copied scene so StorySystems owns the sole EventSystem
            foreach (EventSystem es in UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                UnityEngine.Object.DestroyImmediate(es.gameObject);
            }

            // Configure central GameManager for Story Mode (disable legacy OnGUI HUD)
            WildlockGameManager gm = UnityEngine.Object.FindAnyObjectByType<WildlockGameManager>();
            if (gm != null)
            {
                gm.legacyHudEnabled = false;
                gm.showChecklistOverlay = false;
            }

            // Switch player character to Adam Cole skin (index 1: HeroSkin_AdamVanguard)
            WildlockPlayerController pc = UnityEngine.Object.FindAnyObjectByType<WildlockPlayerController>();
            if (pc != null && pc.characterSkins != null && pc.characterSkins.Length > 1)
            {
                for (int i = 0; i < pc.characterSkins.Length; i++)
                {
                    if (pc.characterSkins[i] != null) pc.characterSkins[i].SetActive(i == 1);
                }
                pc.activeSkinIndex = 1;
            }

            // Disable A2's duplicate friendly Sheriff_Adam NPC since player plays AS Adam Cole
            GameObject a2AdamNpc = GameObject.Find("Sheriff_Adam (Duo Partner)");
            if (a2AdamNpc != null) a2AdamNpc.SetActive(false);

            WildlockCameraDirector.DisableStraySceneCameras();
            return sc;
        }

        private static GameObject InstantiateStoryUI(GameObject uiPrefab)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(uiPrefab);
            inst.name = "StoryUI";
            return inst;
        }

        private static Vector3 SnapToGround(Vector3 pos, float fallbackY)
        {
            Physics.SyncTransforms();
            if (Physics.Raycast(new Vector3(pos.x, pos.y + 40f, pos.z), Vector3.down, out RaycastHit hit, 160f, ~0, QueryTriggerInteraction.Ignore))
            {
                Debug.Log($"[Assignment3Builder] Snapped {pos} -> {hit.point} (hit {hit.collider.name})");
                return hit.point;
            }
            Vector3 fb = new Vector3(pos.x, fallbackY, pos.z);
            Debug.Log($"[Assignment3Builder] Fallback ground pos {fb}");
            return fb;
        }

        private static Transform CreateCutsceneCameraAndAnchors(Transform storyRoot, (string name, Vector3 pos, Vector3 euler)[] anchors)
        {
            GameObject camGo = new GameObject("StoryCutsceneCam");
            camGo.transform.SetParent(storyRoot, false);
            CinemachineCamera vcam = camGo.AddComponent<CinemachineCamera>();
            var lens = vcam.Lens;
            lens.FieldOfView = 48f;
            lens.NearClipPlane = 0.15f;
            lens.FarClipPlane = 2500f;
            vcam.Lens = lens;
            vcam.Priority = new PrioritySettings { Enabled = true, Value = 1 };

            GameObject anchorsRoot = new GameObject("CutsceneAnchors");
            anchorsRoot.transform.SetParent(storyRoot, false);
            foreach (var a in anchors)
            {
                GameObject pt = new GameObject(a.name);
                pt.transform.SetParent(anchorsRoot.transform, false);
                pt.transform.SetPositionAndRotation(a.pos, Quaternion.Euler(a.euler));
            }
            if (anchors.Length > 0) camGo.transform.SetPositionAndRotation(anchors[0].pos, Quaternion.Euler(anchors[0].euler));
            return anchorsRoot.transform;
        }

        private static GameObject SpawnStoryNpc(Transform parent, string name, string fbxPath, Vector3 pos, float rotY)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.position = pos;
            holder.transform.rotation = Quaternion.Euler(0f, rotY, 0f);

            CapsuleCollider col = holder.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.95f, 0f);
            col.height = 1.9f;
            col.radius = 0.45f;

            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx != null)
            {
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, holder.transform);
                inst.name = "Model";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;

                if (fbxPath.Contains("Guard.FBX")) WildlockPrototypeBuilder.ConfigureGuardCharacter(inst);
                else if (fbxPath.Contains("Lu.FBX")) WildlockPrototypeBuilder.ConfigureLuCharacter(inst);

                Animator anim = inst.GetComponent<Animator>();
                if (anim == null) anim = inst.AddComponent<Animator>();
                Avatar av = AssetDatabase.LoadAssetAtPath<Avatar>(fbxPath);
                if (av != null) anim.avatar = av;
                string ctrlPath = fbxPath.Contains("Guard.FBX")
                    ? "Assets/UnityTechnologies/Adam Character Pack/Guard/Guard_AnimationController.controller"
                    : "Assets/UnityTechnologies/Adam Character Pack/Lu/Lu_AnimationController.controller";
                RuntimeAnimatorController rac = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ctrlPath);
                if (rac != null) anim.runtimeAnimatorController = rac;
                anim.applyRootMotion = false;
                if (inst.GetComponent<WildlockAnimationEventReceiver>() == null) inst.AddComponent<WildlockAnimationEventReceiver>();
            }
            return holder;
        }

        private static Material MakeUrpMat(Color col, Color? emission = null)
        {
            Color32 c32 = col;
            Color32 e32 = emission.HasValue ? (Color32)emission.Value : new Color32(0, 0, 0, 0);
            string key = $"{c32.r:X2}{c32.g:X2}{c32.b:X2}_{e32.r:X2}{e32.g:X2}{e32.b:X2}_{(emission.HasValue ? 1 : 0)}";
            string matPath = $"{GenA3Dir}/Materials/Mat_{key}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null) return existing;

            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(s) { color = col };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            AssetDatabase.CreateAsset(m, matPath);
            return m;
        }

        private static GameObject CreatePropBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3? rot = null, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            if (parent != null && parent.position != Vector3.zero)
            {
                go.transform.localPosition = pos;
                if (rot.HasValue) go.transform.localRotation = Quaternion.Euler(rot.Value);
            }
            else
            {
                go.transform.position = pos;
                if (rot.HasValue) go.transform.rotation = Quaternion.Euler(rot.Value);
            }
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider && go.GetComponent<Collider>() != null) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static Light CreatePointLight(Transform parent, string name, Vector3 pos, Color col, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (parent != null && parent.position != Vector3.zero) go.transform.localPosition = pos;
            else go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            return l;
        }

        private static T LoadSO<T>(string subPath) where T : ScriptableObject
            => AssetDatabase.LoadAssetAtPath<T>("Assets/StoryData/Generated/" + subPath + ".asset");
        #endregion

        #region Level 1: Silver Horseshoe
        private static string BuildLevel1Scene(StoryDatabase db, GameObject uiPrefab)
        {
            string scenePath = $"{ScenesDir}/Level1_SilverHorseshoe.unity";
            Scene scene = OpenFreshLevelCopy(scenePath);
            InstantiateStoryUI(uiPrefab);

            // Prevent Lu Vance boss from appearing in Level 1; keep Guard outlaw pickets
            GameObject a2Lu = GameObject.Find("Outlaw_Lu (Mine Cart Boss)");
            if (a2Lu != null) a2Lu.SetActive(false);

            WildlockGameManager gm = UnityEngine.Object.FindAnyObjectByType<WildlockGameManager>();
            if (gm != null) gm.targetGemsForCountdown = 999; // Level 1 needs 5 gems; Showdown is Chapter 3

            WildlockPlayerController pc = UnityEngine.Object.FindAnyObjectByType<WildlockPlayerController>();
            if (pc != null)
            {
                Vector3 sp = SnapToGround(new Vector3(-118.5f, 0.2f, -20.5f), 0.1f);
                pc.transform.SetPositionAndRotation(sp + Vector3.up * 0.05f, Quaternion.Euler(0f, 35f, 0f));
            }

            GameObject storyRoot = new GameObject("StoryLevel");
            CreateCutsceneCameraAndAnchors(storyRoot.transform, new[]
            {
                ("L1_IntroCrawl1", new Vector3(-96f, 22f, -34f), new Vector3(24f, -42f, 0f)),
                ("L1_IntroCrawl2", new Vector3(-116f, 12f, -26f), new Vector3(16f, -20f, 0f)),
                ("L1_IntroFlyover", new Vector3(-120f, 3.2f, -23f), new Vector3(8f, 18f, 0f)),
                ("L1_OutroGate", new Vector3(-141f, 3.6f, 8f), new Vector3(12f, -45f, 0f))
            });

            // Director (Beat B1 + B5)
            LevelStoryDirector dir = storyRoot.AddComponent<LevelStoryDirector>();
            dir.levelData = LoadSO<LevelData>("Levels/LVL_1");
            dir.introCutscene = LoadSO<CutsceneData>("Cutscenes/CUT_L1_Intro");
            dir.overrideTimeOfDay = 0.34f;
            dir.enableLevel1GemBridge = true;
            dir.levelMusicClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Music/Music_Western.mp3");
            dir.musicVolume = 0.16f;
            dir.levelAmbienceClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Ambience/Amb_Wind.mp3");
            dir.ambienceVolume = 0.28f;

            // Spatial saloon honky-tonk piano inside Silver Horseshoe
            AudioClip pianoClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Ambience/Amb_SaloonPiano.mp3");
            if (pianoClip != null)
            {
                GameObject pianoGo = new GameObject("SaloonPianoAmbience");
                pianoGo.transform.SetParent(storyRoot.transform, false);
                pianoGo.transform.position = new Vector3(-111f, 1.8f, -16f);
                AudioSource ps = pianoGo.AddComponent<AudioSource>();
                ps.clip = pianoClip;
                ps.loop = true;
                ps.spatialBlend = 1f;
                ps.maxDistance = 26f;
                ps.volume = 0.55f;
                ps.Play();
            }

            // Environmental Storytelling (no text)
            GameObject envRoot = new GameObject("EnvironmentalClues_L1");
            envRoot.transform.SetParent(storyRoot.transform, false);
            Material woodMat = MakeUrpMat(new Color(0.38f, 0.25f, 0.15f));
            Material rubyMat = MakeUrpMat(new Color(0.95f, 0.12f, 0.22f), new Color(1f, 0.1f, 0.2f) * 2.2f);
            Material ironMat = MakeUrpMat(new Color(0.24f, 0.24f, 0.26f));

            // Grave mound + wooden cross near store edge
            Vector3 gravePos = SnapToGround(new Vector3(-142.5f, 0f, -24.5f), 0f);
            CreatePropBox(envRoot.transform, "Env_GraveMound", gravePos + new Vector3(0f, 0.2f, 0f), new Vector3(1.4f, 0.4f, 2.2f), MakeUrpMat(new Color(0.45f, 0.31f, 0.20f)));
            CreatePropBox(envRoot.transform, "Env_GraveCrossV", gravePos + new Vector3(0f, 0.9f, 0.8f), new Vector3(0.14f, 1.4f, 0.14f), woodMat);
            CreatePropBox(envRoot.transform, "Env_GraveCrossH", gravePos + new Vector3(0f, 1.25f, 0.8f), new Vector3(0.7f, 0.14f, 0.14f), woodMat);

            // Overturned crate & scattered ruby shards near central cart
            CreatePropBox(envRoot.transform, "Env_SmashedCrate", SnapToGround(new Vector3(-131.5f, 0f, 7.2f), 0f) + Vector3.up * 0.35f,
                new Vector3(0.95f, 0.7f, 0.95f), woodMat, new Vector3(15f, 35f, -22f));
            CreatePointLight(envRoot.transform, "Env_SheriffAlarmLight", new Vector3(-108.5f, 2.6f, 6.2f), new Color(1f, 0.2f, 0.15f), 5f, 9f);

            // Beat B2: Meet Silas behind Saloon bar
            Vector3 silasPos = SnapToGround(new Vector3(-111.0f, 0f, -16.8f), 0f);
            GameObject silasTrigGo = new GameObject("Trigger_MeetSilas");
            silasTrigGo.transform.SetParent(storyRoot.transform, false);
            silasTrigGo.transform.position = silasPos;
            CreatePropBox(silasTrigGo.transform, "BarCounterMarker", Vector3.up * 0.55f, new Vector3(1.6f, 1.1f, 0.6f), woodMat);
            CreatePointLight(silasTrigGo.transform, "SaloonBarLantern", Vector3.up * 1.6f, new Color(1f, 0.72f, 0.3f), 5.5f, 8f);
            NarrativeTrigger tSilas = silasTrigGo.AddComponent<NarrativeTrigger>();
            tSilas.beatId = "B2";
            tSilas.mode = NarrativeTrigger.TriggerMode.Interact;
            tSilas.interactRadius = 3.8f;
            tSilas.promptLabel = "Speak with Silas Hollis (Saloon)";
            tSilas.requiredFlags = new[] { "introSeen" };
            tSilas.dialogue = LoadSO<DialogueData>("Dialogues/DLG_L1_MeetSilas");
            tSilas.playDoorSfx = true;
            tSilas.customDoorClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_SaloonDoor.mp3");

            // Beat B3: Wanted Poster on town signboard
            GameObject signObj = GameObject.Find("Sign_final_attempt");
            Vector3 posterPos = signObj != null ? signObj.transform.position : SnapToGround(new Vector3(-121f, 0f, -11.5f), 0f);
            GameObject posterGo = new GameObject("Trigger_WantedPoster");
            posterGo.transform.SetParent(storyRoot.transform, false);
            posterGo.transform.position = posterPos;
            CreatePropBox(posterGo.transform, "PosterParchmentMesh", new Vector3(0f, 1.35f, 0f), new Vector3(0.7f, 0.9f, 0.08f), MakeUrpMat(new Color(0.92f, 0.84f, 0.66f), new Color(0.4f, 0.3f, 0.1f)));
            NarrativeTrigger tPoster = posterGo.AddComponent<NarrativeTrigger>();
            tPoster.beatId = "B3";
            tPoster.mode = NarrativeTrigger.TriggerMode.Interact;
            tPoster.interactRadius = 3.6f;
            tPoster.promptLabel = "Read Bounty Notice (Lu Vance)";
            tPoster.requiredFlags = new[] { "metSilas" };
            tPoster.documentToShow = LoadSO<JournalEntryData>("Journal/JRN_LuWanted");
            tPoster.flagOnComplete = "foundWantedPoster";

            // Beat B4: Foreman Letter pickup near blasted wagon/cart
            Vector3 letterPos = SnapToGround(new Vector3(-131.5f, 0f, 7.2f), 0f);
            GameObject letterGo = new GameObject("Trigger_ForemanLetter");
            letterGo.transform.SetParent(storyRoot.transform, false);
            letterGo.transform.position = letterPos;
            GameObject letterProp = CreatePropBox(letterGo.transform, "LetterEnvelopeProp", Vector3.up * 0.82f, new Vector3(0.42f, 0.08f, 0.30f), MakeUrpMat(Color.white, new Color(0.9f, 0.8f, 0.4f) * 1.4f));
            NarrativeTrigger tLetter = letterGo.AddComponent<NarrativeTrigger>();
            tLetter.beatId = "B4";
            tLetter.mode = NarrativeTrigger.TriggerMode.Interact;
            tLetter.interactRadius = 3.2f;
            tLetter.promptLabel = "Pick Up Unsent Foreman Letter";
            tLetter.requiredFlags = new[] { "metSilas" };
            tLetter.itemToGive = LoadSO<ItemData>("Items/ITEM_ForemanLetter");
            tLetter.documentToShow = LoadSO<JournalEntryData>("Journal/JRN_ForemanLetter");
            tLetter.flagOnComplete = "foundForemanLetter";
            tLetter.deactivateOnComplete = new[] { letterProp };

            // Beat B6: Player Choice — Corner Brass Harlan behind the stables east of General Store
            Vector3 brassPos = SnapToGround(new Vector3(-103.5f, 0f, -14.0f), 0f);
            GameObject brassNpc = SpawnStoryNpc(storyRoot.transform, "NPC_BrassHarlan_L1",
                "Assets/UnityTechnologies/Adam Character Pack/Guard/Guard.FBX", brassPos, -65f);
            CreatePointLight(brassNpc.transform, "BrassSpotlight", Vector3.up * 2.5f, new Color(0.6f, 0.85f, 1f), 4.5f, 7f);
            NarrativeTrigger tBrass = brassNpc.AddComponent<NarrativeTrigger>();
            tBrass.beatId = "B6";
            tBrass.mode = NarrativeTrigger.TriggerMode.Interact;
            tBrass.interactRadius = 3.8f;
            tBrass.promptLabel = "Confront Brass Harlan";
            tBrass.requiredFlags = new[] { "gemsRecovered" };
            tBrass.lockedDialogue = LoadSO<DialogueData>("Dialogues/DLG_L1_BrassLocked");
            tBrass.dialogue = LoadSO<DialogueData>("Dialogues/DLG_L1_ConfrontBrass");
            tBrass.flagOnComplete = "brassConfronted";
            tBrass.deactivateOnComplete = new[] { brassNpc };

            // Beat B7: Mine Road Gate (Level 1 -> Level 2 Transition gated on brassConfronted)
            Vector3 gatePos = SnapToGround(new Vector3(-147.0f, 0f, 12.0f), 0f);
            GameObject gateGo = new GameObject("Trigger_MineRoadGate");
            gateGo.transform.SetParent(storyRoot.transform, false);
            gateGo.transform.position = gatePos;
            CreatePropBox(gateGo.transform, "GatePostLeft", new Vector3(-2.1f, 1.5f, 0f), new Vector3(0.35f, 3.0f, 0.35f), woodMat);
            CreatePropBox(gateGo.transform, "GatePostRight", new Vector3(2.1f, 1.5f, 0f), new Vector3(0.35f, 3.0f, 0.35f), woodMat);
            CreatePropBox(gateGo.transform, "GateBeam", new Vector3(0f, 2.85f, 0f), new Vector3(4.8f, 0.35f, 0.35f), woodMat);
            CreatePropBox(gateGo.transform, "GateLantern", new Vector3(2.1f, 2.5f, 0.35f), Vector3.one * 0.3f, rubyMat);
            CreatePointLight(gateGo.transform, "GateBeacon", new Vector3(0f, 2.7f, 0f), new Color(1f, 0.45f, 0.25f), 7f, 12f);

            NarrativeTrigger tGate = gateGo.AddComponent<NarrativeTrigger>();
            tGate.beatId = "B7";
            tGate.mode = NarrativeTrigger.TriggerMode.Interact;
            tGate.interactRadius = 4.2f;
            tGate.promptLabel = "Ride to The Hollow Mine (Chapter II)";
            tGate.requiredFlags = new[] { "brassConfronted" };
            tGate.lockedDialogue = LoadSO<DialogueData>("Dialogues/DLG_L1_GateLocked");
            tGate.cutscene = LoadSO<CutsceneData>("Cutscenes/CUT_L1_Outro");
            tGate.flagOnComplete = "act1Complete";
            tGate.levelToLoad = LoadSO<LevelData>("Levels/LVL_2");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            return scenePath;
        }
        #endregion

        #region Level 2: The Hollow Mine
        private static string BuildLevel2Scene(StoryDatabase db, GameObject uiPrefab)
        {
            string scenePath = $"{ScenesDir}/Level2_HollowMine.unity";
            Scene scene = OpenFreshLevelCopy(scenePath);
            InstantiateStoryUI(uiPrefab);

            // Hide exterior town environment, sun, and A2 town arena NPCs cleanly so player is inside the subterranean Hollow Mine
            string[] hideRoots =
            {
                "Directional Light", "Plane", "player", "player (1)", "player (2)", "player (3)",
                "saloon_marmoset", "generalstorenoglass", "mine", "Water Tower Water Tanker",
                "lpcarriage2", "Sign_final_attempt", "boxes", "boxes (1)", "barrels", "barrels (1)", "reg gem",
                "SOURCE", "SOURCE (1)", "SOURCE (2)", "SOURCE (3)", "SOURCE (4)", "SOURCE (5)", "SOURCE (6)", "SOURCE (7)", "SOURCE (8)",
                "source", "source (1)", "Wildlock_2v2_AdamPack_NPCs", "Wildlock_OuterVistaTerrain", "Interactive_Arena_Mechanics"
            };
            foreach (string n in hideRoots)
            {
                GameObject go = GameObject.Find(n);
                if (go != null) go.SetActive(false);
            }

            // Disable town daylight floodlights if present
            GameObject lightRoot = GameObject.Find("Lighting_And_Atmosphere");
            if (lightRoot != null)
            {
                foreach (Light l in lightRoot.GetComponentsInChildren<Light>(true))
                {
                    if (l != null) l.enabled = false;
                }
            }

            WildlockGameManager gm = UnityEngine.Object.FindAnyObjectByType<WildlockGameManager>();
            if (gm != null)
            {
                gm.targetGemsForCountdown = 999;
                gm.gemSpawnInterval = 9999f;
            }

            // Build subterranean mine tunnel network at y = -80 under town
            GameObject storyRoot = new GameObject("StoryLevel");
            GameObject mineGeo = new GameObject("HollowMine_Tunnels");
            mineGeo.transform.SetParent(storyRoot.transform, false);

            Material stoneMat = MakeUrpMat(new Color(0.14f, 0.13f, 0.16f));
            Material floorMat = MakeUrpMat(new Color(0.18f, 0.15f, 0.13f));
            Material timberMat = MakeUrpMat(new Color(0.34f, 0.22f, 0.13f));
            Material rubbleMat = MakeUrpMat(new Color(0.40f, 0.24f, 0.18f));
            Material rubyMat = MakeUrpMat(new Color(0.95f, 0.10f, 0.22f), new Color(1f, 0.08f, 0.18f) * 2.5f);
            Material waterMat = MakeUrpMat(new Color(0.08f, 0.22f, 0.38f));

            float baseY = -80f;
            // Main shaft hall: X [-131..-119], Z [-36..10] (open north end into ForkHub)
            CreateTunnelSegment(mineGeo.transform, "MainDrift", new Vector3(-125f, baseY, -13f), 12f, 6.5f, 46f, floorMat, stoneMat, timberMat, capNorth: false, capSouth: true);
            // Fork hall & Lift chamber: X [-146..-104], Z [10..40] (open south neck connecting to MainDrift)
            CreateTunnelSegment(mineGeo.transform, "ForkHub", new Vector3(-125f, baseY, 25f), 42f, 6.8f, 30f, floorMat, stoneMat, timberMat, capNorth: true, capSouth: false);
            // Flanking south walls on ForkHub so only the 12m center passage (X [-131..-119]) opens into MainDrift
            CreatePropBox(mineGeo.transform, "ForkHub_WallSouthWest", new Vector3(-138.5f, baseY + 3.4f, 10f), new Vector3(15f, 6.8f, 1f), stoneMat);
            CreatePropBox(mineGeo.transform, "ForkHub_WallSouthEast", new Vector3(-111.5f, baseY + 3.4f, 10f), new Vector3(15f, 6.8f, 1f), stoneMat);
            // Flooded floor highlight in Left Gallery (X=-140, Z=22)
            CreatePropBox(mineGeo.transform, "Env_FloodedWaterPool", new Vector3(-139f, baseY + 0.06f, 22f), new Vector3(11f, 0.1f, 14f), waterMat, null, false);

            // Rubble wall blocking Z = 6 in Main Drift
            GameObject rubbleCluster = new GameObject("RubbleBlockade");
            rubbleCluster.transform.SetParent(storyRoot.transform, false);
            rubbleCluster.transform.position = new Vector3(-125f, baseY, 6f);
            CreatePropBox(rubbleCluster.transform, "Boulder1", new Vector3(-2.5f, 1.8f, 0f), new Vector3(4.5f, 3.8f, 2.8f), rubbleMat, new Vector3(12, 20, -10));
            CreatePropBox(rubbleCluster.transform, "Boulder2", new Vector3(2.2f, 2.0f, 0.3f), new Vector3(5.0f, 4.2f, 2.6f), rubbleMat, new Vector3(-8, -15, 14));
            CreatePropBox(rubbleCluster.transform, "Boulder3", new Vector3(0f, 3.4f, -0.2f), new Vector3(6.5f, 3.6f, 2.9f), rubbleMat, new Vector3(5, 8, 4));

            // Environmental Storytelling (no text): empty canary cage, collapsed timbers, tally strokes, progressive red ruby guide glow
            CreatePropBox(mineGeo.transform, "Env_EmptyCanaryCage", new Vector3(-129.5f, baseY + 1.1f, -26f), new Vector3(0.45f, 0.65f, 0.45f), MakeUrpMat(new Color(0.75f, 0.60f, 0.25f)));
            for (int t = 0; t < 4; t++)
            {
                CreatePropBox(mineGeo.transform, $"Env_TallyMark_{t}", new Vector3(-119.15f, baseY + 1.8f, -20f + t * 0.28f), new Vector3(0.05f, 0.55f, 0.08f), timberMat, null, false);
            }
            CreatePropBox(mineGeo.transform, "Env_BrokenBeam", new Vector3(-122f, baseY + 0.45f, -10f), new Vector3(3.8f, 0.35f, 0.35f), timberMat, new Vector3(0, 32, 12));

            // Ruby crystals embedded along mine walls growing brighter deeper in
            CreatePointLight(mineGeo.transform, "CaveEntranceGlow", new Vector3(-125f, baseY + 3.2f, -32f), new Color(0.28f, 0.45f, 0.72f), 3.0f, 12f);
            CreatePointLight(mineGeo.transform, "DriftRubyGlow1", new Vector3(-120f, baseY + 2.2f, -16f), new Color(0.85f, 0.14f, 0.24f), 4.0f, 12f);
            CreatePointLight(mineGeo.transform, "DriftRubyGlow2", new Vector3(-129f, baseY + 2.4f, 0f), new Color(0.95f, 0.14f, 0.22f), 5.5f, 14f);
            CreatePointLight(mineGeo.transform, "LiftShaftGlow", new Vector3(-125f, baseY + 3.6f, 35f), new Color(1f, 0.25f, 0.25f), 8.0f, 18f);

            // Player spawn inside Entrance Chamber with extended underground bounds
            WildlockPlayerController pc = UnityEngine.Object.FindAnyObjectByType<WildlockPlayerController>();
            if (pc != null)
            {
                pc.transform.SetPositionAndRotation(new Vector3(-125f, baseY + 0.25f, -33f), Quaternion.identity);
                pc.minBoundX = -145f;
                pc.maxBoundX = -105f;
                pc.minBoundZ = -37f;
                pc.maxBoundZ = 38f;
                pc.minFallY = -110f;
            }

            CreateCutsceneCameraAndAnchors(storyRoot.transform, new[]
            {
                ("L2_IntroShaft", new Vector3(-125f, baseY + 3.0f, -26f), new Vector3(12f, 180f, 0f)),
                ("L2_OutroLift", new Vector3(-121f, baseY + 3.2f, 29f), new Vector3(10f, -25f, 0f))
            });

            // Director (Beat B8)
            LevelStoryDirector dir = storyRoot.AddComponent<LevelStoryDirector>();
            dir.levelData = LoadSO<LevelData>("Levels/LVL_2");
            dir.introCutscene = LoadSO<CutsceneData>("Cutscenes/CUT_L2_CaveIn");
            dir.forceDarkCaveMode = true;
            dir.overrideTimeOfDay = 0.85f;
            dir.overrideFogDensity = 0.026f;
            dir.overrideFogColor = new Color(0.05f, 0.07f, 0.12f);
            dir.levelAmbienceClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Ambience/Amb_CaveDrips.mp3");
            dir.ambienceVolume = 0.50f;

            // Beat B9: Foreman Shift Ledger
            GameObject ledgerGo = new GameObject("Trigger_ForemanJournal");
            ledgerGo.transform.SetParent(storyRoot.transform, false);
            ledgerGo.transform.position = new Vector3(-121.5f, baseY, -18f);
            GameObject ledgerMesh = CreatePropBox(ledgerGo.transform, "LedgerProp", Vector3.up * 0.7f, new Vector3(0.45f, 0.12f, 0.6f), MakeUrpMat(new Color(0.55f, 0.28f, 0.16f), new Color(0.6f, 0.4f, 0.1f)));
            NarrativeTrigger tJournal = ledgerGo.AddComponent<NarrativeTrigger>();
            tJournal.beatId = "B9";
            tJournal.mode = NarrativeTrigger.TriggerMode.Interact;
            tJournal.interactRadius = 3.5f;
            tJournal.promptLabel = "Read Mine Shift Ledger";
            tJournal.requiredFlags = new[] { "caveInSeen" };
            tJournal.itemToGive = LoadSO<ItemData>("Items/ITEM_ForemanJournal");
            tJournal.documentToShow = LoadSO<JournalEntryData>("Journal/JRN_ForemanJournal");
            tJournal.flagOnComplete = "foundForemanJournal";
            tJournal.deactivateOnComplete = new[] { ledgerMesh };

            // Beat B10: Dynamite pickup
            GameObject dynGo = new GameObject("Trigger_DynamitePickup");
            dynGo.transform.SetParent(storyRoot.transform, false);
            dynGo.transform.position = new Vector3(-128.5f, baseY, -6f);
            GameObject dynMesh = CreatePropBox(dynGo.transform, "DynamiteBundleProp", Vector3.up * 0.75f, new Vector3(0.4f, 0.25f, 0.65f), MakeUrpMat(Color.red, new Color(1f, 0.35f, 0.1f)));
            NarrativeTrigger tDyn = dynGo.AddComponent<NarrativeTrigger>();
            tDyn.beatId = "B10";
            tDyn.mode = NarrativeTrigger.TriggerMode.Interact;
            tDyn.interactRadius = 3.5f;
            tDyn.promptLabel = "Collect Miner's Blasting Bundle";
            tDyn.requiredFlags = new[] { "caveInSeen" };
            tDyn.itemToGive = LoadSO<ItemData>("Items/ITEM_Dynamite");
            tDyn.flagOnComplete = "hasDynamite";
            tDyn.deactivateOnComplete = new[] { dynMesh };

            // Beat B11: Blast Rubble
            GameObject blastGo = new GameObject("Trigger_BlastRubble");
            blastGo.transform.SetParent(storyRoot.transform, false);
            blastGo.transform.position = new Vector3(-125f, baseY, 4.2f);
            NarrativeTrigger tBlast = blastGo.AddComponent<NarrativeTrigger>();
            tBlast.beatId = "B11";
            tBlast.mode = NarrativeTrigger.TriggerMode.Interact;
            tBlast.interactRadius = 4.5f;
            tBlast.promptLabel = "Plant & Detonate Dynamite";
            tBlast.requiredFlags = new[] { "hasDynamite" };
            tBlast.lockedDialogue = LoadSO<DialogueData>("Dialogues/DLG_L2_RubbleLocked");
            tBlast.playExplosionSfx = true;
            tBlast.flagOnComplete = "rubbleCleared";
            tBlast.deactivateOnComplete = new[] { rubbleCluster };

            // Lift Gate blocking Z=34.5 until shortcut or detonator unlocks it
            GameObject liftGateMesh = CreatePropBox(storyRoot.transform, "LiftSafetyGate", new Vector3(-125f, baseY + 1.8f, 34.5f), new Vector3(5.0f, 3.6f, 0.35f), MakeUrpMat(new Color(0.55f, 0.42f, 0.20f)));

            // Beat B12a (Branch A: spareBrass): Brass at right drift
            GameObject brassL2 = SpawnStoryNpc(storyRoot.transform, "NPC_BrassHarlan_L2",
                "Assets/UnityTechnologies/Adam Character Pack/Guard/Guard.FBX", new Vector3(-111f, baseY, 22f), -90f);
            CreatePointLight(brassL2.transform, "BrassLantern", Vector3.up * 2.2f, new Color(0.45f, 0.85f, 1f), 5.0f, 10f);
            NarrativeTrigger tBrassL2 = brassL2.AddComponent<NarrativeTrigger>();
            tBrassL2.beatId = "B12a";
            tBrassL2.mode = NarrativeTrigger.TriggerMode.Interact;
            tBrassL2.interactRadius = 4.0f;
            tBrassL2.promptLabel = "Speak with Brass Harlan";
            tBrassL2.requiredFlags = new[] { "rubbleCleared", "spareBrass" };
            tBrassL2.blockedFlags = new[] { "turnedInBrass" };
            tBrassL2.dialogue = LoadSO<DialogueData>("Dialogues/DLG_L2_BrassShortcut");
            tBrassL2.flagOnComplete = "brassShortcutOpened";
            tBrassL2.deactivateOnComplete = new[] { liftGateMesh };

            // Beat B12b (Branch B: turnedInBrass): Detonator pickup in flooded left gallery
            GameObject detGo = new GameObject("Trigger_Detonator");
            detGo.transform.SetParent(storyRoot.transform, false);
            detGo.transform.position = new Vector3(-139f, baseY, 22f);
            GameObject detProp = CreatePropBox(detGo.transform, "DetonatorProp", Vector3.up * 0.7f, new Vector3(0.5f, 0.45f, 0.5f), MakeUrpMat(new Color(0.85f, 0.65f, 0.20f), new Color(1f, 0.6f, 0.1f)));
            CreatePointLight(detGo.transform, "DetonatorGlow", Vector3.up * 1.8f, new Color(0.35f, 0.80f, 1f), 4.5f, 9f);
            NarrativeTrigger tDet = detGo.AddComponent<NarrativeTrigger>();
            tDet.beatId = "B12b";
            tDet.mode = NarrativeTrigger.TriggerMode.Interact;
            tDet.interactRadius = 3.8f;
            tDet.promptLabel = "Take Emergency Detonator";
            tDet.requiredFlags = new[] { "rubbleCleared", "turnedInBrass" };
            tDet.blockedFlags = new[] { "spareBrass" };
            tDet.itemToGive = LoadSO<ItemData>("Items/ITEM_Detonator");
            tDet.documentToShow = LoadSO<JournalEntryData>("Journal/JRN_EmptyCell");
            tDet.flagOnComplete = "hasDetonator";
            tDet.deactivateOnComplete = new[] { detProp, liftGateMesh };

            // Beat B13: Shaft Lift -> Ruby Ridge (Level 3)
            GameObject liftGo = new GameObject("Trigger_ShaftLift");
            liftGo.transform.SetParent(storyRoot.transform, false);
            liftGo.transform.position = new Vector3(-125f, baseY, 36.2f);
            CreatePropBox(liftGo.transform, "LiftCageFrame", Vector3.up * 2.0f, new Vector3(4.2f, 4.0f, 3.2f), timberMat, null, false);
            CreatePropBox(liftGo.transform, "LiftCoreRuby", new Vector3(1.5f, 1.4f, -1.2f), Vector3.one * 0.45f, rubyMat);
            NarrativeTrigger tLift = liftGo.AddComponent<NarrativeTrigger>();
            tLift.beatId = "B13";
            tLift.mode = NarrativeTrigger.TriggerMode.Interact;
            tLift.interactRadius = 4.2f;
            tLift.promptLabel = "Ascend Lift to Ruby Ridge (Chapter III)";
            tLift.requiredFlags = new[] { "rubbleCleared" };
            tLift.requiredAnyFlags = new[] { "brassShortcutOpened", "hasDetonator" };
            tLift.lockedDialogue = LoadSO<DialogueData>("Dialogues/DLG_L2_LiftLocked");
            tLift.cutscene = LoadSO<CutsceneData>("Cutscenes/CUT_L2_Outro");
            tLift.flagOnComplete = "act2Complete";
            tLift.levelToLoad = LoadSO<LevelData>("Levels/LVL_3");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            return scenePath;
        }

        private static void CreateTunnelSegment(Transform parent, string name, Vector3 center, float width, float height, float length, Material floorMat, Material wallMat, Material timberMat, bool capNorth = true, bool capSouth = true)
        {
            GameObject seg = new GameObject(name);
            seg.transform.SetParent(parent, false);
            seg.transform.position = Vector3.zero;

            CreatePropBox(seg.transform, "Floor", new Vector3(center.x, center.y - 0.5f, center.z), new Vector3(width + 4f, 1.0f, length + 4f), floorMat);
            CreatePropBox(seg.transform, "Ceiling", new Vector3(center.x, center.y + height + 0.5f, center.z), new Vector3(width + 4f, 1.0f, length + 4f), wallMat);
            CreatePropBox(seg.transform, "WallWest", new Vector3(center.x - width * 0.5f - 0.5f, center.y + height * 0.5f, center.z), new Vector3(1.0f, height, length + 2f), wallMat);
            CreatePropBox(seg.transform, "WallEast", new Vector3(center.x + width * 0.5f + 0.5f, center.y + height * 0.5f, center.z), new Vector3(1.0f, height, length + 2f), wallMat);
            if (capNorth)
                CreatePropBox(seg.transform, "WallNorth", new Vector3(center.x, center.y + height * 0.5f, center.z + length * 0.5f + 0.5f), new Vector3(width + 2f, height, 1.0f), wallMat);
            if (capSouth)
                CreatePropBox(seg.transform, "WallSouth", new Vector3(center.x, center.y + height * 0.5f, center.z - length * 0.5f - 0.5f), new Vector3(width + 2f, height, 1.0f), wallMat);

            for (float z = -length * 0.4f; z <= length * 0.4f; z += 10f)
            {
                CreatePropBox(seg.transform, "TimberBeam", new Vector3(center.x, center.y + height - 0.35f, center.z + z), new Vector3(width, 0.38f, 0.38f), timberMat);
            }
        }
        #endregion

        #region Level 3: Showdown at Ruby Ridge
        private static string BuildLevel3Scene(StoryDatabase db, GameObject uiPrefab)
        {
            string scenePath = $"{ScenesDir}/Level3_RubyRidge.unity";
            Scene scene = OpenFreshLevelCopy(scenePath);
            InstantiateStoryUI(uiPrefab);

            // Clear town urban buildings so the ridge opens into the red canyon vista & Mother Vein mine
            string[] hideTown = { "saloon_marmoset", "generalstorenoglass", "Water Tower Water Tanker", "Sign_final_attempt", "player", "player (1)", "player (2)", "player (3)" };
            foreach (string n in hideTown)
            {
                GameObject go = GameObject.Find(n);
                if (go != null) go.SetActive(false);
            }

            WildlockGameManager gm = UnityEngine.Object.FindAnyObjectByType<WildlockGameManager>();
            if (gm != null)
            {
                gm.targetGemsForCountdown = 10;
                gm.gemSpawnInterval = 4.2f;
                gm.showdownCountdownDuration = 28.0f;
            }

            WildlockPlayerController pc = UnityEngine.Object.FindAnyObjectByType<WildlockPlayerController>();
            if (pc != null)
            {
                Vector3 sp = SnapToGround(new Vector3(-124.5f, 0.2f, -29.5f), 0.1f);
                pc.transform.SetPositionAndRotation(sp + Vector3.up * 0.05f, Quaternion.identity);
            }

            GameObject storyRoot = new GameObject("StoryLevel");
            CreateCutsceneCameraAndAnchors(storyRoot.transform, new[]
            {
                ("L3_IntroVista", new Vector3(-114f, 9f, -24f), new Vector3(16f, -35f, 0f)),
                ("L3_EndVein", new Vector3(-126f, 4.2f, -2f), new Vector3(14f, -38f, 0f)),
                ("L3_EndEscape", new Vector3(-134f, 6.5f, 14f), new Vector3(12f, 160f, 0f)),
                ("L3_EndCliffhanger", new Vector3(-125f, 16f, -10f), new Vector3(22f, -15f, 0f))
            });

            // Lu Vance's Camp & Environmental Storytelling (burn mark + ruby crates + camp lantern)
            GameObject campRoot = new GameObject("LuCamp_Environment");
            campRoot.transform.SetParent(storyRoot.transform, false);
            Material woodMat = MakeUrpMat(new Color(0.35f, 0.22f, 0.13f));
            Material rubyMat = MakeUrpMat(new Color(0.98f, 0.12f, 0.22f), new Color(1f, 0.10f, 0.20f) * 2.5f);

            Vector3 campCenter = SnapToGround(new Vector3(-114.5f, 0f, -16.5f), 0f);
            CreatePropBox(campRoot.transform, "Env_CampTable", campCenter + Vector3.up * 0.45f, new Vector3(1.8f, 0.9f, 1.1f), woodMat);
            CreatePropBox(campRoot.transform, "Env_StolenRubyCrate", campCenter + new Vector3(-2.1f, 0.5f, 1.2f), new Vector3(1.1f, 1.0f, 1.1f), rubyMat);
            CreatePointLight(campRoot.transform, "CampfireGlow", campCenter + new Vector3(1.6f, 1.2f, -1.5f), new Color(1f, 0.42f, 0.15f), 7f, 14f);

            // Friendly Brass NPC when spareBrass flag was chosen in Level 1
            Vector3 allyPos = SnapToGround(new Vector3(-120.5f, 0f, -23.0f), 0f);
            GameObject allyBrass = SpawnStoryNpc(storyRoot.transform, "NPC_BrassAlly_L3",
                "Assets/UnityTechnologies/Adam Character Pack/Guard/Guard.FBX", allyPos, -15f);

            // Lu Vance Boss NPC beside the Mother Vein Cart
            Vector3 luPos = SnapToGround(new Vector3(-135.5f, 0f, -2.5f), 0f);
            SpawnStoryNpc(storyRoot.transform, "NPC_LuVance_Story",
                "Assets/UnityTechnologies/Adam Character Pack/Lu/Lu.FBX", luPos, 175f);

            // Director (Beats B14 + B17)
            LevelStoryDirector dir = storyRoot.AddComponent<LevelStoryDirector>();
            dir.levelData = LoadSO<LevelData>("Levels/LVL_3");
            dir.introCutscene = LoadSO<CutsceneData>("Cutscenes/CUT_L3_Arrival");
            dir.overrideTimeOfDay = 0.56f;
            dir.overrideFogDensity = 0.007f;
            dir.overrideFogColor = new Color(0.48f, 0.15f, 0.14f);
            dir.levelMusicClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Music/Music_Western.mp3");
            dir.musicVolume = 0.26f;
            dir.levelAmbienceClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Ambience/Amb_Wind.mp3");
            dir.ambienceVolume = 0.25f;
            dir.enableLevel3ShowdownBridge = true;
            dir.allyBrassOnSpare = allyBrass;
            dir.allyRequiredFlag = "spareBrass";

            // Beat B15: Lu's Ledger at Camp
            GameObject ledgerGo = new GameObject("Trigger_LuLedger");
            ledgerGo.transform.SetParent(storyRoot.transform, false);
            ledgerGo.transform.position = campCenter + Vector3.up * 0.9f;
            GameObject ledgerProp = CreatePropBox(ledgerGo.transform, "ContractPapers", Vector3.zero, new Vector3(0.55f, 0.06f, 0.42f), MakeUrpMat(Color.white, new Color(0.9f, 0.7f, 0.3f)));
            NarrativeTrigger tLedger = ledgerGo.AddComponent<NarrativeTrigger>();
            tLedger.beatId = "B15";
            tLedger.mode = NarrativeTrigger.TriggerMode.Interact;
            tLedger.interactRadius = 3.6f;
            tLedger.promptLabel = "Inspect Lu Vance's Syndicate Contract";
            tLedger.requiredFlags = new[] { "arrivedRidge" };
            tLedger.documentToShow = LoadSO<JournalEntryData>("Journal/JRN_LuLedger");
            tLedger.flagOnComplete = "foundLuLedger";
            tLedger.deactivateOnComplete = new[] { ledgerProp };

            // Beat B16: ZoneEnter confrontation with Lu (choice-branched dialogue)
            Vector3 zonePos = SnapToGround(new Vector3(-126f, 0f, -11.5f), 0f);
            GameObject zoneSpared = new GameObject("Trigger_MeetLu_Spared");
            zoneSpared.transform.SetParent(storyRoot.transform, false);
            zoneSpared.transform.position = zonePos;
            BoxCollider bcA = zoneSpared.AddComponent<BoxCollider>();
            bcA.isTrigger = true;
            bcA.size = new Vector3(34f, 6f, 6f);
            NarrativeTrigger tLuA = zoneSpared.AddComponent<NarrativeTrigger>();
            tLuA.beatId = "B16a";
            tLuA.mode = NarrativeTrigger.TriggerMode.ZoneEnter;
            tLuA.requiredFlags = new[] { "arrivedRidge", "spareBrass" };
            tLuA.blockedFlags = new[] { "turnedInBrass", "metLu" };
            tLuA.dialogue = LoadSO<DialogueData>("Dialogues/DLG_L3_MeetLu_Spared");
            tLuA.flagOnComplete = "metLu";

            GameObject zoneTurnedIn = new GameObject("Trigger_MeetLu_TurnedIn");
            zoneTurnedIn.transform.SetParent(storyRoot.transform, false);
            zoneTurnedIn.transform.position = zonePos;
            BoxCollider bcB = zoneTurnedIn.AddComponent<BoxCollider>();
            bcB.isTrigger = true;
            bcB.size = new Vector3(34f, 6f, 6f);
            NarrativeTrigger tLuB = zoneTurnedIn.AddComponent<NarrativeTrigger>();
            tLuB.beatId = "B16b";
            tLuB.mode = NarrativeTrigger.TriggerMode.ZoneEnter;
            tLuB.requiredFlags = new[] { "arrivedRidge" };
            tLuB.blockedFlags = new[] { "spareBrass", "metLu" };
            tLuB.dialogue = LoadSO<DialogueData>("Dialogues/DLG_L3_MeetLu_TurnedIn");
            tLuB.flagOnComplete = "metLu";

            // Beat B18: Final Vein Seal at Central Mine Cart -> Closing Narrative & Cliffhanger -> MainMenu
            Vector3 cartPos = gm != null && gm.centralMineCartTransform != null
                ? gm.centralMineCartTransform.position
                : new Vector3(-134f, 0.2f, 5.1f);
            GameObject sealGo = new GameObject("Trigger_SealMotherVein");
            sealGo.transform.SetParent(storyRoot.transform, false);
            sealGo.transform.position = cartPos;
            NarrativeTrigger tSeal = sealGo.AddComponent<NarrativeTrigger>();
            tSeal.beatId = "B18";
            tSeal.mode = NarrativeTrigger.TriggerMode.Interact;
            tSeal.interactRadius = 4.6f;
            tSeal.promptLabel = "Ignite Charges to Seal the Mother Vein";
            tSeal.requiredFlags = new[] { "gemsHeld" };
            tSeal.lockedDialogue = LoadSO<DialogueData>("Dialogues/DLG_L3_VeinLocked");
            tSeal.playExplosionSfx = true;
            tSeal.cutscene = LoadSO<CutsceneData>("Cutscenes/CUT_L3_Ending");
            tSeal.flagOnComplete = "act3Complete";
            tSeal.levelToLoad = LoadSO<LevelData>("Levels/LVL_MainMenu");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            return scenePath;
        }
        #endregion
    }
}
#endif

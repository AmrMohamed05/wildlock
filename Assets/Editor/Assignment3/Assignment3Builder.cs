#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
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

        internal static bool RunBuildForAutomation()
        {
            return BuildAllInternal(false);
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

            // 2. Build TMP Fonts (Rye titles, Lora body), Revolver Prefab, and Gunslinger Animator
            CreateTmpFontAsset("Assets/Art/Fonts/Rye-Regular.ttf", $"{FontsOutDir}/Rye_SDF.asset", out TMP_FontAsset titleFont);
            CreateTmpFontAsset("Assets/Art/Fonts/Lora-Regular.ttf", $"{FontsOutDir}/Lora_SDF.asset", out TMP_FontAsset bodyFont);
            if (titleFont == null) titleFont = TMP_Settings.defaultFontAsset;
            if (bodyFont == null) bodyFont = TMP_Settings.defaultFontAsset;

            BuildPlayerRevolverPrefab();
            Assignment3VisualPolish.BuildWeaponAndGemPrefabs();
            RuntimeAnimatorController gunslingerCtrl = BuildGunslingerAnimatorController();

            // 3. Build Prefabs
            GameObject uiPrefab = BuildStoryUiPrefab(titleFont, bodyFont);
            BuildStorySystemsPrefab(db, titleFont, bodyFont);

            // 4. Build Scenes
            string menuPath = BuildMainMenuScene(db, titleFont, bodyFont);
            string l1Path = BuildLevel1Scene(db, uiPrefab, gunslingerCtrl);
            string l2Path = BuildLevel2Scene(db, uiPrefab, gunslingerCtrl);
            string l3Path = BuildLevel3Scene(db, uiPrefab, gunslingerCtrl);

            Assignment3VisualPolish.ApplyAllVisualPolish(menuPath, l1Path, l2Path, l3Path, gunslingerCtrl);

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
            EnsureFolder("Assets/Resources", "Weapons");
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

            // 1b. Frontier Compass & Center Reticle / Hitmarker
            RectTransform compRt = CreateRect("CompassBar", root.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(460f, 32f));
            AddPanelImage(compRt, panelDark, new Color(0.12f, 0.08f, 0.06f, 0.78f));
            hud.compassRoot = compRt.gameObject;
            hud.compassText = AddText("CompassText", compRt, "[ N ]", bodyFont, 15f, new Color(0.96f, 0.86f, 0.58f),
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-16f, -4f));

            hud.crosshairText = AddText("Crosshair", root.transform, "+", bodyFont, 24f, new Color(1f, 0.96f, 0.88f, 0.72f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, 48f));
            hud.crosshairText.raycastTarget = false;

            hud.hitmarkerText = AddText("Hitmarker", root.transform, "X", titleFont, 26f, new Color(1f, 0.35f, 0.25f, 1f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f));
            hud.hitmarkerText.raycastTarget = false;
            hud.hitmarkerText.gameObject.SetActive(false);

            // 2. Objective View (Top-Right parchment tracker)
            RectTransform objRt = CreateRect("ObjectiveView", root.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-255f, -118f), new Vector2(470f, 200f));
            AddPanelImage(objRt, panelBrown, new Color(0.16f, 0.11f, 0.08f, 0.90f));
            ObjectiveView objView = objRt.gameObject.AddComponent<ObjectiveView>();
            objView.panelRoot = objRt.gameObject;
            objView.headerText = AddText("ObjHeader", objRt, "CURRENT OBJECTIVES", titleFont, 19f, new Color(0.95f, 0.78f, 0.35f),
                TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -24f), new Vector2(-28f, 28f));
            objView.objectivesBodyText = AddText("ObjBody", objRt, "", bodyFont, 17f, new Color(0.98f, 0.95f, 0.88f),
                TextAlignmentOptions.TopLeft, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, -18f), new Vector2(-28f, -54f));

            // 3. Banner View (Top-Center story toast below CompassBar)
            RectTransform banWrap = CreateRect("BannerView", root.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -74f), new Vector2(680f, 58f));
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
            RectTransform pPanel = CreateRect("PausePanel", pWrap, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 510f));
            AddPanelImage(pPanel, panelBorder, new Color(0.14f, 0.09f, 0.07f, 0.97f));
            AddText("PauseTitle", pPanel, "PAUSED", titleFont, 34f, new Color(0.96f, 0.78f, 0.34f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(360f, 50f));
            Button pResume = CreateStyledButton("ResumeBtn", pPanel, "Resume Ride", bodyFont, 20f, btnBrown, new Color(0.45f, 0.30f, 0.16f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(320f, 52f), out _);
            Button pAudio = CreateStyledButton("AudioVolBtn", pPanel, "Audio Volume: 100%", bodyFont, 19f, btnBrown, new Color(0.38f, 0.28f, 0.18f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -184f), new Vector2(320f, 50f), out TMP_Text pAudioLbl);
            Button pRestart = CreateStyledButton("RestartBtn", pPanel, "Restart Chapter", bodyFont, 20f, btnBrown, new Color(0.45f, 0.30f, 0.16f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(320f, 52f), out _);
            Button pMenu = CreateStyledButton("MainMenuBtn", pPanel, "Main Menu", bodyFont, 20f, btnGrey, new Color(0.32f, 0.24f, 0.18f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -316f), new Vector2(320f, 52f), out _);
            Button pQuit = CreateStyledButton("QuitBtn", pPanel, "Quit Game", bodyFont, 20f, btnRed, new Color(0.58f, 0.20f, 0.16f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -384f), new Vector2(320f, 52f), out _);

            PauseMenuView pm = pWrap.gameObject.AddComponent<PauseMenuView>();
            pm.panelRoot = pPanel.gameObject;
            pm.resumeButton = pResume;
            pm.audioVolumeButton = pAudio;
            pm.audioVolumeLabel = pAudioLbl;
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
            Button btnMenuAudio = CreateStyledButton("MenuAudioVolBtn", bg, "Audio Volume: 100%", bodyFont, 17f, btnGrey, new Color(0.28f, 0.20f, 0.15f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-145f, -42f), new Vector2(240f, 44f), out TMP_Text menuAudioLbl);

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
            ctrl.audioVolumeButton = btnMenuAudio;
            ctrl.audioVolumeLabel = menuAudioLbl;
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

            // Keep ONLY HeroSkin_AdamVanguard in Assignment 3 scenes so unused skins (Guard/Lu/Armature/Kyle) never show or mimic
            WildlockPlayerController pc = UnityEngine.Object.FindAnyObjectByType<WildlockPlayerController>();
            if (pc != null && pc.characterSkins != null && pc.characterSkins.Length > 0)
            {
                GameObject adamSkin = null;
                foreach (GameObject s in pc.characterSkins)
                {
                    if (s == null) continue;
                    if (adamSkin == null && s.name.IndexOf("Adam", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        adamSkin = s;
                    }
                    else
                    {
                        UnityEngine.Object.DestroyImmediate(s);
                    }
                }
                if (adamSkin != null)
                {
                    adamSkin.SetActive(true);
                    pc.characterSkins = new[] { adamSkin };
                    pc.activeSkinIndex = 0;
                    pc.allowSkinSwap = false;

                    WildlockCameraDirector camDir = UnityEngine.Object.FindAnyObjectByType<WildlockCameraDirector>();
                    if (camDir != null)
                    {
                        camDir.playerVisualMeshesToHideInFPS = new[] { adamSkin };
                    }
                }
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
            l.shadows = LightShadows.None;
            return l;
        }

        private static T LoadSO<T>(string subPath) where T : ScriptableObject
            => AssetDatabase.LoadAssetAtPath<T>("Assets/StoryData/Generated/" + subPath + ".asset");
        #endregion

        #region Weapons, Mixamo Gunslinger Animator & 3D Asset Normalization Helpers
        private static void BuildPlayerRevolverPrefab()
        {
            const string prefabPath = "Assets/Resources/Weapons/PlayerRevolver.prefab";
            GameObject meshAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Weapons/ColtPeacemaker.obj");
            if (meshAsset == null)
            {
                Debug.LogWarning("[Assignment3Builder] ColtPeacemaker.obj not found; skipping PlayerRevolver.prefab.");
                return;
            }

            Texture2D coltBase = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Weapons/Textures/colt_low_peacemaker_BaseColor.png");
            Texture2D coltNorm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Weapons/Textures/colt_low_peacemaker_Normal.png");
            Shader urp = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material steelMat = GetOrCreateTexturedMat("Revolver_Steel", urp, new Color(0.22f, 0.24f, 0.28f), coltBase, coltNorm, 0.85f, 0.65f);
            Material brassMat = GetOrCreateTexturedMat("Revolver_Brass", urp, new Color(0.80f, 0.62f, 0.26f), null, null, 0.90f, 0.72f);
            Material walnutMat = GetOrCreateTexturedMat("Revolver_Walnut", urp, new Color(0.32f, 0.16f, 0.08f), null, null, 0.08f, 0.35f);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(meshAsset);
            inst.name = "PlayerRevolver";
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);

            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string mName = mats[i] != null ? mats[i].name : n;
                    if (mName.Contains("Walnut")) mats[i] = walnutMat;
                    else if (mName.Contains("Brass")) mats[i] = brassMat;
                    else mats[i] = steelMat;
                }
                r.sharedMaterials = mats;
            }

            GameObject muzzleTip = new GameObject("MuzzleTip");
            muzzleTip.transform.SetParent(inst.transform, false);
            muzzleTip.transform.localPosition = new Vector3(0f, 0.056f, 0.305f);

            PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
            UnityEngine.Object.DestroyImmediate(inst);
        }

        private static Material GetOrCreateTexturedMat(string matName, Shader shader, Color color, Texture2D mainTex, Texture2D bumpTex, float metallic, float smoothness)
        {
            string path = $"{GenA3Dir}/Materials/{matName}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (mainTex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", mainTex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", mainTex);
            }
            if (bumpTex != null && m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", bumpTex);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static RuntimeAnimatorController BuildGunslingerAnimatorController()
        {
            string[] mixamoPaths =
            {
                "Assets/Art/Animations/Mixamo/Pistol Idle.fbx",
                "Assets/Art/Animations/Mixamo/Pistol Walk.fbx",
                "Assets/Art/Animations/Mixamo/Pistol Run.fbx",
                "Assets/Art/Animations/Mixamo/Shooting Pistol.fbx",
                "Assets/Art/Animations/Mixamo/Shooting.fbx",
                "Assets/Art/Animations/Mixamo/Reloading.fbx"
            };

            foreach (string p in mixamoPaths)
            {
                if (!File.Exists(p)) continue;
                ModelImporter mi = AssetImporter.GetAtPath(p) as ModelImporter;
                if (mi == null) continue;

                bool dirty = false;
                if (mi.animationType != ModelImporterAnimationType.Human)
                {
                    mi.animationType = ModelImporterAnimationType.Human;
                    dirty = true;
                }

                bool shouldLoop = p.Contains("Idle") || p.Contains("Walk") || p.Contains("Run");
                ModelImporterClipAnimation[] clips = mi.clipAnimations != null && mi.clipAnimations.Length > 0
                    ? mi.clipAnimations
                    : mi.defaultClipAnimations;

                if (clips != null && clips.Length > 0)
                {
                    for (int i = 0; i < clips.Length; i++)
                    {
                        if (clips[i].loopTime != shouldLoop ||
                            clips[i].loopPose != shouldLoop ||
                            !clips[i].lockRootRotation ||
                            !clips[i].keepOriginalOrientation ||
                            !clips[i].lockRootHeightY ||
                            !clips[i].keepOriginalPositionY ||
                            clips[i].lockRootPositionXZ ||
                            clips[i].keepOriginalPositionXZ)
                        {
                            clips[i].loopTime = shouldLoop;
                            clips[i].loopPose = shouldLoop;
                            clips[i].lockRootRotation = true;
                            clips[i].keepOriginalOrientation = true;
                            clips[i].lockRootHeightY = true;
                            // CRITICAL: preserve original feet-on-ground Y height instead of sinking hips to Y=0
                            clips[i].keepOriginalPositionY = true;
                            clips[i].lockRootPositionXZ = false;
                            clips[i].keepOriginalPositionXZ = false;
                            dirty = true;
                        }
                    }
                    mi.clipAnimations = clips;
                }

                if (dirty) mi.SaveAndReimport();
            }

            // Clean up any stale cloned .anim assets from earlier builds
            string legacyAnimDir = GenA3Dir + "/Animations";
            if (AssetDatabase.IsValidFolder(legacyAnimDir)) AssetDatabase.DeleteAsset(legacyAnimDir);

            // Base Layer uses Unity StarterAssets native in-place locomotion (feet flush at Y=0, zero XZ slide)
            AnimationClip idleClip = LoadFirstClip("Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations/Stand--Idle.anim.fbx")
                ?? LoadFirstClip("Assets/Art/Animations/Mixamo/Pistol Idle.fbx");
            AnimationClip walkClip = LoadFirstClip("Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations/Locomotion--Walk_N.anim.fbx")
                ?? LoadFirstClip("Assets/Art/Animations/Mixamo/Pistol Walk.fbx");
            AnimationClip runClip = LoadFirstClip("Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations/Locomotion--Run_N.anim.fbx")
                ?? LoadFirstClip("Assets/Art/Animations/Mixamo/Pistol Run.fbx");

            // Upper-body combat overlay uses Mixamo handgun animations masked away from legs/root
            AnimationClip pistolIdleClip = LoadFirstClip("Assets/Art/Animations/Mixamo/Pistol Idle.fbx");
            AnimationClip shootClip = LoadFirstClip("Assets/Art/Animations/Mixamo/Shooting Pistol.fbx")
                ?? LoadFirstClip("Assets/Art/Animations/Mixamo/Shooting.fbx");
            AnimationClip reloadClip = LoadFirstClip("Assets/Art/Animations/Mixamo/Reloading.fbx");

            AnimationClip jumpStart = LoadFirstClip("Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations/Jump--Jump.anim.fbx");
            AnimationClip inAir = LoadFirstClip("Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations/Jump--InAir.anim.fbx");
            AnimationClip jumpLand = LoadFirstClip("Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations/Locomotion--Run_N_Land.anim.fbx");

            if (idleClip == null || walkClip == null || runClip == null)
            {
                return AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                    "Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations/StarterAssetsThirdPerson.controller");
            }

            const string ctrlPath = GenA3Dir + "/GunslingerAnimator.controller";
            if (File.Exists(ctrlPath)) AssetDatabase.DeleteAsset(ctrlPath);
            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);

            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Jump", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("FreeFall", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("MotionSpeed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Reload", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine baseSm = ctrl.layers[0].stateMachine;
            AnimatorState moveState = ctrl.CreateBlendTreeInController("Idle Walk Run Blend", out BlendTree moveTree, 0);
            moveTree.blendType = BlendTreeType.Simple1D;
            moveTree.blendParameter = "Speed";
            moveTree.useAutomaticThresholds = false;
            moveTree.AddChild(idleClip, 0f);
            moveTree.AddChild(walkClip, 3.8f);
            moveTree.AddChild(runClip, 7.2f);
            moveState.speedParameterActive = true;
            moveState.speedParameter = "MotionSpeed";
            baseSm.defaultState = moveState;

            if (jumpStart != null && inAir != null && jumpLand != null)
            {
                AnimatorState stJump = baseSm.AddState("JumpStart");
                stJump.motion = jumpStart;
                AnimatorState stAir = baseSm.AddState("InAir");
                stAir.motion = inAir;
                AnimatorState stLand = baseSm.AddState("JumpLand");
                stLand.motion = jumpLand;

                AnimatorStateTransition toJump = moveState.AddTransition(stJump);
                toJump.hasExitTime = false;
                toJump.duration = 0.08f;
                toJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

                AnimatorStateTransition toFall = moveState.AddTransition(stAir);
                toFall.hasExitTime = false;
                toFall.duration = 0.14f;
                toFall.AddCondition(AnimatorConditionMode.If, 0f, "FreeFall");

                AnimatorStateTransition jumpToAir = stJump.AddTransition(stAir);
                jumpToAir.hasExitTime = true;
                jumpToAir.exitTime = 0.85f;
                jumpToAir.duration = 0.12f;

                AnimatorStateTransition airToLand = stAir.AddTransition(stLand);
                airToLand.hasExitTime = false;
                airToLand.duration = 0.08f;
                airToLand.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");

                AnimatorStateTransition landToMove = stLand.AddTransition(moveState);
                landToMove.hasExitTime = true;
                landToMove.exitTime = 0.8f;
                landToMove.duration = 0.14f;
            }

            // UpperBody Combat Override Layer (Pistol Idle + Shoot + Reload masked strictly away from Root & Legs)
            if (pistolIdleClip != null || shootClip != null || reloadClip != null)
            {
                AvatarMask upperMask = new AvatarMask();
                upperMask.name = "UpperBodyCombatMask";
                for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                {
                    upperMask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
                }
                upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
                upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
                upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
                upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
                upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
                upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
                AssetDatabase.AddObjectToAsset(upperMask, ctrl);

                AnimatorStateMachine upperSm = new AnimatorStateMachine { name = "UpperBody Combat", hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(upperSm, ctrl);

                AnimatorState upperIdle = upperSm.AddState(pistolIdleClip != null ? "PistolIdle" : "IdleEmpty");
                if (pistolIdleClip != null) upperIdle.motion = pistolIdleClip;
                upperSm.defaultState = upperIdle;

                if (shootClip != null)
                {
                    AnimatorState stShoot = upperSm.AddState("Shoot");
                    stShoot.motion = shootClip;
                    stShoot.speed = 1.6f;
                    AnimatorStateTransition anyShoot = upperSm.AddAnyStateTransition(stShoot);
                    anyShoot.hasExitTime = false;
                    anyShoot.duration = 0.05f;
                    anyShoot.canTransitionToSelf = true;
                    anyShoot.AddCondition(AnimatorConditionMode.If, 0f, "Shoot");

                    AnimatorStateTransition shootDone = stShoot.AddTransition(upperIdle);
                    shootDone.hasExitTime = true;
                    shootDone.exitTime = 0.88f;
                    shootDone.duration = 0.12f;
                }

                if (reloadClip != null)
                {
                    AnimatorState stReload = upperSm.AddState("Reload");
                    stReload.motion = reloadClip;
                    stReload.speed = 2.1f;
                    AnimatorStateTransition anyReload = upperSm.AddAnyStateTransition(stReload);
                    anyReload.hasExitTime = false;
                    anyReload.duration = 0.08f;
                    anyReload.canTransitionToSelf = false;
                    anyReload.AddCondition(AnimatorConditionMode.If, 0f, "Reload");

                    AnimatorStateTransition reloadDone = stReload.AddTransition(upperIdle);
                    reloadDone.hasExitTime = true;
                    reloadDone.exitTime = 0.92f;
                    reloadDone.duration = 0.14f;
                }

                AnimatorControllerLayer upperLayer = new AnimatorControllerLayer
                {
                    name = "UpperBody Combat",
                    avatarMask = upperMask,
                    defaultWeight = 0.92f,
                    blendingMode = AnimatorLayerBlendingMode.Override,
                    stateMachine = upperSm
                };
                ctrl.AddLayer(upperLayer);
            }

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            return ctrl;
        }

        private static AnimationClip LoadFirstClip(string fbxPath)
        {
            if (!File.Exists(fbxPath)) return null;
            UnityEngine.Object[] objs = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            if (objs == null) return null;
            foreach (UnityEngine.Object o in objs)
            {
                if (o is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
            }
            return null;
        }

        private static void AssignGunslingerControllerToPlayer(WildlockPlayerController pc, RuntimeAnimatorController ctrl)
        {
            if (pc == null) return;
            if (ctrl != null)
            {
                foreach (Animator a in pc.GetComponentsInChildren<Animator>(true))
                {
                    if (a != null)
                    {
                        a.runtimeAnimatorController = ctrl;
                        a.applyRootMotion = false;
                    }
                }
            }
            pc.LockToCharacterSkin("Adam");
        }

        private static GameObject PlaceFbxNormalized(string assetPath, Transform parent, string name,
            Vector3 groundPos, float rotY, float targetHeight, string texFolder = null, bool addMeshColliders = true,
            Vector3? extraEuler = null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[Assignment3Builder] Missing 3D asset: {assetPath}");
                return null;
            }

            // Preserve the imported FBX base orientation (e.g. -90 X for Blender Low Poly Wild West assets)
            Quaternion baseRot = prefab.transform.localRotation;
            Quaternion worldRot = Quaternion.Euler(0f, rotY, 0f)
                                * (extraEuler.HasValue ? Quaternion.Euler(extraEuler.Value) : Quaternion.identity)
                                * baseRot;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = name;
            inst.transform.SetPositionAndRotation(groundPos, worldRot);

            UpgradeRenderersToUrp(inst, texFolder);

            if (targetHeight > 0f && TryComputeRendererBounds(inst, out Bounds b) && b.size.y > 0.001f)
            {
                float scaleFactor = targetHeight / b.size.y;
                inst.transform.localScale *= scaleFactor;
            }

            if (TryComputeRendererBounds(inst, out Bounds postBounds))
            {
                float deltaY = groundPos.y - postBounds.min.y;
                inst.transform.position += new Vector3(0f, deltaY, 0f);
                postBounds.center += new Vector3(0f, deltaY, 0f);

                string lowerPath = assetPath.ToLowerInvariant();
                bool isHollowStructure = lowerPath.Contains("salooninterior") ||
                                         lowerPath.Contains("wooden portal") ||
                                         lowerPath.Contains("support frame") ||
                                         lowerPath.Contains("campsite");

                if (addMeshColliders && !isHollowStructure)
                {
                    // Single fast O(1) BoxCollider instead of expensive non-convex high-poly MeshColliders
                    foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    GameObject colGo = new GameObject("PropBoundsCollider");
                    colGo.transform.SetParent(inst.transform, false);
                    colGo.transform.SetPositionAndRotation(postBounds.center, Quaternion.identity);
                    BoxCollider bc = colGo.AddComponent<BoxCollider>();
                    Vector3 s = inst.transform.lossyScale;
                    bc.size = new Vector3(
                        postBounds.size.x / Mathf.Max(0.001f, Mathf.Abs(s.x)),
                        postBounds.size.y / Mathf.Max(0.001f, Mathf.Abs(s.y)),
                        postBounds.size.z / Mathf.Max(0.001f, Mathf.Abs(s.z)));
                }
            }
            return inst;
        }

        private static bool TryComputeRendererBounds(GameObject go, out Bounds bounds)
        {
            Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
            bounds = default;
            bool hasAny = false;
            foreach (Renderer r in rends)
            {
                if (r == null) continue;
                if (!hasAny) { bounds = r.bounds; hasAny = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return hasAny;
        }

        private static void UpgradeRenderersToUrp(GameObject root, string texSearchFolder)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            Dictionary<string, Texture2D> texMap = null;
            Texture2D singleDiff = null;
            if (!string.IsNullOrEmpty(texSearchFolder) && AssetDatabase.IsValidFolder(texSearchFolder))
            {
                texMap = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
                string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { texSearchFolder });
                foreach (string g in guids)
                {
                    string tp = AssetDatabase.GUIDToAssetPath(g);
                    Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
                    if (tex != null)
                    {
                        texMap[Path.GetFileNameWithoutExtension(tp)] = tex;
                        if (tp.IndexOf("BaseCol", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            tp.IndexOf("Diff", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            tp.IndexOf("Color", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            if (singleDiff == null) singleDiff = tex;
                        }
                    }
                }
            }

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material src = mats[i];
                    bool needsUpgrade = src == null || src.shader == null || !src.shader.name.Contains("Universal Render Pipeline");
                    Texture2D matchedTex = FindMatchingDiffuseTexture(src != null ? src.name : r.gameObject.name, texMap, singleDiff);

                    if (!needsUpgrade && matchedTex == null) continue;

                    string safeKey = (root.name + "_" + (src != null ? src.name : r.gameObject.name))
                        .Replace(" ", "_").Replace("/", "_").Replace(":", "_");
                    if (safeKey.Length > 48) safeKey = safeKey.Substring(0, 48);

                    Texture oldTex = src != null && src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
                    Color oldCol = src != null && src.HasProperty("_Color") ? src.color : Color.white;
                    if (oldCol.a < 0.05f) oldCol = Color.white;

                    Material urpMat = GetOrCreateTexturedMat("URP_" + safeKey, urpLit, oldCol,
                        matchedTex != null ? matchedTex : oldTex as Texture2D, null, 0f, 0.25f);
                    mats[i] = urpMat;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static Texture2D FindMatchingDiffuseTexture(string name, Dictionary<string, Texture2D> texMap, Texture2D singleFallback)
        {
            if (texMap == null || texMap.Count == 0) return null;
            if (!string.IsNullOrEmpty(name))
            {
                foreach (var kv in texMap)
                {
                    bool isSpecOrNorm = kv.Key.IndexOf("Spec", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        kv.Key.IndexOf("Normal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        kv.Key.IndexOf("Rough", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        kv.Key.IndexOf("Metal", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (isSpecOrNorm) continue;

                    string stem = kv.Key.Replace("_Diff", "").Replace("_diff", "").Replace("_Color", "");
                    if (name.IndexOf(stem, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        stem.IndexOf(name.Split('_')[0], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return kv.Value;
                    }
                }
            }
            return singleFallback;
        }

        private static void AddMeshCollidersIfMissing(GameObject root)
        {
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                string ln = mf.gameObject.name.ToLowerInvariant();
                bool isWalkableOrWall = ln.Contains("ground") || ln.Contains("platform") || ln.Contains("ramp") ||
                                        ln.Contains("stairs") || ln.Contains("planks") || ln.Contains("wall_caves") ||
                                        ln.Contains("wall_mines") || ln.Contains("panel_wood");
                if (!isWalkableOrWall) continue;
                if (mf.GetComponent<Collider>() == null)
                {
                    mf.gameObject.AddComponent<MeshCollider>();
                }
            }
        }

        private static GameObject CreateInvisibleBoxCollider(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            return go;
        }
        #endregion

        #region Level 1: Silver Horseshoe
        private static string BuildLevel1Scene(StoryDatabase db, GameObject uiPrefab, RuntimeAnimatorController gunslingerCtrl)
        {
            const string WT = "Assets/Art/Environments/WesternTown/Low Poly Wild West";
            const string MP = "Assets/Art/Environments/MineProps/FBX";
            const string LOAF = "Assets/LoafbrrAssets/MInesAndCaveSet/prefabs";

            string scenePath = $"{ScenesDir}/Level1_SilverHorseshoe.unity";
            Scene scene = OpenFreshLevelCopy(scenePath);
            InstantiateStoryUI(uiPrefab);

            // Keep original SampleScene Level 1 town props (Water Tower, General Store, barrels, boxes, carriage, reg gem, mine, signs)
            // and ONLY remove old saloon_marmoset, duplicate A2 bots, and A2 primitive arena mechanics / white capsules.
            DestroySceneObjectsByName(scene,
                "saloon_marmoset",
                "Wildlock_2v2_AdamPack_NPCs",
                "Outlaw_Guard (Enemy Enforcer)",
                "Outlaw_Lu (Mine Cart Boss)",
                "Sheriff_Adam (Duo Partner)",
                "Interactive_Arena_Mechanics",
                "player", "player (1)", "player (2)", "player (3)");

            WildlockGameManager gm = UnityEngine.Object.FindAnyObjectByType<WildlockGameManager>();
            if (gm != null)
            {
                gm.targetGemsForCountdown = 999; // Level 1 needs 5 gems; Showdown is Chapter 3
                gm.sheriffArmoryGate = null;
            }

            WildlockPlayerController pc = UnityEngine.Object.FindAnyObjectByType<WildlockPlayerController>();
            if (pc != null)
            {
                AssignGunslingerControllerToPlayer(pc, gunslingerCtrl);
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

            // Real Western Saloon Exterior on Main Street.
            // Shrink inner wall BoxCollider to 0.62x on X/Z so player can walk freely onto the wooden porch steps & doors.
            GameObject saloonExtRoot = new GameObject("SilverHorseshoe_SaloonExterior");
            saloonExtRoot.transform.SetParent(storyRoot.transform, false);
            GameObject saloonBuilding = PlaceFbxNormalized("Assets/Art/Environments/Saloon/source/WesternSaloon.fbx", saloonExtRoot.transform,
                "WesternSaloon_Building", new Vector3(-112.5f, 0f, -21.5f), 0f, 8.2f, "Assets/Art/Environments/Saloon/textures");

            Bounds extB = new Bounds(new Vector3(-112.5f, 4f, -21.5f), new Vector3(12f, 8f, 12f));
            if (saloonBuilding != null)
            {
                if (TryComputeRendererBounds(saloonBuilding, out Bounds measuredExt)) extB = measuredExt;
                BoxCollider innerWallCol = saloonBuilding.GetComponentInChildren<BoxCollider>(true);
                if (innerWallCol != null)
                {
                    innerWallCol.size = new Vector3(innerWallCol.size.x * 0.62f, innerWallCol.size.y, innerWallCol.size.z * 0.62f);
                }
            }

            Vector3 streetPt = new Vector3(-126f, 0f, -8f);
            Vector3 frontEdge = extB.ClosestPoint(new Vector3(streetPt.x, extB.center.y, streetPt.z));
            frontEdge.y = 0f;
            Vector3 outDir = new Vector3(streetPt.x - frontEdge.x, 0f, streetPt.z - frontEdge.z);
            outDir = outDir.sqrMagnitude > 0.01f ? outDir.normalized : Vector3.forward;
            float frontYaw = Quaternion.LookRotation(outDir, Vector3.up).eulerAngles.y;

            Vector3 exitSpot = SnapToGround(new Vector3(-122.5f, 0.2f, -21.5f), 0.1f);

            PlaceFbxNormalized($"{WT}/Clutter/Hitching Post.fbx", saloonExtRoot.transform, "SaloonHitchingPost", new Vector3(-121.5f, 0f, -17.5f), 90f, 1.15f, null, false);
            PlaceFbxNormalized($"{WT}/Clutter/Trough A.fbx", saloonExtRoot.transform, "SaloonTrough", new Vector3(-121.5f, 0f, -25.5f), 90f, 0.75f, null, false);
            PlaceFbxNormalized($"{WT}/Clutter/Barrel A.fbx", saloonExtRoot.transform, "SaloonPorchBarrel", new Vector3(-120.2f, 0f, -15.8f), 15f, 1.0f, null, false);
            PlaceFbxNormalized($"{WT}/Clutter/Lantern.fbx", saloonExtRoot.transform, "SaloonPorchLantern", frontEdge + outDir * 0.25f + Vector3.up * 2.3f, 0f, 0.45f, null, false);
            CreatePointLight(saloonExtRoot.transform, "SaloonPorchWarmGlow", frontEdge + outDir * 0.9f + Vector3.up * 2.5f, new Color(1f, 0.72f, 0.30f), 6f, 10f);

            // Spawn player safely in open Main Street clear of the saloon & props
            if (pc != null)
            {
                pc.transform.SetPositionAndRotation(exitSpot + Vector3.up * 0.05f, Quaternion.Euler(0f, 65f, 0f));
            }

            // Fully enclosed, walkable Saloon Interior at (120, 0, 0) linked via SaloonDoorTeleporter
            Vector3 intOrigin = new Vector3(120f, 0f, 0f);
            GameObject saloonIntRoot = new GameObject("SilverHorseshoe_SaloonInterior");
            saloonIntRoot.transform.SetParent(storyRoot.transform, false);
            GameObject saloonRoom = PlaceFbxNormalized("Assets/Art/Environments/SaloonInterior/source/SketchFabRenderSaloon.fbx", saloonIntRoot.transform,
                "SaloonInteriorRoom", intOrigin, 0f, 5.8f, "Assets/Art/Environments/SaloonInterior/textures", addMeshColliders: false);

            Bounds roomB = new Bounds(intOrigin + Vector3.up * 2.9f, new Vector3(16f, 5.8f, 14f));
            Bounds barB = new Bounds(intOrigin + new Vector3(3.2f, 0.55f, 0.8f), new Vector3(1.1f, 1.1f, 5.8f));
            bool foundBar = false;
            float floorY = 0f;
            float ceilY = 4.4f;
            if (saloonRoom != null && TryComputeRendererBounds(saloonRoom, out Bounds fullRoomB))
            {
                foreach (Collider c in saloonRoom.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);

                floorY = fullRoomB.min.y;
                ceilY = floorY + Mathf.Clamp(fullRoomB.size.y * 0.78f, 3.2f, 4.6f);

                // Hide the torn Sketchfab cutaway roof scraps floating above wall height and measure the real room & bar counter footprint
                bool hasRoom = false;
                foreach (Renderer r in saloonRoom.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    if (r.bounds.min.y > ceilY - 0.1f)
                    {
                        r.enabled = false;
                        continue;
                    }
                    // Double-sided so no single-sided wall polygon disappears from inside
                    bool isBar = r.gameObject.name.IndexOf("BarCounter", StringComparison.OrdinalIgnoreCase) >= 0;
                    foreach (Material m in r.sharedMaterials)
                    {
                        if (m == null) continue;
                        if (m.HasProperty("_Cull")) { m.SetFloat("_Cull", 0f); EditorUtility.SetDirty(m); }
                        if (m.name.IndexOf("BarCounter", StringComparison.OrdinalIgnoreCase) >= 0) isBar = true;
                    }
                    if (!hasRoom) { roomB = r.bounds; hasRoom = true; }
                    else roomB.Encapsulate(r.bounds);

                    if (isBar)
                    {
                        if (!foundBar) { barB = r.bounds; foundBar = true; }
                        else barB.Encapsulate(r.bounds);
                    }
                }
            }

            float minX = roomB.min.x, maxX = roomB.max.x, minZ = roomB.min.z, maxZ = roomB.max.z;
            float roomW = maxX - minX, roomD = maxZ - minZ, wallH = ceilY - floorY;
            float midX = (minX + maxX) * 0.5f, midZ = (minZ + maxZ) * 0.5f;
            // Solid waist-high collider along the East Bar Counter so player stands in front cleanly
            CreateInvisibleBoxCollider(saloonIntRoot.transform, "SaloonBarCollider",
                new Vector3(maxX - 2.0f, floorY + 0.55f, midZ - 0.5f),
                new Vector3(0.95f, 1.1f, 6.2f));

            Shader shellShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            const string SIT = "Assets/Art/Environments/SaloonInterior/textures/";
            Material shellWall = GetOrCreateTexturedMat("SaloonShell_Wall", shellShader, new Color(0.62f, 0.46f, 0.32f),
                AssetDatabase.LoadAssetAtPath<Texture2D>(SIT + "WallTextures1024_Diff.png"), null, 0f, 0.2f);
            Material shellWood = GetOrCreateTexturedMat("SaloonShell_Wood", shellShader, new Color(0.55f, 0.38f, 0.24f),
                AssetDatabase.LoadAssetAtPath<Texture2D>(SIT + "WoodGrain_Diff.png"), null, 0f, 0.2f);
            Material shellTrim = GetOrCreateTexturedMat("SaloonShell_DarkTrim", shellShader, new Color(0.28f, 0.17f, 0.10f), null, null, 0f, 0.3f);

            // Ceiling, rafters, floor underlay and four outer walls fully enclose the room
            CreatePropBox(saloonIntRoot.transform, "SaloonCeiling", new Vector3(midX, ceilY + 0.15f, midZ), new Vector3(roomW + 1.2f, 0.3f, roomD + 1.2f), shellWood);
            for (int i = 0; i < 5; i++)
            {
                float rz = Mathf.Lerp(minZ + 1f, maxZ - 1f, i / 4f);
                CreatePropBox(saloonIntRoot.transform, $"SaloonRafter_{i}", new Vector3(midX, ceilY - 0.12f, rz), new Vector3(roomW + 0.6f, 0.22f, 0.28f), shellTrim, null, false);
            }
            CreatePropBox(saloonIntRoot.transform, "SaloonFloorUnderlay", new Vector3(midX, floorY - 0.15f, midZ), new Vector3(roomW + 1.2f, 0.3f, roomD + 1.2f), shellWood);
            CreatePropBox(saloonIntRoot.transform, "SaloonWall_N", new Vector3(midX, floorY + wallH * 0.5f, maxZ + 0.2f), new Vector3(roomW + 1.2f, wallH + 0.3f, 0.3f), shellWall);
            CreatePropBox(saloonIntRoot.transform, "SaloonWall_S", new Vector3(midX, floorY + wallH * 0.5f, minZ - 0.2f), new Vector3(roomW + 1.2f, wallH + 0.3f, 0.3f), shellWall);
            CreatePropBox(saloonIntRoot.transform, "SaloonWall_W", new Vector3(minX - 0.2f, floorY + wallH * 0.5f, midZ), new Vector3(0.3f, wallH + 0.3f, roomD + 1.2f), shellWall);
            CreatePropBox(saloonIntRoot.transform, "SaloonWall_E", new Vector3(maxX + 0.2f, floorY + wallH * 0.5f, midZ), new Vector3(0.3f, wallH + 0.3f, roomD + 1.2f), shellWall);

            // Interior swinging doors on the South wall mark the way out
            PlaceFbxNormalized("Assets/Art/Environments/SaloonDoors/source/doors.fbx", saloonIntRoot.transform,
                "SaloonInteriorDoors", new Vector3(midX, floorY, minZ + 0.1f), 0f, 2.3f, "Assets/Art/Environments/SaloonDoors/textures", addMeshColliders: false);
            CreatePointLight(saloonIntRoot.transform, "SaloonDoorGlow", new Vector3(midX, floorY + 2.4f, minZ + 0.8f), new Color(1f, 0.78f, 0.42f), 4f, 7f);

            // Warm chandeliers
            PlaceFbxNormalized($"{WT}/Clutter/Lantern.fbx", saloonIntRoot.transform, "SaloonChandelier_W", new Vector3(midX - roomW * 0.22f, ceilY - 0.75f, midZ), 0f, 0.55f, null, false);
            PlaceFbxNormalized($"{WT}/Clutter/Lantern.fbx", saloonIntRoot.transform, "SaloonChandelier_E", new Vector3(midX + roomW * 0.22f, ceilY - 0.75f, midZ), 0f, 0.55f, null, false);
            CreatePointLight(saloonIntRoot.transform, "SaloonChandelierWarm1", new Vector3(midX - roomW * 0.22f, ceilY - 0.9f, midZ), new Color(1f, 0.70f, 0.28f), 9f, 16f);
            CreatePointLight(saloonIntRoot.transform, "SaloonChandelierWarm2", new Vector3(midX + roomW * 0.22f, ceilY - 0.9f, midZ), new Color(1f, 0.70f, 0.28f), 9f, 16f);

            // Door Teleporters connecting Main Street Porch <-> Saloon Interior
            AudioClip doorClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_SaloonDoor.mp3");
            GameObject spawnInside = new GameObject("SaloonInterior_EntrySpawn");
            spawnInside.transform.SetParent(saloonIntRoot.transform, false);
            spawnInside.transform.SetPositionAndRotation(new Vector3(midX - 0.8f, floorY + 0.15f, midZ - 1.2f), Quaternion.Euler(0f, 75f, 0f));

            GameObject spawnOutside = new GameObject("SaloonExterior_ExitSpawn");
            spawnOutside.transform.SetParent(saloonExtRoot.transform, false);
            spawnOutside.transform.SetPositionAndRotation(exitSpot + Vector3.up * 0.1f, Quaternion.Euler(0f, frontYaw, 0f));

            GameObject enterDoorGo = new GameObject("Saloon_EnterDoorTrigger");
            enterDoorGo.transform.SetParent(saloonExtRoot.transform, false);
            enterDoorGo.transform.position = frontEdge;
            SaloonDoorTeleporter enterTp = enterDoorGo.AddComponent<SaloonDoorTeleporter>();
            enterTp.promptLabel = "Enter Silver Horseshoe Saloon";
            enterTp.destination = spawnInside.transform;
            enterTp.interactRadius = 5.5f;
            enterTp.useBoundsZone = true;
            enterTp.zoneCenter = extB.center;
            enterTp.zoneSize = extB.size;
            enterTp.doorSfxClip = doorClip;
            enterTp.overrideBounds = true;
            enterTp.newMinX = minX + 0.45f;
            enterTp.newMaxX = maxX - 0.45f;
            enterTp.newMinZ = minZ + 0.45f;
            enterTp.newMaxZ = maxZ - 0.45f;

            // South Entrance/Exit Door Trigger
            GameObject exitDoorGo = new GameObject("Saloon_ExitDoorTrigger");
            exitDoorGo.transform.SetParent(saloonIntRoot.transform, false);
            exitDoorGo.transform.position = new Vector3(midX, floorY, minZ + 0.8f);
            SaloonDoorTeleporter exitTp = exitDoorGo.AddComponent<SaloonDoorTeleporter>();
            exitTp.promptLabel = "Step Outside to Main Street";
            exitTp.destination = spawnOutside.transform;
            exitTp.interactRadius = 3.4f;
            exitTp.doorSfxClip = doorClip;
            exitTp.overrideBounds = true;
            exitTp.newMinX = -153.5f;
            exitTp.newMaxX = -97.5f;
            exitTp.newMinZ = -38.5f;
            exitTp.newMaxZ = 18.0f;

            // North Batwing Saloon Doors Trigger (so BOTH swinging doors inside the saloon let you step outside)
            GameObject northExitDoorGo = new GameObject("Saloon_NorthExitDoorTrigger");
            northExitDoorGo.transform.SetParent(saloonIntRoot.transform, false);
            northExitDoorGo.transform.position = new Vector3(midX - 1.4f, floorY, maxZ - 3.0f);
            SaloonDoorTeleporter northExitTp = northExitDoorGo.AddComponent<SaloonDoorTeleporter>();
            northExitTp.promptLabel = "Step Outside to Main Street";
            northExitTp.destination = spawnOutside.transform;
            northExitTp.interactRadius = 3.2f;
            northExitTp.doorSfxClip = doorClip;
            northExitTp.overrideBounds = true;
            northExitTp.newMinX = -153.5f;
            northExitTp.newMaxX = -97.5f;
            northExitTp.newMinZ = -38.5f;
            northExitTp.newMaxZ = 18.0f;

            // Silas Hollis stands behind the East Bar Counter facing West across the barstools (never inside a center table!)
            Vector3 silasPos = new Vector3(maxX - 1.05f, floorY, midZ - 0.5f);
            Vector3 silasTriggerPos = new Vector3(maxX - 2.95f, floorY, midZ - 0.5f);
            GameObject silasMarker = new GameObject("SilasStandPoint");
            silasMarker.transform.SetParent(saloonIntRoot.transform, false);
            silasMarker.transform.SetPositionAndRotation(silasPos, Quaternion.Euler(0f, -90f, 0f));

            // Spatial saloon honky-tonk piano right inside Silver Horseshoe Interior
            AudioClip pianoClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Ambience/Amb_SaloonPiano.mp3");
            if (pianoClip != null)
            {
                GameObject pianoGo = new GameObject("SaloonPianoAmbience");
                pianoGo.transform.SetParent(saloonIntRoot.transform, false);
                pianoGo.transform.position = intOrigin + new Vector3(-3f, 1.8f, 3f);
                AudioSource ps = pianoGo.AddComponent<AudioSource>();
                ps.clip = pianoClip;
                ps.loop = true;
                ps.spatialBlend = 0.7f;
                ps.maxDistance = 30f;
                ps.volume = 0.55f;
                ps.Play();
            }

            // Town Dressing & Environmental Storytelling (Windmill moved away from original Water Tower)
            GameObject envRoot = new GameObject("EnvironmentalClues_L1");
            envRoot.transform.SetParent(storyRoot.transform, false);
            PlaceFbxNormalized($"{WT}/Nature/Cactus A.fbx", envRoot.transform, "TownCactus_1", new Vector3(-145.5f, 0f, -26.5f), 25f, 2.4f);
            PlaceFbxNormalized($"{WT}/Nature/Cactus B.fbx", envRoot.transform, "TownCactus_2", new Vector3(-101.0f, 0f, 6.5f), -40f, 2.1f);
            PlaceFbxNormalized($"{WT}/Nature/Cactus C.fbx", envRoot.transform, "TownCactus_3", new Vector3(-102.0f, 0f, -28.0f), 110f, 1.9f);
            PlaceFbxNormalized($"{WT}/Nature/Tumbleweed.fbx", envRoot.transform, "TownTumbleweed_1", new Vector3(-126.5f, 0f, -24.0f), 0f, 0.85f, null, false);
            PlaceFbxNormalized($"{WT}/Transportation/Cart A.fbx", envRoot.transform, "Env_BlastedWagon", new Vector3(-131.5f, 0f, 7.2f), 32f, 1.8f);
            PlaceFbxNormalized($"{WT}/Clutter/Crate.fbx", envRoot.transform, "Env_WagonCrate", new Vector3(-129.8f, 0f, 6.2f), 18f, 0.9f);
            PlaceFbxNormalized($"{WT}/Clutter/Wheel A.fbx", envRoot.transform, "Env_DetachedWheel", new Vector3(-133.2f, 0f, 6.5f), 78f, 0.95f, null, true, new Vector3(72f, 0f, 0f));
            PlaceFbxNormalized($"{WT}/Miscellaneous/Windmill.fbx", envRoot.transform, "TownWindmill", new Vector3(-148.0f, 0f, -18.0f), -125f, 9.5f);
            PlaceFbxNormalized($"{WT}/Clutter/Bucket.fbx", envRoot.transform, "WellBucket", new Vector3(-120.5f, 0f, -6.5f), 0f, 0.5f);

            // Beat B2: Meet Silas inside Silver Horseshoe Saloon right in front of the East Bar Counter
            GameObject silasTrigGo = new GameObject("Trigger_MeetSilas");
            silasTrigGo.transform.SetParent(saloonIntRoot.transform, false);
            silasTrigGo.transform.position = silasTriggerPos;
            NarrativeTrigger tSilas = silasTrigGo.AddComponent<NarrativeTrigger>();
            tSilas.beatId = "B2";
            tSilas.mode = NarrativeTrigger.TriggerMode.Interact;
            tSilas.interactRadius = 4.2f;
            tSilas.promptLabel = "Speak with Silas Hollis (Saloon)";
            tSilas.requiredFlags = new[] { "introSeen" };
            tSilas.dialogue = LoadSO<DialogueData>("Dialogues/DLG_L1_MeetSilas");
            tSilas.playDoorSfx = true;
            tSilas.customDoorClip = doorClip;

            // Beat B3: Wanted Poster on Sheriff Town Signboard (uses original Sign_final_attempt when present)
            GameObject signObj = GameObject.Find("Sign_final_attempt");
            Vector3 posterPos = signObj != null ? signObj.transform.position : SnapToGround(new Vector3(-121f, 0f, -11.5f), 0f);
            GameObject posterGo = new GameObject("Trigger_WantedPoster");
            posterGo.transform.SetParent(storyRoot.transform, false);
            posterGo.transform.position = posterPos;
            if (signObj == null)
            {
                PlaceFbxNormalized($"{WT}/Modular/Signs/Sheriff Sign A.fbx", posterGo.transform, "SheriffSignModel", posterPos, 0f, 1.8f, null, false);
            }
            NarrativeTrigger tPoster = posterGo.AddComponent<NarrativeTrigger>();
            tPoster.beatId = "B3";
            tPoster.mode = NarrativeTrigger.TriggerMode.Interact;
            tPoster.interactRadius = 3.8f;
            tPoster.promptLabel = "Read Bounty Notice (Lu Vance)";
            tPoster.requiredFlags = new[] { "metSilas" };
            tPoster.documentToShow = LoadSO<JournalEntryData>("Journal/JRN_LuWanted");
            tPoster.flagOnComplete = "foundWantedPoster";

            // Beat B4: Foreman Letter pickup beside the Blasted Wagon
            Vector3 letterPos = SnapToGround(new Vector3(-130.5f, 0f, 5.4f), 0f);
            GameObject letterGo = new GameObject("Trigger_ForemanLetter");
            letterGo.transform.SetParent(storyRoot.transform, false);
            letterGo.transform.position = letterPos;
            GameObject letterProp = PlaceFbxNormalized($"{WT}/Clutter/Lantern.fbx", letterGo.transform, "ForemanSatchelLantern", letterPos, 15f, 0.55f, null, false);
            NarrativeTrigger tLetter = letterGo.AddComponent<NarrativeTrigger>();
            tLetter.beatId = "B4";
            tLetter.mode = NarrativeTrigger.TriggerMode.Interact;
            tLetter.interactRadius = 3.4f;
            tLetter.promptLabel = "Pick Up Unsent Foreman Letter";
            tLetter.requiredFlags = new[] { "metSilas" };
            tLetter.itemToGive = LoadSO<ItemData>("Items/ITEM_ForemanLetter");
            tLetter.documentToShow = LoadSO<JournalEntryData>("Journal/JRN_ForemanLetter");
            tLetter.flagOnComplete = "foundForemanLetter";
            if (letterProp != null) tLetter.deactivateOnComplete = new[] { letterProp };

            // Keep original central 'reg gem' cart if present, otherwise add Level1_RubySpillCart
            if (GameObject.Find("reg gem") == null)
            {
                GameObject l1Cart = PlacePrefabNative($"{LOAF}/MineCart/Mine_Cart_AB_grp.prefab", envRoot.transform,
                    "Level1_RubySpillCart", new Vector3(-128f, 0.05f, -4f), 25f, 1.1f);
                if (l1Cart != null && gm != null)
                {
                    gm.centralMineCartTransform = l1Cart.transform;
                }
            }

            // Beat B6: Player Choice — Corner Brass Harlan along Main Street East of Saloon
            Vector3 brassPos = SnapToGround(new Vector3(-108.0f, 0f, -8.0f), 0f);
            PlaceFbxNormalized($"{WT}/Transportation/Stagecoach.fbx", envRoot.transform, "BrassStagecoach", new Vector3(-102.5f, 0f, -15.5f), -45f, 2.7f);
            PlaceFbxNormalized($"{WT}/Clutter/Fence A.fbx", envRoot.transform, "StableFence1", new Vector3(-100.5f, 0f, -12.0f), 90f, 1.3f);
            PlaceFbxNormalized($"{WT}/Clutter/Barrel B.fbx", envRoot.transform, "StableBarrel", new Vector3(-105.5f, 0f, -16.5f), 0f, 1.0f);

            GameObject brassNpc = SpawnStoryNpc(storyRoot.transform, "NPC_BrassHarlan_L1",
                "Assets/UnityTechnologies/Adam Character Pack/Guard/Guard.FBX", brassPos, -65f);
            CreatePointLight(brassNpc.transform, "BrassSpotlight", Vector3.up * 2.5f, new Color(0.6f, 0.85f, 1f), 4.5f, 7f);
            NarrativeTrigger tBrass = brassNpc.AddComponent<NarrativeTrigger>();
            tBrass.beatId = "B6";
            tBrass.mode = NarrativeTrigger.TriggerMode.Interact;
            tBrass.interactRadius = 4.5f;
            tBrass.promptLabel = "Confront Brass Harlan";
            tBrass.requiredFlags = new[] { "gemsRecovered" };
            tBrass.lockedDialogue = LoadSO<DialogueData>("Dialogues/DLG_L1_BrassLocked");
            tBrass.dialogue = LoadSO<DialogueData>("Dialogues/DLG_L1_ConfrontBrass");
            tBrass.flagOnComplete = "brassConfronted";
            tBrass.deactivateOnComplete = new[] { brassNpc };

            // Beat B7: Mine Road Gate (Level 1 -> Level 2 Transition at ground level in front of the Mine entrance)
            GameObject origMine = GameObject.Find("mine");
            Vector3 gatePos = origMine != null
                ? new Vector3(-135.2f, 0.05f, 6.2f)
                : SnapToGround(new Vector3(-140.0f, 0f, 8.0f), 0f);
            GameObject gateGo = new GameObject("Trigger_MineRoadGate");
            gateGo.transform.SetParent(storyRoot.transform, false);
            gateGo.transform.position = gatePos;
            if (origMine == null)
            {
                PlaceFbxNormalized($"{MP}/Mine Entrance Wooden Portal.fbx", gateGo.transform, "MineGatePortalMesh", gatePos, -45f, 3.8f);
            }
            PlaceFbxNormalized($"{MP}/Mine Warning Sign.fbx", gateGo.transform, "MineGateWarningSign", gatePos + new Vector3(2.4f, 0f, -1.4f), -35f, 1.6f, null, false);
            PlaceFbxNormalized($"{MP}/Hand Lantern.fbx", gateGo.transform, "MineGateLanternProp", gatePos + new Vector3(-1.5f, 1.8f, 0f), 0f, 0.55f, null, false);
            CreatePointLight(gateGo.transform, "GateBeacon", new Vector3(0f, 2.5f, 0f), new Color(1f, 0.45f, 0.25f), 7f, 12f);

            NarrativeTrigger tGate = gateGo.AddComponent<NarrativeTrigger>();
            tGate.beatId = "B7";
            tGate.mode = NarrativeTrigger.TriggerMode.Interact;
            tGate.interactRadius = 6.2f;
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

        #region Level 2: The Hollow Mine (Mines and Cave Set + MineProps)
        private static void DestroySceneObjectsByName(Scene targetScene, params string[] names)
        {
            HashSet<string> targetSet = new HashSet<string>(names);
            List<GameObject> victims = new List<GameObject>();
            foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t == null || t.gameObject.scene != targetScene) continue;
                if (targetSet.Contains(t.name)) victims.Add(t.gameObject);
            }
            foreach (GameObject go in victims)
            {
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static GameObject PlacePrefabNative(string assetPath, Transform parent, string name,
            Vector3 pos, float rotY, float uniformScale = 1f, bool addMeshColliders = true, bool stripColliders = false)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[Assignment3Builder] Missing prefab asset: {assetPath}");
                return null;
            }
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = name;
            inst.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, rotY, 0f));
            inst.transform.localScale *= uniformScale;
            if (stripColliders)
            {
                foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            }
            else if (addMeshColliders)
            {
                AddMeshCollidersIfMissing(inst);
            }
            return inst;
        }

        private static string BuildLevel2Scene(StoryDatabase db, GameObject uiPrefab, RuntimeAnimatorController gunslingerCtrl)
        {
            const string MP = "Assets/Art/Environments/MineProps/FBX";
            const string WT = "Assets/Art/Environments/WesternTown/Low Poly Wild West";
            const string LOAF = "Assets/LoafbrrAssets/MInesAndCaveSet/prefabs";

            string scenePath = $"{ScenesDir}/Level2_HollowMine.unity";
            Scene scene = OpenFreshLevelCopy(scenePath);
            InstantiateStoryUI(uiPrefab);

            // Destroy all surface town & nested SampleScene objects (including inactive player* & OuterVista)
            DestroySceneObjectsByName(scene,
                "OuterVista_FoliageAndMountains", "Wildlock_OuterVistaTerrain", "Wildlock_2v2_AdamPack_NPCs",
                "Interactive_Arena_Mechanics", "Directional Light", "Plane",
                "player", "player (1)", "player (2)", "player (3)",
                "saloon_marmoset", "generalstorenoglass", "mine", "Water Tower Water Tanker",
                "lpcarriage2", "Sign_final_attempt", "boxes", "boxes (1)", "barrels", "barrels (1)", "reg gem",
                "SOURCE", "SOURCE (1)", "SOURCE (2)", "SOURCE (3)", "SOURCE (4)",
                "SOURCE (5)", "SOURCE (6)", "SOURCE (7)", "SOURCE (8)", "source", "source (1)");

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
                gm.sheriffArmoryGate = null;
            }

            GameObject storyRoot = new GameObject("StoryLevel");

            // Additively load TestDemo.unity, discard MinesSet palette grid, and shift TestLevel from (52,0,-65) to (0,0,0)
            const string testDemoPath = "Assets/LoafbrrAssets/MInesAndCaveSet/TestDemo.unity";
            if (File.Exists(testDemoPath))
            {
                Scene demoScene = EditorSceneManager.OpenScene(testDemoPath, OpenSceneMode.Additive);
                GameObject mineContainer = new GameObject("HollowMine_LoafbrrSet");
                Vector3 demoShift = new Vector3(-52.0f, 0.0f, 65.0f);

                foreach (GameObject rootObj in demoScene.GetRootGameObjects())
                {
                    if (rootObj == null) continue;
                    string rn = rootObj.name;
                    if (rn == "Main Camera" || rn == "Global Volume" || rn == "MinesSet") continue;

                    SceneManager.MoveGameObjectToScene(rootObj, scene);
                    rootObj.transform.position += demoShift;
                    rootObj.transform.SetParent(mineContainer.transform, true);

                    foreach (Light l in rootObj.GetComponentsInChildren<Light>(true))
                    {
                        if (l == null) continue;
                        l.range = Mathf.Max(l.range, 16f);
                        l.intensity = Mathf.Max(l.intensity, 4.5f);
                    }
                }
                EditorSceneManager.CloseScene(demoScene, true);
                AddMeshCollidersIfMissing(mineContainer);
            }

            // Safety floor collider under the entire mine footprint (falls back cleanly if any floor seam occurs)
            CreateInvisibleBoxCollider(storyRoot.transform, "HollowMine_SafetyFloor", new Vector3(-6f, -0.55f, 0f), new Vector3(110f, 1.0f, 80f));

            // Player spawns in the West Timber Drift (-36, 0.20, 2.8) facing East (+X) down the main tunnel
            WildlockPlayerController pc = UnityEngine.Object.FindAnyObjectByType<WildlockPlayerController>();
            if (pc != null)
            {
                AssignGunslingerControllerToPlayer(pc, gunslingerCtrl);
                pc.transform.SetPositionAndRotation(new Vector3(-36.0f, 0.20f, 2.8f), Quaternion.Euler(0f, 90f, 0f));
                pc.minBoundX = -46f;
                pc.maxBoundX = 20f;
                pc.minBoundZ = -16f;
                pc.maxBoundZ = 18f;
                pc.minFallY = -15f;
            }

            CreateCutsceneCameraAndAnchors(storyRoot.transform, new[]
            {
                ("L2_IntroShaft", new Vector3(-31f, 2.3f, 2.8f), new Vector3(8f, -90f, 0f)),
                ("L2_OutroLift", new Vector3(5.5f, 2.6f, 5.0f), new Vector3(8f, 90f, 0f))
            });

            // Director (Beat B8)
            LevelStoryDirector dir = storyRoot.AddComponent<LevelStoryDirector>();
            dir.levelData = LoadSO<LevelData>("Levels/LVL_2");
            dir.introCutscene = LoadSO<CutsceneData>("Cutscenes/CUT_L2_CaveIn");
            dir.forceDarkCaveMode = true;
            dir.overrideTimeOfDay = 0.85f;
            dir.overrideFogDensity = 0.022f;
            dir.overrideFogColor = new Color(0.05f, 0.07f, 0.12f);
            dir.levelAmbienceClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Ambience/Amb_CaveDrips.mp3");
            dir.ambienceVolume = 0.50f;

            // Environmental Storytelling Props + Wall Lanterns + Minecarts + Glowing Ruby Ore Veins
            GameObject mineClues = new GameObject("EnvironmentalClues_L2");
            mineClues.transform.SetParent(storyRoot.transform, false);
            PlaceFbxNormalized($"{MP}/Mine Entrance Wooden Portal.fbx", mineClues.transform, "Entrance_CavePortal", new Vector3(-39f, 0f, 3.0f), 90f, 3.6f);
            PlaceFbxNormalized($"{MP}/Mining Pickaxe.fbx", mineClues.transform, "Env_Pickaxe", new Vector3(-31.2f, 0f, 4.4f), 25f, 1.1f, null, false);
            PlaceFbxNormalized($"{MP}/Mining Shovel.fbx", mineClues.transform, "Env_Shovel", new Vector3(-30.5f, 0f, 4.3f), -40f, 1.2f, null, false);
            PlaceFbxNormalized($"{MP}/Wheelbarrow.fbx", mineClues.transform, "Env_Wheelbarrow", new Vector3(-22.5f, 0f, 4.1f), 45f, 1.0f);
            PlaceFbxNormalized($"{MP}/Spider web.fbx", mineClues.transform, "Env_SpiderWeb1", new Vector3(-28f, 2.5f, 4.5f), 0f, 1.5f, null, false);
            PlaceFbxNormalized($"{MP}/Stalagmite Cluster.fbx", mineClues.transform, "Env_Stalagmites1", new Vector3(-14f, 0f, 4.5f), 0f, 1.8f);
            PlaceFbxNormalized($"{MP}/Gold Ore Rock.fbx", mineClues.transform, "Env_RubyOreVein1", new Vector3(4.5f, 0f, 8.2f), 30f, 1.5f);
            PlaceFbxNormalized($"{MP}/Natural Rock Column.fbx", mineClues.transform, "Env_RockColumn", new Vector3(1.5f, 0f, -1.8f), 0f, 3.6f);

            PlacePrefabNative($"{LOAF}/MineCart/Mine_Cart_AB_grp.prefab", mineClues.transform, "Env_DriftMinecart1", new Vector3(-24.5f, 0f, 1.2f), 0f, 1f);
            PlacePrefabNative($"{LOAF}/MineCart/Mine_Cart_AB_grp.prefab", mineClues.transform, "Env_CavernMinecart2", new Vector3(3.0f, 0f, 1.0f), 35f, 1f);

            string rubyVisualPath = "Assets/Resources/Weapons/RubyGemVisual.prefab";
            PlacePrefabNative(rubyVisualPath, mineClues.transform, "Env_RubyCluster_Tunnel", new Vector3(-15f, 0.8f, 4.6f), 15f, 1.4f, false, true);
            PlacePrefabNative(rubyVisualPath, mineClues.transform, "Env_RubyCluster_Cavern", new Vector3(4.5f, 0.6f, 8.5f), 45f, 1.6f, false, true);
            PlacePrefabNative(rubyVisualPath, mineClues.transform, "Env_RubyCluster_East", new Vector3(8.8f, 0.9f, 2.2f), -30f, 1.5f, false, true);

            // Wall lantern fixtures & warm atmospheric point lights guiding player through tunnels
            Vector3[] wallLampPos =
            {
                new Vector3(-33f, 2.2f, 1.6f),
                new Vector3(-22f, 2.2f, 1.3f),
                new Vector3(-13f, 2.2f, 1.3f),
                new Vector3(1.0f, 2.3f, 10.6f),
                new Vector3(5.5f, 2.3f, -4.6f),
                new Vector3(9.5f, 2.6f, 5.0f)
            };
            Color[] wallLampCols =
            {
                new Color(1f, 0.68f, 0.30f),
                new Color(0.95f, 0.32f, 0.24f),
                new Color(1f, 0.55f, 0.25f),
                new Color(0.45f, 0.82f, 1.0f),
                new Color(0.42f, 0.78f, 1.0f),
                new Color(1f, 0.35f, 0.28f)
            };
            for (int i = 0; i < wallLampPos.Length; i++)
            {
                PlaceFbxNormalized($"{MP}/Mining Wall Lighting.fbx", mineClues.transform, $"WallLamp_{i}", wallLampPos[i], 0f, 0.65f, null, false);
                CreatePointLight(mineClues.transform, $"WallLampLight_{i}", wallLampPos[i] + Vector3.up * 0.2f, wallLampCols[i], 5.5f, 15f);
            }

            // Rubble blockade sealing the tunnel mouth right before the Central Cavern at (-9.5, 0, 3.0)
            GameObject rubbleCluster = new GameObject("RubbleBlockade");
            rubbleCluster.transform.SetParent(storyRoot.transform, false);
            Vector3 rubblePos = new Vector3(-9.5f, 0f, 3.0f);
            PlaceFbxNormalized($"{MP}/Rockfall Debris Pile.fbx", rubbleCluster.transform, "RockfallMain", rubblePos, 90f, 2.8f);
            PlaceFbxNormalized($"{MP}/Large Cave Boulder.fbx", rubbleCluster.transform, "BoulderL", new Vector3(-9.5f, 0f, 4.6f), 15f, 3.0f);
            PlaceFbxNormalized($"{MP}/Large Cave Boulder.fbx", rubbleCluster.transform, "BoulderR", new Vector3(-9.5f, 0f, 1.4f), -35f, 2.9f);
            PlaceFbxNormalized($"{MP}/Large Cave Boulder.fbx", rubbleCluster.transform, "BoulderTop", new Vector3(-9.1f, 1.5f, 3.0f), 70f, 2.4f);
            PlaceFbxNormalized($"{MP}/Mine Warning Sign.fbx", rubbleCluster.transform, "RubbleWarningSign", new Vector3(-11.8f, 0f, 4.2f), -80f, 1.5f);

            // Beat B9: Foreman Shift Ledger
            Vector3 journalPos = new Vector3(-26.5f, 0f, 2.9f);
            GameObject ledgerGo = new GameObject("Trigger_ForemanJournal");
            ledgerGo.transform.SetParent(storyRoot.transform, false);
            ledgerGo.transform.position = journalPos;
            PlaceFbxNormalized($"{MP}/Supply Mining Crate.fbx", ledgerGo.transform, "JournalCrate", journalPos + new Vector3(0f, 0f, 1.0f), 15f, 0.9f);
            GameObject ledgerMesh = PlaceFbxNormalized($"{MP}/Mining Helmet.fbx", ledgerGo.transform, "LedgerAndHelmetProp", journalPos + new Vector3(0f, 0.9f, 1.0f), -20f, 0.35f, null, false);
            CreatePointLight(ledgerGo.transform, "LedgerLight", journalPos + new Vector3(0f, 1.9f, 0.5f), new Color(1f, 0.65f, 0.22f), 4.5f, 9f);
            NarrativeTrigger tJournal = ledgerGo.AddComponent<NarrativeTrigger>();
            tJournal.beatId = "B9";
            tJournal.mode = NarrativeTrigger.TriggerMode.Interact;
            tJournal.interactRadius = 3.8f;
            tJournal.promptLabel = "Read Mine Shift Ledger";
            tJournal.requiredFlags = new[] { "caveInSeen" };
            tJournal.itemToGive = LoadSO<ItemData>("Items/ITEM_ForemanJournal");
            tJournal.documentToShow = LoadSO<JournalEntryData>("Journal/JRN_ForemanJournal");
            tJournal.flagOnComplete = "foundForemanJournal";
            if (ledgerMesh != null) tJournal.deactivateOnComplete = new[] { ledgerMesh };

            // Beat B10: Dynamite pickup (barrel tucked safely at z=4.1 so tunnel center stays passable)
            Vector3 dynPos = new Vector3(-18.5f, 0f, 2.9f);
            GameObject dynGo = new GameObject("Trigger_DynamitePickup");
            dynGo.transform.SetParent(storyRoot.transform, false);
            dynGo.transform.position = dynPos;
            PlaceFbxNormalized($"{MP}/Wooden Mining Barrel.fbx", dynGo.transform, "DynBarrel", new Vector3(-18.5f, 0f, 4.1f), 0f, 1.0f);
            GameObject dynMesh = PlaceFbxNormalized($"{WT}/Clutter/Dynamite B.fbx", dynGo.transform, "DynamiteBundleProp", new Vector3(-18.5f, 0.95f, 4.1f), 25f, 0.45f, null, false);
            CreatePointLight(dynGo.transform, "DynamiteGlow", dynPos + new Vector3(0f, 1.6f, 0.6f), new Color(1f, 0.35f, 0.12f), 4.5f, 8f);
            NarrativeTrigger tDyn = dynGo.AddComponent<NarrativeTrigger>();
            tDyn.beatId = "B10";
            tDyn.mode = NarrativeTrigger.TriggerMode.Interact;
            tDyn.interactRadius = 3.8f;
            tDyn.promptLabel = "Collect Miner's Blasting Bundle";
            tDyn.requiredFlags = new[] { "caveInSeen" };
            tDyn.itemToGive = LoadSO<ItemData>("Items/ITEM_Dynamite");
            tDyn.flagOnComplete = "hasDynamite";
            if (dynMesh != null) tDyn.deactivateOnComplete = new[] { dynMesh };

            // Beat B11: Blast Rubble
            Vector3 blastPos = new Vector3(-12.0f, 0f, 3.0f);
            GameObject blastGo = new GameObject("Trigger_BlastRubble");
            blastGo.transform.SetParent(storyRoot.transform, false);
            blastGo.transform.position = blastPos;
            NarrativeTrigger tBlast = blastGo.AddComponent<NarrativeTrigger>();
            tBlast.beatId = "B11";
            tBlast.mode = NarrativeTrigger.TriggerMode.Interact;
            tBlast.interactRadius = 4.6f;
            tBlast.promptLabel = "Plant & Detonate Dynamite";
            tBlast.requiredFlags = new[] { "hasDynamite" };
            tBlast.lockedDialogue = LoadSO<DialogueData>("Dialogues/DLG_L2_RubbleLocked");
            tBlast.playExplosionSfx = true;
            tBlast.flagOnComplete = "rubbleCleared";
            tBlast.deactivateOnComplete = new[] { rubbleCluster };

            // Lift Gate inside East Cavern (8.2, 0, 5.0) before the Wooden Lift Deck
            GameObject liftGateMesh = PlaceFbxNormalized($"{WT}/Modular/Doors/Cell Door.fbx", storyRoot.transform,
                "LiftSafetyGate", new Vector3(8.2f, 0f, 5.0f), 90f, 3.0f);

            // Beat B12a (Branch A: spareBrass): Brass standing inside the open North Drift doorway (1.0, 0, 13.2)
            Vector3 brassL2Pos = new Vector3(1.0f, 0f, 13.2f);
            GameObject brassL2 = SpawnStoryNpc(storyRoot.transform, "NPC_BrassHarlan_L2",
                "Assets/UnityTechnologies/Adam Character Pack/Guard/Guard.FBX", brassL2Pos, 180f);
            PlaceFbxNormalized($"{MP}/Minecart.fbx", storyRoot.transform, "BrassDriftMinecart", new Vector3(3.2f, 0f, 13.5f), 10f, 1.3f);
            CreatePointLight(brassL2.transform, "BrassLantern", Vector3.up * 2.2f, new Color(0.45f, 0.85f, 1f), 5.5f, 11f);
            NarrativeTrigger tBrassL2 = brassL2.AddComponent<NarrativeTrigger>();
            tBrassL2.beatId = "B12a";
            tBrassL2.mode = NarrativeTrigger.TriggerMode.Interact;
            tBrassL2.interactRadius = 4.2f;
            tBrassL2.promptLabel = "Speak with Brass Harlan";
            tBrassL2.requiredFlags = new[] { "rubbleCleared", "spareBrass" };
            tBrassL2.blockedFlags = new[] { "turnedInBrass" };
            tBrassL2.dialogue = LoadSO<DialogueData>("Dialogues/DLG_L2_BrassShortcut");
            tBrassL2.flagOnComplete = "brassShortcutOpened";
            if (liftGateMesh != null) tBrassL2.deactivateOnComplete = new[] { liftGateMesh };

            // Beat B12b (Branch B: turnedInBrass): Detonator pickup along the open South Gallery rail corridor (5.8, 0, -9.5)
            Vector3 detPos = new Vector3(5.8f, 0f, -9.5f);
            GameObject detGo = new GameObject("Trigger_Detonator");
            detGo.transform.SetParent(storyRoot.transform, false);
            detGo.transform.position = detPos;
            PlaceFbxNormalized($"{MP}/Rope Coil.fbx", detGo.transform, "DetonatorRopeCoil", detPos + new Vector3(1.1f, 0f, 0f), 0f, 0.55f);
            GameObject detProp = PlaceFbxNormalized($"{MP}/Hand Lantern.fbx", detGo.transform, "DetonatorProp", detPos, 0f, 0.65f);
            CreatePointLight(detGo.transform, "DetonatorGlow", detPos + Vector3.up * 1.8f, new Color(0.35f, 0.80f, 1f), 5.0f, 10f);
            NarrativeTrigger tDet = detGo.AddComponent<NarrativeTrigger>();
            tDet.beatId = "B12b";
            tDet.mode = NarrativeTrigger.TriggerMode.Interact;
            tDet.interactRadius = 4.0f;
            tDet.promptLabel = "Take Emergency Detonator";
            tDet.requiredFlags = new[] { "rubbleCleared", "turnedInBrass" };
            tDet.blockedFlags = new[] { "spareBrass" };
            tDet.itemToGive = LoadSO<ItemData>("Items/ITEM_Detonator");
            tDet.documentToShow = LoadSO<JournalEntryData>("Journal/JRN_EmptyCell");
            tDet.flagOnComplete = "hasDetonator";
            tDet.deactivateOnComplete = liftGateMesh != null ? new[] { detProp, liftGateMesh } : new[] { detProp };

            // Beat B13: Shaft Lift -> Ruby Ridge (Level 3) on walkable East Cavern floor at (9.8, 0, 5.0)
            Vector3 liftPos = new Vector3(9.8f, 0f, 5.0f);
            GameObject liftGo = new GameObject("Trigger_ShaftLift");
            liftGo.transform.SetParent(storyRoot.transform, false);
            liftGo.transform.position = liftPos;
            PlacePrefabNative($"{LOAF}/WOodPlatforms/Wood_Platform_B.prefab", liftGo.transform, "ShaftLiftDeck", new Vector3(10.0f, 0.02f, 5.0f), 0f, 1f);
            PlaceFbxNormalized($"{MP}/Mine Entrance Wooden Portal.fbx", liftGo.transform, "ShaftLiftPortal", liftPos, 90f, 3.6f);
            PlaceFbxNormalized($"{MP}/Wooden Mine Ladder.fbx", liftGo.transform, "ShaftLiftLadder", new Vector3(10.6f, 0f, 6.1f), 90f, 3.4f, null, false);
            NarrativeTrigger tLift = liftGo.AddComponent<NarrativeTrigger>();
            tLift.beatId = "B13";
            tLift.mode = NarrativeTrigger.TriggerMode.Interact;
            tLift.interactRadius = 4.5f;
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
        #endregion

        #region Level 3: Showdown at Ruby Ridge
        private static string BuildLevel3Scene(StoryDatabase db, GameObject uiPrefab, RuntimeAnimatorController gunslingerCtrl)
        {
            const string WT = "Assets/Art/Environments/WesternTown/Low Poly Wild West";
            const string MP = "Assets/Art/Environments/MineProps/FBX";
            const string LOAF = "Assets/LoafbrrAssets/MInesAndCaveSet/prefabs";

            string scenePath = $"{ScenesDir}/Level3_RubyRidge.unity";
            Scene scene = OpenFreshLevelCopy(scenePath);
            InstantiateStoryUI(uiPrefab);

            // Clear all Level 1 urban buildings, SampleScene town prefabs, old mine placeholder & inactive player* capsules
            DestroySceneObjectsByName(scene,
                "saloon_marmoset", "generalstorenoglass", "Water Tower Water Tanker", "Sign_final_attempt",
                "lpcarriage2", "boxes", "boxes (1)", "barrels", "barrels (1)", "mine",
                "source", "source (1)", "reg gem",
                "Interactive_Arena_Mechanics", "Sheriff_Adam (Duo Partner)",
                "player", "player (1)", "player (2)", "player (3)");

            WildlockGameManager gm = UnityEngine.Object.FindAnyObjectByType<WildlockGameManager>();
            if (gm != null)
            {
                gm.targetGemsForCountdown = 10;
                gm.gemSpawnInterval = 4.2f;
                gm.showdownCountdownDuration = 28.0f;
                gm.sheriffArmoryGate = null;
            }

            WildlockPlayerController pc = UnityEngine.Object.FindAnyObjectByType<WildlockPlayerController>();
            if (pc != null)
            {
                AssignGunslingerControllerToPlayer(pc, gunslingerCtrl);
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

            // Mother Vein Minehead & Central Ruby Cart anchored at (-134, 0, 5.1)
            GameObject veinRoot = new GameObject("MotherVein_Complex");
            veinRoot.transform.SetParent(storyRoot.transform, false);
            PlacePrefabNative($"{LOAF}/Wall/Cave_Rocks_A.prefab", veinRoot.transform, "VeinCliff_L", new Vector3(-139f, 0f, 10.5f), 20f, 1.5f);
            PlacePrefabNative($"{LOAF}/Wall/Cave_Rocks_B.prefab", veinRoot.transform, "VeinCliff_R", new Vector3(-129f, 0f, 10.2f), -35f, 1.5f);
            PlacePrefabNative($"{LOAF}/Wall/Cave_Rocks_D.prefab", veinRoot.transform, "VeinCliff_Back", new Vector3(-134f, 0f, 12.2f), 0f, 1.7f);
            PlacePrefabNative($"{LOAF}/Wall/Cave_Pillar_A.prefab", veinRoot.transform, "VeinCliff_PillarW", new Vector3(-141f, 0f, 7.5f), 10f, 1.3f);

            PlaceFbxNormalized($"{MP}/Mine Entrance Wooden Portal.fbx", veinRoot.transform, "MotherVeinPortal", new Vector3(-134f, 0f, 9.2f), 0f, 4.4f);
            PlaceFbxNormalized($"{MP}/Timber Support Frame.fbx", veinRoot.transform, "MotherVeinSupport", new Vector3(-134f, 0f, 7.2f), 0f, 3.8f);
            PlacePrefabNative($"{LOAF}/Rails/Rail_A.prefab", veinRoot.transform, "MotherVeinRail_N", new Vector3(-134f, 0.02f, 8.0f), 90f, 1f);
            PlacePrefabNative($"{LOAF}/Rails/Rail_A.prefab", veinRoot.transform, "MotherVeinRail_S", new Vector3(-134f, 0.02f, 5.6f), 90f, 1f);

            GameObject centralCart = PlacePrefabNative($"{LOAF}/MineCart/Mine_Cart_AB_grp.prefab", veinRoot.transform,
                "MotherVein_CentralCart", new Vector3(-134f, 0.05f, 5.1f), 0f, 1.15f);
            if (centralCart != null && gm != null)
            {
                gm.centralMineCartTransform = centralCart.transform;
            }

            // Embedded glowing giant Ruby crystals & crimson focal lighting on the Mother Vein
            const string rubyVisualPath = "Assets/Resources/Weapons/RubyGemVisual.prefab";
            PlacePrefabNative(rubyVisualPath, veinRoot.transform, "MotherRubyCluster_L", new Vector3(-136.5f, 1.4f, 9.8f), 25f, 2.8f, false, true);
            PlacePrefabNative(rubyVisualPath, veinRoot.transform, "MotherRubyCluster_R", new Vector3(-131.5f, 1.6f, 9.6f), -40f, 3.0f, false, true);
            PlacePrefabNative(rubyVisualPath, veinRoot.transform, "MotherRubyCluster_Top", new Vector3(-134.0f, 2.8f, 10.8f), 10f, 3.5f, false, true);
            PlacePrefabNative(rubyVisualPath, veinRoot.transform, "MotherRubyCluster_Cart", new Vector3(-134.0f, 1.1f, 5.1f), 55f, 2.2f, false, true);
            PlacePrefabNative(rubyVisualPath, veinRoot.transform, "MotherRubyCluster_West", new Vector3(-138.0f, 1.0f, 7.2f), -15f, 2.4f, false, true);
            CreatePointLight(veinRoot.transform, "MotherVeinCrimsonGlow", new Vector3(-134f, 2.8f, 6.2f), new Color(1f, 0.14f, 0.22f), 9f, 18f);

            // Fortified Syndicate Stronghold, East Watchtower & Central Ridge Tactical Cover
            GameObject campRoot = new GameObject("LuCamp_Environment");
            campRoot.transform.SetParent(storyRoot.transform, false);

            Vector3 campCenter = SnapToGround(new Vector3(-113.5f, 0f, -16.5f), 0f);
            PlaceFbxNormalized("Assets/Art/Environments/Camp/source/arlowesterncampsite.fbx", campRoot.transform,
                "OutlawWesternCampsite", campCenter, -30f, 4.2f);
            PlaceFbxNormalized($"{WT}/Transportation/Stagecoach.fbx", campRoot.transform, "CampStagecoach", new Vector3(-104.5f, 0f, -21.0f), -60f, 2.7f);
            PlaceFbxNormalized($"{WT}/Transportation/Cart C.fbx", campRoot.transform, "CampSupplyCart", new Vector3(-119.5f, 0f, -14.5f), 25f, 1.8f);
            PlaceFbxNormalized($"{WT}/Clutter/Dynamite B.fbx", campRoot.transform, "MotherVeinDetCharges", new Vector3(-133.2f, 0.6f, 5.1f), 0f, 0.55f, null, false);
            CreatePointLight(campRoot.transform, "CampfireGlow", campCenter + new Vector3(1.6f, 1.2f, -1.5f), new Color(1f, 0.42f, 0.15f), 7f, 14f);

            // East Ridge Syndicate Watchtower & Elevated Catwalk
            PlaceFbxNormalized($"{WT}/Miscellaneous/Water Tank.fbx", campRoot.transform, "EastRidge_WaterTower", new Vector3(-104.5f, 0f, 7.5f), -35f, 7.5f);
            PlaceFbxNormalized($"{WT}/Miscellaneous/Gallows.fbx", campRoot.transform, "EastRidge_Gallows", new Vector3(-106.5f, 0f, -12.5f), -50f, 4.2f);
            PlacePrefabNative($"{LOAF}/WOodPlatforms/Wood_Platform_A.prefab", campRoot.transform, "EastCatwalk_1", new Vector3(-108f, 0f, -2f), 0f, 1f);
            PlacePrefabNative($"{LOAF}/WOodPlatforms/Wood_Platform_A.prefab", campRoot.transform, "EastCatwalk_2", new Vector3(-108f, 0f, 2f), 0f, 1f);
            PlacePrefabNative($"{LOAF}/WOodPlatforms/Wood_Platform_Stairs_A.prefab", campRoot.transform, "EastCatwalk_Stairs", new Vector3(-108f, 0f, -6f), 0f, 1f);
            PlaceFbxNormalized($"{MP}/Timber Walkway Module.fbx", campRoot.transform, "EastTimberWalkway", new Vector3(-106f, 0f, -3.5f), 90f, 1.2f);
            PlaceFbxNormalized($"{MP}/Supply Mining Crate.fbx", campRoot.transform, "OutpostCrate1", new Vector3(-111f, 0f, -8.5f), 20f, 1.0f);
            PlaceFbxNormalized($"{MP}/Wooden Mining Barrel.fbx", campRoot.transform, "OutpostBarrel1", new Vector3(-110f, 0f, -7.2f), 0f, 1.05f);

            // Central Ridge Showdown Tactical Cover & Ore Outcrops
            PlaceFbxNormalized($"{WT}/Transportation/Cart A.fbx", campRoot.transform, "Cover_CartA", new Vector3(-123.5f, 0f, -3.5f), 55f, 1.85f);
            PlaceFbxNormalized($"{WT}/Transportation/Cart B.fbx", campRoot.transform, "Cover_CartB", new Vector3(-128.5f, 0f, -8.5f), -35f, 1.85f);
            PlaceFbxNormalized($"{WT}/Clutter/Fence A.fbx", campRoot.transform, "Cover_FenceA", new Vector3(-121f, 0f, -1.5f), 20f, 1.35f);
            PlaceFbxNormalized($"{WT}/Clutter/Fence B.fbx", campRoot.transform, "Cover_FenceB", new Vector3(-130f, 0f, -5.0f), -25f, 1.35f);
            PlacePrefabNative($"{LOAF}/Wall/Cave_Rocks_C.prefab", campRoot.transform, "Cover_RidgeRocks", new Vector3(-119.5f, 0f, 2.5f), 45f, 1.1f);
            PlaceFbxNormalized($"{MP}/Large Cave Boulder.fbx", campRoot.transform, "Cover_BoulderW", new Vector3(-142.5f, 0f, -6.5f), 15f, 3.2f);
            PlaceFbxNormalized($"{MP}/Gold Ore Rock.fbx", campRoot.transform, "MotherVeinOre1", new Vector3(-137.0f, 0f, 4.5f), 25f, 1.8f);
            PlaceFbxNormalized($"{MP}/Copper Ore Rock.fbx", campRoot.transform, "MotherVeinCopperOre", new Vector3(-129.0f, 0f, 8.2f), -15f, 1.7f);
            PlaceFbxNormalized($"{MP}/Stalagmite Cluster.fbx", campRoot.transform, "RidgeRocks1", new Vector3(-104.0f, 0f, 7.0f), 0f, 2.5f);
            PlaceFbxNormalized($"{WT}/Nature/Cactus A.fbx", campRoot.transform, "RidgeCactus1", new Vector3(-145.0f, 0f, -20.0f), 0f, 2.5f);
            PlaceFbxNormalized($"{WT}/Nature/Cactus D.fbx", campRoot.transform, "RidgeCactus2", new Vector3(-102.0f, 0f, -28.0f), 45f, 2.2f);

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
            ledgerGo.transform.position = campCenter;
            GameObject ledgerProp = PlaceFbxNormalized($"{WT}/Clutter/Table A.fbx", ledgerGo.transform, "CampLedgerTable", campCenter, 12f, 0.85f);
            PlaceFbxNormalized($"{WT}/Clutter/Lantern.fbx", ledgerGo.transform, "CampTableLantern", campCenter + new Vector3(0.2f, 0.85f, 0f), 0f, 0.45f, null, false);
            NarrativeTrigger tLedger = ledgerGo.AddComponent<NarrativeTrigger>();
            tLedger.beatId = "B15";
            tLedger.mode = NarrativeTrigger.TriggerMode.Interact;
            tLedger.interactRadius = 4.0f;
            tLedger.promptLabel = "Inspect Lu Vance's Syndicate Contract";
            tLedger.requiredFlags = new[] { "arrivedRidge" };
            tLedger.documentToShow = LoadSO<JournalEntryData>("Journal/JRN_LuLedger");
            tLedger.flagOnComplete = "foundLuLedger";
            if (ledgerProp != null) tLedger.deactivateOnComplete = new[] { ledgerProp };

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
            Vector3 sealPos = gm != null && gm.centralMineCartTransform != null
                ? gm.centralMineCartTransform.position
                : new Vector3(-134f, 0.2f, 5.1f);
            GameObject sealGo = new GameObject("Trigger_SealMotherVein");
            sealGo.transform.SetParent(storyRoot.transform, false);
            sealGo.transform.position = sealPos;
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

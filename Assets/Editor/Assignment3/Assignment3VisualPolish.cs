#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Wildlock.Story;

namespace Wildlock.Editor
{
    /// <summary>
    /// Post-build visual and combat polish pass for Assignment 3 ("Wildlock: The Ruby Vein").
    /// Adds 3D weapon/gem prefabs, procedural chapter skyboxes, Soil_Rocks ground & perimeter dressing,
    /// the MainMenu sunset diorama + camera controller, Mixamo idle/weapon attachment on all Story & Outlaw NPCs,
    /// Silas Hollis behind the Saloon bar in Level 1, and an active Outlaw Guard patrol in Level 2.
    /// </summary>
    public static class Assignment3VisualPolish
    {
        private const string GenA3MatDir = "Assets/Wildlock_Generated/A3/Materials";
        private const string WeaponsResDir = "Assets/Resources/Weapons";
        private const string WildWestRoot = "Assets/Art/Environments/WesternTown/Low Poly Wild West";
        private const string MinePropsRoot = "Assets/Art/Environments/MineProps/FBX";

        /// <summary>
        /// Builds 3D prefabs for thrown dynamite sticks and glowing faceted ruby crystals under Resources/Weapons/.
        /// </summary>
        public static void BuildWeaponAndGemPrefabs()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(WeaponsResDir)) AssetDatabase.CreateFolder("Assets/Resources", "Weapons");
            if (!Directory.Exists(GenA3MatDir)) Directory.CreateDirectory(GenA3MatDir);

            Shader urp = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            // 1. ThrownDynamite.prefab from Dynamite A.fbx
            GameObject dynSrc = AssetDatabase.LoadAssetAtPath<GameObject>($"{WildWestRoot}/Clutter/Dynamite A.fbx");
            if (dynSrc != null)
            {
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(dynSrc);
                inst.name = "ThrownDynamite";
                foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                UpgradeRenderersToUrp(inst, urp);

                if (TryGetBounds(inst, out Bounds b) && b.size.y > 0.001f)
                {
                    inst.transform.localScale *= 0.38f / b.size.y;
                }
                PrefabUtility.SaveAsPrefabAsset(inst, $"{WeaponsResDir}/ThrownDynamite.prefab");
                Object.DestroyImmediate(inst);
            }

            // 2. RubyGemVisual.prefab from faceted Coal Chunk.fbx with glowing crimson crystal URP shader
            GameObject rockSrc = AssetDatabase.LoadAssetAtPath<GameObject>($"{MinePropsRoot}/Coal Chunk.fbx");
            if (rockSrc != null)
            {
                Material rubyMat = AssetDatabase.LoadAssetAtPath<Material>($"{GenA3MatDir}/Mat_RubyCrystal.mat");
                if (rubyMat == null)
                {
                    rubyMat = new Material(urp);
                    AssetDatabase.CreateAsset(rubyMat, $"{GenA3MatDir}/Mat_RubyCrystal.mat");
                }
                rubyMat.shader = urp;
                Color rubyBase = new Color(1f, 0.08f, 0.22f);
                Color rubyGlow = new Color(0.95f, 0.05f, 0.18f) * 2.4f;
                rubyMat.color = rubyBase;
                if (rubyMat.HasProperty("_BaseColor")) rubyMat.SetColor("_BaseColor", rubyBase);
                if (rubyMat.HasProperty("_Metallic")) rubyMat.SetFloat("_Metallic", 0.20f);
                if (rubyMat.HasProperty("_Smoothness")) rubyMat.SetFloat("_Smoothness", 0.92f);
                if (rubyMat.HasProperty("_EmissionColor"))
                {
                    rubyMat.EnableKeyword("_EMISSION");
                    rubyMat.SetColor("_EmissionColor", rubyGlow);
                }
                EditorUtility.SetDirty(rubyMat);

                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(rockSrc);
                inst.name = "RubyGemVisual";
                foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = rubyMat;
                    r.sharedMaterials = mats;
                }
                if (TryGetBounds(inst, out Bounds b) && b.size.y > 0.001f)
                {
                    inst.transform.localScale *= 0.52f / b.size.y;
                }
                if (TryGetBounds(inst, out Bounds post))
                {
                    inst.transform.position -= post.center;
                }
                PrefabUtility.SaveAsPrefabAsset(inst, $"{WeaponsResDir}/RubyGemVisual.prefab");
                Object.DestroyImmediate(inst);
            }
        }

        /// <summary>
        /// Ensures Mixamo AnimatorController parameters default to MotionSpeed=1 and Grounded=true
        /// so static NPCs and diorama characters animate smoothly in Pistol Idle instead of freezing on frame 0.
        /// </summary>
        public static void EnsureControllerDefaults(RuntimeAnimatorController rac)
        {
            if (!(rac is AnimatorController ctrl)) return;
            AnimatorControllerParameter[] ps = ctrl.parameters;
            bool changed = false;
            for (int i = 0; i < ps.Length; i++)
            {
                if (ps[i].name == "MotionSpeed" && !Mathf.Approximately(ps[i].defaultFloat, 1f))
                {
                    ps[i].defaultFloat = 1f;
                    changed = true;
                }
                else if (ps[i].name == "Grounded" && !ps[i].defaultBool)
                {
                    ps[i].defaultBool = true;
                    changed = true;
                }
            }
            if (changed)
            {
                ctrl.parameters = ps;
                EditorUtility.SetDirty(ctrl);
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>
        /// Applies all post-build visual upgrades sequentially across MainMenu and Levels 1-3.
        /// </summary>
        public static void ApplyAllVisualPolish(string menuPath, string l1Path, string l2Path, string l3Path, RuntimeAnimatorController gunslingerCtrl)
        {
            EnsureControllerDefaults(gunslingerCtrl);

            PolishMainMenuScene(menuPath, gunslingerCtrl);
            PolishLevel1Scene(l1Path, gunslingerCtrl);
            PolishLevel2Scene(l2Path, gunslingerCtrl);
            PolishLevel3Scene(l3Path, gunslingerCtrl);

            AssetDatabase.SaveAssets();
        }

        private static void PolishMainMenuScene(string menuPath, RuntimeAnimatorController gunslingerCtrl)
        {
            if (!File.Exists(menuPath)) return;
            Scene sc = EditorSceneManager.OpenScene(menuPath, OpenSceneMode.Single);

            RenderSettings.skybox = BuildProceduralSkybox("Sky_CrimsonSunset",
                new Color(0.84f, 0.34f, 0.18f), new Color(0.24f, 0.13f, 0.08f), 0.72f, 1.38f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.36f, 0.26f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.25f, 0.18f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.12f, 0.08f);

            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.transform.SetPositionAndRotation(new Vector3(-1.4f, 2.3f, -9.0f), Quaternion.Euler(6f, 11f, 0f));
            }

            // Soften MenuBackground so the 3D frontier sunset diorama breathes behind UI buttons
            GameObject bgGo = GameObject.Find("MenuBackground");
            if (bgGo != null)
            {
                Image img = bgGo.GetComponent<Image>();
                if (img != null)
                {
                    img.color = new Color(0.08f, 0.05f, 0.04f, 0.30f);
                    img.raycastTarget = false;
                }
            }

            GameObject oldDiorama = GameObject.Find("MainMenuDiorama");
            if (oldDiorama != null) Object.DestroyImmediate(oldDiorama);

            GameObject diorama = new GameObject("MainMenuDiorama");

            // Directional sunset key light
            GameObject sunGo = new GameObject("SunsetDirectionalLight");
            sunGo.transform.SetParent(diorama.transform, false);
            sunGo.transform.rotation = Quaternion.Euler(22f, -148f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.68f, 0.38f);
            sun.intensity = 2.0f;
            RenderSettings.sun = sun;

            // Desert soil ground plane
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "DioramaGround";
            ground.transform.SetParent(diorama.transform, false);
            ground.transform.position = new Vector3(0f, 0f, 10f);
            ground.transform.localScale = new Vector3(16f, 1f, 16f);
            Renderer gr = ground.GetComponent<Renderer>();
            if (gr != null) gr.sharedMaterial = GetOrCreateWesternGroundMat(42f);

            // Saloon silhouette + Outlaw camp + Stagecoach + Western foliage
            PlaceProp("Assets/Art/Environments/Saloon/source/WesternSaloon.fbx", diorama.transform, "Menu_Saloon",
                new Vector3(-6.8f, 0f, 8.8f), 22f, 8.2f, "Assets/Art/Environments/Saloon/textures");
            PlaceProp("Assets/Art/Environments/Camp/source/arlowesterncampsite.fbx", diorama.transform, "Menu_Campsite",
                new Vector3(4.2f, 0f, 3.0f), -35f, 3.6f);
            PlaceProp($"{WildWestRoot}/Transportation/Stagecoach.fbx", diorama.transform, "Menu_Stagecoach",
                new Vector3(8.5f, 0f, 10.2f), -65f, 2.7f);
            PlaceProp($"{WildWestRoot}/Nature/Cactus A.fbx", diorama.transform, "Menu_Cactus1", new Vector3(-11.8f, 0f, 4.5f), 20f, 2.5f);
            PlaceProp($"{WildWestRoot}/Nature/Cactus B.fbx", diorama.transform, "Menu_Cactus2", new Vector3(10.8f, 0f, 5.2f), -40f, 2.1f);
            PlaceProp("Assets/TerrainSampleAssets/Prefabs/BushDry_A.prefab", diorama.transform, "Menu_Bush1", new Vector3(-4.2f, 0f, 0.5f), 0f, 1.3f);
            PlaceProp("Assets/TerrainSampleAssets/Prefabs/BushDry_B.prefab", diorama.transform, "Menu_Bush2", new Vector3(6.2f, 0f, -1.2f), 55f, 1.4f);
            PlaceProp("Assets/TerrainSampleAssets/Prefabs/GrassDry_A.prefab", diorama.transform, "Menu_Grass1", new Vector3(-0.8f, 0f, 1.8f), 15f, 0.7f);

            // Warm campfire glow
            GameObject fireGo = new GameObject("Menu_CampfireLight");
            fireGo.transform.SetParent(diorama.transform, false);
            fireGo.transform.position = new Vector3(4.8f, 1.15f, 2.0f);
            Light fireLight = fireGo.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1f, 0.44f, 0.14f);
            fireLight.intensity = 6.5f;
            fireLight.range = 14f;

            // Hero Adam standing guard on the left side facing the camera with his Colt Peacemaker
            SpawnAnimatedHumanoid(diorama.transform, "Menu_AdamVanguard",
                "Assets/UnityTechnologies/Adam Character Pack/Adam/Adam.FBX",
                new Vector3(-2.3f, 0f, -1.6f), 155f, gunslingerCtrl, equipRevolver: true);

            if (cam != null)
            {
                MenuDioramaCamera mdc = cam.gameObject.GetComponent<MenuDioramaCamera>() ?? cam.gameObject.AddComponent<MenuDioramaCamera>();
                mdc.basePosition = cam.transform.position;
                mdc.baseEuler = cam.transform.eulerAngles;
                mdc.campfireLight = fireLight;
                mdc.baseFireIntensity = 6.5f;
            }

            DisableNonDirectionalShadows();
            FrontierAtmosphere menuAtmo = diorama.AddComponent<FrontierAtmosphere>();
            menuAtmo.profile = FrontierAtmosphere.AtmosphereProfile.CrimsonSunsetEmbers;

            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc, menuPath);
        }

        private static void PolishLevel1Scene(string l1Path, RuntimeAnimatorController gunslingerCtrl)
        {
            if (!File.Exists(l1Path)) return;
            Scene sc = EditorSceneManager.OpenScene(l1Path, OpenSceneMode.Single);

            RenderSettings.skybox = BuildProceduralSkybox("Sky_DesertNoon",
                new Color(0.55f, 0.72f, 0.90f), new Color(0.52f, 0.38f, 0.24f), 0.42f, 1.15f);

            GameObject envRoot = GameObject.Find("EnvironmentalClues_L1") ?? new GameObject("EnvironmentalDressing_L1");
            ApplyWesternGroundAndPerimeter(envRoot.transform);

            // Spawn Silas Hollis visibly inside the enclosed Silver Horseshoe Saloon at SilasStandPoint
            GameObject saloonInt = GameObject.Find("SilverHorseshoe_SaloonInterior");
            if (saloonInt != null && GameObject.Find("NPC_SilasHollis_L1") == null)
            {
                GameObject marker = GameObject.Find("SilasStandPoint");
                Vector3 silasPos = marker != null ? marker.transform.position : new Vector3(120f, 0f, 2.0f);
                float silasYaw = marker != null ? marker.transform.eulerAngles.y : 180f;

                GameObject silasNpc = SpawnAnimatedHumanoid(saloonInt.transform, "NPC_SilasHollis_L1",
                    "Assets/UnityTechnologies/Adam Character Pack/Lu/Lu.FBX",
                    silasPos, silasYaw, gunslingerCtrl, equipRevolver: false);

                GameObject silasLightGo = new GameObject("SilasOverheadLight");
                silasLightGo.transform.SetParent(silasNpc.transform, false);
                silasLightGo.transform.localPosition = new Vector3(0f, 2.4f, 0.3f);
                Light sl = silasLightGo.AddComponent<Light>();
                sl.type = LightType.Point;
                sl.color = new Color(1f, 0.80f, 0.45f);
                sl.intensity = 5.0f;
                sl.range = 8.0f;
                sl.shadows = LightShadows.None;
            }

            UpgradeStoryAndOutlawNpcs(gunslingerCtrl);
            DisableNonDirectionalShadows();
            FrontierAtmosphere l1Atmo = envRoot.GetComponent<FrontierAtmosphere>() ?? envRoot.AddComponent<FrontierAtmosphere>();
            l1Atmo.profile = FrontierAtmosphere.AtmosphereProfile.DesertDust;

            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc, l1Path);
        }

        private static void PolishLevel2Scene(string l2Path, RuntimeAnimatorController gunslingerCtrl)
        {
            if (!File.Exists(l2Path)) return;
            Scene sc = EditorSceneManager.OpenScene(l2Path, OpenSceneMode.Single);

            RenderSettings.skybox = BuildProceduralSkybox("Sky_HollowMineDark",
                new Color(0.05f, 0.08f, 0.14f), new Color(0.02f, 0.02f, 0.03f), 0.15f, 0.35f);

            // Spawn an active enemy Outlaw Guard patrolling inside the walkable Central Cavern (TestLevel at 0,0,0)
            GameObject storyRoot = GameObject.Find("StoryLevel");
            if (storyRoot != null && GameObject.Find("Outlaw_MineGuard") == null)
            {
                GameObject mineGuard = new GameObject("Outlaw_MineGuard");
                mineGuard.transform.SetParent(storyRoot.transform, false);
                mineGuard.transform.SetPositionAndRotation(new Vector3(2.0f, 0.05f, 3.0f), Quaternion.Euler(0f, -90f, 0f));

                CapsuleCollider col = mineGuard.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 0.95f, 0f);
                col.height = 1.9f;
                col.radius = 0.45f;

                SpawnAnimatedHumanoid(mineGuard.transform, "Model",
                    "Assets/UnityTechnologies/Adam Character Pack/Guard/Guard.FBX",
                    mineGuard.transform.position, mineGuard.transform.eulerAngles.y, gunslingerCtrl, equipRevolver: true);

                WildlockNpcAgent agent = mineGuard.AddComponent<WildlockNpcAgent>();
                agent.npcDisplayName = "Syndicate Tunnel Guard";
                agent.isEnemyOutlaw = true;
                agent.maxHealth = 450f;
                agent.currentHealth = 450f;
                agent.moveSpeed = 3.0f;
                agent.currentState = WildlockNpcAgent.NpcState.Patrol;
                agent.patrolWaypoints = new[]
                {
                    new Vector3(0.0f, 0.05f, 3.0f),
                    new Vector3(7.0f, 0.05f, 3.0f),
                    new Vector3(5.0f, 0.05f, 7.0f)
                };
            }

            UpgradeStoryAndOutlawNpcs(gunslingerCtrl);
            DisableNonDirectionalShadows();
            if (storyRoot != null)
            {
                FrontierAtmosphere l2Atmo = storyRoot.GetComponent<FrontierAtmosphere>() ?? storyRoot.AddComponent<FrontierAtmosphere>();
                l2Atmo.profile = FrontierAtmosphere.AtmosphereProfile.HollowMineSpores;
            }

            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc, l2Path);
        }

        private static void PolishLevel3Scene(string l3Path, RuntimeAnimatorController gunslingerCtrl)
        {
            if (!File.Exists(l3Path)) return;
            Scene sc = EditorSceneManager.OpenScene(l3Path, OpenSceneMode.Single);

            RenderSettings.skybox = BuildProceduralSkybox("Sky_CrimsonSunset",
                new Color(0.84f, 0.34f, 0.18f), new Color(0.24f, 0.13f, 0.08f), 0.72f, 1.38f);

            GameObject campRoot = GameObject.Find("LuCamp_Environment") ?? new GameObject("EnvironmentalDressing_L3");
            ApplyWesternGroundAndPerimeter(campRoot.transform);

            // Override ground Plane with red-ochre canyon rock material so Level 3 looks distinct from Level 1
            Material rubyGroundMat = GetOrCreateRubyRidgeGroundMat(26f);
            GameObject groundPlane = GameObject.Find("Plane");
            if (groundPlane != null)
            {
                Renderer gr = groundPlane.GetComponent<Renderer>();
                if (gr != null) gr.sharedMaterial = rubyGroundMat;
            }

            // Tint surrounding canyon SOURCE cliffs to warm sunset crimson-ochre rock
            Material cliffMat = GetOrCreateRubyCliffMat();
            foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t == null || t.gameObject.scene != sc) continue;
                if (t.name.StartsWith("SOURCE"))
                {
                    foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null) continue;
                        Material[] mats = new Material[r.sharedMaterials.Length];
                        for (int i = 0; i < mats.Length; i++) mats[i] = cliffMat;
                        r.sharedMaterials = mats;
                    }
                }
            }

            // Reposition SampleScene outlaws onto clean Ruby Ridge patrol routes
            foreach (WildlockNpcAgent agent in Object.FindObjectsByType<WildlockNpcAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (agent == null || !agent.isEnemyOutlaw) continue;
                if (agent.name.Contains("Guard"))
                {
                    agent.transform.position = new Vector3(-124f, 0.1f, -2f);
                    agent.patrolWaypoints = new[]
                    {
                        new Vector3(-124f, 0.1f, -2f),
                        new Vector3(-116f, 0.1f, 3f)
                    };
                }
                else if (agent.name.Contains("Lu"))
                {
                    agent.npcDisplayName = "Lu Vance (Syndicate Boss)";
                    agent.isBossEncounter = true;
                    agent.maxHealth = 850f;
                    agent.currentHealth = 850f;
                    agent.transform.position = new Vector3(-131f, 0.1f, 2f);
                    agent.patrolWaypoints = new[]
                    {
                        new Vector3(-131f, 0.1f, 2f),
                        new Vector3(-127f, 0.1f, 6f)
                    };
                }
            }

            // Add an extra Ridge Watchtower Sniper near the East elevated catwalk
            GameObject storyRoot = GameObject.Find("StoryLevel");
            if (storyRoot != null && GameObject.Find("Outlaw_RidgeSniper") == null)
            {
                GameObject sniper = new GameObject("Outlaw_RidgeSniper");
                sniper.transform.SetParent(storyRoot.transform, false);
                sniper.transform.SetPositionAndRotation(new Vector3(-112f, 0.1f, -6f), Quaternion.Euler(0f, -60f, 0f));

                CapsuleCollider col = sniper.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 0.95f, 0f);
                col.height = 1.9f;
                col.radius = 0.45f;

                SpawnAnimatedHumanoid(sniper.transform, "Model",
                    "Assets/UnityTechnologies/Adam Character Pack/Guard/Guard.FBX",
                    sniper.transform.position, sniper.transform.eulerAngles.y, gunslingerCtrl, equipRevolver: true);

                WildlockNpcAgent agent = sniper.AddComponent<WildlockNpcAgent>();
                agent.npcDisplayName = "Ruby Ridge Sniper";
                agent.isEnemyOutlaw = true;
                agent.maxHealth = 480f;
                agent.currentHealth = 480f;
                agent.moveSpeed = 3.2f;
                agent.currentState = WildlockNpcAgent.NpcState.Patrol;
                agent.patrolWaypoints = new[]
                {
                    new Vector3(-112f, 0.1f, -6f),
                    new Vector3(-109f, 0.1f, -1f)
                };
            }

            UpgradeStoryAndOutlawNpcs(gunslingerCtrl);
            DisableNonDirectionalShadows();
            FrontierAtmosphere l3Atmo = campRoot.GetComponent<FrontierAtmosphere>() ?? campRoot.AddComponent<FrontierAtmosphere>();
            l3Atmo.profile = FrontierAtmosphere.AtmosphereProfile.CrimsonSunsetEmbers;

            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc, l3Path);
        }

        private static Material GetOrCreateRubyRidgeGroundMat(float tiling = 26f)
        {
            if (!Directory.Exists(GenA3MatDir)) Directory.CreateDirectory(GenA3MatDir);
            string path = $"{GenA3MatDir}/RubyRidgeGround.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader urp = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (m == null)
            {
                m = new Material(urp);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = urp;

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/TerrainSampleAssets/Textures/Terrain/Rock_BaseColor.tif")
                            ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/TerrainSampleAssets/Textures/Terrain/Soil_Rocks_BaseColor.tif");
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/TerrainSampleAssets/Textures/Terrain/Rock_Normal.tif")
                            ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/TerrainSampleAssets/Textures/Terrain/Soil_Rocks_Normal.tif");

            Color tint = new Color(0.74f, 0.43f, 0.34f);
            m.color = tint;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (albedo != null)
            {
                if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", albedo); m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling)); }
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", albedo); m.SetTextureScale("_MainTex", new Vector2(tiling, tiling)); }
            }
            if (normal != null && m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", normal);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.0f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.14f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material GetOrCreateRubyCliffMat()
        {
            if (!Directory.Exists(GenA3MatDir)) Directory.CreateDirectory(GenA3MatDir);
            string path = $"{GenA3MatDir}/RubyRidgeCliffRock.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader urp = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (m == null)
            {
                m = new Material(urp);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = urp;

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/TerrainSampleAssets/Textures/Terrain/Rock_BaseColor.tif");
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/TerrainSampleAssets/Textures/Terrain/Rock_Normal.tif");

            Color tint = new Color(0.78f, 0.42f, 0.32f);
            m.color = tint;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (albedo != null)
            {
                if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", albedo); m.SetTextureScale("_BaseMap", new Vector2(4f, 4f)); }
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", albedo); m.SetTextureScale("_MainTex", new Vector2(4f, 4f)); }
            }
            if (normal != null && m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", normal);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.0f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.16f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void UpgradeStoryAndOutlawNpcs(RuntimeAnimatorController gunslingerCtrl)
        {
            string[] storyNpcNames = { "NPC_BrassHarlan_L1", "NPC_BrassHarlan_L2", "NPC_BrassAlly_L3", "NPC_LuVance_Story" };
            foreach (string npcName in storyNpcNames)
            {
                GameObject npcGo = GameObject.Find(npcName);
                if (npcGo == null) continue;
                string fbxHint = npcName.Contains("Lu") ? "Lu.FBX" : "Guard.FBX";
                ApplyGunslingerToAnimatorHolder(npcGo, gunslingerCtrl, equipRevolver: true, fbxHint);
            }

            foreach (WildlockNpcAgent agent in Object.FindObjectsByType<WildlockNpcAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (agent == null) continue;
                string fbxHint = agent.name.Contains("Lu") ? "Lu.FBX" : (agent.name.Contains("Adam") ? "Adam.FBX" : "Guard.FBX");
                ApplyGunslingerToAnimatorHolder(agent.gameObject, gunslingerCtrl, equipRevolver: true, fbxHint);
            }
        }

        private static GameObject SpawnAnimatedHumanoid(Transform parent, string name, string fbxPath,
            Vector3 pos, float rotY, RuntimeAnimatorController ctrl, bool equipRevolver)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, rotY, 0f));

            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) return holder;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, holder.transform);
            inst.name = name == "Model" ? "CharacterMesh" : "Model";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;

            if (fbxPath.Contains("Adam.FBX")) WildlockPrototypeBuilder.ConfigureAdamCharacter(inst);
            else if (fbxPath.Contains("Guard.FBX")) WildlockPrototypeBuilder.ConfigureGuardCharacter(inst);
            else if (fbxPath.Contains("Lu.FBX")) WildlockPrototypeBuilder.ConfigureLuCharacter(inst);

            Animator anim = inst.GetComponent<Animator>() ?? inst.AddComponent<Animator>();
            Avatar av = AssetDatabase.LoadAssetAtPath<Avatar>(fbxPath);
            if (av != null) anim.avatar = av;
            if (ctrl != null) anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            if (inst.GetComponent<WildlockAnimationEventReceiver>() == null) inst.AddComponent<WildlockAnimationEventReceiver>();

            if (equipRevolver) AttachRevolverToRightHand(anim);
            return holder;
        }

        private static void ApplyGunslingerToAnimatorHolder(GameObject holder, RuntimeAnimatorController ctrl, bool equipRevolver, string fbxHint)
        {
            Animator anim = holder.GetComponentInChildren<Animator>(true);
            if (anim == null) return;

            if (ctrl != null)
            {
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
            if (anim.GetComponent<WildlockAnimationEventReceiver>() == null)
            {
                anim.gameObject.AddComponent<WildlockAnimationEventReceiver>();
            }
            if (equipRevolver) AttachRevolverToRightHand(anim);
        }

        private static void AttachRevolverToRightHand(Animator anim)
        {
            if (anim == null || !anim.isHuman) return;
            Transform rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (rightHand == null) return;

            if (rightHand.Find("NPC_HeldRevolver") != null) return;

            GameObject revPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{WeaponsResDir}/PlayerRevolver.prefab");
            if (revPrefab == null) return;

            GameObject rev = (GameObject)PrefabUtility.InstantiatePrefab(revPrefab, rightHand);
            rev.name = "NPC_HeldRevolver";
            foreach (Collider c in rev.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            Transform lowerArm = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Vector3 forearmDir = lowerArm != null
                ? (rightHand.position - lowerArm.position).normalized
                : anim.transform.forward;
            if (forearmDir.sqrMagnitude < 0.001f) forearmDir = anim.transform.forward;

            rev.transform.position = rightHand.position + forearmDir * 0.05f - Vector3.up * 0.02f;
            rev.transform.rotation = Quaternion.LookRotation(forearmDir, Vector3.up);
        }

        private static Material BuildProceduralSkybox(string assetName, Color skyTint, Color groundColor, float atmosphere, float exposure)
        {
            if (!Directory.Exists(GenA3MatDir)) Directory.CreateDirectory(GenA3MatDir);
            string path = $"{GenA3MatDir}/{assetName}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader == null) return RenderSettings.skybox;

            if (m == null)
            {
                m = new Material(skyShader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = skyShader;
            if (m.HasProperty("_SkyTint")) m.SetColor("_SkyTint", skyTint);
            if (m.HasProperty("_GroundColor")) m.SetColor("_GroundColor", groundColor);
            if (m.HasProperty("_AtmosphereThickness")) m.SetFloat("_AtmosphereThickness", atmosphere);
            if (m.HasProperty("_Exposure")) m.SetFloat("_Exposure", exposure);
            if (m.HasProperty("_SunSize")) m.SetFloat("_SunSize", 0.045f);
            if (m.HasProperty("_SunSizeConvergence")) m.SetFloat("_SunSizeConvergence", 5f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material GetOrCreateWesternGroundMat(float tiling = 28f)
        {
            if (!Directory.Exists(GenA3MatDir)) Directory.CreateDirectory(GenA3MatDir);
            string path = $"{GenA3MatDir}/WesternCanyonGround.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader urp = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (m == null)
            {
                m = new Material(urp);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = urp;

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/TerrainSampleAssets/Textures/Terrain/Soil_Rocks_BaseColor.tif")
                            ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/TerrainSampleAssets/Textures/Terrain/Sand_BaseColor.tif");
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/TerrainSampleAssets/Textures/Terrain/Soil_Rocks_Normal.tif");

            Color tint = new Color(0.76f, 0.64f, 0.50f);
            m.color = tint;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (albedo != null)
            {
                if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", albedo); m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling)); }
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", albedo); m.SetTextureScale("_MainTex", new Vector2(tiling, tiling)); }
            }
            if (normal != null && m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", normal);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.0f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.10f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void ApplyWesternGroundAndPerimeter(Transform envRoot)
        {
            // Swap SampleScene's neon-orange ground Plane to natural desert soil + rock texture
            GameObject groundPlane = GameObject.Find("Plane");
            if (groundPlane != null)
            {
                Renderer r = groundPlane.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = GetOrCreateWesternGroundMat(30f);
            }

            if (envRoot == null || envRoot.Find("PerimeterDressingRoot") != null) return;

            GameObject perim = new GameObject("PerimeterDressingRoot");
            perim.transform.SetParent(envRoot, false);

            // Fence line + boulders + dry western bushes along outer play perimeter (keeping X[-145..-102] clear)
            PlaceProp($"{WildWestRoot}/Clutter/Fence A.fbx", perim.transform, "RimFence_E1", new Vector3(-99f, 0f, -26f), 90f, 1.35f);
            PlaceProp($"{WildWestRoot}/Clutter/Fence B.fbx", perim.transform, "RimFence_E2", new Vector3(-99f, 0f, -18f), 90f, 1.35f);
            PlaceProp($"{WildWestRoot}/Clutter/Fence A.fbx", perim.transform, "RimFence_W1", new Vector3(-151f, 0f, -24f), 90f, 1.35f);
            PlaceProp($"{MinePropsRoot}/Large Cave Boulder.fbx", perim.transform, "RimBoulder_NW", new Vector3(-149f, 0f, 16f), 40f, 3.8f);
            PlaceProp($"{MinePropsRoot}/Large Cave Boulder.fbx", perim.transform, "RimBoulder_NE", new Vector3(-98f, 0f, 15f), -30f, 4.2f);
            PlaceProp("Assets/TerrainSampleAssets/Prefabs/BushDry_A.prefab", perim.transform, "RimBush_1", new Vector3(-146f, 0f, -31f), 25f, 1.4f);
            PlaceProp("Assets/TerrainSampleAssets/Prefabs/BushDry_B.prefab", perim.transform, "RimBush_2", new Vector3(-102f, 0f, -33f), -45f, 1.5f);
            PlaceProp("Assets/TerrainSampleAssets/Prefabs/BushDry_A.prefab", perim.transform, "RimBush_3", new Vector3(-142f, 0f, 14f), 110f, 1.3f);
            PlaceProp("Assets/TerrainSampleAssets/Prefabs/GrassDry_A.prefab", perim.transform, "RimGrass_1", new Vector3(-124f, 0f, -34f), 0f, 0.9f);
            PlaceProp("Assets/TerrainSampleAssets/Prefabs/GrassDry_B.prefab", perim.transform, "RimGrass_2", new Vector3(-115f, 0f, 14f), 35f, 0.9f);
        }

        private static void DisableNonDirectionalShadows()
        {
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l != null && l.type != LightType.Directional)
                {
                    l.shadows = LightShadows.None;
                }
            }
        }

        private static GameObject PlaceProp(string assetPath, Transform parent, string name,
            Vector3 pos, float rotY, float targetHeight, string texFolder = null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return null;

            Quaternion baseRot = prefab.transform.localRotation;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = name;
            inst.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, rotY, 0f) * baseRot);

            Shader urp = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            UpgradeRenderersToUrp(inst, urp, texFolder);

            if (targetHeight > 0f && TryGetBounds(inst, out Bounds b) && b.size.y > 0.001f)
            {
                inst.transform.localScale *= targetHeight / b.size.y;
            }
            if (TryGetBounds(inst, out Bounds post))
            {
                float dy = pos.y - post.min.y;
                inst.transform.position += new Vector3(0f, dy, 0f);
            }
            return inst;
        }

        private static void UpgradeRenderersToUrp(GameObject root, Shader urp, string texFolder = null)
        {
            if (urp == null) return;
            Texture2D fallbackTex = null;
            if (!string.IsNullOrEmpty(texFolder) && Directory.Exists(texFolder))
            {
                string[] pngs = Directory.GetFiles(texFolder, "*.png", SearchOption.AllDirectories);
                if (pngs.Length > 0)
                {
                    fallbackTex = AssetDatabase.LoadAssetAtPath<Texture2D>(pngs[0].Replace("\\", "/"));
                }
            }

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null)
                    {
                        m = new Material(urp) { color = new Color(0.65f, 0.45f, 0.30f) };
                        if (fallbackTex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", fallbackTex);
                        mats[i] = m;
                        changed = true;
                        continue;
                    }
                    if (!m.shader.name.Contains("Universal Render Pipeline") && !m.shader.name.Contains("Shader Graphs"))
                    {
                        Texture oldTex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                        if (oldTex == null) oldTex = fallbackTex;
                        Color oldCol = m.HasProperty("_Color") ? m.color : Color.white;
                        string safeKey = (m.name + (oldTex != null ? "_" + oldTex.name : "")).Replace(" ", "_").Replace("/", "_");
                        string matPath = $"{GenA3MatDir}/AutoUrp_{safeKey}.mat";
                        Material nm = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        if (nm == null)
                        {
                            nm = new Material(urp) { name = "AutoUrp_" + safeKey, color = oldCol };
                            if (nm.HasProperty("_BaseColor")) nm.SetColor("_BaseColor", oldCol);
                            if (oldTex != null && nm.HasProperty("_BaseMap")) nm.SetTexture("_BaseMap", oldTex);
                            if (nm.HasProperty("_Smoothness")) nm.SetFloat("_Smoothness", 0.25f);
                            AssetDatabase.CreateAsset(nm, matPath);
                        }
                        mats[i] = nm;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static bool TryGetBounds(GameObject root, out Bounds bounds)
        {
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            bounds = default;
            bool has = false;
            foreach (Renderer r in rends)
            {
                if (r == null) continue;
                if (!has) { bounds = r.bounds; has = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return has;
        }
    }
}
#endif

using System.Collections.Generic;
using System.IO;
using SwordDuel.AI;
using SwordDuel.Combat;
using SwordDuel.Core;
using SwordDuel.Data;
using SwordDuel.Platform;
using SwordDuel.Progression;
using SwordDuel.UI;
using SwordDuel.VFX;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SwordDuel.EditorTools
{
    /// <summary>
    /// Tools > Sword Duel > Sahneyi ve Arayüzü Otomatik Kur
    /// Açık sahnede arenayı, kamerayı, ışıkları, sistem nesnelerini, yer tutucu karakter
    /// prefab'larını ve tüm Canvas arayüzünü üretir; SerializeField referanslarını
    /// SerializedObject ile bağlar, rakip prefab'larını OpponentDefinition asset'lerine atar
    /// ve sahneyi kaydeder. Tekrar çalıştırıldığında kendi ürettiği nesneleri silip baştan kurar.
    /// </summary>
    public static class SceneAutoBuilder
    {
        private const string DatabasePath = "Assets/GameData/GameDatabase.asset";
        private const string VolumeProfilePath = "Assets/GameData/ArenaVolumeProfile.asset";
        private const string PrefabFolder = "Assets/Prefabs";
        private const string MaterialFolder = PrefabFolder + "/Materials";
        private const string UiFolder = PrefabFolder + "/UI";
        private const string VfxFolder = PrefabFolder + "/VFX";
        private const string DefaultScenePath = "Assets/Scenes/Arena.unity";

        private const string ArenaRootName = "SwordDuel_Arena";
        private const string PersistentName = "SwordDuel_Persistent";
        private const string CanvasName = "SwordDuel_Canvas";
        private const string EventSystemName = "SwordDuel_EventSystem";
        private const int UiLayer = 5;

        private static readonly Color Gold = new Color(1f, 0.85f, 0.4f);
        private static readonly Color PanelColor = new Color(0.07f, 0.06f, 0.08f, 0.92f);
        private static readonly Color BarBackColor = new Color(0f, 0f, 0f, 0.6f);
        private static readonly Color ButtonColor = new Color(0.22f, 0.2f, 0.26f, 0.95f);
        private static readonly Color AccentRed = new Color(0.72f, 0.12f, 0.1f, 1f);

        private static Sprite _uiSprite;
        private static Sprite _backgroundSprite;
        private static Sprite _knobSprite;
        private static Sprite _arrowSprite;

        private struct Palette
        {
            public Color cloth;
            public Color accent;
            public Color metal;

            public Palette(Color cloth, Color accent, Color metal)
            {
                this.cloth = cloth;
                this.accent = accent;
                this.metal = metal;
            }
        }

        private sealed class Warrior
        {
            public GameObject root;
            public Transform hitPoint;
            public Transform weaponTip;
            public SwordTrailController trail;
            public WeaponTelegraphFlash flash;
            public ProceduralCombatMotion motion;
        }

        private sealed class SceneRefs
        {
            public Transform arenaRoot;
            public Transform arenaDecor;
            public Transform cameraRig;
            public Transform hubAnchor;
            public Transform fightAnchor;
            public Transform enemySpawn;
            public Camera camera;
            public PlayerCombatController player;
            public PotionBelt potionBelt;
            public EnemyAIController fallbackEnemy;
            public DuelManager duel;
            public PunishWindow punish;
            public MatchBootstrapper bootstrapper;
            public MatchRewardController rewards;
            public ImpactVFXManager impactVfx;
        }

        // ================================================================== Giriş noktası

        [MenuItem("Tools/Sword Duel/Sahneyi ve Arayüzü Otomatik Kur")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Sword Duel", "Önce Play modundan çıkın.", "Tamam");
                return;
            }

            GameDatabase database = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (database == null)
            {
                EditorUtility.DisplayDialog("Sword Duel",
                    "Assets/GameData/GameDatabase bulunamadı.\nÖnce Tools > Sword Duel > Varsayılan İçeriği Oluştur menüsünü çalıştırın.",
                    "Tamam");
                return;
            }

            // TextMeshPro temel kaynakları (varsayılan font) yoksa metinler görünmez.
            if (Resources.Load<TMP_Settings>("TMP Settings") == null)
            {
                TMP_PackageResourceImporter.ImportResources(true, false, false);
                EditorUtility.DisplayDialog("Sword Duel",
                    "TextMeshPro temel kaynakları içe aktarıldı.\nİçe aktarma bitince bu menüye bir kez daha tıklayın.",
                    "Tamam");
                return;
            }

            if (!EditorUtility.DisplayDialog("Sword Duel",
                    "Açık sahneye arena, kamera, ışıklar, sistemler ve tüm arayüz kurulacak.\n\n" +
                    "• Daha önce bu araçla üretilen nesneler silinip yeniden oluşturulur.\n" +
                    "• Sahnedeki diğer kameralar ve yönlü ışıklar devre dışı bırakılır (silinmez).\n" +
                    "• Assets/Prefabs altındaki yer tutucu prefab'lar yeniden yazılır ve rakip tanımlarına atanır.\n" +
                    "• Sahne kaydedilir ve Build Settings'e eklenir.",
                    "Kur", "Vazgeç"))
            {
                return;
            }

            Scene scene = SceneManager.GetActiveScene();

            DestroyExisting(scene);
            EnsureFolders();
            LoadSprites();

            int disabled = DisableForeignCamerasAndSuns(scene);

            Dictionary<string, ParticleSystem> vfx = BuildVfxPrefabs();
            EnemyAIController fallbackPrefab = BuildOpponentPrefabs(database);

            SceneRefs refs = BuildArena(fallbackPrefab, vfx);
            BuildPersistent(database);
            BuildCanvas(refs);
            EnsureEventSystem(scene);

            AssetDatabase.SaveAssets();
            SaveScene(scene);

            Selection.activeGameObject = refs.arenaRoot.gameObject;
            EditorUtility.DisplayDialog("Sword Duel",
                "Kurulum tamamlandı.\n\n" +
                "Sahne: " + SceneManager.GetActiveScene().path + "\n" +
                "Devre dışı bırakılan eski kamera / ışık: " + disabled + "\n\n" +
                "Play'e basın: hub açılır, SAVAŞ! ile düello başlar.\n" +
                "Karakterler animasyonsuz yer tutucudur; kendi modellerinizi Assets/Prefabs içindeki prefab'lara koyabilirsiniz.",
                "Tamam");
        }

        // ================================================================== Hazırlık

        private static void DestroyExisting(Scene scene)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == ArenaRootName || go.name == PersistentName ||
                    go.name == CanvasName || go.name == EventSystemName)
                {
                    Object.DestroyImmediate(go);
                }
            }
        }

        private static void EnsureFolders()
        {
            Directory.CreateDirectory(MaterialFolder);
            Directory.CreateDirectory(UiFolder);
            Directory.CreateDirectory(VfxFolder);
            Directory.CreateDirectory("Assets/Scenes");
            AssetDatabase.Refresh();
        }

        private static void LoadSprites()
        {
            _uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            _backgroundSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            _knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            _arrowSprite = CreateArrowSprite();

            if (_uiSprite == null || _knobSprite == null)
                Debug.LogWarning("SceneAutoBuilder: yerleşik UI sprite'ları bulunamadı; doluluk barları düz görünebilir.");
        }

        /// <summary>Telegraph oku için yukarıyı gösteren üçgen sprite üretir.</summary>
        private static Sprite CreateArrowSprite()
        {
            const string path = UiFolder + "/TelegraphArrow.png";
            const int size = 64;

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                // Üstte sivri, altta geniş üçgen + alt orta kısımda gövde.
                float t = y / (float)(size - 1);
                float halfWidth = y >= size / 2 ? Mathf.Lerp(0.5f, 0.02f, (t - 0.5f) * 2f) : 0.16f;
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x / (float)(size - 1) - 0.5f);
                    texture.SetPixel(x, y, dx <= halfWidth ? Color.white : Color.clear);
                }
            }
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static int DisableForeignCamerasAndSuns(Scene scene)
        {
            int count = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Camera cam in root.GetComponentsInChildren<Camera>(false))
                {
                    cam.gameObject.SetActive(false);
                    count++;
                }

                foreach (Light light in root.GetComponentsInChildren<Light>(false))
                {
                    if (light.type != LightType.Directional) continue;
                    light.gameObject.SetActive(false);
                    count++;
                }
            }
            return count;
        }

        // ================================================================== SerializedObject yardımcıları

        /// <summary>Özel [SerializeField] alanını adıyla atar. Alan bulunamazsa uyarı basar.</summary>
        private static void Set(Object target, string propertyPath, object value)
        {
            if (target == null)
            {
                Debug.LogWarning("SceneAutoBuilder: '" + propertyPath + "' için hedef nesne yok.");
                return;
            }

            SerializedObject so = new SerializedObject(target);
            SerializedProperty property = so.FindProperty(propertyPath);
            if (property == null)
            {
                Debug.LogWarning("SceneAutoBuilder: " + target.GetType().Name + "." + propertyPath + " alanı bulunamadı.");
                return;
            }

            if (value == null)
            {
                property.objectReferenceValue = null;
            }
            else
            {
                switch (value)
                {
                    case Object[] array:
                        property.arraySize = array.Length;
                        for (int i = 0; i < array.Length; i++)
                            property.GetArrayElementAtIndex(i).objectReferenceValue = array[i];
                        break;
                    case Object reference:
                        property.objectReferenceValue = reference;
                        if (property.objectReferenceValue == null)
                            Debug.LogWarning("SceneAutoBuilder: " + target.GetType().Name + "." + propertyPath + " için tür uyuşmuyor.");
                        break;
                    case bool b: property.boolValue = b; break;
                    case int i: property.intValue = i; break;
                    case float f: property.floatValue = f; break;
                    case string s: property.stringValue = s; break;
                    case Color c: property.colorValue = c; break;
                    default:
                        Debug.LogWarning("SceneAutoBuilder: desteklenmeyen değer türü: " + value.GetType().Name);
                        break;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ================================================================== Malzemeler

        private static Material LitMaterial(string name, Color color, float metallic, float smoothness, bool emissive)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);

            if (emissive)
            {
                // WeaponTelegraphFlash emisyon rengini çalışma zamanında yazar; anahtar kelime açık olmalı.
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>İz ve partiküller için köşe rengini kullanan saydam malzeme.</summary>
        private static Material EffectMaterial()
        {
            string path = MaterialFolder + "/Effect_VertexColor.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // ================================================================== VFX prefab'ları

        private static Dictionary<string, ParticleSystem> BuildVfxPrefabs()
        {
            Dictionary<string, ParticleSystem> result = new Dictionary<string, ParticleSystem>();
            result["Sparks"] = BuildParticlePrefab("VFX_Sparks", new Color(1f, 0.8f, 0.35f), 26, 7f, 0.06f, 0.35f, 1.2f);
            result["Parry"] = BuildParticlePrefab("VFX_ParrySparks", new Color(1f, 0.92f, 0.6f), 48, 10f, 0.08f, 0.45f, 1f);
            result["ShieldBreak"] = BuildParticlePrefab("VFX_ShieldBreak", new Color(0.75f, 0.55f, 0.3f), 60, 8f, 0.14f, 0.7f, 2f);
            result["Hit"] = BuildParticlePrefab("VFX_StylizedHit", new Color(1f, 1f, 1f, 0.9f), 18, 4f, 0.16f, 0.3f, 0.2f);
            result["Critical"] = BuildParticlePrefab("VFX_StylizedCritical", new Color(1f, 0.75f, 0.2f), 36, 6.5f, 0.2f, 0.4f, 0.2f);
            return result;
        }

        private static ParticleSystem BuildParticlePrefab(
            string name, Color color, int count, float speed, float size, float lifetime, float gravity)
        {
            GameObject go = new GameObject(name);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = ps.main;
            main.duration = 0.3f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.5f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count * 2;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 38f;
            shape.radius = 0.05f;

            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = EffectMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, VfxFolder + "/" + name + ".prefab");
            Object.DestroyImmediate(go);
            return prefab.GetComponent<ParticleSystem>();
        }

        // ================================================================== Karakter yer tutucuları

        private static GameObject Prim(
            PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 scale, Vector3 euler, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider); // dövüş zamanlama tabanlı; fizik yok

            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        private static Transform Empty(Transform parent, string name, Vector3 position, Vector3 euler)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localEulerAngles = euler;
            return go.transform;
        }

        /// <summary>
        /// Stilize savaşçı: gövde, bacaklar, baş, miğfer, omuzluklar, kılıç / yatağan ve kalkan.
        /// janissary açıkken börk başlık, kaftan, kuşak ve kıvrık yatağan eklenir.
        /// </summary>
        private static Warrior BuildWarrior(string name, Palette palette, bool janissary, float scale, bool facesCamera)
        {
            Material cloth = LitMaterial(name + "_Cloth", palette.cloth, 0f, 0.25f, false);
            Material accent = LitMaterial(name + "_Accent", palette.accent, 0.1f, 0.4f, false);
            Material metal = LitMaterial(name + "_Metal", palette.metal, 0.9f, 0.75f, false);
            Material skin = LitMaterial("Shared_Skin", new Color(0.82f, 0.62f, 0.48f), 0f, 0.3f, false);
            Material dark = LitMaterial("Shared_Dark", new Color(0.12f, 0.1f, 0.09f), 0f, 0.2f, false);
            Material wood = LitMaterial("Shared_Wood", new Color(0.36f, 0.23f, 0.12f), 0f, 0.2f, false);
            Material blade = LitMaterial(name + "_Blade", new Color(0.82f, 0.84f, 0.88f), 1f, 0.9f, true);

            Warrior warrior = new Warrior();
            GameObject root = new GameObject(name);
            warrior.root = root;

            // Tüm görsel "Visual" altında: kök yerinde kalır, ProceduralCombatMotion bunu oynatır.
            Transform t = Empty(root.transform, "Visual", Vector3.zero, Vector3.zero);

            // Gövde ve bacaklar
            Prim(PrimitiveType.Capsule, t, "Torso", new Vector3(0f, 1.05f, 0f), new Vector3(0.56f, 0.5f, 0.4f), Vector3.zero, cloth);
            Prim(PrimitiveType.Cube, t, "Belt", new Vector3(0f, 0.74f, 0f), new Vector3(0.5f, 0.09f, 0.38f), Vector3.zero, accent);
            Prim(PrimitiveType.Cylinder, t, "LegL", new Vector3(-0.14f, 0.36f, 0f), new Vector3(0.17f, 0.36f, 0.17f), Vector3.zero, dark);
            Prim(PrimitiveType.Cylinder, t, "LegR", new Vector3(0.14f, 0.36f, 0f), new Vector3(0.17f, 0.36f, 0.17f), Vector3.zero, dark);

            // Baş
            Prim(PrimitiveType.Sphere, t, "Head", new Vector3(0f, 1.72f, 0f), new Vector3(0.3f, 0.32f, 0.3f), Vector3.zero, skin);

            // Omuzluklar. Kollar yok: eller silah ve kalkanla birlikte serbestçe hareket eder (stilize).
            Prim(PrimitiveType.Sphere, t, "ShoulderL", new Vector3(-0.36f, 1.4f, 0f), new Vector3(0.24f, 0.2f, 0.24f), Vector3.zero, janissary ? cloth : metal);
            Prim(PrimitiveType.Sphere, t, "ShoulderR", new Vector3(0.36f, 1.4f, 0f), new Vector3(0.24f, 0.2f, 0.24f), Vector3.zero, janissary ? cloth : metal);

            if (janissary)
            {
                // Börk: uzun beyaz başlık, arkaya sarkan yatırma ve öndeki kaşıklık.
                Material felt = LitMaterial(name + "_Bork", new Color(0.95f, 0.94f, 0.9f), 0f, 0.15f, false);
                Prim(PrimitiveType.Cylinder, t, "Bork", new Vector3(0f, 2.02f, 0f), new Vector3(0.3f, 0.2f, 0.3f), Vector3.zero, felt);
                Prim(PrimitiveType.Cube, t, "BorkFlap", new Vector3(0f, 1.86f, -0.2f), new Vector3(0.26f, 0.62f, 0.04f), new Vector3(-14f, 0f, 0f), felt);
                Prim(PrimitiveType.Cube, t, "BorkOrnament", new Vector3(0f, 1.98f, 0.15f), new Vector3(0.06f, 0.26f, 0.04f), Vector3.zero, metal);
                Prim(PrimitiveType.Cube, t, "BorkBand", new Vector3(0f, 1.86f, 0f), new Vector3(0.33f, 0.06f, 0.33f), Vector3.zero, metal);
                Prim(PrimitiveType.Cube, t, "Mustache", new Vector3(0f, 1.66f, 0.15f), new Vector3(0.2f, 0.035f, 0.03f), Vector3.zero, dark);

                // Kaftan: etek, ön pervaz ve altın kuşak.
                Prim(PrimitiveType.Cylinder, t, "KaftanSkirt", new Vector3(0f, 0.5f, 0f), new Vector3(0.66f, 0.3f, 0.5f), Vector3.zero, cloth);
                Prim(PrimitiveType.Cube, t, "KaftanTrim", new Vector3(0f, 0.9f, 0.2f), new Vector3(0.08f, 1.05f, 0.03f), Vector3.zero, metal);
                Prim(PrimitiveType.Cube, t, "Sash", new Vector3(0f, 0.8f, 0f), new Vector3(0.6f, 0.12f, 0.46f), Vector3.zero, accent);
            }
            else
            {
                // Miğfer: kubbe, sivri tepe ve burunluk.
                Prim(PrimitiveType.Sphere, t, "Helmet", new Vector3(0f, 1.8f, 0f), new Vector3(0.35f, 0.26f, 0.35f), Vector3.zero, metal);
                Prim(PrimitiveType.Cylinder, t, "HelmetSpike", new Vector3(0f, 1.98f, 0f), new Vector3(0.045f, 0.09f, 0.045f), Vector3.zero, metal);
                Prim(PrimitiveType.Cube, t, "NoseGuard", new Vector3(0f, 1.72f, 0.155f), new Vector3(0.04f, 0.16f, 0.02f), Vector3.zero, metal);
                Prim(PrimitiveType.Cube, t, "ChestPlate", new Vector3(0f, 1.16f, 0.17f), new Vector3(0.4f, 0.4f, 0.08f), Vector3.zero, metal);
            }

            // Silah (sağ el)
            Transform weapon = Empty(t, "WeaponPivot", new Vector3(0.44f, 1.02f, 0.3f), new Vector3(-40f, 0f, -12f));
            Prim(PrimitiveType.Cylinder, weapon, "Grip", new Vector3(0f, 0f, 0f), new Vector3(0.045f, 0.1f, 0.045f), Vector3.zero, wood);
            Prim(PrimitiveType.Sphere, weapon, "HandR", new Vector3(0f, -0.02f, 0f), new Vector3(0.14f, 0.14f, 0.14f), Vector3.zero, skin);
            Prim(PrimitiveType.Cube, weapon, "Guard", new Vector3(0f, 0.11f, 0f), new Vector3(0.2f, 0.035f, 0.05f), Vector3.zero, metal);

            List<Object> bladeRenderers = new List<Object>();
            float tipHeight;

            if (janissary)
            {
                // Yatağan: öne doğru kıvrılan üç parçalı namlu.
                bladeRenderers.Add(Prim(PrimitiveType.Cube, weapon, "BladeA", new Vector3(0f, 0.32f, 0f), new Vector3(0.07f, 0.38f, 0.016f), Vector3.zero, blade).GetComponent<Renderer>());
                bladeRenderers.Add(Prim(PrimitiveType.Cube, weapon, "BladeB", new Vector3(0.03f, 0.66f, 0f), new Vector3(0.075f, 0.34f, 0.016f), new Vector3(0f, 0f, -10f), blade).GetComponent<Renderer>());
                bladeRenderers.Add(Prim(PrimitiveType.Cube, weapon, "BladeC", new Vector3(0.1f, 0.95f, 0f), new Vector3(0.06f, 0.28f, 0.016f), new Vector3(0f, 0f, -22f), blade).GetComponent<Renderer>());
                tipHeight = 1.08f;
            }
            else
            {
                bladeRenderers.Add(Prim(PrimitiveType.Cube, weapon, "Blade", new Vector3(0f, 0.55f, 0f), new Vector3(0.06f, 0.85f, 0.016f), Vector3.zero, blade).GetComponent<Renderer>());
                tipHeight = 0.97f;
            }

            Transform tip = Empty(weapon, "WeaponTip", new Vector3(janissary ? 0.14f : 0f, tipHeight, 0f), Vector3.zero);
            warrior.weaponTip = tip;

            // SwordTrailController, TrailRenderer'ı RequireComponent ile kendisi ekler.
            warrior.trail = tip.gameObject.AddComponent<SwordTrailController>();
            TrailRenderer trailRenderer = tip.GetComponent<TrailRenderer>();
            trailRenderer.sharedMaterial = EffectMaterial();
            trailRenderer.emitting = false;

            GameObject glint = new GameObject("GlintLight");
            glint.transform.SetParent(tip, false);
            Light glintLight = glint.AddComponent<Light>();
            glintLight.type = LightType.Point;
            glintLight.range = 3f;
            glintLight.intensity = 0f;
            glintLight.enabled = false;

            warrior.flash = weapon.gameObject.AddComponent<WeaponTelegraphFlash>();
            Set(warrior.flash, "weaponRenderers", bladeRenderers.ToArray());
            Set(warrior.flash, "glintLight", glintLight);

            // Kalkan (sol el)
            Transform shield = Empty(t, "ShieldPivot", new Vector3(-0.46f, 1.12f, 0.3f), Vector3.zero);
            Prim(PrimitiveType.Cylinder, shield, "ShieldBody", Vector3.zero, new Vector3(0.6f, 0.025f, 0.6f), new Vector3(90f, 0f, 0f), accent);
            Prim(PrimitiveType.Cylinder, shield, "ShieldRim", new Vector3(0f, 0f, -0.01f), new Vector3(0.66f, 0.015f, 0.66f), new Vector3(90f, 0f, 0f), metal);
            Prim(PrimitiveType.Sphere, shield, "ShieldBoss", new Vector3(0f, 0f, 0.03f), new Vector3(0.16f, 0.16f, 0.08f), Vector3.zero, metal);
            Prim(PrimitiveType.Sphere, shield, "HandL", new Vector3(0f, 0f, -0.07f), new Vector3(0.14f, 0.14f, 0.14f), Vector3.zero, skin);

            // Darbe efektleri sabit bir noktadan çıksın diye HitPoint kökte kalır (kaçınmada kaymaz).
            warrior.hitPoint = Empty(root.transform, "HitPoint", new Vector3(0f, 1.2f, 0.25f), Vector3.zero);

            // ---- Prosedürel hareket
            // Kırmızı parlama gövde parçalarına uygulanır; namlunun emisyonunu WeaponTelegraphFlash yönetir.
            List<Object> flashRenderers = new List<Object>();
            foreach (MeshRenderer renderer in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!bladeRenderers.Contains(renderer)) flashRenderers.Add(renderer);
            }

            warrior.motion = root.AddComponent<ProceduralCombatMotion>();
            Set(warrior.motion, "body", t);
            Set(warrior.motion, "weaponArm", weapon);
            Set(warrior.motion, "shieldArm", shield);
            Set(warrior.motion, "flashRenderers", flashRenderers.ToArray());
            Set(warrior.motion, "facesCamera", facesCamera);

            if (facesCamera)
            {
                // Rakip: telegraph'ta silah zaten gerili; vuruş strikeTime sonunda (darbe anında) biter.
                Set(warrior.motion, "anticipationTime", 0.08f);
                Set(warrior.motion, "strikeTime", janissary ? 0.24f : 0.26f);
                Set(warrior.motion, "recoverTime", 0.28f);
            }
            else
            {
                // Oyuncu: darbe swipe'tan 0,1 sn sonra iner (attackWindup); vuruş o anın etrafında.
                Set(warrior.motion, "anticipationTime", 0.04f);
                Set(warrior.motion, "strikeTime", 0.14f);
                Set(warrior.motion, "recoverTime", 0.2f);
            }

            root.transform.localScale = Vector3.one * scale;
            return warrior;
        }

        /// <summary>Rakip prefab'larını üretir, OpponentDefinition'lara atar; yedek rakip prefab'ını döndürür.</summary>
        private static EnemyAIController BuildOpponentPrefabs(GameDatabase database)
        {
            Palette[] palettes =
            {
                new Palette(new Color(0.45f, 0.32f, 0.2f), new Color(0.2f, 0.45f, 0.6f), new Color(0.6f, 0.55f, 0.45f)),  // Bozkır
                new Palette(new Color(0.15f, 0.35f, 0.5f), new Color(0.85f, 0.75f, 0.45f), new Color(0.75f, 0.76f, 0.8f)), // Selçuklu
                new Palette(new Color(0.2f, 0.16f, 0.12f), new Color(0.6f, 0.5f, 0.3f), new Color(0.5f, 0.45f, 0.35f)),    // Er Meydanı
                new Palette(new Color(0.55f, 0.14f, 0.12f), new Color(0.9f, 0.6f, 0.2f), new Color(0.35f, 0.33f, 0.32f)),  // Deli Ocağı
                new Palette(new Color(0.12f, 0.3f, 0.2f), new Color(0.8f, 0.2f, 0.15f), new Color(0.8f, 0.72f, 0.4f))      // Yeniçeri
            };

            EnemyAIController fallback = null;
            int chapterCount = database.ChapterCount;

            for (int c = 0; c < chapterCount; c++)
            {
                ChapterDefinition chapter = database.chapters[c];
                if (chapter == null || chapter.opponents == null) continue;

                Palette palette = palettes[Mathf.Min(c, palettes.Length - 1)];
                bool finalChapter = c == chapterCount - 1;

                EnemyAIController normal = SaveEnemyPrefab("Warrior_Chapter" + (c + 1), palette, false, 1f);
                if (fallback == null) fallback = normal;

                EnemyAIController boss;
                if (finalChapter)
                {
                    Palette janissary = new Palette(new Color(0.62f, 0.08f, 0.08f), new Color(0.9f, 0.72f, 0.25f), new Color(0.9f, 0.75f, 0.3f));
                    boss = SaveEnemyPrefab("Boss_BasYeniceri", janissary, true, 1.15f);
                }
                else
                {
                    // Bölüm sonu beyi: aynı kıyafet, altın donanım ve daha iri gövde.
                    Palette lord = new Palette(palette.cloth * 0.8f, palette.accent, new Color(0.9f, 0.75f, 0.3f));
                    lord.cloth.a = 1f;
                    boss = SaveEnemyPrefab("Boss_Chapter" + (c + 1), lord, false, 1.12f);
                }

                foreach (OpponentDefinition opponent in chapter.opponents)
                {
                    if (opponent == null) continue;
                    opponent.prefab = opponent.isBoss ? boss : normal;
                    EditorUtility.SetDirty(opponent);
                }
            }

            return fallback;
        }

        private static EnemyAIController SaveEnemyPrefab(string name, Palette palette, bool janissary, float scale)
        {
            Warrior warrior = BuildWarrior(name, palette, janissary, scale, true);

            EnemyAIController ai;
            if (janissary)
            {
                ai = warrior.root.AddComponent<JanissaryBossAI>();

                // JanissaryBossAI.Reset ile aynı değerler; Reset tetiklenmese de boss doğru ayarla kaydedilsin.
                Set(ai, "maxHealth", 420f);
                Set(ai, "tuning.baseDamage", 14f);
                Set(ai, "tuning.shieldDamage", 24f);
                Set(ai, "tuning.heavyDamageMultiplier", 2f);
                Set(ai, "tuning.telegraphTime", 0.6f);
                Set(ai, "tuning.heavyTelegraphScale", 1.35f);
                Set(ai, "tuning.strikeTime", 0.28f);
                Set(ai, "tuning.comboGap", 0.16f);
                Set(ai, "tuning.idleMin", 1.1f);
                Set(ai, "tuning.idleMax", 2f);
                Set(ai, "tuning.recoverTime", 0.7f);
                Set(ai, "tuning.minCombo", 3);
                Set(ai, "tuning.maxCombo", 3);
                Set(ai, "tuning.blockChance", 0.6f);
                Set(ai, "tuning.adaptiveBlockPerHit", 0.1f);
                Set(ai, "tuning.maxBlockChance", 0.92f);
                Set(ai, "tuning.parriedStagger", 1.4f);
                Set(ai, "tuning.punishDuration", 1.7f);
            }
            else
            {
                ai = warrior.root.AddComponent<EnemyAIController>();
            }

            Set(ai, "hitPoint", warrior.hitPoint);
            Set(ai, "weaponTip", warrior.weaponTip);
            Set(ai, "weaponTrail", warrior.trail);
            Set(ai, "telegraphFlash", warrior.flash);
            Set(ai, "motion", warrior.motion);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(warrior.root, PrefabFolder + "/" + name + ".prefab");
            Object.DestroyImmediate(warrior.root);
            return prefab.GetComponent<EnemyAIController>();
        }

        // ================================================================== Arena, kamera, sistemler

        private static void Aim(Transform t, Vector3 position, Vector3 target)
        {
            t.position = position;
            t.rotation = Quaternion.LookRotation(target - position, Vector3.up);
        }

        private static SceneRefs BuildArena(EnemyAIController fallbackPrefab, Dictionary<string, ParticleSystem> vfx)
        {
            SceneRefs refs = new SceneRefs();
            GameObject root = new GameObject(ArenaRootName);
            refs.arenaRoot = root.transform;

            // ---- Zemin ve dekor kökü
            Transform environment = Empty(refs.arenaRoot, "Environment", Vector3.zero, Vector3.zero);
            Material sand = LitMaterial("Arena_Sand", new Color(0.72f, 0.6f, 0.42f), 0f, 0.1f, false);
            Material stone = LitMaterial("Arena_Stone", new Color(0.42f, 0.38f, 0.34f), 0f, 0.2f, false);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(environment, false);
            ground.transform.localScale = new Vector3(4f, 1f, 4f);
            ground.GetComponent<Renderer>().sharedMaterial = sand;

            refs.arenaDecor = Empty(environment, "ChapterDecor", Vector3.zero, Vector3.zero);

            // ---- Işıklar: güneş + meşale direkleri
            Transform lighting = Empty(refs.arenaRoot, "Lighting", Vector3.zero, Vector3.zero);

            GameObject sunObject = new GameObject("Sun");
            sunObject.transform.SetParent(lighting, false);
            sunObject.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            Light sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.intensity = 1.3f;
            sun.color = new Color(1f, 0.95f, 0.84f);

            Vector3[] torchPositions =
            {
                new Vector3(-4f, 0f, 4f), new Vector3(4f, 0f, 4f),
                new Vector3(-4f, 0f, -3f), new Vector3(4f, 0f, -3f)
            };
            List<Object> torches = new List<Object>();
            for (int i = 0; i < torchPositions.Length; i++)
            {
                Transform post = Empty(lighting, "Torch_" + (i + 1), torchPositions[i], Vector3.zero);
                Prim(PrimitiveType.Cylinder, post, "Post", new Vector3(0f, 1.1f, 0f), new Vector3(0.12f, 1.1f, 0.12f), Vector3.zero, stone);

                GameObject flame = new GameObject("Flame");
                flame.transform.SetParent(post, false);
                flame.transform.localPosition = new Vector3(0f, 2.4f, 0f);
                Light torch = flame.AddComponent<Light>();
                torch.type = LightType.Point;
                torch.range = 9f;
                torch.intensity = 1.2f;
                torch.color = new Color(1f, 0.62f, 0.28f);
                torches.Add(torch);
            }

            ArenaLightingController lightingController = lighting.gameObject.AddComponent<ArenaLightingController>();
            Set(lightingController, "sun", sun);
            Set(lightingController, "torches", torches.ToArray());

            // ---- Kamera rig'i ve çapalar
            Vector3 playerPosition = new Vector3(0f, 0f, -1.2f);
            Vector3 enemyPosition = new Vector3(0f, 0f, 1.2f);

            Transform anchors = Empty(refs.arenaRoot, "CameraAnchors", Vector3.zero, Vector3.zero);
            refs.hubAnchor = Empty(anchors, "HubCameraAnchor", Vector3.zero, Vector3.zero);
            refs.fightAnchor = Empty(anchors, "CombatCameraAnchor", Vector3.zero, Vector3.zero);
            Aim(refs.hubAnchor, new Vector3(4.4f, 1.55f, 0f), new Vector3(0f, 1.05f, 0f));       // yandan: oyuncu ve rakip birlikte
            Aim(refs.fightAnchor, new Vector3(0.8f, 1.9f, -3.7f), new Vector3(0f, 1.15f, 1.2f)); // oyuncunun omzunun arkasından

            refs.cameraRig = Empty(refs.arenaRoot, "CameraRig", Vector3.zero, Vector3.zero);
            refs.cameraRig.SetPositionAndRotation(refs.hubAnchor.position, refs.hubAnchor.rotation);

            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(refs.cameraRig, false);
            refs.camera = cameraObject.AddComponent<Camera>();
            refs.camera.fieldOfView = 50f;
            refs.camera.nearClipPlane = 0.1f;
            refs.camera.allowHDR = true;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<CameraFeelController>();
            refs.camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            // ---- URP Global Volume
            GameObject volumeObject = new GameObject("Global Volume");
            volumeObject.transform.SetParent(refs.arenaRoot, false);
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }
            volume.sharedProfile = profile;
            volumeObject.AddComponent<PostProcessController>(); // Bloom / Vignette / Color Adjustments'ı çalışma zamanında ekler

            // ---- Sistemler
            GameObject systems = new GameObject("Systems");
            systems.transform.SetParent(refs.arenaRoot, false);
            systems.AddComponent<TimeController>();
            systems.AddComponent<InputManager>();
            refs.punish = systems.AddComponent<PunishWindow>();
            refs.duel = systems.AddComponent<DuelManager>();
            refs.bootstrapper = systems.AddComponent<MatchBootstrapper>();
            refs.rewards = systems.AddComponent<MatchRewardController>();
            systems.AddComponent<ImpactFeedbackDirector>();
            refs.impactVfx = systems.AddComponent<ImpactVFXManager>();

            Set(refs.impactVfx, "parrySparks", vfx["Parry"]);
            Set(refs.impactVfx, "blockSparks", vfx["Sparks"]);
            Set(refs.impactVfx, "shieldBreakBurst", vfx["ShieldBreak"]);
            Set(refs.impactVfx, "stylizedHit", vfx["Hit"]);
            Set(refs.impactVfx, "stylizedCriticalHit", vfx["Critical"]);
            Set(refs.impactVfx, "viewCamera", refs.camera);

            // ---- Oyuncu (prefab olarak kaydedilir, sahnede bağlı örneği kalır)
            Transform fighters = Empty(refs.arenaRoot, "Fighters", Vector3.zero, Vector3.zero);
            Palette playerPalette = new Palette(new Color(0.16f, 0.2f, 0.42f), new Color(0.75f, 0.15f, 0.12f), new Color(0.78f, 0.8f, 0.84f));
            Warrior playerWarrior = BuildWarrior("Player", playerPalette, false, 1f, false);
            playerWarrior.root.transform.SetParent(fighters, false);
            playerWarrior.root.transform.localPosition = playerPosition;

            // PlayerCombatController; ShieldSystem, ComboSystem ve RageSystem'i RequireComponent ile ekler.
            PlayerCombatController player = playerWarrior.root.AddComponent<PlayerCombatController>();
            OsmanliTokadi special = playerWarrior.root.AddComponent<OsmanliTokadi>();
            PotionBelt belt = playerWarrior.root.AddComponent<PotionBelt>();

            Set(player, "hitPoint", playerWarrior.hitPoint);
            Set(player, "weaponTip", playerWarrior.weaponTip);
            Set(player, "swordTrail", playerWarrior.trail);
            Set(player, "special", special);
            Set(player, "motion", playerWarrior.motion);
            Set(belt, "player", player);

            // Dönüş değeri prefab asset'idir; sahne referansları için bağlı kalan sahne örneği kullanılır.
            PrefabUtility.SaveAsPrefabAssetAndConnect(
                playerWarrior.root, PrefabFolder + "/Player.prefab", InteractionMode.AutomatedAction);
            refs.player = player;
            refs.potionBelt = belt;
            Set(refs.player, "punishWindow", refs.punish);

            // ---- Rakip doğma noktası ve yedek rakip
            refs.enemySpawn = Empty(fighters, "EnemySpawnPoint", enemyPosition, new Vector3(0f, 180f, 0f));

            if (fallbackPrefab != null)
            {
                GameObject fallback = (GameObject)PrefabUtility.InstantiatePrefab(fallbackPrefab.gameObject, fighters);
                fallback.name = "FallbackEnemy";
                fallback.transform.SetPositionAndRotation(refs.enemySpawn.position, refs.enemySpawn.rotation);
                refs.fallbackEnemy = fallback.GetComponent<EnemyAIController>();
                Set(refs.fallbackEnemy, "player", refs.player);
                Set(refs.fallbackEnemy, "punishWindow", refs.punish);
                Set(refs.player, "enemy", refs.fallbackEnemy);
            }

            // ---- Düello ve maç kurulumu
            Set(refs.duel, "player", refs.player);
            Set(refs.duel, "enemy", refs.fallbackEnemy);
            Set(refs.duel, "punishWindow", refs.punish);
            Set(refs.duel, "autoStart", false);

            Set(refs.bootstrapper, "player", refs.player);
            Set(refs.bootstrapper, "duelManager", refs.duel);
            Set(refs.bootstrapper, "punishWindow", refs.punish);
            Set(refs.bootstrapper, "potionBelt", refs.potionBelt);
            Set(refs.bootstrapper, "fallbackEnemy", refs.fallbackEnemy);
            Set(refs.bootstrapper, "enemySpawnPoint", refs.enemySpawn);
            Set(refs.bootstrapper, "arenaRoot", refs.arenaDecor);

            Set(refs.rewards, "bootstrapper", refs.bootstrapper);
            return refs;
        }

        private static void BuildPersistent(GameDatabase database)
        {
            // Kök seviyede olmalı: DontDestroyOnLoad yalnızca kök nesnelerde çalışır.
            GameObject persistent = new GameObject(PersistentName);
            GameSession session = persistent.AddComponent<GameSession>();
            persistent.AddComponent<MonetizationManager>();
            Set(session, "database", database);
        }

        private static void EnsureEventSystem(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.GetComponentInChildren<EventSystem>(false) != null) return;
            }

            // InputManager klasik Input API kullandığı için klasik giriş modülü eklenir.
            GameObject go = new GameObject(EventSystemName);
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }

        private static void SaveScene(Scene scene)
        {
            EditorSceneManager.MarkSceneDirty(scene);

            if (string.IsNullOrEmpty(scene.path)) EditorSceneManager.SaveScene(scene, DefaultScenePath);
            else EditorSceneManager.SaveScene(scene);

            // DuelManager.Restart sahneyi buildIndex ile yükler; sahne Build Settings'te olmalı.
            string path = SceneManager.GetActiveScene().path;
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);

            int existing = scenes.FindIndex(s => s.path == path);
            if (existing < 0) scenes.Add(new EditorBuildSettingsScene(path, true));
            else scenes[existing].enabled = true;

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ================================================================== UI yardımcıları

        private static RectTransform Rect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = UiLayer;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Çapa = pivot. pos, o köşeden içeri doğru ofsettir.</summary>
        private static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        private static RectTransform Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        private static Image Img(string name, Transform parent, Color color, Sprite sprite, bool raycast)
        {
            RectTransform rt = Rect(name, parent);
            Image image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null && sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            image.raycastTarget = raycast; // dekoratif görseller swipe'ı engellemesin
            return image;
        }

        private static TextMeshProUGUI Txt(
            string name, Transform parent, string text, float size, Color color, TextAlignmentOptions alignment)
        {
            RectTransform rt = Rect(name, parent);
            TextMeshProUGUI label = rt.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.color = color;
            label.alignment = alignment;
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = Mathf.Min(14f, size);
            label.fontSize = size;
            label.raycastTarget = false;
            return label;
        }

        private static Button Btn(string name, Transform parent, string text, float fontSize, Color color, out TextMeshProUGUI label)
        {
            Image image = Img(name, parent, color, _uiSprite, true);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            label = Txt("Label", image.transform, text, fontSize, Color.white, TextAlignmentOptions.Center);
            Stretch(label.rectTransform, 8f, 4f, 8f, 4f);
            return button;
        }

        /// <summary>Arka plan + doluluk görseli. Doluluk Image'ını döndürür.</summary>
        private static Image Bar(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color fillColor, bool fillFromRight)
        {
            Image back = Img(name, parent, BarBackColor, _uiSprite, false);
            Place(back.rectTransform, anchor, position, size);

            Image fill = Img("Fill", back.transform, fillColor, _uiSprite, false);
            Stretch(fill.rectTransform, 3f, 3f, 3f, 3f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = fillFromRight ? (int)Image.OriginHorizontal.Right : (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 1f;
            return fill;
        }

        private static HoldButton TouchButton(
            string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size,
            string text, HoldButton.Action action, Color color, Sprite sprite)
        {
            Image image = Img(name, parent, color, sprite, true);
            Place(image.rectTransform, anchor, position, size);

            TextMeshProUGUI label = Txt("Label", image.transform, text, 34f, Color.white, TextAlignmentOptions.Center);
            Stretch(label.rectTransform, 10f, 10f, 10f, 10f);

            HoldButton hold = image.gameObject.AddComponent<HoldButton>();
            Set(hold, "action", (int)action);
            return hold;
        }

        private static void SetLayerRecursive(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayerRecursive(t.GetChild(i), layer);
        }

        private static DefaultControls.Resources ControlResources()
        {
            return new DefaultControls.Resources
            {
                standard = _uiSprite,
                background = _backgroundSprite,
                knob = _knobSprite,
                checkmark = _knobSprite,
                mask = _uiSprite
            };
        }

        // ================================================================== Canvas

        private static void BuildCanvas(SceneRefs refs)
        {
            GameObject canvasObject = new GameObject(CanvasName, typeof(RectTransform));
            canvasObject.layer = UiLayer;
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            // Tam ekran kenar parlaması: ilk çocuk olduğu için arayüzün arkasında çizilir ve hep aktiftir.
            Image vignette = Img("ScreenVignetteFlash", canvasObject.transform, Color.clear, null, false);
            Stretch(vignette.rectTransform);
            vignette.gameObject.AddComponent<ScreenVignetteFlash>();

            RectTransform hubRoot = Stretch(Rect("HubRoot", canvasObject.transform));
            RectTransform combatRoot = Stretch(Rect("CombatHudRoot", canvasObject.transform));

            // ArenaHubController Canvas'ta durur: SAVAŞ! sırasında HubRoot kapanır ve
            // kapanan nesnedeki coroutine durur; kamera geçişi yarıda kalmamalı.
            ArenaHubController hub = canvasObject.AddComponent<ArenaHubController>();

            CombatHUD hud = BuildCombatHud(combatRoot, refs);
            BuildHub(hub, hubRoot, combatRoot, refs);

            Set(refs.bootstrapper, "hud", hud);

            SetLayerRecursive(canvasObject.transform, UiLayer);
        }

        // ------------------------------------------------------------------ Hub

        private static void BuildHub(ArenaHubController hub, RectTransform hubRoot, RectTransform combatRoot, SceneRefs refs)
        {
            // ---- Üst çubuk: seviye, can, XP, gümüş, altın
            Image topBar = Img("TopBar", hubRoot, BarBackColor, null, false);
            RectTransform topRect = topBar.rectTransform;
            topRect.anchorMin = new Vector2(0f, 1f);
            topRect.anchorMax = new Vector2(1f, 1f);
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.anchoredPosition = Vector2.zero;
            topRect.sizeDelta = new Vector2(0f, 110f);

            Vector2 left = new Vector2(0f, 0.5f);
            Vector2 right = new Vector2(1f, 0.5f);

            TextMeshProUGUI levelText = Txt("LevelText", topRect, "Seviye 1", 40f, Gold, TextAlignmentOptions.Left);
            Place(levelText.rectTransform, left, new Vector2(30f, 0f), new Vector2(230f, 60f));

            TextMeshProUGUI healthText = Txt("HealthText", topRect, "Can 100", 34f, new Color(1f, 0.5f, 0.45f), TextAlignmentOptions.Left);
            Place(healthText.rectTransform, left, new Vector2(270f, 0f), new Vector2(200f, 60f));

            Image xpFill = Bar("XpBar", topRect, left, new Vector2(490f, 0f), new Vector2(420f, 36f), new Color(0.35f, 0.7f, 1f), false);
            TextMeshProUGUI xpText = Txt("XpText", xpFill.transform.parent, "0 / 100 XP", 22f, Color.white, TextAlignmentOptions.Center);
            Stretch(xpText.rectTransform);

            TextMeshProUGUI goldText = Txt("GoldText", topRect, "0", 36f, Gold, TextAlignmentOptions.Right);
            Place(goldText.rectTransform, right, new Vector2(-30f, 0f), new Vector2(170f, 60f));
            TextMeshProUGUI goldLabel = Txt("GoldLabel", topRect, "Altın", 26f, Gold, TextAlignmentOptions.Right);
            Place(goldLabel.rectTransform, right, new Vector2(-210f, 0f), new Vector2(100f, 60f));

            TextMeshProUGUI silverText = Txt("SilverText", topRect, "0", 36f, new Color(0.85f, 0.87f, 0.92f), TextAlignmentOptions.Right);
            Place(silverText.rectTransform, right, new Vector2(-330f, 0f), new Vector2(190f, 60f));
            TextMeshProUGUI silverLabel = Txt("SilverLabel", topRect, "Gümüş", 26f, new Color(0.85f, 0.87f, 0.92f), TextAlignmentOptions.Right);
            Place(silverLabel.rectTransform, right, new Vector2(-530f, 0f), new Vector2(120f, 60f));

            ProfileBarUI profileBar = topBar.gameObject.AddComponent<ProfileBarUI>();
            Set(profileBar, "levelText", levelText);
            Set(profileBar, "healthText", healthText);
            Set(profileBar, "xpFill", xpFill);
            Set(profileBar, "xpText", xpText);
            Set(profileBar, "silverText", silverText);
            Set(profileBar, "goldText", goldText);

            // ---- Sıradaki rakip bilgisi
            Vector2 topCenter = new Vector2(0.5f, 1f);
            TextMeshProUGUI chapterTitle = Txt("ChapterTitle", hubRoot, "Bölüm", 40f, Gold, TextAlignmentOptions.Center);
            Place(chapterTitle.rectTransform, topCenter, new Vector2(0f, -125f), new Vector2(1200f, 60f));
            TextMeshProUGUI opponentName = Txt("OpponentName", hubRoot, "Rakip", 60f, Color.white, TextAlignmentOptions.Center);
            Place(opponentName.rectTransform, topCenter, new Vector2(0f, -185f), new Vector2(1200f, 80f));
            TextMeshProUGUI opponentInfo = Txt("OpponentInfo", hubRoot, "Rakip 1 / 5", 30f, new Color(0.9f, 0.9f, 0.9f), TextAlignmentOptions.Center);
            Place(opponentInfo.rectTransform, topCenter, new Vector2(0f, -265f), new Vector2(900f, 44f));
            TextMeshProUGUI ruleText = Txt("RuleText", hubRoot, string.Empty, 28f, new Color(1f, 0.55f, 0.4f), TextAlignmentOptions.Center);
            Place(ruleText.rectTransform, topCenter, new Vector2(0f, -310f), new Vector2(1100f, 44f));

            // ---- SAVAŞ!
            TextMeshProUGUI fightLabel;
            Button fightButton = Btn("FightButton", hubRoot, "SAVAŞ!", 84f, AccentRed, out fightLabel);
            Place((RectTransform)fightButton.transform, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(480f, 150f));
            fightLabel.fontStyle = FontStyles.Bold;

            // ---- Günlük sandık ve kılıç bileme
            RectTransform daily = Place(Rect("DailyRewards", hubRoot), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(400f, 220f));
            TextMeshProUGUI chestLabel;
            Button chestButton = Btn("ChestButton", daily, "Günlük Sandık", 28f, ButtonColor, out chestLabel);
            Place((RectTransform)chestButton.transform, new Vector2(0f, 1f), Vector2.zero, new Vector2(400f, 100f));
            TextMeshProUGUI sharpenLabel;
            Button sharpenButton = Btn("SharpenButton", daily, "Kılıcı Bile", 28f, ButtonColor, out sharpenLabel);
            Place((RectTransform)sharpenButton.transform, new Vector2(0f, 0f), Vector2.zero, new Vector2(400f, 100f));

            DailyRewardsUI dailyUi = daily.gameObject.AddComponent<DailyRewardsUI>();
            Set(dailyUi, "chestButton", chestButton);
            Set(dailyUi, "chestLabel", chestLabel);
            Set(dailyUi, "sharpenButton", sharpenButton);
            Set(dailyUi, "sharpenLabel", sharpenLabel);

            // ---- Sekme panelleri (alt çubuktan önce: çubuk üstte çizilsin)
            RectTransform tournament = TabPanel("TournamentPanel", hubRoot, "TURNUVA İLERLEMESİ");
            BuildTournamentPanel(tournament, refs);
            RectTransform blacksmith = TabPanel("BlacksmithPanel", hubRoot, "DEMİRCİ");
            BuildBlacksmithPanel(blacksmith);
            RectTransform skills = TabPanel("SkillsPanel", hubRoot, "YETENEKLER");
            BuildSkillsPanel(skills);
            RectTransform settings = TabPanel("SettingsPanel", hubRoot, "AYARLAR");
            BuildSettingsPanel(settings, refs);

            // ---- Alt çubuk: 4 sekme butonu
            Image bottomBar = Img("BottomBar", hubRoot, BarBackColor, null, true);
            RectTransform bottomRect = bottomBar.rectTransform;
            bottomRect.anchorMin = new Vector2(0f, 0f);
            bottomRect.anchorMax = new Vector2(1f, 0f);
            bottomRect.pivot = new Vector2(0.5f, 0f);
            bottomRect.anchoredPosition = Vector2.zero;
            bottomRect.sizeDelta = new Vector2(0f, 110f);

            string[] tabNames = { "Turnuva", "Demirci", "Yetenekler", "Ayarlar" };
            for (int i = 0; i < tabNames.Length; i++)
            {
                TextMeshProUGUI tabLabel;
                Button tab = Btn("Tab_" + tabNames[i], bottomRect, tabNames[i], 36f, ButtonColor, out tabLabel);
                RectTransform tabRect = (RectTransform)tab.transform;
                tabRect.anchorMin = new Vector2(i / 4f, 0f);
                tabRect.anchorMax = new Vector2((i + 1) / 4f, 1f);
                tabRect.offsetMin = new Vector2(8f, 10f);
                tabRect.offsetMax = new Vector2(-8f, -10f);

                // Kalıcı (Inspector'da görünen) OnClick bağlantısı: ArenaHubController.OpenTab(i)
                UnityEventTools.AddIntPersistentListener(tab.onClick, hub.OpenTab, i);
            }

            // ---- ArenaHubController bağlantıları
            Set(hub, "duelManager", refs.duel);
            Set(hub, "hubRoot", hubRoot.gameObject);
            Set(hub, "combatHudRoot", combatRoot.gameObject);
            Set(hub, "fightButton", fightButton);
            Set(hub, "chapterTitleText", chapterTitle);
            Set(hub, "opponentNameText", opponentName);
            Set(hub, "opponentInfoText", opponentInfo);
            Set(hub, "ruleText", ruleText);
            Set(hub, "tabPanels", new Object[] { tournament.gameObject, blacksmith.gameObject, skills.gameObject, settings.gameObject });
            Set(hub, "cameraRig", refs.cameraRig);
            Set(hub, "hubCameraAnchor", refs.hubAnchor);
            Set(hub, "fightCameraAnchor", refs.fightAnchor);
        }

        private static RectTransform TabPanel(string name, Transform parent, string title)
        {
            Image panel = Img(name, parent, PanelColor, _uiSprite, true);
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(1300f, 700f));

            TextMeshProUGUI titleText = Txt("Title", panel.transform, title, 44f, Gold, TextAlignmentOptions.Center);
            Place(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(1000f, 60f));
            titleText.fontStyle = FontStyles.Bold;

            panel.gameObject.SetActive(false);
            return panel.rectTransform;
        }

        private static void BuildTournamentPanel(RectTransform panel, SceneRefs refs)
        {
            TournamentPanelUI ui = panel.gameObject.AddComponent<TournamentPanelUI>();
            Set(ui, "duelManager", refs.duel);

            const int rowCount = 5;
            SerializedObject so = new SerializedObject(ui);
            SerializedProperty rows = so.FindProperty("rows");
            rows.arraySize = rowCount;

            Vector2 left = new Vector2(0f, 0.5f);
            for (int i = 0; i < rowCount; i++)
            {
                Image row = Img("ChapterRow_" + (i + 1), panel, new Color(1f, 1f, 1f, 0.06f), _uiSprite, false);
                Place(row.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -95f - i * 118f), new Vector2(1220f, 106f));

                TextMeshProUGUI title = Txt("Title", row.transform, "Bölüm " + (i + 1), 32f, Color.white, TextAlignmentOptions.Left);
                Place(title.rectTransform, left, new Vector2(24f, 0f), new Vector2(640f, 70f));

                TextMeshProUGUI progress = Txt("Progress", row.transform, "0 / 5", 30f, new Color(0.85f, 0.85f, 0.85f), TextAlignmentOptions.Center);
                Place(progress.rectTransform, left, new Vector2(680f, 0f), new Vector2(200f, 70f));

                Image medal = Img("Medal", row.transform, Gold, _knobSprite, false);
                Place(medal.rectTransform, left, new Vector2(900f, 0f), new Vector2(60f, 60f));

                Image lockIcon = Img("Lock", row.transform, new Color(0.5f, 0.5f, 0.5f), _uiSprite, false);
                Place(lockIcon.rectTransform, left, new Vector2(900f, 0f), new Vector2(54f, 54f));

                TextMeshProUGUI replayLabel;
                Button replay = Btn("ReplayButton", row.transform, "Baştan", 26f, ButtonColor, out replayLabel);
                Place((RectTransform)replay.transform, new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(190f, 70f));

                SerializedProperty element = rows.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("titleText").objectReferenceValue = title;
                element.FindPropertyRelative("progressText").objectReferenceValue = progress;
                element.FindPropertyRelative("medalIcon").objectReferenceValue = medal.gameObject;
                element.FindPropertyRelative("lockIcon").objectReferenceValue = lockIcon.gameObject;
                element.FindPropertyRelative("replayButton").objectReferenceValue = replay;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildBlacksmithPanel(RectTransform panel)
        {
            // ---- Kaydırılabilir liste
            GameObject scrollObject = DefaultControls.CreateScrollView(ControlResources());
            scrollObject.name = "ItemScroll";
            scrollObject.transform.SetParent(panel, false);
            Stretch((RectTransform)scrollObject.transform, 24f, 24f, 24f, 90f);

            Image scrollBackground = scrollObject.GetComponent<Image>();
            if (scrollBackground != null) scrollBackground.color = new Color(0f, 0f, 0f, 0.35f);

            ScrollRect scroll = scrollObject.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.scrollSensitivity = 40f;

            RectTransform content = scroll.content;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;

            VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 12, 12);
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            BlacksmithPanelUI ui = panel.gameObject.AddComponent<BlacksmithPanelUI>();
            Set(ui, "rowPrefab", BuildShopRowPrefab());
            Set(ui, "content", content);
        }

        private static ShopItemRowUI BuildShopRowPrefab()
        {
            GameObject rowObject = new GameObject("ShopItemRow", typeof(RectTransform));
            rowObject.layer = UiLayer;
            RectTransform row = (RectTransform)rowObject.transform;
            row.sizeDelta = new Vector2(1200f, 104f);

            Image background = rowObject.AddComponent<Image>();
            background.sprite = _uiSprite;
            background.type = Image.Type.Sliced;
            background.color = new Color(1f, 1f, 1f, 0.07f);

            LayoutElement element = rowObject.AddComponent<LayoutElement>();
            element.minHeight = 104f;
            element.preferredHeight = 104f;

            Vector2 left = new Vector2(0f, 0.5f);
            Vector2 right = new Vector2(1f, 0.5f);

            Image icon = Img("Icon", row, Color.white, null, false);
            Place(icon.rectTransform, left, new Vector2(14f, 0f), new Vector2(80f, 80f));

            TextMeshProUGUI nameText = Txt("Name", row, "Eşya", 30f, Color.white, TextAlignmentOptions.Left);
            Place(nameText.rectTransform, new Vector2(0f, 1f), new Vector2(110f, -10f), new Vector2(520f, 44f));

            TextMeshProUGUI statsText = Txt("Stats", row, string.Empty, 22f, new Color(0.8f, 0.85f, 0.9f), TextAlignmentOptions.Left);
            Place(statsText.rectTransform, new Vector2(0f, 0f), new Vector2(110f, 10f), new Vector2(640f, 40f));

            Image badge = Img("EquippedBadge", row, new Color(0.3f, 0.8f, 0.4f), _knobSprite, false);
            Place(badge.rectTransform, left, new Vector2(640f, 20f), new Vector2(28f, 28f));

            TextMeshProUGUI priceText = Txt("Price", row, string.Empty, 26f, Gold, TextAlignmentOptions.Right);
            Place(priceText.rectTransform, right, new Vector2(-250f, 0f), new Vector2(300f, 60f));

            TextMeshProUGUI actionLabel;
            Button action = Btn("ActionButton", row, "SATIN AL", 26f, AccentRed, out actionLabel);
            Place((RectTransform)action.transform, right, new Vector2(-14f, 0f), new Vector2(220f, 76f));

            ShopItemRowUI ui = rowObject.AddComponent<ShopItemRowUI>();
            Set(ui, "icon", icon);
            Set(ui, "nameText", nameText);
            Set(ui, "statsText", statsText);
            Set(ui, "priceText", priceText);
            Set(ui, "actionButton", action);
            Set(ui, "actionLabel", actionLabel);
            Set(ui, "equippedBadge", badge.gameObject);

            SetLayerRecursive(row, UiLayer);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(rowObject, UiFolder + "/ShopItemRow.prefab");
            Object.DestroyImmediate(rowObject);
            return prefab.GetComponent<ShopItemRowUI>();
        }

        private static void BuildSkillsPanel(RectTransform panel)
        {
            Vector2 topLeft = new Vector2(0f, 1f);

            TextMeshProUGUI points = Txt("PointsText", panel, "Dağıtılacak Puan: 0", 34f, Gold, TextAlignmentOptions.Left);
            Place(points.rectTransform, topLeft, new Vector2(60f, -100f), new Vector2(600f, 56f));

            string[] names = { "Strength", "Agility", "Endurance" };
            string[] labels = { "Güç  0", "Çeviklik  0", "Dayanıklılık  0" };
            TextMeshProUGUI[] texts = new TextMeshProUGUI[3];
            Button[] buttons = new Button[3];

            for (int i = 0; i < 3; i++)
            {
                float y = -200f - i * 120f;
                texts[i] = Txt(names[i] + "Text", panel, labels[i], 38f, Color.white, TextAlignmentOptions.Left);
                Place(texts[i].rectTransform, topLeft, new Vector2(60f, y), new Vector2(440f, 80f));

                TextMeshProUGUI plusLabel;
                buttons[i] = Btn(names[i] + "Button", panel, "+", 54f, AccentRed, out plusLabel);
                Place((RectTransform)buttons[i].transform, topLeft, new Vector2(520f, y), new Vector2(90f, 80f));
            }

            TextMeshProUGUI summary = Txt("SummaryText", panel, string.Empty, 30f, new Color(0.85f, 0.9f, 0.95f), TextAlignmentOptions.TopLeft);
            Place(summary.rectTransform, new Vector2(1f, 1f), new Vector2(-60f, -110f), new Vector2(520f, 480f));

            SkillsPanelUI ui = panel.gameObject.AddComponent<SkillsPanelUI>();
            Set(ui, "pointsText", points);
            Set(ui, "strengthText", texts[0]);
            Set(ui, "strengthButton", buttons[0]);
            Set(ui, "agilityText", texts[1]);
            Set(ui, "agilityButton", buttons[1]);
            Set(ui, "enduranceText", texts[2]);
            Set(ui, "enduranceButton", buttons[2]);
            Set(ui, "summaryText", summary);
        }

        private static void BuildSettingsPanel(RectTransform panel, SceneRefs refs)
        {
            Vector2 topLeft = new Vector2(0f, 1f);

            // ---- Ses
            TextMeshProUGUI volumeLabel = Txt("VolumeLabel", panel, "Ses", 34f, Color.white, TextAlignmentOptions.Left);
            Place(volumeLabel.rectTransform, topLeft, new Vector2(80f, -120f), new Vector2(420f, 60f));

            GameObject sliderObject = DefaultControls.CreateSlider(ControlResources());
            sliderObject.name = "VolumeSlider";
            sliderObject.transform.SetParent(panel, false);
            Place((RectTransform)sliderObject.transform, topLeft, new Vector2(520f, -132f), new Vector2(520f, 36f));
            Slider slider = sliderObject.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;

            // ---- Stilize darbe efektleri
            TextMeshProUGUI toggleLabel = Txt("StylizedLabel", panel, "Stilize darbe efektleri", 34f, Color.white, TextAlignmentOptions.Left);
            Place(toggleLabel.rectTransform, topLeft, new Vector2(80f, -220f), new Vector2(420f, 60f));

            GameObject toggleObject = DefaultControls.CreateToggle(ControlResources());
            toggleObject.name = "StylizedToggle";
            toggleObject.transform.SetParent(panel, false);
            Place((RectTransform)toggleObject.transform, topLeft, new Vector2(520f, -224f), new Vector2(52f, 52f));

            // Hazır gelen eski tip (legacy Text) etiketi kaldır; etiket TMP ile yukarıda.
            Transform legacyLabel = toggleObject.transform.Find("Label");
            if (legacyLabel != null) Object.DestroyImmediate(legacyLabel.gameObject);

            Transform toggleBackground = toggleObject.transform.Find("Background");
            if (toggleBackground != null) Stretch((RectTransform)toggleBackground);

            Toggle toggle = toggleObject.GetComponent<Toggle>();
            toggle.isOn = true;
            if (toggle.graphic != null)
            {
                toggle.graphic.color = AccentRed;
                Stretch(toggle.graphic.rectTransform, 8f, 8f, 8f, 8f);
            }

            // ---- Satın alma bölümü (IAP yoksa SettingsPanelUI gizler)
            RectTransform iap = Place(Rect("IapSection", panel), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1100f, 220f));

            TextMeshProUGUI removeAdsLabel;
            Button removeAds = Btn("RemoveAdsButton", iap, "Reklamları Kaldır", 32f, AccentRed, out removeAdsLabel);
            Place((RectTransform)removeAds.transform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(700f, 96f));

            TextMeshProUGUI restoreLabel;
            Button restore = Btn("RestoreButton", iap, "Satın Alımları Geri Yükle", 28f, ButtonColor, out restoreLabel);
            Place((RectTransform)restore.transform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(700f, 84f));

            SettingsPanelUI ui = panel.gameObject.AddComponent<SettingsPanelUI>();
            Set(ui, "volumeSlider", slider);
            Set(ui, "stylizedImpactsToggle", toggle);
            Set(ui, "impactVfx", refs.impactVfx);
            Set(ui, "iapSection", iap.gameObject);
            Set(ui, "removeAdsButton", removeAds);
            Set(ui, "removeAdsLabel", removeAdsLabel);
            Set(ui, "restoreButton", restore);
        }

        // ------------------------------------------------------------------ Dövüş HUD'u

        private static CombatHUD BuildCombatHud(RectTransform root, SceneRefs refs)
        {
            CombatHUD hud = root.gameObject.AddComponent<CombatHUD>();

            Vector2 topLeft = new Vector2(0f, 1f);
            Vector2 topRight = new Vector2(1f, 1f);
            Vector2 center = new Vector2(0.5f, 0.5f);

            // ---- Barlar
            Image playerHealth = Bar("PlayerHealth", root, topLeft, new Vector2(30f, -30f), new Vector2(580f, 40f), new Color(0.85f, 0.2f, 0.18f), false);
            Image shield = Bar("PlayerShield", root, topLeft, new Vector2(30f, -80f), new Vector2(420f, 24f), new Color(0.45f, 0.75f, 1f), false);
            Image enemyHealth = Bar("EnemyHealth", root, topRight, new Vector2(-30f, -30f), new Vector2(580f, 40f), new Color(0.85f, 0.2f, 0.18f), true);

            // ---- Metinler
            TextMeshProUGUI combo = Txt("ComboText", root, "3 Hit Combo!", 56f, Color.white, TextAlignmentOptions.Left);
            Place(combo.rectTransform, new Vector2(0f, 0.5f), new Vector2(40f, 130f), new Vector2(560f, 90f));
            combo.fontStyle = FontStyles.Bold;

            // Seyirci tezahüratı: ekranın sağında
            TextMeshProUGUI crowd = Txt("CrowdText", root, "Muazzam!", 64f, Gold, TextAlignmentOptions.Right);
            Place(crowd.rectTransform, new Vector2(1f, 0.5f), new Vector2(-40f, 130f), new Vector2(620f, 100f));
            crowd.fontStyle = FontStyles.Bold | FontStyles.Italic;

            TextMeshProUGUI punish = Txt("PunishText", root, "ŞİMDİ SALDIR!", 90f, new Color(1f, 0.3f, 0.2f), TextAlignmentOptions.Center);
            Place(punish.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1000f, 120f));
            punish.rectTransform.pivot = center; // nabız animasyonu merkezden ölçeklensin
            punish.rectTransform.anchoredPosition = new Vector2(0f, -210f);
            punish.fontStyle = FontStyles.Bold;

            TextMeshProUGUI banner = Txt("BannerText", root, string.Empty, 80f, Color.white, TextAlignmentOptions.Center);
            Place(banner.rectTransform, center, new Vector2(0f, 170f), new Vector2(1200f, 120f));
            banner.fontStyle = FontStyles.Bold;

            // ---- Telegraph oku (sprite yukarıyı gösterir; CombatHUD yöne göre döndürür)
            Image arrow = Img("TelegraphArrow", root, Gold, _arrowSprite, false);
            Place(arrow.rectTransform, center, new Vector2(0f, -10f), new Vector2(150f, 150f));

            // ---- Dokunmatik butonlar
            TouchButton("DodgeLeftButton", root, new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(200f, 200f),
                "SOL", HoldButton.Action.DodgeLeft, ButtonColor, _knobSprite);
            TouchButton("DodgeRightButton", root, new Vector2(1f, 0f), new Vector2(-40f, 40f), new Vector2(200f, 200f),
                "SAĞ", HoldButton.Action.DodgeRight, ButtonColor, _knobSprite);
            TouchButton("BlockButton", root, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(320f, 150f),
                "BLOK", HoldButton.Action.Block, new Color(0.2f, 0.35f, 0.55f, 0.95f), _uiSprite);

            // ---- Osmanlı Tokadı: sağ altta dairesel öfke barı
            RectTransform specialRoot = Place(Rect("SpecialAbility", root), new Vector2(1f, 0f), new Vector2(-50f, 270f), new Vector2(200f, 200f));

            Image ringBack = Img("RingBack", specialRoot, BarBackColor, _knobSprite, false);
            Stretch(ringBack.rectTransform);

            Image ringFill = Img("RageRingFill", specialRoot, Gold, _knobSprite, false);
            Stretch(ringFill.rectTransform);
            ringFill.type = Image.Type.Filled;
            ringFill.fillMethod = Image.FillMethod.Radial360;
            ringFill.fillOrigin = (int)Image.Origin360.Top;
            ringFill.fillClockwise = true;
            ringFill.fillAmount = 0f;

            Image specialImage = Img("SpecialButton", specialRoot, AccentRed, _knobSprite, true);
            Stretch(specialImage.rectTransform, 20f, 20f, 20f, 20f);
            HoldButton specialHold = specialImage.gameObject.AddComponent<HoldButton>();
            Set(specialHold, "action", (int)HoldButton.Action.Special);
            CanvasGroup specialGroup = specialImage.gameObject.AddComponent<CanvasGroup>();

            // Nabız animasyonu bu iç nesneyi ölçekler; HoldButton'ın basma ölçeğiyle çakışmaz.
            RectTransform specialIcon = Stretch(Rect("Icon", specialImage.transform));
            TextMeshProUGUI specialLabel = Txt("Label", specialIcon, "OSMANLI\nTOKADI", 26f, Color.white, TextAlignmentOptions.Center);
            Stretch(specialLabel.rectTransform, 14f, 14f, 14f, 14f);
            specialLabel.fontStyle = FontStyles.Bold;

            // ---- İksirler: 0 Can, 1 Öfke, 2 Kalkan Yenileme
            RectTransform potions = Place(Rect("PotionBar", root), new Vector2(0f, 0f), new Vector2(270f, 40f), new Vector2(350f, 110f));
            string[] potionNames = { "Can", "Öfke", "Kalkan" };
            Color[] potionColors =
            {
                new Color(0.7f, 0.15f, 0.15f, 0.95f), new Color(0.75f, 0.5f, 0.1f, 0.95f), new Color(0.2f, 0.4f, 0.7f, 0.95f)
            };
            Object[] potionButtons = new Object[3];
            Object[] potionCounts = new Object[3];

            for (int i = 0; i < 3; i++)
            {
                TextMeshProUGUI potionLabel;
                Button potion = Btn("Potion_" + potionNames[i], potions, potionNames[i], 24f, potionColors[i], out potionLabel);
                Place((RectTransform)potion.transform, new Vector2(0f, 0f), new Vector2(i * 120f, 0f), new Vector2(110f, 110f));

                TextMeshProUGUI count = Txt("Count", potion.transform, "0", 28f, Color.white, TextAlignmentOptions.Right);
                Place(count.rectTransform, new Vector2(1f, 1f), new Vector2(-8f, -4f), new Vector2(50f, 34f));
                count.fontStyle = FontStyles.Bold;

                potionButtons[i] = potion;
                potionCounts[i] = count;
            }

            PotionBarUI potionBar = potions.gameObject.AddComponent<PotionBarUI>();
            Set(potionBar, "belt", refs.potionBelt);
            Set(potionBar, "buttons", potionButtons);
            Set(potionBar, "countTexts", potionCounts);

            // ---- Maç sonu ekranı (en üstte çizilsin diye en sonda)
            BuildResultPanel(root, refs);

            // ---- CombatHUD bağlantıları
            Set(hud, "player", refs.player);
            Set(hud, "enemy", refs.fallbackEnemy);
            Set(hud, "playerHealthFill", playerHealth);
            Set(hud, "enemyHealthFill", enemyHealth);
            Set(hud, "shieldFill", shield);
            Set(hud, "rageRingFill", ringFill);
            Set(hud, "specialButton", specialIcon);
            Set(hud, "specialButtonGroup", specialGroup);
            Set(hud, "comboText", combo);
            Set(hud, "crowdText", crowd);
            Set(hud, "punishText", punish);
            Set(hud, "bannerText", banner);
            Set(hud, "telegraphArrow", arrow.rectTransform);
            Set(hud, "telegraphArrowImage", arrow);
            return hud;
        }

        private static void BuildResultPanel(RectTransform root, SceneRefs refs)
        {
            // Tutucu her zaman aktif kalır; MatchResultUI olayları buradan dinler.
            RectTransform holder = Stretch(Rect("MatchResult", root));

            Image dim = Img("Panel", holder, new Color(0f, 0f, 0f, 0.75f), null, true);
            Stretch(dim.rectTransform);

            Image box = Img("Box", dim.transform, PanelColor, _uiSprite, false);
            Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 680f));

            Vector2 top = new Vector2(0.5f, 1f);
            Vector2 bottom = new Vector2(0.5f, 0f);

            TextMeshProUGUI title = Txt("Title", box.transform, "ZAFER!", 84f, Gold, TextAlignmentOptions.Center);
            Place(title.rectTransform, top, new Vector2(0f, -30f), new Vector2(780f, 110f));
            title.fontStyle = FontStyles.Bold;

            TextMeshProUGUI reward = Txt("RewardText", box.transform, "+0 Gümüş\n+0 XP", 40f, Color.white, TextAlignmentOptions.Center);
            Place(reward.rectTransform, top, new Vector2(0f, -160f), new Vector2(780f, 170f));

            TextMeshProUGUI extra = Txt("ExtraText", box.transform, string.Empty, 28f, new Color(1f, 0.75f, 0.45f), TextAlignmentOptions.Center);
            Place(extra.rectTransform, top, new Vector2(0f, -340f), new Vector2(780f, 110f));

            TextMeshProUGUI doubleLabel;
            Button doubleButton = Btn("DoubleRewardButton", box.transform, "Ödülü 2'ye Katla (Reklam İzle)", 32f, new Color(0.2f, 0.55f, 0.25f), out doubleLabel);
            Place((RectTransform)doubleButton.transform, bottom, new Vector2(0f, 130f), new Vector2(700f, 90f));

            TextMeshProUGUI continueLabel;
            Button continueButton = Btn("ContinueButton", box.transform, "DEVAM", 36f, AccentRed, out continueLabel);
            Place((RectTransform)continueButton.transform, bottom, new Vector2(0f, 26f), new Vector2(700f, 90f));

            MatchResultUI ui = holder.gameObject.AddComponent<MatchResultUI>();
            Set(ui, "rewards", refs.rewards);
            Set(ui, "duelManager", refs.duel);
            Set(ui, "panel", dim.gameObject);
            Set(ui, "titleText", title);
            Set(ui, "rewardText", reward);
            Set(ui, "extraText", extra);
            Set(ui, "doubleButton", doubleButton);
            Set(ui, "continueButton", continueButton);

            dim.gameObject.SetActive(false);
        }
    }
}

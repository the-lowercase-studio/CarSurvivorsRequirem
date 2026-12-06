using System;
using Assets.Scripts.HealthSystem;
using Assets.Scripts.Player;
using Assets.Scripts.PowerUps.Armor;
using Assets.Scripts.PowerUps.Config;
using Assets.Scripts.PowerUps.Constants;
using Assets.Scripts.PowerUps.Shield;
using Assets.Scripts.ReflexDI;
using Assets.Scripts.UI.DevConsole;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Editor.Tools
{
    public static class ArmorWiringTool
    {
        private const string HEALTH_BAR_CANVAS_PREFAB_PATH = "Assets/Prefabs/UI/HealthBarCanvas.prefab";
        private const string ARMOR_CONFIG_PATH = "Assets/ScriptableObjects/Collectibles/PowerUps/ArmorConfig.asset";
        private const string RUINED_BLOOD_CITY_SCENE_PATH = "Assets/Scenes/RuinedBloodCity.unity";

        [MenuItem("Tools/Armor/Wire Armor Power-Up")]
        public static void WireArmor()
        {
            ValidateHealthBarCanvasPrefab();
            WireRuinedBloodCityScene();
            AssetDatabase.SaveAssets();
            Debug.Log("Armor Power-Up wiring completed successfully.");
        }

        [MenuItem("Tools/Armor/Play From Boot")]
        public static void PlayFromBoot()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Boot.unity");
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Tools/Armor/Open Gameplay Scene")]
        public static void OpenGameplayScene()
        {
            EditorSceneManager.OpenScene(RUINED_BLOOD_CITY_SCENE_PATH);
        }

        private static void ValidateHealthBarCanvasPrefab()
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(HEALTH_BAR_CANVAS_PREFAB_PATH);
            if (root == null ||
                !root.TryGetComponent(out ArmorPlatesView armorPlatesView))
            {
                throw new InvalidOperationException("The authored HealthBarCanvas prefab requires an ArmorPlatesView.");
            }

            HealthBar healthBar = root.GetComponentInChildren<HealthBar>(true);
            if (healthBar == null)
            {
                throw new InvalidOperationException("The authored HealthBarCanvas prefab requires a HealthBar.");
            }

            using SerializedObject serializedHealthBar = new SerializedObject(healthBar);
            if (!HasSprite(serializedHealthBar, "_iconImage") || !HasSprite(serializedHealthBar, "_frameImage"))
            {
                throw new InvalidOperationException("The player health bar requires authored icon and frame tint targets.");
            }

            ValidateSliderFill(healthBar);
            using SerializedObject serializedPlates = new SerializedObject(armorPlatesView);
            SerializedProperty slots = serializedPlates.FindProperty("_plateViews");
            if (slots.arraySize != ArmorConstants.MAX_ARMOR_LEVEL)
            {
                throw new InvalidOperationException("The player health bar requires three authored armor socket views.");
            }

            ArmorPlateItemView[] views = new ArmorPlateItemView[slots.arraySize];
            for (int i = 0; i < views.Length; i++)
            {
                ArmorPlateItemView view = slots.GetArrayElementAtIndex(i).objectReferenceValue as ArmorPlateItemView;
                if (view == null || Array.IndexOf(views, view) >= 0)
                {
                    throw new InvalidOperationException($"Armor socket {i + 1} requires a distinct view.");
                }

                views[i] = view;
                ValidateSliderFill(view);
            }
        }

        private static bool HasSprite(SerializedObject view, string fieldName)
        {
            return view.FindProperty(fieldName).objectReferenceValue is Image image && image.sprite != null;
        }

        private static void ValidateSliderFill(Component view)
        {
            using SerializedObject serializedView = new SerializedObject(view);
            Image fill = serializedView.FindProperty("_fillImage").objectReferenceValue as Image;
            if (!view.TryGetComponent(out Slider slider) || fill == null || fill.sprite == null ||
                slider.fillRect != fill.rectTransform || fill.type != Image.Type.Filled ||
                fill.fillMethod != Image.FillMethod.Horizontal)
            {
                throw new InvalidOperationException($"{view.name} requires a Slider wired to a horizontal fill sprite.");
            }
        }

        public static void WireRuinedBloodCityScene()
        {
            var scene = EditorSceneManager.OpenScene(RUINED_BLOOD_CITY_SCENE_PATH, OpenSceneMode.Single);

            BubbleShieldService bubbleShieldService = UnityEngine.Object.FindAnyObjectByType<BubbleShieldService>();
            ArmorService armorService = UnityEngine.Object.FindAnyObjectByType<ArmorService>();
            if (armorService == null)
            {
                GameObject asGo = new GameObject("ArmorService");
                armorService = asGo.AddComponent<ArmorService>();

                if (bubbleShieldService != null)
                {
                    asGo.transform.SetParent(bubbleShieldService.transform.parent, false);
                    asGo.transform.SetSiblingIndex(bubbleShieldService.transform.GetSiblingIndex() + 1);
                }
            }

            ArmorConfigSO configAsset = AssetDatabase.LoadAssetAtPath<ArmorConfigSO>(ARMOR_CONFIG_PATH);
            if (configAsset == null)
            {
                throw new InvalidOperationException($"ArmorConfig asset not found at {ARMOR_CONFIG_PATH}");
            }

            PlayerManager player = UnityEngine.Object.FindAnyObjectByType<PlayerManager>();
            if (player == null)
            {
                throw new InvalidOperationException("PlayerManager not found in RuinedBloodCity scene.");
            }

            ArmorPlatesView platesView = player.GetComponentInChildren<ArmorPlatesView>(true);
            if (platesView == null)
            {
                throw new InvalidOperationException("ArmorPlatesView not found in player children in RuinedBloodCity scene.");
            }

            SerializedObject asSo = new SerializedObject(armorService);
            asSo.FindProperty("_config").objectReferenceValue = configAsset;
            asSo.FindProperty("_armorPlatesView").objectReferenceValue = platesView;
            asSo.ApplyModifiedPropertiesWithoutUndo();

            DefaultGameplaySceneInstaller installer = UnityEngine.Object.FindAnyObjectByType<DefaultGameplaySceneInstaller>();
            if (installer == null)
            {
                throw new InvalidOperationException("DefaultGameplaySceneInstaller not found in RuinedBloodCity scene.");
            }

            SerializedObject instSo = new SerializedObject(installer);
            instSo.FindProperty("_armorService").objectReferenceValue = armorService;
            instSo.ApplyModifiedPropertiesWithoutUndo();

            GameplayDevCommandsRegistrar devCommands = UnityEngine.Object.FindAnyObjectByType<GameplayDevCommandsRegistrar>();
            if (devCommands != null)
            {
                GameObject armorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Collectibles/Armor.prefab");
                SerializedObject devSo = new SerializedObject(devCommands);
                devSo.FindProperty("_armorPrefab").objectReferenceValue = armorPrefab;
                devSo.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}

using System;
using System.Linq;
using StepIK.Sandbox;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StepIK.Editor
{
    public static partial class StepIKSandboxBuilder
    {
        private const string MinigamePath = "Assets/Scenes/Minigame.unity";

        [MenuItem("Tools/STEP-IK/Build Coin Minigame")]
        public static void BuildMinigame()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play mode before building the coin minigame.");
            var studio = SceneManager.GetActiveScene();
            var sandbox = studio.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<StepIKSandbox>(true)).FirstOrDefault();
            if (!sandbox || !sandbox.template || string.IsNullOrEmpty(studio.path))
                throw new InvalidOperationException("Open a saved STEP-IK Studio scene or a generated sandbox first.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MinigamePath))
            {
                RegisterDemoScenes(studio.path);
                return;
            }
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!AssetDatabase.IsValidFolder("Assets/StepIKGenerated")) AssetDatabase.CreateFolder("Assets", "StepIKGenerated");
            if (!AssetDatabase.IsValidFolder("Assets/StepIKGenerated/CoinCourse")) AssetDatabase.CreateFolder("Assets/StepIKGenerated", "CoinCourse");

            string savedFolder = folder;
            var savedFont = font;
            var savedSurface = roundedSurface;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                folder = "Assets/StepIKGenerated/CoinCourse";
                font = sandbox.noteLabel.font;
                roundedSurface = sandbox.matrixButton.GetComponent<Image>().sprite;
                var player = UnityEngine.Object.Instantiate(sandbox.template.gameObject);
                player.name = "Minigame Player";
                player.transform.SetPositionAndRotation(new Vector3(0f, 0f, 0.35f), Quaternion.identity);
                UnityEngine.Object.DestroyImmediate(player.GetComponent<StepIKController>());
                player.SetActive(true);
                var course = new GameObject("Coin Course");
                var surface = Material("Treads", new Color(0.51f, 0.57f, 0.58f));
                var trim = Material("Tread edges", new Color(0.07f, 0.3f, 0.32f));
                var baseMaterial = Material("Course base", new Color(0.10f, 0.15f, 0.21f));
                var gold = Material("Coin gold", new Color(1f, 0.63f, 0.08f));
                var mint = Material("Coin face", new Color(1f, 0.86f, 0.27f));
                Box("Island", course.transform, new Vector3(0f, -0.53f, 6.5f), new Vector3(10.4f, 0.4f, 19f), baseMaterial, false);
                for (int step = -3; step < 32; step++)
                {
                    float z = step * 0.5f + 0.25f;
                    float height = SandboxTerrain.HeightAt(2, 0f, z);
                    Box("Tread " + step, course.transform, new Vector3(0f, (height - 0.3f) * 0.5f, z),
                        new Vector3(8f, height + 0.3f, 0.5f), surface, true);
                    foreach (float edge in new[] { -3.8f, 3.8f })
                        Box("Path edge", course.transform, new Vector3(edge, height + 0.02f, z), new Vector3(0.16f, 0.045f, 0.5f), trim, false);
                }
                var positions = new[] { 1.3f, 2.6f, 3.7f, 4.7f, 5.7f, 7.1f, 9.4f, 10.8f, 12.2f, 13.8f };
                var coins = new Transform[positions.Length];
                for (int index = 0; index < coins.Length; index++)
                {
                    float z = positions[index];
                    var token = new GameObject($"Coin {index + 1}").transform;
                    token.SetParent(course.transform, false);
                    token.position = new Vector3(index % 2 == 0 ? -0.12f : 0.12f, SandboxTerrain.StairRootHeight(z) + 0.56f, z);
                    CoinDisc(token, gold, 0.31f, 0.037f);
                    CoinDisc(token, mint, 0.216f, 0.043f);
                    coins[index] = token;
                }

                BuildLighting();
                var camera = BuildCamera();
                camera.backgroundColor = new Color(0.15f, 0.24f, 0.35f);
                var canvas = new GameObject("Coin HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = canvas.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1440f, 810f);
                scaler.matchWidthOrHeight = 0.5f;
                var header = Panel("Goal", canvas.transform, new Vector2(0f, 0.88f), new Vector2(1f, 1f));
                var score = Text("Coin count", header, "COIN COURSE", 25f, new Color(1f, 0.85f, 0.43f));
                Fill(score.rectTransform, 8f);
                score.alignment = TextAlignmentOptions.Center;
                var footer = Panel("Controls", canvas.transform, Vector2.zero, new Vector2(1f, 0.16f));
                var instructions = Text("Instructions", footer, "", 20f, Color.white);
                Fill(instructions.rectTransform, 8f);
                instructions.alignment = TextAlignmentOptions.Center;
                var driver = new GameObject("Minigame Controller").AddComponent<MinigameController>();
                driver.Configure(player.GetComponent<Animator>(), player.GetComponent<CrowdProfile>(), camera, coins,
                    score, instructions, studio.name);
                if (!EditorSceneManager.SaveScene(scene, MinigamePath))
                    throw new InvalidOperationException("Could not save the coin minigame.");
                RegisterDemoScenes(studio.path);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                folder = savedFolder;
                font = savedFont;
                roundedSurface = savedSurface;
                SceneManager.SetActiveScene(studio);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void RegisterDemoScenes(string studioPath)
        {
            var scenes = EditorBuildSettings.scenes.Where(entry => entry.path != studioPath && entry.path != MinigamePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(studioPath, true),
                new EditorBuildSettingsScene(MinigamePath, true) }.Concat(scenes).ToArray();
        }

        private static void CoinDisc(Transform parent, Material material, float diameter, float halfDepth)
        {
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.transform.SetParent(parent, false);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            disc.transform.localScale = new Vector3(diameter, halfDepth, diameter);
            disc.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.layer = 2;
        }
    }
}

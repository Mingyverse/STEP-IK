using System;
using System.Collections.Generic;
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
        public static void BuildMinigame() => BuildMinigame(false);

        public static void BuildMinigame(bool rebuild)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play mode before building the coin minigame.");
            var studio = SceneManager.GetActiveScene();
            var sandbox = studio.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<StepIKSandbox>(true)).FirstOrDefault();
            if (!sandbox || !sandbox.template || string.IsNullOrEmpty(studio.path))
                throw new InvalidOperationException("Open a saved STEP-IK Studio scene or a generated sandbox first.");
            if (!rebuild && AssetDatabase.LoadAssetAtPath<SceneAsset>(MinigamePath))
            {
                RegisterDemoScenes(studio.path);
                return;
            }
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!AssetDatabase.IsValidFolder("Assets/StepIKGenerated")) AssetDatabase.CreateFolder("Assets", "StepIKGenerated");
            string generatedFolder = AssetDatabase.GenerateUniqueAssetPath("Assets/StepIKGenerated/WoodlandCourse");
            AssetDatabase.CreateFolder("Assets/StepIKGenerated", System.IO.Path.GetFileName(generatedFolder));

            string savedFolder = folder;
            var savedFont = font;
            var savedSurface = roundedSurface;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                folder = generatedFolder;
                font = sandbox.noteLabel.font;
                roundedSurface = sandbox.matrixButton.GetComponent<Image>().sprite;
                var player = UnityEngine.Object.Instantiate(sandbox.template.gameObject);
                player.name = "Minigame Player";
                player.transform.SetPositionAndRotation(new Vector3(0f, SandboxTerrain.CoinCourseHeight(0f, 0.35f), 0.35f), Quaternion.identity);
                UnityEngine.Object.DestroyImmediate(player.GetComponent<StepIKController>());
                player.SetActive(true);
                var course = new GameObject("Coin Course");
                var grass = Material("Meadow grass", new Color(0.27f, 0.43f, 0.24f));
                var path = Material("Trail soil", new Color(0.58f, 0.46f, 0.29f));
                var wood = Material("Lodge wood", new Color(0.34f, 0.20f, 0.11f));
                var roof = Material("Lodge roofing", new Color(0.28f, 0.28f, 0.24f));
                var leaves = Material("Pine canopy", new Color(0.13f, 0.36f, 0.27f));
                var stone = Material("Boulders", new Color(0.36f, 0.39f, 0.36f));
                var gold = Material("Coin gold", new Color(1f, 0.63f, 0.08f));
                var mint = Material("Coin face", new Color(1f, 0.86f, 0.27f));
                BuildWoodlandSurface(course.transform, grass, path);
                BuildLodge(course.transform, wood, roof);
                BuildWoodlandProps(course.transform, wood, leaves, stone);
                var positions = new List<Vector2>();
                foreach (float z in new[] { 1.8f, 3.5f, 5.2f, 7.2f, 9.4f, 11.8f, 14.1f, 16.3f, 18.3f, 20.9f })
                    positions.Add(new Vector2(SandboxTerrain.CoinTrailX(z), z));
                positions.AddRange(new[] { new Vector2(2.7f, 22.6f), new Vector2(5.5f, 23.6f),
                    new Vector2(5.1f, 25.6f), new Vector2(6.2f, 27.2f), new Vector2(4.8f, 28.6f),
                    new Vector2(2.5f, 31.5f), new Vector2(0.2f, 34f), new Vector2(-1.4f, 36f) });
                var coins = new Transform[positions.Count];
                for (int index = 0; index < coins.Length; index++)
                {
                    float x = positions[index].x, z = positions[index].y;
                    var token = new GameObject($"Coin {index + 1}").transform;
                    token.SetParent(course.transform, false);
                    token.position = new Vector3(x, SandboxTerrain.CoinCourseRootHeight(x, z) + 0.56f, z);
                    CoinDisc(token, gold, 0.31f, 0.037f);
                    CoinDisc(token, mint, 0.216f, 0.043f);
                    coins[index] = token;
                }

                BuildLighting();
                var camera = BuildCamera();
                camera.backgroundColor = new Color(0.48f, 0.68f, 0.77f);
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

        private static void BuildWoodlandSurface(Transform parent, Material grass, Material path)
        {
            // Extend the scenery beyond the walking bounds so the camera never immediately sees an edge.
            const int nx = 88, nz = 122;
            const float size = 0.5f;
            var points = new Vector3[(nx + 1) * (nz + 1)];
            var grassFaces = new List<int>();
            var trailFaces = new List<int>();
            for (int j = 0; j <= nz; j++)
            for (int i = 0; i <= nx; i++)
            {
                float x = i * size - 22f, z = j * size - 9f;
                int a = j * (nx + 1) + i;
                points[a] = new Vector3(x, SandboxTerrain.CoinCourseHeight(x, z), z);
                if (i == nx || j == nz) continue;
                var faces = Mathf.Abs(x + size * 0.5f - SandboxTerrain.CoinTrailX(z)) <= 1.35f ? trailFaces : grassFaces;
                int b = a + nx + 1;
                faces.Add(a); faces.Add(b); faces.Add(a + 1);
                faces.Add(a + 1); faces.Add(b); faces.Add(b + 1);
            }
            var mesh = new Mesh { name = "Woodland ground", vertices = points, subMeshCount = 2 };
            mesh.SetTriangles(grassFaces, 0);
            mesh.SetTriangles(trailFaces, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, folder + "/Woodland ground.asset");
            var ground = new GameObject("Woodland ground", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            ground.transform.SetParent(parent, false);
            ground.GetComponent<MeshFilter>().sharedMesh = mesh;
            ground.GetComponent<MeshRenderer>().sharedMaterials = new[] { grass, path };
            ground.GetComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static void BuildLodge(Transform parent, Material wood, Material roof)
        {
            var lodge = new GameObject("Open trail lodge").transform;
            lodge.SetParent(parent, false);
            lodge.localPosition = new Vector3(5.5f, 0.65f, 26f);
            // Separate the visible deck from the flat grass. Its top is also walkable for the foot probes.
            Box("Floor", lodge, new Vector3(0f, SandboxTerrain.LodgeDeckTop - 0.65f - 0.10f, 0f),
                new Vector3(5.9f, 0.20f, 5.6f), wood, true);
            foreach (float x in new[] { -2.7f, 2.7f })
            foreach (float z in new[] { -2.5f, 2.5f })
                ObstacleBox("Timber post", lodge, new Vector3(x, 1.9f, z), new Vector3(0.23f, 3.8f, 0.23f), wood);
            foreach (float side in new[] { -1f, 1f })
            {
                var panel = Box("Roof slope", lodge, new Vector3(side * 1.59f, 4.32f, 0f),
                    new Vector3(3.52f, 0.19f, 6.2f), roof, false);
                panel.transform.localRotation = Quaternion.Euler(0f, 0f, -side * 19f);
            }
            ObstacleBox("Back bench", lodge, new Vector3(1.5f, 0.26f, 2.45f), new Vector3(1.6f, 0.24f, 0.45f), wood);
        }

        private static GameObject ObstacleBox(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var prop = Box(name, parent, position, scale, material, true);
            prop.layer = MinigameController.ObstacleLayer;
            return prop;
        }

        private static void BuildWoodlandProps(Transform parent, Material wood, Material leaves, Material stone)
        {
            var rng = new System.Random(402);
            for (int i = 0; i < 36; i++)
            {
                float z = i * 1.15f - 1f;
                float x = (i % 2 == 0 ? -1f : 1f) * (7.3f + (float)rng.NextDouble() * 7.8f);
                if (x > 0f && z > 21f && z < 30f) continue;
                float y = SandboxTerrain.CoinCourseHeight(x, z), scale = 0.8f + (float)rng.NextDouble() * 0.65f;
                ObstacleBox("Pine trunk", parent, new Vector3(x, y + 0.8f * scale, z), new Vector3(0.25f, 1.6f, 0.25f) * scale, wood);
                for (int tier = 0; tier < 3; tier++)
                    SceneryPrimitive(PrimitiveType.Cylinder, "Pine canopy", parent, new Vector3(x, y + (1.55f + tier * 0.48f) * scale, z),
                        new Vector3(2.1f - tier * 0.46f, 0.29f, 2.1f - tier * 0.46f) * scale, leaves);
                float rockX = x * 0.62f;
                if (rockX > 0f && z > 20f && z < 32f) continue;
                float rockY = SandboxTerrain.CoinCourseHeight(rockX, z + 0.6f);
                SceneryPrimitive(PrimitiveType.Sphere, "Trail boulder", parent, new Vector3(rockX, rockY + 0.13f, z + 0.6f),
                    new Vector3(1f, 0.48f, 0.64f) * scale, stone, solid: true);
            }
        }

        private static void SceneryPrimitive(PrimitiveType shape, string label, Transform parent,
            Vector3 position, Vector3 scale, Material material, bool solid = false)
        {
            var prop = GameObject.CreatePrimitive(shape);
            prop.name = label;
            prop.transform.SetParent(parent, false);
            prop.transform.localPosition = position;
            prop.transform.localScale = scale;
            prop.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(prop.GetComponent<Collider>());
            prop.layer = MinigameController.ObstacleLayer;
            if (solid)
            {
                var collider = prop.AddComponent<MeshCollider>();
                collider.sharedMesh = prop.GetComponent<MeshFilter>().sharedMesh;
                collider.convex = true;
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

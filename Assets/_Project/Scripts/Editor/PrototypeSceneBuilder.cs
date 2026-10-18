using System.Linq;
using BlockLeague.Data;
using BlockLeague.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace BlockLeague.Editor
{
    /// <summary>Generates the prototype Main scene from code so it stays reproducible and reviewable.</summary>
    public static class PrototypeSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Main.unity";
        private const int GlobalLightType = 4; // Light2D.LightType.Global

        [MenuItem("Block League/Build Prototype Scene")]
        public static void Build()
        {
            var mode = AssetDatabase.LoadAssetAtPath<ModeDefinition>("Assets/_Project/Data/Modes/AllStar.asset");
            var config = AssetDatabase.LoadAssetAtPath<GameConfigAsset>("Assets/_Project/Data/GameConfig.asset");
            if (mode == null || config == null)
            {
                DefaultDataBuilder.Build();
                mode = AssetDatabase.LoadAssetAtPath<ModeDefinition>("Assets/_Project/Data/Modes/AllStar.asset");
                config = AssetDatabase.LoadAssetAtPath<GameConfigAsset>("Assets/_Project/Data/GameConfig.asset");
            }

            System.IO.Directory.CreateDirectory("Assets/_Project/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 8f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(0x0B, 0x12, 0x1C, 0xFF);
            cameraGo.transform.position = new Vector3(0f, 2.5f, -10f);
            cameraGo.AddComponent<UniversalAdditionalCameraData>();

            var lightGo = new GameObject("Global Light 2D");
            var light = lightGo.AddComponent<Light2D>();
            var so = new SerializedObject(light);
            so.FindProperty("m_LightType").intValue = GlobalLightType;
            so.ApplyModifiedPropertiesWithoutUndo();

            var boardGo = new GameObject("Board");
            boardGo.transform.position = new Vector3(-mode.width / 2f, 0f, 0f);
            var boardView = boardGo.AddComponent<BoardView>();

            var trayGo = new GameObject("Tray");
            trayGo.transform.position = new Vector3(0f, -2.5f, 0f);
            var trayView = trayGo.AddComponent<TrayView>();

            var gameGo = new GameObject("Game");
            var drag = gameGo.AddComponent<DragController>();
            var game = gameGo.AddComponent<GameController>();

            var canvasGo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;

            game.mode = mode;
            game.config = config;
            game.worldCamera = camera;
            game.boardView = boardView;
            game.trayView = trayView;
            game.dragController = drag;
            game.scoreText = NewText(canvasGo.transform, "Score", new Vector2(0.5f, 1f), new Vector2(0f, -140f), 96);
            game.comboText = NewText(canvasGo.transform, "Combo", new Vector2(0.5f, 1f), new Vector2(0f, -250f), 56);
            game.coinsText = NewText(canvasGo.transform, "Coins", new Vector2(0f, 1f), new Vector2(260f, -60f), 44);
            game.coinsText.rectTransform.sizeDelta = new Vector2(440f, 120f);
            game.coinsText.alignment = TextAnchor.MiddleLeft;
            game.celebrationText = NewText(canvasGo.transform, "Celebration", new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), 120);
            game.gameOverText = NewText(canvasGo.transform, "GameOver", new Vector2(0.5f, 0.5f), Vector2.zero, 90);

            drag.worldCamera = camera;
            drag.game = game;
            drag.boardView = boardView;
            drag.trayView = trayView;

            EditorSceneManager.SaveScene(scene, ScenePath);

            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("Block League prototype scene built.");
        }

        private static Text NewText(Transform parent, string name, Vector2 anchor, Vector2 position, int size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(1000f, size * 2.6f);

            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = string.Empty;
            return text;
        }
    }
}

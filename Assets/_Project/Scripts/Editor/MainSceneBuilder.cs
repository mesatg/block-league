using System.Linq;
using BlockLeague.Data;
using BlockLeague.Game;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace BlockLeague.Editor
{
    /// <summary>Generates the Main scene from code so it stays reproducible and reviewable.</summary>
    public static class MainSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Main.unity";
        private const int GlobalLightType = 4; // Light2D.LightType.Global

        [MenuItem("Block League/Build Main Scene")]
        public static void Build()
        {
            var mode = AssetDatabase.LoadAssetAtPath<ModeDefinition>("Assets/_Project/Data/Modes/AllStar.asset");
            var config = AssetDatabase.LoadAssetAtPath<GameConfigAsset>("Assets/_Project/Data/GameConfig.asset");
            var platform = AssetDatabase.LoadAssetAtPath<PlatformConfig>("Assets/_Project/Data/PlatformConfig.asset");
            if (mode == null || config == null || platform == null)
            {
                DefaultDataBuilder.Build();
                mode = AssetDatabase.LoadAssetAtPath<ModeDefinition>("Assets/_Project/Data/Modes/AllStar.asset");
                config = AssetDatabase.LoadAssetAtPath<GameConfigAsset>("Assets/_Project/Data/GameConfig.asset");
                platform = AssetDatabase.LoadAssetAtPath<PlatformConfig>("Assets/_Project/Data/PlatformConfig.asset");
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
            cameraGo.AddComponent<AudioListener>(); // the only listener: without one nothing is audible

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

            game.mode = mode;
            game.config = config;
            game.worldCamera = camera;
            game.boardView = boardView;
            game.trayView = trayView;
            game.dragController = drag;
            var art = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/_Project/Art/ArtLibrary.asset");
            game.art = art;

            var app = new GameObject("App").AddComponent<BlockLeague.UI.AppRoot>();
            app.game = game;
            app.platform = platform;
            app.art = art;
            app.sounds = AssetDatabase.LoadAssetAtPath<SoundLibrary>("Assets/_Project/Audio/SoundLibrary.asset");
            app.feelConfig = AssetDatabase.LoadAssetAtPath<FeelConfigAsset>("Assets/_Project/Data/FeelConfig.asset");
            app.titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetBuilder.TitleAssetPath);
            app.bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetBuilder.BodyAssetPath);
            app.wordmark = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Brand/dreamninja-wordmark-light-1024.png");
            app.splashWordmark = AssetDatabase.LoadAssetAtPath<Sprite>(SplashWordmarkBuilder.OutputPath);

            drag.worldCamera = camera;
            drag.game = game;
            drag.boardView = boardView;
            drag.trayView = trayView;

            EditorSceneManager.SaveScene(scene, ScenePath);

            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("Block League main scene built.");
        }
    }
}

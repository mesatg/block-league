using System.IO;
using BlockLeague.Art;
using BlockLeague.Data;
using UnityEditor;
using UnityEngine;

namespace BlockLeague.Editor
{
    /// <summary>Creates (or refreshes) the v1 sport, mode and config assets.</summary>
    public static class DefaultDataBuilder
    {
        private const string Root = "Assets/_Project/Data";

        private static readonly (string id, string name, string celebration)[] Sports =
        {
            ("football", "Football", "GOAL!"),
            ("basketball", "Basketball", "SWISH!"),
            ("tennis", "Tennis", "ACE!"),
            ("volleyball", "Volleyball", "SPIKE!"),
            ("baseball", "Baseball", "HOME RUN!"),
        };

        [MenuItem("Block League/Build Default Data")]
        public static void Build()
        {
            Directory.CreateDirectory($"{Root}/Sports");
            Directory.CreateDirectory($"{Root}/Modes");

            var sports = new SportDefinition[Sports.Length];
            for (int i = 0; i < Sports.Length; i++)
            {
                var (id, name, celebration) = Sports[i];
                var sport = LoadOrCreate<SportDefinition>($"{Root}/Sports/{name}.asset");
                sport.id = id;
                sport.displayName = name;
                var body = Palette.Sports[i];
                sport.color = new Color32(body.R, body.G, body.B, 255);
                sport.celebration = celebration;
                EditorUtility.SetDirty(sport);
                sports[i] = sport;
            }

            var mode = LoadOrCreate<ModeDefinition>($"{Root}/Modes/AllStar.asset");
            mode.id = "allstar";
            mode.displayName = "All-Star";
            mode.sports = sports;
            mode.width = 8;
            mode.height = 8;
            EditorUtility.SetDirty(mode);

            LoadOrCreate<GameConfigAsset>($"{Root}/GameConfig.asset");
            LoadOrCreate<FeelConfigAsset>($"{Root}/FeelConfig.asset");
            LoadOrCreate<PlatformConfig>($"{Root}/PlatformConfig.asset");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Block League default data built.");
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}

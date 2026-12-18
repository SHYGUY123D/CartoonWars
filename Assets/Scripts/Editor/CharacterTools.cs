using System.IO;
using System.Linq;
using InklineSiege.Battle;
using InklineSiege.Core;
using InklineSiege.Tools;
using InklineSiege.Units;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace InklineSiege.EditorTools
{
    /// Menu: Inkline Siege > Characters.
    /// - Make Character Files: saves each unit's code-drawn stick figure as an editable prefab in GameData/Characters
    ///   and links it to the unit (UnitDefinition.look). Units that already have a file are skipped.
    /// - Open Character Viewer: opens (and makes, if needed) the scene that shows all characters animating.
    public static class CharacterTools
    {
        const string UnitsFolder = "Assets/GameData/Units";
        const string CharFolder = "Assets/GameData/Characters";
        const string ShapeFolder = "Assets/Art/Shapes";
        const string ViewerScene = "Assets/Scenes/CharacterViewer.unity";

        [MenuItem("Inkline Siege/Characters/Make Character Files")]
        public static void MakeCharacterFiles()
        {
            var square = ShapeSprite("Square", Shapes.Square);
            var circle = ShapeSprite("Circle", Shapes.Circle);
            Directory.CreateDirectory(CharFolder);
            var settings = Settings();
            Color body = settings != null ? settings.inkBodyColor : Color.black;

            int made = 0;
            foreach (var def in AllUnits())
            {
                if (def.look != null) continue;
                var temp = new GameObject("temp");
                var rig = UnitRig.Build(temp.transform, def, body, 1);
                rig.PoseRest();
                var art = rig.Art;
                art.SetParent(null, false);
                art.localScale = Vector3.one;
                art.localPosition = Vector3.zero;
                art.name = def.name;

                int n = 0;
                foreach (var sr in art.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    sr.sprite = sr.sprite == Shapes.Circle ? circle : square;
                    if (sr.name == "Part") sr.name = "Part " + (++n);
                    if (Same(sr.color, body)) sr.gameObject.AddComponent<TeamTint>();
                }

                string path = $"{CharFolder}/{def.name}.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(art.gameObject, path);
                Object.DestroyImmediate(art.gameObject);
                Object.DestroyImmediate(temp);
                def.look = prefab;
                EditorUtility.SetDirty(def);
                made++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[CharacterTools] Made {made} character file(s) in {CharFolder}.");
        }

        [MenuItem("Inkline Siege/Characters/Open Character Viewer")]
        public static void OpenViewer()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ViewerScene)) { EditorSceneManager.OpenScene(ViewerScene, OpenSceneMode.Single); return; }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 2f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.96f, 0.94f, 0.88f);
            camGo.transform.position = new Vector3(0, 1, -10);

            var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;

            var viewer = new GameObject("Character Viewer").AddComponent<CharacterViewer>();
            viewer.units = AllUnits().ToList();
            viewer.settings = Settings();

            EditorSceneManager.SaveScene(scene, ViewerScene);
        }

        static UnitDefinition[] AllUnits() =>
            AssetDatabase.FindAssets("t:UnitDefinition", new[] { UnitsFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<UnitDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(d => d != null).OrderBy(d => d.slotOrder).ToArray();

        static BattleSettings Settings() =>
            AssetDatabase.FindAssets("t:BattleSettings").Select(g => AssetDatabase.LoadAssetAtPath<BattleSettings>(AssetDatabase.GUIDToAssetPath(g)))
                .FirstOrDefault();

        static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.01f;

        /// Saves a code-made shape as a PNG sprite asset (1 x 1 unit) so prefabs can keep it.
        static Sprite ShapeSprite(string name, Sprite source)
        {
            string path = $"{ShapeFolder}/{name}.png";
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(ShapeFolder);
                File.WriteAllBytes(path, source.texture.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = source.texture.width;
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}

#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Web-only diet for the browser build. Alphabet Rush ships every one of its 30-odd level prefabs
/// (about a third of the whole build); the reel and the menu only ever open a handful. For a WebGL
/// build the level list points every unused slot at a level that is kept, so indices still resolve
/// and the unused prefabs drop out of the build. The asset is restored right after the build.
public static class WebTrim
{
    const string Holder = "Assets/Games/Alphabet/Resources/Gameplay/LevelData/Levels.asset";
    // 16 is the reel's level; 0 and 1 are where a fresh player starts. Later slots replay level 16.
    static readonly int[] Keep = { 0, 1, 16 };
    const int KeepBonus = 0;

    static readonly List<(string prop, int index, Object value)> _saved = new();
    // Every level's data asset sits in a Resources folder, and Unity ships everything in Resources.
    // The unused ones are parked outside it for the build (a move keeps their GUIDs) and moved back after.
    const string Park = "Assets/Games/Alphabet/WebTrimParked";
    static readonly List<(string from, string to)> _moved = new();

    static int Map(int i) => System.Array.IndexOf(Keep, i) >= 0 ? i : i >= 16 ? 16 : i % 2;

    public static void Apply()
    {
        _saved.Clear();
        var holder = AssetDatabase.LoadMainAssetAtPath(Holder);
        if (!holder) { Debug.LogWarning("[WebTrim] Alphabet level list not found"); return; }
        var so = new SerializedObject(holder);
        Remap(so.FindProperty("levelsList"), "levelsList", Map);
        Remap(so.FindProperty("bonusLevels"), "bonusLevels", _ => KeepBonus);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(holder);
        AssetDatabase.SaveAssets();

        var stillUsed = new HashSet<Object>();
        foreach (var name in new[] { "levelsList", "bonusLevels" })
        {
            var list = so.FindProperty(name);
            for (int i = 0; i < list.arraySize; i++) stillUsed.Add(list.GetArrayElementAtIndex(i).objectReferenceValue);
        }
        _moved.Clear();
        // Park every level data asset the remapped lists no longer use (some, like extra bonus levels,
        // were never in the lists at all but still ship because they sit in Resources).
        var folder = System.IO.Path.GetDirectoryName(Holder).Replace('\\', '/');
        foreach (var g in AssetDatabase.FindAssets("", new[] { folder }))
        {
            var from = AssetDatabase.GUIDToAssetPath(g);
            if (from == Holder || AssetDatabase.IsValidFolder(from)) continue;
            var value = AssetDatabase.LoadMainAssetAtPath(from);
            if (!value || stillUsed.Contains(value)) continue;
            if (string.IsNullOrEmpty(from) || _moved.Exists(m => m.from == from)) continue;
            if (!AssetDatabase.IsValidFolder(Park)) AssetDatabase.CreateFolder("Assets/Games/Alphabet", "WebTrimParked");
            var to = Park + "/" + System.IO.Path.GetFileName(from);
            var err = AssetDatabase.MoveAsset(from, to);
            if (string.IsNullOrEmpty(err)) _moved.Add((from, to)); else Debug.LogWarning($"[WebTrim] could not park {from}: {err}");
        }
        Debug.Log($"[WebTrim] Alphabet levels remapped for the web: {_saved.Count} slots point at kept levels, {_moved.Count} level assets parked outside Resources");
    }

    public static void Restore()
    {
        foreach (var (from, to) in _moved)
        {
            var err = AssetDatabase.MoveAsset(to, from);
            if (!string.IsNullOrEmpty(err)) Debug.LogError($"[WebTrim] could not move {to} back to {from}: {err}");
        }
        if (_moved.Count > 0 && AssetDatabase.IsValidFolder(Park) && AssetDatabase.FindAssets("", new[] { Park }).Length == 0)
            AssetDatabase.DeleteAsset(Park);
        _moved.Clear();
        if (_saved.Count == 0) return;
        var holder = AssetDatabase.LoadMainAssetAtPath(Holder);
        var so = new SerializedObject(holder);
        foreach (var (prop, index, value) in _saved)
            so.FindProperty(prop).GetArrayElementAtIndex(index).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(holder);
        AssetDatabase.SaveAssets();
        _saved.Clear();
        Debug.Log("[WebTrim] Alphabet level list restored");
    }

    static void Remap(SerializedProperty list, string name, System.Func<int, int> map)
    {
        if (list == null || !list.isArray) return;
        var originals = new Object[list.arraySize];
        for (int i = 0; i < originals.Length; i++) originals[i] = list.GetArrayElementAtIndex(i).objectReferenceValue;
        for (int i = 0; i < originals.Length; i++)
        {
            int j = Mathf.Clamp(map(i), 0, originals.Length - 1);
            if (j == i) continue;
            _saved.Add((name, i, originals[i]));
            list.GetArrayElementAtIndex(i).objectReferenceValue = originals[j];
        }
    }

    /// Web-only texture settings: a WebGL platform override on each texture, capped at 512 px and
    /// crunch-compressed. The Windows build never reads these overrides, so it keeps full-size art.
    /// Crunched DXT is far smaller over the wire and still decodes to the same GPU format.
    public static void CrunchForWeb(int maxSize, int quality)
    {
        var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Games", "Assets/Shared", "Assets/GamesSoup" });
        int changed = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var g in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) continue;
                var type = ti.textureType;
                if (type == TextureImporterType.Lightmap || type == TextureImporterType.DirectionalLightmap ||
                    type == TextureImporterType.Shadowmask || type == TextureImporterType.NormalMap ||
                    type == TextureImporterType.Cursor || type == TextureImporterType.SingleChannel) continue;
                if (path.EndsWith(".exr", System.StringComparison.OrdinalIgnoreCase) || path.EndsWith(".hdr", System.StringComparison.OrdinalIgnoreCase)) continue;
                var web = ti.GetPlatformTextureSettings("WebGL");
                var fmt = ti.DoesSourceTextureHaveAlpha() ? TextureImporterFormat.DXT5Crunched : TextureImporterFormat.DXT1Crunched;
                int size = Mathf.Min(maxSize, ti.maxTextureSize);
                if (web.overridden && web.format == fmt && web.maxTextureSize == size && web.compressionQuality == quality) continue;
                web.overridden = true;
                web.maxTextureSize = size;
                web.format = fmt;
                web.crunchedCompression = true;
                web.compressionQuality = quality;
                ti.SetPlatformTextureSettings(web);
                ti.SaveAndReimport();
                changed++;
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.SaveAssets();
        Debug.Log($"[WebTrim] web texture overrides: {changed} of {guids.Length} textures set to {maxSize} px crunched (q{quality})");
    }

    static readonly List<(string path, ModelImporterMeshCompression was)> _meshes = new();

    /// Web-only mesh compression: quantize vertex data of every model the games use, restored after the build.
    public static void CompressMeshesForWeb(ModelImporterMeshCompression level)
    {
        _meshes.Clear();
        var guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Games", "Assets/Shared" });
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var g in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                if (AssetImporter.GetAtPath(path) is not ModelImporter mi || mi.meshCompression >= level) continue;
                _meshes.Add((path, mi.meshCompression));
                mi.meshCompression = level;
                mi.SaveAndReimport();
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        Debug.Log($"[WebTrim] mesh compression {level} on {_meshes.Count} of {guids.Length} models for the web");
    }

    public static void RestoreMeshes()
    {
        if (_meshes.Count == 0) return;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var (path, was) in _meshes)
                if (AssetImporter.GetAtPath(path) is ModelImporter mi) { mi.meshCompression = was; mi.SaveAndReimport(); }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        Debug.Log($"[WebTrim] mesh compression restored on {_meshes.Count} models");
        _meshes.Clear();
    }

    /// The scene's own Levels component also lists every level prefab, only to count them.
    /// In a web build, keep one entry (the count must stay above zero).
    sealed class TrimScene : IProcessSceneWithReport
    {
        public int callbackOrder => 0;
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || report.summary.platform != BuildTarget.WebGL) return;
            if (!scene.path.StartsWith("Assets/Games/Alphabet/")) return;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!mb || mb.GetType().Name != "Levels") continue;
                    var so = new SerializedObject(mb);
                    var list = so.FindProperty("levels");
                    if (list == null || list.arraySize <= 1) continue;
                    // Keep the reel's level so whatever reads it still finds a real prefab.
                    var keep = list.GetArrayElementAtIndex(Mathf.Min(16, list.arraySize - 1)).objectReferenceValue;
                    list.arraySize = 1;
                    list.GetArrayElementAtIndex(0).objectReferenceValue = keep;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    Debug.Log($"[WebTrim] {scene.name}: Levels list trimmed to one entry for the web");
                }
        }
    }
}
#endif

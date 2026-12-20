#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class DevBuild
{
    // GitHub refuses files over 100 MB, so the data file ships as numbered parts plus a count file
    // (<name>.parts). The page template fetches the parts, joins them into one Blob and hands its
    // URL to the Unity loader. Each part stays a plain byte range of the compressed file.
    public const int PartBytes = 48 * 1024 * 1024;
    public static void SplitData(string buildDir)
    {
        foreach (var path in System.IO.Directory.GetFiles(buildDir, "*.data*"))
        {
            if (path.Contains(".part") || path.EndsWith(".parts")) continue;
            var bytes = System.IO.File.ReadAllBytes(path);
            int n = (bytes.Length + PartBytes - 1) / PartBytes;
            for (int k = 0; k < n; k++)
            {
                int off = k * PartBytes, len = System.Math.Min(PartBytes, bytes.Length - off);
                using var fs = System.IO.File.Create($"{path}.part{k}");
                fs.Write(bytes, off, len);
            }
            System.IO.File.WriteAllText(path + ".parts", n.ToString());
            System.IO.File.Delete(path);
            Debug.Log($"[DevBuild] {System.IO.Path.GetFileName(path)} split into {n} parts of up to {PartBytes / 1048576} MB");
        }
    }

    // Unity.exe -batchmode -quit -projectPath . -executeMethod DevBuild.WindowsScene -buildScene <scene> -buildOut <dir/Game.exe>
    public static void WindowsScene()
    {
        var a = System.Environment.GetCommandLineArgs();
        string Arg(string k) { int i = System.Array.IndexOf(a, k); return i >= 0 ? a[i + 1] : null; }
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { Arg("-buildScene") },
            locationPathName = Arg("-buildOut"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development,
        });
        Debug.Log($"[DevBuild] {report.summary.result} errors={report.summary.totalErrors} size={report.summary.totalSize / 1048576}MB time={report.summary.totalTime}");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    // Direct3D 12 crashed the player inside the driver's scratch allocator (AMD, mid-reel scene swaps);
    // Direct3D 11 runs the whole reel cleanly.
    static void UseD3D11()
    {
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
    }

    // Browser build for the showreel page. Unity.exe -batchmode -quit -projectPath . -executeMethod DevBuild.WebGL -buildOut <dir>
    // Textures are capped (512 px) for the web only (the Windows build keeps full size), Brotli with the JS decompression
    // fallback so plain static hosts (GitHub Pages) can serve it, and memory may grow to 4 GB.
    public static void WebGL()
    {
        ReelSetup.Run();
        var a = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(a, "-buildOut");
        int cap = 512;
        int ci = System.Array.IndexOf(a, "-maxTexture");
        if (ci >= 0) int.TryParse(a[ci + 1], out cap);
        EditorUserBuildSettings.overrideMaxTextureSize = cap;
        PlayerSettings.WebGL.template = "PROJECT:GamesSoup";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        // The games were never written for the web: a stray null reference must log and carry on, not halt the page.
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;
        PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
        PlayerSettings.WebGL.initialMemorySize = 256;
        PlayerSettings.WebGL.maximumMemorySize = 4096;
        PlayerSettings.WebGL.nameFilesAsHashes = false;
        PlayerSettings.runInBackground = true;
        PlayerSettings.defaultWebScreenWidth = 540;
        PlayerSettings.defaultWebScreenHeight = 960;
        // (Crunch was tried and dropped: smaller download, but the browser decodes crunched textures
        // on the CPU and the reel stuttered on every load.)
        bool stripWas = PlayerSettings.stripUnusedMeshComponents;
        PlayerSettings.stripUnusedMeshComponents = true;   // drop vertex channels no shader reads
        WebTrim.Apply();                                    // only the Alphabet levels the reel and menu open
        WebTrim.CompressMeshesForWeb(ModelImporterMeshCompression.High);
        try
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = System.Array.ConvertAll(EditorBuildSettings.scenes, s => s.path),
                locationPathName = i >= 0 ? a[i + 1] : "Builds/Web",
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            });
            Debug.Log($"[DevBuild] {report.summary.result} errors={report.summary.totalErrors} size={report.summary.totalSize / 1048576}MB time={report.summary.totalTime}");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
            SplitData(System.IO.Path.Combine(i >= 0 ? a[i + 1] : "Builds/Web", "Build"));
        }
        finally
        {
            EditorUserBuildSettings.overrideMaxTextureSize = 0;
            PlayerSettings.stripUnusedMeshComponents = stripWas;
            WebTrim.RestoreMeshes();
            WebTrim.Restore();
        }
    }

    // The build to hand out: no development watermark or console. Builds/Release/GamesSoup.exe
    public static void WindowsRelease()
    {
        ReelSetup.Run();
        UseD3D11();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = System.Array.ConvertAll(EditorBuildSettings.scenes, s => s.path),
            locationPathName = "Builds/Release/GamesSoup.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        Debug.Log($"[DevBuild] {report.summary.result} errors={report.summary.totalErrors} size={report.summary.totalSize / 1048576}MB time={report.summary.totalTime}");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    // Unity.exe -batchmode -quit -projectPath . -executeMethod DevBuild.WindowsReel -buildOut Builds/Reel/GamesSoup.exe
    public static void WindowsReel()
    {
        ReelSetup.Run();
        UseD3D11();
        var a = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(a, "-buildOut");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = System.Array.ConvertAll(EditorBuildSettings.scenes, s => s.path),
            locationPathName = i >= 0 ? a[i + 1] : "Builds/Reel/GamesSoup.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development,
        });
        Debug.Log($"[DevBuild] {report.summary.result} errors={report.summary.totalErrors} size={report.summary.totalSize / 1048576}MB time={report.summary.totalTime}");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
#endif

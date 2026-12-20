using System.Collections;
using System.Linq;
using UnityEngine;

namespace GamesSoup.Core
{
    /// Dev-build helper: run the player with "-autoshot <dir>" to capture a few frames and quit.
    /// Lets a port be smoke-tested without anyone at the keyboard.
    public sealed class AutoShot : MonoBehaviour
    {
        string _dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-autoshot");
            if (i < 0 || i + 1 >= args.Length) return;
            var go = new GameObject("AutoShot");
            DontDestroyOnLoad(go);
            go.AddComponent<AutoShot>()._dir = args[i + 1];
        }

        IEnumerator Start()
        {
            System.IO.Directory.CreateDirectory(_dir);
            var args = System.Environment.GetCommandLineArgs();
            float every = ArgF(args, "-autoshotEvery", 0), total = ArgF(args, "-autoshotFor", 9);
            float[] at = every > 0
                ? System.Linq.Enumerable.Range(1, Mathf.FloorToInt(total / every)).Select(i => i * every).ToArray()
                : new[] { 1f, 3f, 6f, 9f };
            float t0 = Time.realtimeSinceStartup;
            for (int k = 0; k < at.Length; k++)
            {
                while (Time.realtimeSinceStartup - t0 < at[k]) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(_dir, $"shot_{k:000}.png"));
                Debug.Log($"[AutoShot] frame {Time.frameCount} t={at[k]} fps~{1f / Time.smoothDeltaTime:F0} timeScale={Time.timeScale}");
            }
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }

        static float ArgF(string[] a, string k, float d)
        {
            int i = System.Array.IndexOf(a, k);
            return i >= 0 && i + 1 < a.Length && float.TryParse(a[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : d;
        }
    }
}

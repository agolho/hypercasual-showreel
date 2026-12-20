using UnityEngine;
using UnityEngine.Rendering;

namespace GamesSoup.Core
{
    [CreateAssetMenu(menuName = "Games Soup/Showcase Entry")]
    public sealed class ShowcaseEntry : ScriptableObject
    {
        public string id;
        public string displayName;
        [TextArea] public string credit = "Lead developer";
        [Tooltip("Scene path as listed in Build Settings")] public string scenePath;
        [Tooltip("Assembly-qualified type of the IShowcaseGame component, e.g. \"MedusaShowcase, Games.Medusa\"")]
        public string showcaseType;
        [Tooltip("The URP asset the game shipped with")] public RenderPipelineAsset pipeline;
        [Tooltip("The game shipped on the built-in renderer: run it with no render pipeline asset")] public bool builtInRenderer;
        [Min(1)] public float beatSeconds = 8f;
        [Tooltip("Written to PlayerPrefs before the scene starts (-1 = leave alone)")] public int levelIndex = -1;
        public string levelPrefsKey = "levelNumberToBuildLevel";
        [Tooltip("Hidden fast-forward speed before the cut-in; 0 uses the reel's default")] public float prerollSpeed;
        [Header("Title (Netflix-style, built from the game's own font)")]
        public Font titleFont;
        public Color titleTop = Color.white, titleBottom = Color.white, titleOutline = Color.black;
        [Range(-10, 10)] public float titleTilt;
        public bool titleUpper;
        [Tooltip("A finished logo image; replaces the font-built title when set")] public Sprite titleLogo;
        [Tooltip("Reel-only music bed for this beat; none keeps the game's own soundtrack")] public AudioClip music;
        [Tooltip("Game audio level under the music bed (0..1)")] [Range(0, 1)] public float gameVolumeUnderMusic = 0.55f;
        [Tooltip("Max game-seconds to fast-forward before showtime")] public float maxPrerollSeconds = 15f;
        [Tooltip("Load only after the previous game has unloaded (no preload): saves memory at the cost of a longer hidden cut")]
        public bool loadAfterUnload;
    }
}

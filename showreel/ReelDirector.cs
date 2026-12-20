using System;
using System.Collections;
using System.Collections.Generic;
using GamesSoup.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;

namespace GamesSoup.Reel
{
    /// Plays the showreel: each game's scene is preloaded while the previous one plays,
    /// then swapped in behind a frozen frame that keeps pushing forward (the camera carry),
    /// fast-forwarded past its menus, and handed to that game's attract bot for one beat.
    /// Ends on the menu; "Skip to menu" and Esc jump there at any time.
    public sealed class ReelDirector : MonoBehaviour
    {
        [Header("Running order")]
        public ShowcaseEntry[] reel;
        [Header("Menu")]
        public ShowcaseEntry[] menuGames;
        public string menuTitle = "Showreel";
        public string menuSubtitle = "2022 \u2013 2023";

        [Header("Transition")]
        [Tooltip("Game time runs this much faster while the next game is hidden behind the carry")]
        public float prerollTimeScale = 10f;
        [Tooltip("Slow push on the frozen frame while the next game prerolls")]
        public float holdPush = 0.06f;
        [Tooltip("Real seconds for the frozen frame to rush past the camera and reveal the next game")]
        public float carrySeconds = 0.45f;
        public float carryZoom = 2.4f;

        Font _font;
        RectTransform _frozenRect;
        RawImage _frozen;
        Image _black;
        Text _blackTitle, _blackSub;
        Image _accent;   // thin gold rule under the opening title
        bool _titleOnBlack;   // the title card belongs to the reel's opening black only
        static readonly bool _debug = Array.IndexOf(Environment.GetCommandLineArgs(), "-reeldebug") >= 0;
        // Lean mode (always in a browser): one game in memory at a time. No preload; each game's assets
        // are freed before the next one loads behind the frozen frame.
        static readonly bool _lean = Application.platform == RuntimePlatform.WebGLPlayer || Array.IndexOf(Environment.GetCommandLineArgs(), "-lean") >= 0;
        GameObject _skip, _menu, _back;
        Text _caption, _credit;
        TextMeshProUGUI _title;
        Image _titleLogo;
        RectTransform _titleRoot;
        readonly Dictionary<Font, TMP_FontAsset> _titleFonts = new();
        CanvasGroup _captionGroup;

        Scene _scene;
        IShowcaseGame _game;
        ShowcaseEntry _loadingEntry;
        bool _attractLoad;
        bool _skipRequested;
        Coroutine _run;
        Texture2D _frozenTex;
        Coroutine _captionCo;
        ShowcaseEntry _onScreen;                       // the game the frozen frame will capture
        readonly Dictionary<string, Texture2D> _posters = new();   // last frame of each game's beat, for the menu
        readonly List<(ShowcaseEntry e, RawImage poster, Image fill)> _cards = new();
        int _cutIndex;

        RenderPipelineAsset _startPipeline, _startQualityPipeline;
        RenderPipelineGlobalSettings _globals;
        [Range(0, 1)] public float musicVolume = 0.6f;
        readonly AudioSource[] _music = new AudioSource[2];
        int _musicIdx;
        Coroutine _musicFade;

        // Crossfade the reel's music bed to this clip (null fades it out). Same clip: keep playing.
        void SetMusic(AudioClip clip, float seconds = 0.8f)
        {
            var cur = _music[_musicIdx];
            if (cur && cur.clip == clip && cur.isPlaying) return;
            if (_musicFade != null) StopCoroutine(_musicFade);
            _musicFade = StartCoroutine(FadeMusic(clip, seconds));
        }

        IEnumerator FadeMusic(AudioClip clip, float seconds)
        {
            var from = _music[_musicIdx];
            AudioSource to = null;
            if (clip)
            {
                _musicIdx = 1 - _musicIdx;
                to = _music[_musicIdx];
                to.clip = clip;
                to.volume = 0;
                to.Play();
            }
            float fromStart = from.volume;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = t / seconds;
                if (from != to) from.volume = fromStart * (1 - k);
                if (to) to.volume = musicVolume * k;
                yield return null;
            }
            if (from != to) { from.volume = 0; from.Stop(); }
            if (to) to.volume = musicVolume;
        }

        // Each game renders with the pipeline it shipped with: its own URP asset, or none at all for a
        // built-in renderer game. Entries that name neither get the project's own default back.
        void ApplyPipeline(ShowcaseEntry e)
        {
            bool builtIn = e.builtInRenderer && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-nobuiltin") < 0;
            var p = builtIn ? null : e.pipeline ? e.pipeline : _startPipeline;
            // Dropping to the built-in renderer also drops URP's global settings; put them back first.
            if (p && _globals) GraphicsSettings.TrySetCurrentRenderPipelineGlobalSettings(_globals);
            GraphicsSettings.defaultRenderPipeline = p;
            QualitySettings.renderPipeline = builtIn ? null : e.pipeline ? e.pipeline : _startQualityPipeline;
        }

        void Start()
        {
            _startPipeline = GraphicsSettings.defaultRenderPipeline;
            _startQualityPipeline = QualitySettings.renderPipeline;
            GraphicsSettings.TryGetCurrentRenderPipelineGlobalSettings(out _globals);
            Application.runInBackground = true;   // a reel keeps playing when the window loses focus
            Debug.developerConsoleEnabled = false; // a game's own warnings never cover the reel
            Sfx.Init();   // load every effect now, never mid-game
            for (int k = 0; k < 2; k++)
            {
                _music[k] = gameObject.AddComponent<AudioSource>();
                _music[k].loop = true;
                _music[k].playOnAwake = false;
                _music[k].ignoreListenerVolume = true;   // game audio is ducked through the listener, the bed is not
                _music[k].volume = 0;
            }
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUi();
            SceneManager.sceneLoaded += OnSceneLoaded;
            _run = StartCoroutine(RunReel());
        }

        void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_menu.activeSelf) return;
                if (_back.activeSelf) BackToMenu(); else Skip();
            }
        }

        // ---------------------------------------------------------------- reel

        IEnumerator RunReel()
        {
            _skipRequested = false;
            _menu.SetActive(false);
            _back.SetActive(false);
            _skip.SetActive(true);
            _titleOnBlack = true;
            SetBlack(1);
            _onScreen = null;
            _cutIndex = 0;
            StartCoroutine(OpeningTitle());

            // Test flag: -reelonly rowing,medusa plays just those beats.
            var argv = Environment.GetCommandLineArgs();
            int oi = Array.IndexOf(argv, "-reelonly");
            if (oi >= 0 && oi + 1 < argv.Length)
            {
                var keep = argv[oi + 1].Split(',');
                reel = Array.FindAll(reel, x => Array.IndexOf(keep, x.id) >= 0);
            }

            var pending = _lean ? null : Preload(reel[0]);
            for (int i = 0; i < reel.Length; i++)
            {
                yield return CutTo(reel[i], pending, i == 0, attract: true);
                _titleOnBlack = false;
                pending = null;
                if (_skipRequested) break;
                if (i + 1 < reel.Length && !reel[i + 1].loadAfterUnload && !_lean) pending = Preload(reel[i + 1]);

                bool done = false;
                _game?.BeginAttract(() => done = true);
                _captionCo = StartCoroutine(ShowCaption(reel[i]));
                float worst = 0, sum = 0, worstAt = 0; int frames = 0, slow = 0;
                for (float t = 0; t < reel[i].beatSeconds && !done && !_skipRequested; t += Time.unscaledDeltaTime)
                {
                    yield return null;
                    float dt = Time.unscaledDeltaTime;
                    if (dt > worst) { worst = dt; worstAt = t; }
                    sum += dt; frames++; if (dt > 1f / 30f) slow++;
                }
                if (_debug) Debug.Log($"[ReelDebug] beat {reel[i].id}: {frames} frames, avg {1000f * sum / Mathf.Max(1, frames):F1} ms, worst {1000f * worst:F0} ms at {worstAt:F1} s, gc {System.GC.CollectionCount(0)}, {slow} over 33 ms");
                if (_skipRequested) break;
            }

            if (pending != null)        // a preload with activation held blocks every other load: flush it
            {
                var strayPath = _loadingEntry.scenePath;
                _loadingEntry = null;                       // not a game we will show: OnSceneLoaded ignores it
                pending.allowSceneActivation = true;
                while (!pending.isDone) yield return null;
                for (int k = 0; k < SceneManager.sceneCount; k++)
                {
                    var stray = SceneManager.GetSceneAt(k);
                    if (stray.path != strayPath || stray == _scene) continue;
                    foreach (var r in stray.GetRootGameObjects()) r.SetActive(false);
                    yield return SceneManager.UnloadSceneAsync(stray);
                    break;
                }
            }
            yield return ShowMenu();
        }

        // The opening card eases in: the title settles from slightly large with its letters drawing together.
        IEnumerator OpeningTitle()
        {
            for (float t = 0; t < 1.2f && _titleOnBlack; t += Time.unscaledDeltaTime)
            {
                float k = 1 - Mathf.Pow(1 - Mathf.Clamp01(t / 1.2f), 3);
                _blackTitle.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, k);
                _blackTitle.lineSpacing = 1;
                _blackTitle.color = new Color(1, 1, 1, k * _black.color.a);
                _blackSub.rectTransform.anchoredPosition = new Vector2(0, Mathf.Lerp(-90, -60, k));
                _blackSub.color = new Color(1, 1, 1, 0.7f * Mathf.Clamp01((t - 0.35f) / 0.6f) * _black.color.a);
                _accent.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(0, 220, Mathf.Clamp01((t - 0.2f) / 0.8f)), 6);
                _accent.color = new Color(1, 0.75f, 0.25f, _black.color.a);
                yield return null;
            }
        }

        AsyncOperation Preload(ShowcaseEntry e)
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-nopreload") >= 0) { _loadingEntry = e; return null; }
            // Load the next game gently while this one plays: high priority hitches the beat on screen.
            Application.backgroundLoadingPriority = ThreadPriority.Low;
            var op = SceneManager.LoadSceneAsync(e.scenePath, LoadSceneMode.Additive);
            op.allowSceneActivation = false;
            _loadingEntry = e;
            return op;
        }

        IEnumerator CutTo(ShowcaseEntry e, AsyncOperation op, bool fromBlack, bool attract)
        {
            if (!fromBlack) yield return Freeze();
            // Switch the old game off before the new one wakes (no two Camera.mains), but unload it
            // only after the new scene has activated: a held preload blocks every other scene operation.
            var old = _scene;
            _game?.Teardown();
            _game = null;
            Pointer.Override = null;
            if (old.IsValid() && old.isLoaded)
                foreach (var r in old.GetRootGameObjects()) r.SetActive(false);

            if (attract && e.levelIndex >= 0) PlayerPrefs.SetInt(e.levelPrefsKey, e.levelIndex);
            // Let the old game's objects finish switching off before the render pipeline changes under
            // them: swapping built-in -> URP in the same frame crashed the release player.
            yield return null;
            ApplyPipeline(e);
            yield return null;

            // Fast-forward past menus and intros while the frozen frame (or black) covers the screen.
            AudioListener.volume = 0;
            float speed = e.prerollSpeed > 0 ? e.prerollSpeed : prerollTimeScale;
            Time.timeScale = speed;
            // Bigger physics steps while hidden, so fast-forwarding doesn't multiply the physics cost.
            Time.fixedDeltaTime = 0.02f * Mathf.Min(speed, 4f);
            Time.maximumDeltaTime = 1f;
            _attractLoad = attract;
            _loadingEntry = e;
            Application.backgroundLoadingPriority = ThreadPriority.High;   // hidden behind the freeze now: finish fast
            if (op == null)
            {
                // Not preloaded: free the old game first, then load this one behind the frozen frame.
                if (old.IsValid() && old.isLoaded) { yield return SceneManager.UnloadSceneAsync(old); old = default; }
                if (_lean) { yield return Resources.UnloadUnusedAssets(); GC.Collect(); }
                op = SceneManager.LoadSceneAsync(e.scenePath, LoadSceneMode.Additive);
            }
            if (_debug) Debug.Log($"[ReelDebug] stage {e.id}: activating");
            op.allowSceneActivation = true;
            float hold = 0;
            while (!op.isDone) { hold += Time.unscaledDeltaTime; Push(hold); yield return null; }
            float activateT = hold;
            if (_debug) Debug.Log($"[ReelDebug] stage {e.id}: activated, unloading old");
            if (old.IsValid() && old.isLoaded && old != _scene) yield return SceneManager.UnloadSceneAsync(old);
            float unloadT = hold;
            if (_debug) Debug.Log($"[ReelDebug] stage {e.id}: old unloaded, prerolling");

            float gameT = 0;
            while (_game != null && !_game.IsShowtime && gameT < e.maxPrerollSeconds && !_skipRequested)
            {
                // Some games reset timeScale in their own Start (Seesaw does); keep fast-forwarding
                // unless the game has paused itself.
                if (Time.timeScale > 0 && Time.timeScale < speed) Time.timeScale = speed;
                // A hitch (a slow frame while the browser loads) must not eat the preroll budget,
                // or a game can be cut in before its showtime.
                gameT += Mathf.Min(Time.deltaTime, speed / 20f);
                hold += Time.unscaledDeltaTime;
                Push(hold);
                yield return null;
            }
            if (_debug) RenderProbe.LogEnvironment(e.id);
            if (_debug) Debug.Log($"[ReelDebug] cut to {e.id}: activate {activateT:F2} s, unload old +{unloadT - activateT:F2} s, preroll +{hold - unloadT:F2} s (game {gameT:F1} s), " +
                                  $"mem {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB alloc / {UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / 1048576} MB reserved");
            Time.timeScale = 1;
            Time.fixedDeltaTime = 0.02f;
            Time.maximumDeltaTime = 1f / 3f;
            // The reel's own music bed carries the beat; the game's sound sits under it.
            bool bed = attract && e.music;
            AudioListener.volume = bed ? e.gameVolumeUnderMusic : 1;
            SetMusic(bed ? e.music : null);

            _onScreen = e;
            // The carry: the old frame leaves while the new game is already moving. Three moves in
            // rotation keep the cuts from feeling mechanical: a rush past the camera, a whip to the
            // left, and a drop out of frame.
            float startScale = _frozenRect.localScale.x;
            int style = fromBlack ? 0 : _cutIndex++ % 3;
            float w = ((RectTransform)_frozenRect.parent).rect.width, h = ((RectTransform)_frozenRect.parent).rect.height;
            for (float t = 0; t < carrySeconds; t += Time.unscaledDeltaTime)
            {
                float k = t / carrySeconds;
                float ease = k * k;
                switch (style)
                {
                    case 0:
                        _frozenRect.localScale = Vector3.one * Mathf.Lerp(startScale, carryZoom, ease);
                        _frozen.color = new Color(1, 1, 1, 1 - ease);
                        break;
                    case 1:
                        _frozenRect.anchoredPosition = new Vector2(-w * 1.1f * ease * ease, 0);
                        _frozenRect.localRotation = Quaternion.Euler(0, 0, 6f * ease);
                        _frozen.color = new Color(1, 1, 1, 1 - 0.3f * ease);
                        break;
                    default:
                        _frozenRect.anchoredPosition = new Vector2(w * 0.08f * ease, -h * 1.1f * ease);
                        _frozenRect.localRotation = Quaternion.Euler(0, 0, -9f * ease);
                        _frozenRect.localScale = Vector3.one * Mathf.Lerp(startScale, startScale * 0.9f, ease);
                        break;
                }
                SetBlack(_black.color.a > 0 ? 1 - Mathf.SmoothStep(0, 1, k) : 0);
                yield return null;
            }
            _frozen.gameObject.SetActive(false);
            _frozenRect.anchoredPosition = Vector2.zero;
            _frozenRect.localRotation = Quaternion.identity;
            SetBlack(0);
        }

        void Push(float t)
        {
            if (_frozen.gameObject.activeSelf)
                _frozenRect.localScale = Vector3.one * (1 + holdPush * (1 - Mathf.Exp(-t * 2f)));
        }

        IEnumerator Freeze()
        {
            // Capture the game alone: hide the reel's own chrome for that one frame.
            bool skipWasOn = _skip.activeSelf;
            _skip.SetActive(false);
            if (_captionCo != null) { StopCoroutine(_captionCo); _captionCo = null; }
            _captionGroup.alpha = 0;
            yield return new WaitForEndOfFrame();
            if (_frozenTex && !_posters.ContainsValue(_frozenTex)) Destroy(_frozenTex);
            _frozenTex = ScreenCapture.CaptureScreenshotAsTexture();
            if (_onScreen != null)
            {
                // The frame a game leaves on doubles as its card in the menu.
                if (_posters.TryGetValue(_onScreen.id, out var oldPoster) && oldPoster != _frozenTex) Destroy(oldPoster);
                _posters[_onScreen.id] = _frozenTex;
            }
            _skip.SetActive(skipWasOn);
            _frozen.texture = _frozenTex;
            _frozen.color = Color.white;
            _frozenRect.localScale = Vector3.one;
            _frozenRect.anchoredPosition = Vector2.zero;
            _frozenRect.localRotation = Quaternion.identity;
            _frozen.gameObject.SetActive(true);
        }

        IEnumerator UnloadCurrent()
        {
            _game?.Teardown();
            _game = null;
            Pointer.Override = null;
            if (_scene.IsValid() && _scene.isLoaded)
            {
                var s = _scene;
                _scene = default;
                yield return SceneManager.UnloadSceneAsync(s);
                if (_lean) { yield return Resources.UnloadUnusedAssets(); GC.Collect(); }
            }
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_loadingEntry == null || scene.path != _loadingEntry.scenePath) return;
            // Runs after the scene's Awake/OnEnable and before its Start.
            SceneManager.SetActiveScene(scene);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var es in root.GetComponentsInChildren<EventSystem>(true))
                    es.gameObject.SetActive(false);         // the reel's own EventSystem serves every canvas
            _scene = scene;
            _game = null;
            var type = Type.GetType(_loadingEntry.showcaseType);
            if (type == null) { Debug.LogError($"[Reel] showcase type not found: {_loadingEntry.showcaseType}"); return; }
            var go = new GameObject("Showcase (" + _loadingEntry.id + ")");
            SceneManager.MoveGameObjectToScene(go, scene);
            _game = (IShowcaseGame)go.AddComponent(type);
            if (_debug) Debug.Log($"[ReelDebug] stage {_loadingEntry.id}: scene loaded, preparing");
            _game.Prepare(_attractLoad);
            if (_debug) Debug.Log($"[ReelDebug] stage {_loadingEntry.id}: prepared");
        }

        // ---------------------------------------------------------------- menu

        public void Skip()
        {
            if (_menu.activeSelf || _skipRequested) return;
            _skipRequested = true;
        }

        IEnumerator ShowMenu()
        {
            Time.timeScale = 1;
            AudioListener.volume = 1;
            SetMusic(null, 0.5f);
            _skip.SetActive(false);
            if (_scene.IsValid() && _scene.isLoaded) yield return Freeze();
            _onScreen = null;
            yield return UnloadCurrent();
            RefreshCards();
            _menu.SetActive(true);
            var menuGroup = _menu.GetComponent<CanvasGroup>();
            for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / 0.35f);
                _frozenRect.localScale = Vector3.one * Mathf.Lerp(1, 1.3f, k);
                _frozen.color = new Color(1, 1, 1, 1 - k);
                SetBlack(k);
                menuGroup.alpha = k;
                // Cards land one after another.
                for (int c = 0; c < _cards.Count; c++)
                {
                    float ck = Mathf.Clamp01((t - 0.05f * c) / 0.3f);
                    float pop = 1 - Mathf.Pow(1 - ck, 3);
                    var rt = (RectTransform)_cards[c].poster.transform.parent;
                    rt.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, pop);
                    _cards[c].poster.transform.parent.GetComponent<CanvasGroup>().alpha = ck;
                }
                yield return null;
            }
            menuGroup.alpha = 1;
            foreach (var c in _cards) { c.poster.transform.parent.localScale = Vector3.one; c.poster.transform.parent.GetComponent<CanvasGroup>().alpha = 1; }
            _frozen.gameObject.SetActive(false);
            SetBlack(1);
        }

        void Play(ShowcaseEntry e)
        {
            if (_run != null) StopCoroutine(_run);
            _run = StartCoroutine(PlayRoutine(e));
        }

        IEnumerator PlayRoutine(ShowcaseEntry e)
        {
            _menu.SetActive(false);
            yield return UnloadCurrent();
            ApplyPipeline(e);
            yield return null;
            _attractLoad = false;
            _loadingEntry = e;
            yield return SceneManager.LoadSceneAsync(e.scenePath, LoadSceneMode.Additive);
            _onScreen = e;
            SetBlack(0);
            _back.SetActive(true);
        }

        void BackToMenu()
        {
            if (_run != null) StopCoroutine(_run);
            _back.SetActive(false);
            _run = StartCoroutine(ShowMenu());
        }

        void ReplayReel()
        {
            if (_run != null) StopCoroutine(_run);
            _run = StartCoroutine(RunReel());
        }

        // ---------------------------------------------------------------- UI (built in code so the scene stays tiny)

        void BuildUi()
        {
            if (!FindFirstObjectByType<EventSystem>())
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(transform);

            var canvasGo = new GameObject("ReelOverlay", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasGo.transform;

            _black = Stretch(new GameObject("Black", typeof(Image)), root).GetComponent<Image>();
            _black.color = Color.black;
            _black.raycastTarget = false;
            // Title card on the black while the first game loads, so the reel never opens on nothing.
            _blackTitle = Label(_black.transform, menuTitle, 96, FontStyle.Bold, Vector2.zero);
            _blackTitle.alignment = TextAnchor.MiddleCenter;
            Center(_blackTitle.rectTransform, new Vector2(0, 40), new Vector2(1000, 140));
            _blackSub = Label(_black.transform, menuSubtitle, 40, FontStyle.Normal, Vector2.zero);
            _blackSub.alignment = TextAnchor.MiddleCenter;
            Center(_blackSub.rectTransform, new Vector2(0, -60), new Vector2(1000, 80));
            _accent = new GameObject("Accent", typeof(Image)).GetComponent<Image>();
            _accent.rectTransform.SetParent(_black.transform, false);
            Center(_accent.rectTransform, new Vector2(0, -16), new Vector2(0, 6));
            _accent.raycastTarget = false;

            _frozen = Stretch(new GameObject("FrozenFrame", typeof(RawImage)), root).GetComponent<RawImage>();
            _frozen.raycastTarget = false;
            _frozenRect = _frozen.rectTransform;
            _frozen.gameObject.SetActive(false);

            // Caption: game name and role, lower left.
            var cap = new GameObject("Caption", typeof(RectTransform), typeof(CanvasGroup));
            cap.transform.SetParent(root, false);
            var capRt = (RectTransform)cap.transform;
            capRt.anchorMin = capRt.anchorMax = capRt.pivot = new Vector2(0, 0);
            capRt.anchoredPosition = new Vector2(48, 64);
            capRt.sizeDelta = new Vector2(900, 160);
            _captionGroup = cap.GetComponent<CanvasGroup>();
            _captionGroup.alpha = 0;
            _captionGroup.blocksRaycasts = false;
            _caption = Label(cap.transform, "", 64, FontStyle.Bold, new Vector2(0, 60));
            _credit = Label(cap.transform, "", 36, FontStyle.Normal, new Vector2(0, 0));
            capRt.sizeDelta = new Vector2(980, 300);
            // The date sits on bright floors in some games: give it a dark edge so it always reads.
            var edge = _credit.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0, 0, 0, 0.85f);
            edge.effectDistance = new Vector2(2.5f, -2.5f);
            _credit.fontStyle = FontStyle.Bold;

            // Netflix-style title: the game's own display font, its palette as a gradient, outline and drop shadow.
            _titleRoot = new GameObject("Title", typeof(RectTransform)).GetComponent<RectTransform>();
            _titleRoot.SetParent(cap.transform, false);
            _titleRoot.anchorMin = _titleRoot.anchorMax = _titleRoot.pivot = new Vector2(0, 0);
            _titleRoot.anchoredPosition = new Vector2(0, 56);
            _titleRoot.sizeDelta = new Vector2(980, 220);
            _title = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            _title.rectTransform.SetParent(_titleRoot, false);
            _title.rectTransform.anchorMin = Vector2.zero;
            _title.rectTransform.anchorMax = Vector2.one;
            _title.rectTransform.offsetMin = _title.rectTransform.offsetMax = Vector2.zero;
            _title.alignment = TextAlignmentOptions.BottomLeft;
            _title.enableAutoSizing = true;
            _title.fontSizeMin = 50;
            _title.fontSizeMax = 132;
            _title.textWrappingMode = TextWrappingModes.NoWrap;   // one line: auto-size shrinks long names instead
            _title.raycastTarget = false;
            _titleLogo = new GameObject("TitleLogo", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _titleLogo.rectTransform.SetParent(_titleRoot, false);
            _titleLogo.rectTransform.anchorMin = Vector2.zero;
            _titleLogo.rectTransform.anchorMax = Vector2.one;
            _titleLogo.rectTransform.offsetMin = _titleLogo.rectTransform.offsetMax = Vector2.zero;
            _titleLogo.preserveAspect = true;
            _titleLogo.raycastTarget = false;

            _skip = Button(root, "Skip to menu  \u25B6", new Vector2(1, 1), new Vector2(-40, -40), new Vector2(360, 96), Skip);
            _back = Button(root, "\u25C0  Menu", new Vector2(0, 1), new Vector2(40, -40), new Vector2(260, 96), BackToMenu);
            _back.SetActive(false);

            // Menu: a card per game, showing the frame the reel left it on.
            _menu = Stretch(new GameObject("Menu", typeof(Image), typeof(CanvasGroup)), root).gameObject;
            _menu.GetComponent<Image>().color = new Color(0.03f, 0.03f, 0.05f, 0.96f);
            var title = Label(_menu.transform, menuTitle, 104, FontStyle.Bold, Vector2.zero);
            title.alignment = TextAnchor.MiddleCenter;
            Center(title.rectTransform, new Vector2(0, 800), new Vector2(1000, 150));
            var rule = new GameObject("Rule", typeof(Image)).GetComponent<Image>();
            rule.rectTransform.SetParent(_menu.transform, false);
            Center(rule.rectTransform, new Vector2(0, 738), new Vector2(220, 6));
            rule.color = new Color(1, 0.75f, 0.25f, 1);
            rule.raycastTarget = false;
            var sub = Label(_menu.transform, menuSubtitle + "   \u00B7   tap a game to play it", 36, FontStyle.Normal, Vector2.zero);
            sub.alignment = TextAnchor.MiddleCenter;
            Center(sub.rectTransform, new Vector2(0, 690), new Vector2(1000, 70));
            sub.color = new Color(1, 1, 1, 0.65f);
            var games = menuGames != null && menuGames.Length > 0 ? menuGames : reel;
            _cards.Clear();
            const float cw = 470, ch = 300, gap = 30;
            int rows = (games.Length + 1) / 2;
            float top = 540;
            for (int i = 0; i < games.Length; i++)
            {
                var e = games[i];
                int col = i % 2, row = i / 2;
                var pos = new Vector2((col == 0 ? -1 : 1) * (cw + gap) / 2, top - row * (ch + gap) - ch / 2);
                _cards.Add(Card(_menu.transform, e, pos, new Vector2(cw, ch)));
            }
            var replay = Button(_menu.transform, "\u21BB  Replay the reel", new Vector2(0.5f, 0.5f), new Vector2(0, top - rows * (ch + gap) - 70), new Vector2(970, 110), ReplayReel);
            replay.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0.5f);
            replay.GetComponent<Image>().color = new Color(1, 1, 1, 0.1f);
            _menu.SetActive(false);
        }

        (ShowcaseEntry, RawImage, Image) Card(Transform parent, ShowcaseEntry e, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(e.displayName, typeof(Image), typeof(Button), typeof(Mask), typeof(CanvasGroup));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Center(rt, pos, size);
            var bg = go.GetComponent<Image>();
            bg.color = Color.white;
            go.GetComponent<Mask>().showMaskGraphic = true;
            go.GetComponent<Button>().onClick.AddListener(() => Play(e));
            // Fallback fill in the title's own colours until the reel has given the card a frame.
            var fill = Stretch(new GameObject("Fill", typeof(Image)), rt).GetComponent<Image>();
            fill.color = Color.Lerp(e.titleBottom, Color.black, 0.55f);
            fill.raycastTarget = false;
            var poster = Stretch(new GameObject("Poster", typeof(RawImage)), rt).GetComponent<RawImage>();
            poster.raycastTarget = false;
            poster.enabled = false;
            var shade = Stretch(new GameObject("Shade", typeof(RawImage)), rt).GetComponent<RawImage>();
            shade.texture = ShadeTexture();
            shade.raycastTarget = false;
            var t = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            t.rectTransform.SetParent(rt, false);
            t.rectTransform.anchorMin = new Vector2(0, 0); t.rectTransform.anchorMax = new Vector2(1, 0);
            t.rectTransform.pivot = new Vector2(0, 0);
            t.rectTransform.anchoredPosition = new Vector2(22, 54);
            t.rectTransform.sizeDelta = new Vector2(-44, 90);
            t.alignment = TextAlignmentOptions.BottomLeft;
            t.enableAutoSizing = true; t.fontSizeMin = 26; t.fontSizeMax = 58;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            var fa = TitleFont(e.titleFont);
            if (fa)
            {
                t.font = fa;
                t.fontSharedMaterial = TitleMaterial(fa, e.titleOutline);
                t.enableVertexGradient = true;
                t.colorGradient = new VertexGradient(e.titleTop, e.titleTop, e.titleBottom, e.titleBottom);
            }
            t.text = e.titleUpper ? e.displayName.ToUpperInvariant() : e.displayName;
            t.rectTransform.localRotation = Quaternion.Euler(0, 0, e.titleTilt * 0.6f);
            var date = Label(rt, e.credit, 28, FontStyle.Bold, new Vector2(24, 16));
            date.color = new Color(1, 1, 1, 0.8f);
            date.rectTransform.sizeDelta = new Vector2(-48, 40);
            return (e, poster, fill);
        }

        void RefreshCards()
        {
            foreach (var (e, poster, _) in _cards)
            {
                if (!_posters.TryGetValue(e.id, out var tex) || !tex) { poster.enabled = false; continue; }
                poster.texture = tex;
                poster.enabled = true;
                // Fill the landscape card from the portrait frame: keep the middle band.
                var card = ((RectTransform)poster.transform.parent).rect;
                float frameAspect = (float)tex.width / tex.height, cardAspect = card.width / card.height;
                float vh = Mathf.Clamp01(frameAspect / cardAspect);
                poster.uvRect = new Rect(0, 0.5f - vh * 0.45f, 1, vh);
            }
        }

        static Texture2D _shade;
        static Texture2D ShadeTexture()
        {
            if (_shade) return _shade;
            _shade = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
            {
                float a = Mathf.Pow(1 - y / 63f, 1.6f) * 0.92f;
                _shade.SetPixel(0, y, new Color(0, 0, 0, a));
            }
            _shade.Apply();
            return _shade;
        }

        readonly Dictionary<(TMP_FontAsset, Color), Material> _titleMats = new();
        Material TitleMaterial(TMP_FontAsset fa, Color outline)
        {
            if (_titleMats.TryGetValue((fa, outline), out var m)) return m;
            m = new Material(fa.material);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.28f);
            m.SetColor(ShaderUtilities.ID_OutlineColor, outline);
            m.SetFloat(ShaderUtilities.ID_FaceDilate, 0.15f);
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0, 0, 0, 0.65f));
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.6f);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.7f);
            m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.3f);
            m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.25f);
            _titleMats[(fa, outline)] = m;
            return m;
        }

        bool StyleTitle(ShowcaseEntry e)
        {
            _titleRoot.localRotation = Quaternion.Euler(0, 0, e.titleTilt);
            _titleLogo.gameObject.SetActive(e.titleLogo);
            if (e.titleLogo) { _titleLogo.sprite = e.titleLogo; _title.gameObject.SetActive(false); return true; }
            var fa = TitleFont(e.titleFont);
            _title.gameObject.SetActive(fa);
            if (!fa) return false;
            _title.font = fa;
            _title.text = e.titleUpper ? e.displayName.ToUpperInvariant() : e.displayName;
            _title.color = Color.white;
            _title.enableVertexGradient = true;
            _title.colorGradient = new VertexGradient(e.titleTop, e.titleTop, e.titleBottom, e.titleBottom);
            var m = new Material(fa.material);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.28f);
            m.SetColor(ShaderUtilities.ID_OutlineColor, e.titleOutline);
            m.SetFloat(ShaderUtilities.ID_FaceDilate, 0.15f);
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0, 0, 0, 0.65f));
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.6f);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.7f);
            m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.3f);
            m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.25f);
            if (_title.fontSharedMaterial && _title.fontSharedMaterial != fa.material) Destroy(_title.fontSharedMaterial);
            _title.fontSharedMaterial = m;
            return true;
        }

        TMP_FontAsset TitleFont(Font f)
        {
            if (!f) return null;
            if (_titleFonts.TryGetValue(f, out var fa)) return fa;
            // Dynamic SDF atlas with room for a thick outline and shadow.
            fa = TMP_FontAsset.CreateFontAsset(f, 90, 12, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
            _titleFonts[f] = fa;
            return fa;
        }

        IEnumerator ShowCaption(ShowcaseEntry e)
        {
            bool styled = StyleTitle(e);
            _caption.text = styled ? "" : e.displayName;
            _credit.text = e.credit;
            float beat = Mathf.Max(2f, e.beatSeconds);
            for (float t = 0; t < beat; t += Time.unscaledDeltaTime)
            {
                float a = Mathf.Clamp01(t / 0.3f) * Mathf.Clamp01((beat - 0.4f - t) / 0.3f);
                _captionGroup.alpha = a;
                // Scale-pop in: overshoot to 112% and settle, like a title slamming on.
                float k = Mathf.Clamp01(t / 0.45f);
                float pop = k < 0.6f ? Mathf.Lerp(0.6f, 1.12f, k / 0.6f) : Mathf.Lerp(1.12f, 1f, (k - 0.6f) / 0.4f);
                _titleRoot.localScale = Vector3.one * pop;
                yield return null;
            }
            _captionGroup.alpha = 0;
        }

        void SetBlack(float a)
        {
            _black.color = new Color(0, 0, 0, a);
            float t = _titleOnBlack ? a : 0;
            if (_blackTitle) { _blackTitle.color = new Color(1, 1, 1, t); _blackSub.color = new Color(1, 1, 1, 0.7f * t); }
            if (_accent) _accent.color = new Color(1, 0.75f, 0.25f, t);
            _black.gameObject.SetActive(a > 0.001f);
        }

        static RectTransform Stretch(GameObject go, Transform parent)
        {
            var rt = go.GetComponent<RectTransform>() ?? go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static void Center(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        Text Label(Transform parent, string text, int size, FontStyle style, Vector2 pos)
        {
            var go = new GameObject("Text", typeof(Text), typeof(Shadow));
            var t = go.GetComponent<Text>();
            t.rectTransform.SetParent(parent, false);
            t.rectTransform.anchorMin = new Vector2(0, 0);
            t.rectTransform.anchorMax = new Vector2(1, 0);
            t.rectTransform.pivot = new Vector2(0, 0);
            t.rectTransform.anchoredPosition = pos;
            t.rectTransform.sizeDelta = new Vector2(0, size * 1.4f);
            t.font = _font;
            t.fontSize = size;
            t.fontStyle = style;
            t.text = WebSafe(text);
            t.color = Color.white;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            go.GetComponent<Shadow>().effectDistance = new Vector2(2, -3);
            return t;
        }

        // The browser player's built-in font has no dashes or arrows: fall back to plain characters there.
        static string WebSafe(string text)
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer || text == null) return text;
            return text.Replace("\u2013", "-").Replace("\u25B6", "").Replace("\u25C0", "").Replace("\u21BB", "").Trim();
        }

        GameObject Button(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(text, typeof(Image), typeof(Button));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = new Color(0, 0, 0, 0.55f);
            go.GetComponent<Button>().onClick.AddListener(onClick);
            var label = Label(go.transform, text, 40, FontStyle.Bold, Vector2.zero);
            label.alignment = TextAnchor.MiddleCenter;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            return go;
        }
    }
}

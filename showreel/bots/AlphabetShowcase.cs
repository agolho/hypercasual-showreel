using System;
using System.Collections;
using System.Collections.Generic;
using GamesSoup.Core;
using UnityEngine;

/// Attract bot for Alphabet Rush: start the run during the hidden preroll, then steer like a
/// player would, toward letters it can eat (its own letter or lower) and around bigger ones.
public sealed class AlphabetShowcase : MonoBehaviour, IShowcaseGame
{
    const float CutInAfterRun = 1.2f;    // game seconds of running before the reel cuts in
    const float LookAhead = 14f;         // metres of road the bot reads
    const float EatWidth = 0.9f;         // sideways distance that still catches a letter
    const float DangerWidth = 1.4f;      // sideways distance a bigger letter needs to be passed
    const float MaxBeat = 9f;            // safety stop if nothing ends the beat

    bool _attract, _running;
    float _runTime;
    readonly List<Enemy> _enemies = new();

    public void Prepare(bool attract)
    {
        _attract = attract;
        StartCoroutine(SkyReflection());
        if (!attract) return;
        StartCoroutine(StartRun());
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-reeldebug") >= 0) StartCoroutine(DebugProbe());
    }

    // The level's fog blends into the sky cubemap through the reflection probe slot (ApplyCubeFog samples
    // unity_SpecCube0). Loaded additively after a pipeline switch, the scene's custom reflection never reaches
    // that slot, so the far road fades into blank grey. A scene-wide probe holding the same cubemap fixes it.
    IEnumerator SkyReflection()
    {
        Texture cube = null;
        for (int i = 0; i < 120 && !(cube = RenderSettings.customReflectionTexture); i++) yield return null;
        if (!cube) yield break;
        var go = new GameObject("GamesSoup Sky Reflection");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, gameObject.scene);
        var probe = go.AddComponent<ReflectionProbe>();
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
        probe.customBakedTexture = cube;
        probe.size = Vector3.one * 5000f;
        probe.importance = 100;
        probe.boxProjection = false;
        probe.blendDistance = 0;
        while (probe)   // levels swap the sky: follow it
        {
            var now = RenderSettings.customReflectionTexture;
            if (now && probe.customBakedTexture != now) probe.customBakedTexture = now;
            yield return null;
        }
    }

    IEnumerator StartRun()
    {
        // Wait for the level to build and the player to be placed on its spline.
        while (!Player.Instance || !Player.Instance.playerMovement || !Player.Instance.playerMovement.initialised
               || !InputManager.instance)
            yield return null;
        yield return new WaitForSeconds(0.3f);
        InputManager.instance.BotStart();
        _enemies.Clear();
        _enemies.AddRange(FindObjectsByType<Enemy>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
        _running = true;
    }

    void Update()
    {
        if (_running) _runTime += Time.deltaTime;
        if (_attract) HidePopups();
    }

    // Meta-game screens (daily rewards, offers, settings, store, wheel, chest room) open over the
    // run on their own timers; none of them belongs in the attract run, so keep them shut.
    readonly List<GameObject> _popups = new();
    void HidePopups()
    {
        if (_popups.Count == 0)
        {
            void Add<T>() where T : Component
            {
                foreach (var c in FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (c && c.gameObject.scene == gameObject.scene) _popups.Add(c.gameObject);
            }
            Add<OnOffGames.DailyRewardManager>();
            Add<Game.Components.HidableObject>();      // daily reward opener, store, settings
            Add<OneTimeOffer>();
            Add<WheelOfFortune>();
            Add<Game.Features.ChestRoom.Views.ChestRoomPopupView>();
            if (_popups.Count == 0) _popups.Add(null);   // looked once; nothing to hide
        }
        foreach (var go in _popups)
            if (go && go.activeSelf) go.SetActive(false);
    }

    IEnumerator DebugProbe()
    {
        for (int i = 0; i < 40; i++)
        {
            if (i % 6 == 2)
            {
                GamesSoup.Core.RenderProbe.Log("alphabet", new Vector2(0.5f, 0.75f));
                var sky = RenderSettings.skybox; var cam = Camera.main;
                Debug.Log($"[ReelDebug] alphabet render: active={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} " +
                          $"sky={(sky ? sky.name + "/" + sky.shader.name + " ok=" + sky.shader.isSupported + " tex=" + (sky.mainTexture ? sky.mainTexture.name : "null") : "none")} " +
                          $"fog={RenderSettings.fog} mode={RenderSettings.fogMode} col={RenderSettings.fogColor} start={RenderSettings.fogStartDistance} end={RenderSettings.fogEndDistance} " +
                          $"refl={(RenderSettings.customReflectionTexture ? RenderSettings.customReflectionTexture.name : "null")} mode={RenderSettings.defaultReflectionMode} " +
                          $"cam={(cam ? cam.name + " clear=" + cam.clearFlags + " far=" + cam.farClipPlane : "none")} rp={(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline ? "URP" : "builtin")}");
            }
            var p = Player.Instance;
            Debug.Log($"[ReelDebug] alphabet t={Time.time:F2} ts={Time.timeScale} running={_running} run={_runTime:F1} " +
                      $"state={(p ? p.playerState.ToString() : "-")} letter={(p ? p.playerCurrentLetter.ToString() : "-")} " +
                      $"offset={(p && p.playerMovement ? p.playerMovement.BotOffset : 0):F2} enemies={_enemies.Count}");
            yield return new WaitForSecondsRealtime(0.5f);
        }
    }

    void FixedUpdate()
    {
        if (!_attract || !_running) return;
        var p = Player.Instance;
        if (!p || p.playerState != PlayerStates.Running) return;
        var mv = p.playerMovement;
        // Calm, human-like input: commit to a lane, swipe there with one eased drag, then run straight.
        // A new swipe needs a real lane change (dead zone) and a pause since the last one, unless a
        // bigger letter is about to block the current lane.
        float want = PickOffset(p, mv, out bool blocked);
        float now = Time.time;
        if (Mathf.Abs(want - _goal) > DeadZone && (now - _swipeStart > MinSwipeGap || blocked))
        {
            _from = Mathf.Lerp(_from, _goal, Ease(_swipeStart, now));
            _goal = want;
            _swipeStart = now;
        }
        mv.BotSteer(Mathf.Lerp(_from, _goal, Ease(_swipeStart, now)));
    }

    const float DeadZone = 0.7f, MinSwipeGap = 0.8f, SwipeTime = 0.35f;
    float _from, _goal, _swipeStart = -10f;
    static float Ease(float start, float now) => Mathf.SmoothStep(0, 1, Mathf.Clamp01((now - start) / SwipeTime));

    // Score sideways positions across the road: eat what we can, stay clear of what would eat us,
    // nearer letters counting more. Small preference for staying put so the run doesn't jitter.
    float PickOffset(Player p, PlayerMovement mv, out bool blocked)
    {
        blocked = false;
        var basis = mv.model ? mv.model : p.transform;
        Vector3 origin = basis.position, fwd = basis.forward, right = basis.right;
        float current = mv.BotOffset, max = mv.MaxBotOffset, lane = _goal;
        float best = lane, bestScore = float.NegativeInfinity;
        for (float x = -max; x <= max + 0.001f; x += 0.25f)
        {
            float score = -0.3f * Mathf.Abs(x - lane);   // strongly prefer the lane already chosen
            foreach (var e in _enemies)
            {
                if (!e || !e.gameObject.activeInHierarchy) continue;
                var d = e.transform.position - origin;
                float z = Vector3.Dot(d, fwd);
                if (z < -0.5f || z > LookAhead) continue;
                float ex = current + Vector3.Dot(d, right);   // the enemy's offset in road units
                float w = 1f / (1f + Mathf.Max(z, 0f));
                float gap = Mathf.Abs(x - ex);
                if (p.playerCurrentLetter >= e.enemyLetter) { if (gap < EatWidth) score += 2f * w; }
                else if (gap < DangerWidth)
                {
                    score -= 10f * w;
                    if (z < 6f && Mathf.Abs(lane - ex) < DangerWidth) blocked = true;
                }
            }
            if (score > bestScore) { bestScore = score; best = x; }
        }
        return best;
    }

    public bool IsShowtime => _running && _runTime >= CutInAfterRun;

    public void BeginAttract(Action onSegmentDone) => StartCoroutine(Play(onSegmentDone));

    IEnumerator Play(Action done)
    {
        float t = 0;
        while (t < MaxBeat)
        {
            var p = Player.Instance;
            if (p && p.playerState is PlayerStates.Dead or PlayerStates.Arena) { yield return new WaitForSeconds(1.2f); break; }
            t += Time.deltaTime;
            yield return null;
        }
        done?.Invoke();
    }

    public void Teardown()
    {
        _running = false;
        StopAllCoroutines();
        Pointer.Override = null;
        DG.Tweening.DOTween.KillAll();
    }
}

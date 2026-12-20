using System;
using System.Collections;
using GameEnvironment.Vehicles;
using Gameplay;
using GamesSoup.Core;
using Managers;
using UnityEngine;

/// Attract bot for Seesaw: a well-fed jumper off a tall tower and a perfect power-meter hit, all
/// during the hidden preroll, so the reel cuts in with the ragdoll already in the air. Then double
/// jumps keep it up there as long as the game allows.
public sealed class SeesawShowcase : MonoBehaviour, IShowcaseGame
{
    // A save a few sessions in: what a player sees once the tower and the jumper have grown.
    const int TowerHeight = 30;
    const float JumperWeight = 20;
    const int DoubleJumps = 3;
    // The level's own launch caps (inspector values 4500 / 1500), lifted for the showcase only.
    const int MaxKickPower = 6000;
    const int MaxUpPower = 3000;
    const float CutInAfterTakeoff = 0.35f;   // game seconds of flight before the reel cuts in

    bool _jumped, _landed, _tookOff;
    float _flight;

    public void Prepare(bool attract)
    {
        Player.OnPlayerJump += OnJump;
        Enemy.OnEnemyLand += OnLand;
        Enemy.OnEnemyTakeOff += OnTakeOff;
        // The original shipped silent: a boing off the board, a pop at launch, a smack and a flute on the crash.
        Player.OnPlayerJump += SfxJump;
        Enemy.OnEnemyTakeOff += SfxLaunch;
        Enemy.OnEnemyLand += SfxCrash;
        if (!attract) return;
        _steer = true;
        if (Enemy.Instance)
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(Enemy).GetField("maximumKickPower", flags)?.SetValue(Enemy.Instance, MaxKickPower);
            typeof(Enemy).GetField("maximumYPower", flags)?.SetValue(Enemy.Instance, MaxUpPower);
        }
        var gm = GameManager.Instance;
        if (gm)
        {
            gm.diveTowerHeight = Mathf.Max(gm.diveTowerHeight, TowerHeight);
            gm.playerWeight = Mathf.Max(gm.playerWeight, JumperWeight);
            gm.doubleJumpCount = Mathf.Max(gm.doubleJumpCount, DoubleJumps);
            gm.jumpAttempts = 0;   // first jump of a session: the meter stops dead centre
            gm.doubleJumpUsed = Mathf.Max(gm.doubleJumpUsed, 1);   // past the double-jump tutorial, which pauses time
        }
        StartCoroutine(TapToJump());
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-reeldebug") >= 0)
        {
            Player.OnPlayerLand += () => Debug.Log($"[ReelDebug] seesaw land t={Time.time:F2}");
            Enemy.OnEnemyTakeOff += () => Debug.Log($"[ReelDebug] seesaw takeoff t={Time.time:F2}");
            StartCoroutine(DebugProbe());
        }
    }

    IEnumerator DebugProbe()
    {
        for (int i = 0; i < 60; i++)
        {
            var p = Player.Instance;
            Debug.Log($"[ReelDebug] seesaw t={Time.time:F2} ts={Time.timeScale} jumped={_jumped} landed={_landed} ready={(p ? p.startReadyDelay : false)} " +
                      $"player={(p ? p.transform.position.ToString() : "-")} flying={(Enemy.Instance ? Enemy.Instance.isFlying : false)} tower={(GameManager.Instance ? GameManager.Instance.diveTowerHeight : -1)} enemy={(Enemy.Instance && Enemy.Instance.rb ? Enemy.Instance.rb.position.ToString() : "-")}");
            yield return new WaitForSecondsRealtime(0.5f);
        }
    }

    void OnJump() { _jumped = true; if (Array.IndexOf(Environment.GetCommandLineArgs(), "-reeldebug") >= 0) Debug.Log($"[ReelDebug] seesaw jump t={Time.time:F2}"); }
    void OnLand() => _landed = true;
    void OnTakeOff() => _tookOff = true;
    static void SfxJump() => Sfx.Play("boing");
    static void SfxLaunch() { Sfx.Play("poof"); Sfx.Play("boing2", 0.8f); }
    static void SfxCrash() { Sfx.Play("smack"); Sfx.Play("flute_sting", 0.8f); }

    void Update()
    {
        if (_tookOff && !_landed) _flight += Time.deltaTime;
    }

    // The reel keeps the distance bar and the broken-bone list; tutorial hands and the
    // double-jump button are for a player, and they crowd a 7-second beat.
    static readonly string[] ReelHiddenUi = { "swerveTutorial", "doubleJumpButtonInGame", "handCursor", "handCursorDj", "focusBackground", "focusBgForDj" };
    void LateUpdate()
    {
        if (!_steer) return;
        var ui = UIManager.Instance;
        if (ui)
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            foreach (var n in ReelHiddenUi)
                if (typeof(UIManager).GetField(n, flags)?.GetValue(ui) is GameObject go && go && go.activeSelf) go.SetActive(false);
        }
    }


    // Steer like a thumb on the game's joystick would (same force as InputScripts.FlightMovement):
    // line up with the car ahead, so the ragdoll comes down in the traffic.
    const float SteerLookAhead = 70f;
    void FixedUpdate()
    {
        if (!_steer || !_tookOff || _landed) return;
        var e = Enemy.Instance;
        var mover = e ? e.GetComponentInChildren<InputScripts.FlightMovement>() : null;
        if (!mover) mover = FindAnyObjectByType<InputScripts.FlightMovement>();
        if (!mover) return;
        var rb = mover.GetComponent<Rigidbody>();
        if (!rb) return;
        if (!_targetCar || _targetCar.position.z > rb.position.z - 2f) _targetCar = NearestCarAhead(rb.position);
        if (!_targetCar) return;
        var speed = (float)typeof(InputScripts.FlightMovement)
            .GetField("speed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(mover);
        float dx = _targetCar.position.x - rb.position.x;
        // A steady lean, not a twitch: proportional push with a dead zone once lined up.
        if (Mathf.Abs(dx) > 1f) rb.AddForce(Vector3.right * (Mathf.Clamp(dx / 4f, -1f, 1f) * speed));
    }

    Transform _targetCar;
    // The flight heads down -z; take the closest car in front of the jumper.
    static Transform NearestCarAhead(Vector3 from)
    {
        Transform best = null; float bestD = float.MaxValue;
        foreach (var c in FindObjectsByType<CarMover>(FindObjectsSortMode.None)) Consider(c.transform);
        foreach (var c in FindObjectsByType<CarHorizontalMover>(FindObjectsSortMode.None)) Consider(c.transform);
        return best;

        void Consider(Transform t)
        {
            float ahead = from.z - t.position.z;
            if (ahead < 2f || ahead > SteerLookAhead) return;
            if (ahead < bestD) { bestD = ahead; best = t; }
        }
    }
    bool _steer;

    IEnumerator TapToJump()
    {
        while (!_jumped)
        {
            if (Player.Instance) Player.Instance.BotTap();
            yield return new WaitForSeconds(0.3f);
        }
    }

    public bool IsShowtime => _tookOff && _flight >= CutInAfterTakeoff;

    public void BeginAttract(Action onSegmentDone) => StartCoroutine(Play(onSegmentDone));

    IEnumerator Play(Action done)
    {
        int used = 0;
        while (!_landed)
        {
            var e = Enemy.Instance;
            if (e && e.isFlying)
            {
                // Boost as soon as the game allows it (high enough, still fast), once per window.
                if (used < DoubleJumps && _flight > 0.9f + used * 1.1f)
                {
                    int before = LevelManager.Instance.doubleJumpThisLevelCount;
                    e.DoubleJump();
                    if (LevelManager.Instance.doubleJumpThisLevelCount < before) used++;
                }
            }
            yield return null;
        }
        yield return new WaitForSeconds(1.2f);   // let the crash settle
        done?.Invoke();
    }

    public void Teardown()
    {
        StopAllCoroutines();
        Player.OnPlayerJump -= OnJump;
        Enemy.OnEnemyLand -= OnLand;
        Enemy.OnEnemyTakeOff -= OnTakeOff;
        Player.OnPlayerJump -= SfxJump;
        Enemy.OnEnemyTakeOff -= SfxLaunch;
        Enemy.OnEnemyLand -= SfxCrash;
        Pointer.Override = null;
        DG.Tweening.DOTween.KillAll();
        // Seesaw keeps its managers alive across scene loads; the reel loads it additively, so clear them out.
        if (GameManager.Instance) { GameManager.Instance.OnOnUnsubscribe(); Destroy(GameManager.Instance.gameObject); }
        if (InputManager.Instance) Destroy(InputManager.Instance.gameObject);
    }
}

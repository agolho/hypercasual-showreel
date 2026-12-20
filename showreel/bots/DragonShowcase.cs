using System;
using System.Collections;
using System.Linq;
using GamesSoup.Core;
using UnityEngine;

/// Attract bot for Dragon Action Master: picks an egg and the fire element, rides the
/// fly-in, then holds the breath on whichever enemy is closest.
public sealed class DragonShowcase : MonoBehaviour, IShowcaseGame
{
    Coroutine _bot;
    bool _holding;
    Vector3 _aimPoint, _aimVel;
    bool _aimSet;

    public void Prepare(bool attract)
    {
        // Port fix (both modes): the mouth rig carrying the jaws and every breath effect has a
        // non-kinematic Rigidbody. Under Unity 6 physics it stays where it spawned, 50 m back on
        // the flight path, instead of riding with the first-person camera. Kinematic without
        // interpolation lets the transform hierarchy carry it again.
        foreach (var mouth in FindObjectsByType<DragonMouth>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (mouth.TryGetComponent<Rigidbody>(out var rb)) { rb.interpolation = RigidbodyInterpolation.None; rb.isKinematic = true; }

        if (!attract) return;
        // This game keeps its level in the scene, not PlayerPrefs (its loader is commented out),
        // so take the reel's pick from the prefs key the director writes.
        if (GameManager.instance) GameManager.instance.levelNumberToBuildLevel = PlayerPrefs.GetInt("levelNumberToBuildLevel", 0);
        if (InputManager.instance) InputManager.instance.isUserInputLocked = true;
        StartCoroutine(PickEggAndElements());
    }

    IEnumerator PickEggAndElements()
    {
        yield return new WaitForSeconds(0.4f);
        var egg = FindObjectsByType<EggModel>(FindObjectsSortMode.None).FirstOrDefault(e => e.interactable);
        if (egg) yield return Tap(egg.gameObject);
        yield return new WaitForSeconds(1.4f);

        int slots = Mathf.Max(1, LevelManager.instance ? LevelManager.instance.elementCount : 1);
        for (int i = 0; i < slots; i++)
        {
            var el = FindObjectsByType<Elements>(FindObjectsSortMode.None)
                .Where(e => !e.active)
                .OrderBy(e => e.skill == Skills.Fire ? 0 : 1)
                .FirstOrDefault();
            if (!el) break;
            yield return Tap(el.gameObject);
            yield return new WaitForSeconds(0.4f);
        }
    }

    static IEnumerator Tap(GameObject go)
    {
        var cam = Camera.main;
        if (cam) Pointer.Override = cam.WorldToScreenPoint(go.transform.position);
        go.SendMessage("OnMouseDown", SendMessageOptions.DontRequireReceiver);
        yield return new WaitForSeconds(0.1f);
        go.SendMessage("OnMouseUp", SendMessageOptions.DontRequireReceiver);
    }

    // Showtime is the last stretch of the fly-in: the dive and slam landing lead straight into the breath.
    public bool IsShowtime => _landingNear;
    bool _sawFlying, _landingNear;
    float _flyTime;

    void Update()
    {
        var p = Player.Instance;
        if (!p || _landingNear) return;
        if (p.BotFlying) { _sawFlying = true; _flyTime += Time.deltaTime; }
        if (_sawFlying && (!p.BotFlying || _flyTime > FlightSkip)) _landingNear = true;
    }

    const float FlightSkip = 2.2f;   // game-seconds of the fly-in to skip

    public void BeginAttract(Action onSegmentDone)
    {
        _bot = StartCoroutine(Play(onSegmentDone));
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-reeldebug") >= 0) StartCoroutine(DebugProbe());
    }

    // Logs what the first-person rig is doing, to see why an effect is or isn't on screen.
    IEnumerator DebugProbe()
    {
        var bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        for (int i = 0; i < 40; i++)
        {
            var p = Player.Instance;
            var cam = Camera.main;
            if (p && cam)
            {
                var fire = (GameObject)typeof(Player).GetField("fireBreathEffects", bf).GetValue(p);
                var fp = CameraScriptMain.Instance ? CameraScriptMain.Instance.firstPersonTransform : null;
                var vp = fire ? cam.WorldToViewportPoint(fire.transform.position) : Vector3.zero;
                var ps = fire ? fire.GetComponentsInChildren<ParticleSystem>() : new ParticleSystem[0];
                GamesSoup.Core.RenderProbe.Log("dragon", new Vector2(0.5f, 0.3f));
                Debug.Log($"[ReelDebug] t={Time.time:F1} fps={p.fpsState} tps={p.tpsState} canFire={p.BotCanFire} using={typeof(Player).GetField("isUsingSkill", bf)?.GetValue(p)} skill={p.activeSkill} " +
                          $"fireActive={(fire ? fire.activeInHierarchy : false)} fireVP={vp} fireScale={(fire ? fire.transform.lossyScale.x : 0):F2} particles={ps.Sum(x => x.particleCount)} " +
                          $"cam={cam.name}@{cam.transform.position} fpT={(fp ? fp.name + fp.position.ToString() : "-")} player={p.transform.position} fire@{(fire ? fire.transform.position.ToString() : "-")} fireParent={(fire ? fire.transform.parent.parent.name + fire.transform.parent.parent.position : "-")} spline={((Component)typeof(Player).GetField("splineFollower", bf).GetValue(p))?.name}");
            }
            yield return new WaitForSecondsRealtime(0.25f);
        }
    }

    IEnumerator Play(Action done)
    {
        var aim = FindFirstObjectByType<CameraControllerFPS>();
        bool wasPlaying = false;
        while (true)
        {
            var p = Player.Instance;
            var lm = LevelManager.instance;
            if (lm && lm.gameState) wasPlaying = true;
            else if (wasPlaying)
            {
                if (_holding) { InputManager.BotUp(); _holding = false; }
                yield return new WaitForSeconds(0.9f);
                done?.Invoke();
                yield break;
            }
            if (p && p.BotCanFire)
            {
                var target = ClosestEnemy();
                if (target && aim)
                {
                    // Ease the aim toward the target (~0.2 s) instead of snapping: quick, but a hand moved it.
                    var want = target.transform.position + Vector3.up * 1.2f;
                    if (!_aimSet) { _aimPoint = aim.transform.position + aim.transform.forward * 20f; _aimSet = true; }
                    _aimPoint = Vector3.SmoothDamp(_aimPoint, want, ref _aimVel, 0.18f, Mathf.Infinity, Time.unscaledDeltaTime);
                    aim.BotLookAt(_aimPoint);
                }
                Pointer.Override = new Vector3(Screen.width * 0.5f, Screen.height * 0.45f);
                InputManager.BotHold();
                _holding = true;
            }
            else if (_holding)
            {
                InputManager.BotUp();
                _holding = false;
            }
            yield return null;
        }
    }

    static Enemy ClosestEnemy()
    {
        var cam = Camera.main;
        if (!cam) return null;
        return FindObjectsByType<Enemy>(FindObjectsSortMode.None)
            .Where(e => e.alive && cam.WorldToViewportPoint(e.transform.position).z > 0)
            .OrderBy(e => (e.transform.position - cam.transform.position).sqrMagnitude)
            .FirstOrDefault();
    }

    public void Teardown()
    {
        if (_bot != null) StopCoroutine(_bot);
        if (_holding) InputManager.BotUp();
        Pointer.Override = null;
        DG.Tweening.DOTween.KillAll();
    }
}

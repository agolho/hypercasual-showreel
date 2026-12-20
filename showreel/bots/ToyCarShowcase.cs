using System;
using System.Collections;
using System.Linq;
using GamesSoup.Core;
using UnityEngine;

/// Attract bot for Toy Car Run: taps to start, then eases the brick car across the lane toward
/// the next block in its path so both guns chew through it, the way a player swerves.
public sealed class ToyCarShowcase : MonoBehaviour, IShowcaseGame
{
    const float Bounds = 3.6f;
    Coroutine _bot;
    float _drivenFor;
    float _xVel;

    public void Prepare(bool attract)
    {
        if (!attract) return;
        if (InputManager.instance) InputManager.instance.isUserInputLocked = true;
        if (GameManager.instance) GameManager.instance.levelNumberToDisplay = Mathf.Max(GameManager.instance.levelNumberToDisplay, 6);
        _bot = StartCoroutine(Bot());
    }

    public bool IsShowtime => _drivenFor > 1.2f;

    public void BeginAttract(Action onSegmentDone) { }   // the reel's timer ends the beat

    IEnumerator Bot()
    {
        yield return null;
        yield return new WaitForSeconds(0.3f);
        InputManager.OnClicked();               // "tap to start"
        InputManager.OnClickedUp();
        while (true)
        {
            var p = Player.Instance;
            if (!p || p.playerState != PlayerState.Runner) { yield return null; continue; }
            foreach (var lean in p.GetComponentsInChildren<Lean.Touch.LeanMultiUpdate>()) lean.enabled = false;   // the bot steers
            _drivenFor += Time.deltaTime;
            var t = p.transform;
            float target = PickLane(t.position);
            var pos = t.position;
            pos.x = Mathf.SmoothDamp(pos.x, target, ref _xVel, 0.45f, 6f);
            t.position = pos;
            yield return null;
        }
    }

    // Line up with the nearest block ahead; drift back to the middle when the road is clear.
    static float PickLane(Vector3 car)
    {
        var next = FindObjectsByType<Destroyable>(FindObjectsSortMode.None)
            .Where(d => d.gameObject.activeInHierarchy)
            .Select(d => d.transform.position)
            .Where(q => q.z > car.z + 1.5f && q.z < car.z + 22f)
            .OrderBy(q => q.z)
            .Cast<Vector3?>()
            .FirstOrDefault();
        return next.HasValue ? Mathf.Clamp(next.Value.x, -Bounds, Bounds) : 0f;
    }

    public void Teardown()
    {
        if (_bot != null) StopCoroutine(_bot);
        DG.Tweening.DOTween.KillAll();
    }
}

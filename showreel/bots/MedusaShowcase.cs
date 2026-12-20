using System;
using System.Collections;
using System.Linq;
using GamesSoup.Core;
using UnityEngine;

/// Attract bot for Medusa Action Master: skips the craft screen, then snaps the
/// snake hair at the nearest enemy's limbs, the way a player taps them.
public sealed class MedusaShowcase : MonoBehaviour, IShowcaseGame
{
    const float TapHold = 0.15f;
    const float TapGap = 0.35f;
    Coroutine _bot;

    public void Prepare(bool attract)
    {
        StartCoroutine(Haze());
        if (!attract) return;
        if (LevelManager.instance) LevelManager.instance.craftScreenActive = false;
        if (InputManager.instance) InputManager.instance.isUserInputLocked = true;
        if (Player.Instance) Player.Instance.activeSkill = Skills.Melee;   // limbs fly off: the most readable hit
        StartCoroutine(TapToStart());
    }

    // Distance haze in the sky's own colour, like Dragon's (the two share a template): the arena
    // otherwise ends in a hard line against the sky. Set after the level has applied its own fog colour.
    IEnumerator Haze()
    {
        yield return null;
        yield return null;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.62f, 0.9f, 1f);
        RenderSettings.fogStartDistance = 15f;
        RenderSettings.fogEndDistance = 260f;
    }

    IEnumerator TapToStart()
    {
        yield return null;                 // after every Start has subscribed
        FaceThePlayer();
        InputManager.BotDown();
        InputManager.BotUp();
    }

    // The levels park regular enemies facing away, so they turn round when the player arrives.
    // The bot strikes before that turn, so in the reel they would only show their backs: face them
    // toward their waypoint (where the player will stand) from the start. Bosses already do.
    static void FaceThePlayer()
    {
        foreach (var e in FindObjectsByType<Enemy>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!e.waypoint || e.active) continue;
            var to = e.waypoint.transform.position - e.transform.position;
            to.y = 0;
            if (to.sqrMagnitude > 0.01f) e.transform.rotation = Quaternion.LookRotation(to);
        }
    }

    public bool IsShowtime => Player.Instance && Player.Instance.InFpsView;

    public void BeginAttract(Action onSegmentDone) => _bot = StartCoroutine(Play(onSegmentDone));

    IEnumerator Play(Action done)
    {
        while (true)
        {
            var p = Player.Instance;
            if (p && (p.Finished || !p.alive))
            {
                yield return new WaitForSeconds(0.9f);   // let the victory turn land, then cut
                done?.Invoke();
                yield break;
            }
            if (p && p.alive && p.readyToAttack && Snakes.Instance && Snakes.Instance.attackEnabled)
            {
                var part = PickBodyPart();
                if (part)
                {
                    Pointer.Override = Camera.main.WorldToScreenPoint(part.transform.position);
                    part.SendMessage("OnMouseDown", SendMessageOptions.DontRequireReceiver);
                    yield return new WaitForSeconds(TapHold);
                    part.SendMessage("OnMouseUp", SendMessageOptions.DontRequireReceiver);
                    yield return new WaitForSeconds(TapGap);
                    continue;
                }
            }
            yield return null;
        }
    }

    static BodyPart PickBodyPart()
    {
        var cam = Camera.main;
        if (!cam) return null;
        return FindObjectsByType<BodyPart>(FindObjectsSortMode.None)
            .Where(b =>
            {
                var e = b.GetComponentInParent<Enemy>();
                if (!e || !e.active || !e.alive) return false;
                var v = cam.WorldToViewportPoint(b.transform.position);
                return v.z > 0 && v.x > 0.05f && v.x < 0.95f && v.y > 0.1f && v.y < 0.9f;
            })
            .OrderBy(b => (b.transform.position - cam.transform.position).sqrMagnitude)
            .ThenBy(_ => UnityEngine.Random.value)
            .FirstOrDefault();
    }

    public void Teardown()
    {
        if (_bot != null) StopCoroutine(_bot);
        Pointer.Override = null;
        DG.Tweening.DOTween.KillAll();
    }
}

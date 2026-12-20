using System;
using System.Collections;
using GamesSoup.Core;
using UnityEngine;

/// Attract bot for Guitar Hi Rush: nails the strum circles and swipes in time with the
/// song for a few bars, then hits Fight and lands every punch on the beat.
public sealed class GuitarShowcase : MonoBehaviour, IShowcaseGame
{
    const float StrumBeforeFight = 2.6f;   // seconds of guitar after showtime before the fight starts
    const float PlayerPunch = 4;           // damage per hit, so a fight fits in the beat

    bool _attract, _fightStarted;
    float _songTime;
    Coroutine _bot;

    const string GuitarLevelKey = "GuitarLevel";
    const int TopGuitarLevel = 2;
    int _savedGuitarLevel = -1;

    public void Prepare(bool attract)
    {
        _attract = attract;
        if (!attract) return;
        if (GameManager.instance) GameManager.instance.tutorialActive = false;   // tutorial freezes time on each tap
        // Show the top-tier guitar (the game's last upgrade, level 2) instead of the starter one.
        // IdleManager reads the pref in Start and Guitar reads IdleManager in its own Start, in either
        // order, so set both; Teardown puts the player's own pref back.
        _savedGuitarLevel = PlayerPrefs.GetInt(GuitarLevelKey);
        PlayerPrefs.SetInt(GuitarLevelKey, TopGuitarLevel);
        if (IdleManager.Instance) IdleManager.Instance.guitarLevel = TopGuitarLevel;
        _bot = StartCoroutine(Strum());
    }

    // Showtime once the song has been going a moment, so the beat opens mid-groove.
    public bool IsShowtime => _songTime > 1.2f;

    void Update()
    {
        if (BeatManager.Instance && BeatManager.Instance.songStarted) _songTime += Time.deltaTime;
    }

    // The solo layer needs a 16-hit combo and then waits for the next 8-beat bar, which a 10-second
    // beat only reaches at its very end. Start the reel's player on a 15 streak: the first perfect taps
    // level the music up and the solo is in by the time the fight starts.
    const int ReelComboHead = 15;

    IEnumerator Strum()
    {
        yield return null;
        while (!Player.Instance || !BeatManager.Instance || !BeatManager.Instance.songStarted) yield return null;
        Player.Instance.comboCount = Mathf.Max(Player.Instance.comboCount, ReelComboHead);
        while (true)
        {
            var input = PlayerInputManager.Instance;
            if (input && Player.Instance && Player.Instance.gameState == GameStates.Idle)
            {
                // Tap only inside the "perfect" band, so the combo never breaks and the music levels up to the solo.
                if (input.BotTapShowing && Mathf.Abs(input.BotCircleX) < 20f)
                {
                    input.Click();
                    yield return new WaitForSeconds(0.2f);
                    continue;
                }
                if (input.sliderActive && input.activeItem && input.activeItem.activeInHierarchy)
                {
                    var slider = input.activeItem.GetComponentInChildren<BeatSliderInput>();
                    if (slider)
                    {
                        slider.BotSwipe(0.3f);
                        yield return new WaitForSeconds(0.5f);
                        continue;
                    }
                }
            }
            yield return null;
        }
    }

    public void BeginAttract(Action onSegmentDone) => StartCoroutine(Play(onSegmentDone));

    IEnumerator Play(Action done)
    {
        float t = 0;
        while (t < StrumBeforeFight) { t += Time.deltaTime; yield return null; }

        if (_bot != null) StopCoroutine(_bot);
        _fightStarted = true;
        UIManager.instance.FightButton();
        Player.Instance.playerDmg = Mathf.Max(Player.Instance.playerDmg, (int)PlayerPunch);

        while (true)
        {
            var p = Player.Instance;
            if (LevelManager.instance.levelWon || p.dead)
            {
                yield return new WaitForSeconds(1.2f);
                done?.Invoke();
                yield break;
            }
            var pin = PlayerInputManager.Instance;
            bool onCircle = pin.BotCircleActive ? Mathf.Abs(pin.BotCircleX) < 40f : pin.BotOnBeat;   // both count as perfect
            if (p.inPlaceFight && p.canAttack && onCircle)
            {
                PlayerInputManager.Instance.Click();
                yield return new WaitForSeconds(0.25f);
                continue;
            }
            yield return null;
        }
    }

    public void Teardown()
    {
        if (_savedGuitarLevel >= 0) { PlayerPrefs.SetInt(GuitarLevelKey, _savedGuitarLevel); _savedGuitarLevel = -1; }
        StopAllCoroutines();
        DG.Tweening.DOTween.KillAll();
    }
}

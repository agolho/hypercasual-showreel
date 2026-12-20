using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class BeatManager : MonoBehaviour
{
    public static BeatManager Instance;
    [SerializeField] private bool quiet;
    [SerializeField] private bool metronome;
    public Text beatText;
    
    [Header("Constants")]
    public float bpm = 120f;
    public bool songStarted;
    
    [SerializeField] private AudioHighPassFilter[] highPassFilters;
    [SerializeField] private AudioLowPassFilter[] lowPassFilters;
    
    [SerializeField] private Image bpmImage,fillImage;
    [SerializeField] private AudioSource audioSource,metronomeAudioSource;
    [SerializeField] private AudioSource drumLayer, bassLayer, rhythmLayer,rhythmLayer2, leadLayer,leadLayer2;
    [SerializeField] private AudioSource fxCh1, fxCh2;
    [SerializeField] [Range(0, 2f)] private float musicStartDelay;
    
    [Header("Tap Mechanic")] 
    //[SerializeField] private TapButton tapButton;
    private TapButton _currentTapButton;
    
    [Header("Music Levels")]
    public int musicLevel = 0;
    [SerializeField] private MusicLevel[] musicLevels;
    
    private float _beatInterval; 
    private float _beatIntervalHalf; 
    public float timer = 0f;
    public float halfTimer;
    public float quadrupleTimer;
    private int _currentBeat = 0;
    private int _currentBeat8 = 1;
    private int _currentBeat16 = 1;
    private bool _startCounting;

    private List<AudioSource> _playingSources = new List<AudioSource>();

    public static event Action Beat,Beat8,Beat16,HalfBeat,LevelUp,LevelDown;
    private void Awake()
    {
        Instance = this;
    }
    private void Start() {
        _beatInterval = 60f / bpm;
        _beatIntervalHalf = 60f / (bpm * 2);

        SetUnsetQuietMode();
        StartMusic();
    }

    private void SetUnsetQuietMode() {
        drumLayer.gameObject.SetActive(!quiet);
        bassLayer.gameObject.SetActive(!quiet);
        rhythmLayer.gameObject.SetActive(!quiet);
        rhythmLayer2.gameObject.SetActive(!quiet);
        leadLayer.gameObject.SetActive(!quiet);
        leadLayer2.gameObject.SetActive(!quiet);
        fxCh1.gameObject.SetActive(!quiet);
        fxCh2.gameObject.SetActive(!quiet);
    }

    private void StartMusic() {
        Invoke(nameof(StartCountingBeats),musicStartDelay);
    }

    private void StartCountingBeats() {
        songStarted = true;
        _startCounting = true;
        MusicLevelStart();
        Player.Instance.StartIdle();
    }

    public void HighPassOn() {
        foreach (var afx in highPassFilters) afx.enabled = true;
    }

    public void HighPassOff() {
        foreach (var afx in highPassFilters) afx.enabled = false;
    }

    public void LowPassOn() {
        foreach (var afx in lowPassFilters)
        {
            afx.enabled = true;
            var t = 10000;
            DOTween.To(() => t, x => t = x, 10, 2)
                .OnUpdate(() =>
                {
                    afx.cutoffFrequency = t;
                });
        }
    }
    private bool _lowPassCheck;
    public void LowPassOnTutorial() {
        if (_lowPassCheck) return;
        _lowPassCheck = true;
        foreach (var afx in lowPassFilters)
        {
            afx.enabled = true;
            afx.cutoffFrequency = 1000;
        }
    }

    public void LowPassOff() {
        _lowPassCheck = false;
        foreach (var afx in lowPassFilters)
        {
            afx.enabled = false;
            afx.cutoffFrequency = 10000;
        }
    }
    
    
    private void Update() {
        if (!_startCounting) return;
        CountBeats();
        CountHalves();
        beatText.text = ""+ _currentBeat16;
    }
    
    private void CountBeats()
    {
        timer += Time.deltaTime;
        quadrupleTimer += Time.deltaTime;
        quadrupleTimer %= _beatInterval * 4;
        
        if (timer < _beatInterval) return;
        timer -= _beatInterval;

        _currentBeat = (_currentBeat + 1) % 4;
        _currentBeat8 = (_currentBeat8 + 1) % 8;
        _currentBeat16 = (_currentBeat16 + 1) % 16;

        if (_currentBeat8 == 0) OnBeat8();
        if (_currentBeat16 == 0) OnBeat16();

        OnBeat();
    }

    private void CountHalves() {
        halfTimer += Time.deltaTime;
        if (!(halfTimer >= _beatIntervalHalf)) return;
        halfTimer -= _beatIntervalHalf;
        OnHalfBeat();
        PlayMetronome();
    }
    private void PlayMetronome()
    {
        if (metronome) metronomeAudioSource.Play();
    }

    public void SuccessfulTap()
    {
        //if (_currentTapButton == null) return;
        AddToCombo();
        //Destroy(_currentTapButton.gameObject);
        Player.Instance.SuccessfulTap();
        SoundEffectManager.Instance.PlaySuccess();
    }

    public void BadTap()
    {
        //if (!_currentTapButton) return;
        //Destroy(_currentTapButton.gameObject);
        ResetCombo();
        Player.Instance.BadTap();
        SoundEffectManager.Instance.PlayFail();
    }

    private static void OnBeat()
    {
        Beat?.Invoke();
    }

    private void AddToCombo()
    {
        Player.Instance.comboCount++;
        if(Player.Instance.comboCount == 1) VFXManager.Instance.LevelUp();
        
        if (musicLevel > musicLevels.Length - 1) musicLevel = musicLevels.Length - 1;
        if (Player.Instance.comboCount > musicLevels[musicLevel].requiredComboCount -1)
        {
            MusicLevelUp();
        }
        UpdateComboUI();
    }

    #region MusicLevels

    public void ResetMusicLevel() {
        musicLevel = 0;
        Beat += PlayMusicLevelCard;
    }
    private void MusicLevelStart() {
        PlayMusicLevelCard();
    }
    private void MusicLevelUp()
    {
        musicLevel++;
        if (musicLevel > musicLevels.Length-1) musicLevel = musicLevels.Length -1;
        if(musicLevel >= 2) VFXManager.Instance.PlayElectricity(true);
        OnLevelUp();
        Beat8 += PlayMusicLevelCard;
        VFXManager.Instance.LevelUp();
        //if(musicLevel == 2) Beat8 += PlayBassLayer;
        //if(musicLevel == 3) Beat8 += PlayRhythmLayer;
    }

    private void MusicLevelDown() {
        _failAmount = 0;
        musicLevel--;
        OnLevelDown();
        if (musicLevel < 0) musicLevel = 0;
        PlayMusicLevelCard();
        //if(musicLevel == 1) bassLayer.Stop();
        //if(musicLevel == 2) rhythmLayer.Stop();
    }

    private void GetOutOfMusicLoop() {
        Beat -= PlayMusicLevelCard;
    }
    private void PlayMusicLevelCard() {
        Beat8 -= PlayMusicLevelCard;
        Beat8 += GetOutOfMusicLoop;
        var index = musicLevel;
        
        //Drums
        if (musicLevels[index].drums) drumLayer.Play();
        else drumLayer.Stop();
        //Bass
        if (musicLevels[index].bass) bassLayer.Play();
        else bassLayer.Stop();
        //Rhythm
        if (musicLevels[index].rhythm) rhythmLayer.Play();
        else rhythmLayer.Stop();
        //Rhythm2
        if (musicLevels[index].rhythm2) rhythmLayer2.Play();
        else rhythmLayer2.Stop();
        //Lead
        if (musicLevels[index].lead) leadLayer.Play();
        else leadLayer.Stop();
        //Lead2
        if (musicLevels[index].lead2) leadLayer2.Play();
        else leadLayer2.Stop();
    }

    #endregion

    private int _failAmount;
    private void ResetCombo()
    {        
        Player.Instance.comboCount = 0;
        _failAmount++;
        if(_failAmount > 1) MusicLevelDown();
        UpdateComboUI();
    }
    
    private void UpdateComboUI()
    {
        UIManager.instance.UpdateComboUI();
    }

    private static void OnBeat16()
    {
        Beat16?.Invoke();
    }

    private static void OnBeat8()
    {
        Beat8?.Invoke();
    }

    private static void OnLevelUp() {
        LevelUp?.Invoke();
    }

    private static void OnHalfBeat() {
        HalfBeat?.Invoke();
    }

    private static void OnLevelDown() {
        LevelDown?.Invoke();
    }
}
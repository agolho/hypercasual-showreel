using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class Gate : MonoBehaviour {
    
    [SerializeField] private BonusType bonusType;
    [SerializeField] private float bonusAmount;

    [Space] 
    [SerializeField] private bool giveBrick;
    [SerializeField] private int totalHp;
    [SerializeField] private int requiredHits;
    private int _currentHits;
    [Space] 
    [SerializeField] private ParticleSystem buffFx;
    [SerializeField] private ParticleSystem hitFx;
    [SerializeField] private CraftableBrick craftablePrefab;
    [SerializeField] private Transform spawnTransform;
    [SerializeField] private GameObject gateArea;
    private List<Renderer> _disabledBricks = new List<Renderer>();

    [Space]
    [Header("Display Elements")] 
    [SerializeField] private Text gateText;
    [SerializeField] private Text bonusText;
    [SerializeField] private Image[] fillImages;
    
    [Space]
    [SerializeField] private CrossSectionPlane csPlane;
    [SerializeField] private Renderer displayBrickRenderer;
    [SerializeField] private Transform quad, qStart, qEnd;
    
    [Header("Coloring")]
    [SerializeField] private Renderer[] gateRenderers;
    [SerializeField] private Material redMat, greenMat;
    [SerializeField] private Image gateImage;
    [SerializeField] private Image roadImage;
    [SerializeField] private Color greenColor, redColor;
    
    [Header("Hit Text")] 
    [SerializeField] private RectTransform hitText, hitTextStart;
    [SerializeField] private Text hitTextContent;
    
    
    [Header("Creative")] 
    public Vector3 initialDisplayBrickScale;
    [SerializeField] private Transform brickParent;
    public float fillPercentage;
    [SerializeField] private Text percentage;
    [SerializeField] private ParticleSystem growFx;
    [SerializeField] private Color disableColor = Color.gray;
    
    private void Start() {
        /*
        for (int i = 0; i < requiredBrickCount; i++)
        {
            bricks[bricks.Length - i - 1].enabled = false;
            _disabledBricks.Add(bricks[bricks.Length - i - 1]);
        }
        */
        _currentHits = totalHp - requiredHits;
        var t = (float)_currentHits / totalHp;
        foreach (var fi in fillImages) {
            fi.fillAmount = t;
        }
        csPlane.mat1 = displayBrickRenderer.material;
        quad.transform.position = Vector3.Lerp(qStart.position, qEnd.position, t);
        if(giveBrick) initialDisplayBrickScale = brickParent.localScale;
        SetGateText();
        SetGateColor();
    }

    void SetGateText() {
        var s = "";
        Color nCol = default;
        if (bonusType == BonusType.FireRate)
        {
            s += "Fire Rate";
            nCol = craftablePrefab.fireRateMaterial.color;
        }

        if (bonusType == BonusType.FirePower)
        {
            s += "Fire Power";
            nCol = craftablePrefab.firePowerMaterial.color;
        }

        if (bonusType == BonusType.BulletSize)
        {
            s += "Bullet Size";
            nCol = craftablePrefab.bulletSizeMaterial.color;
        }

        if (bonusType == BonusType.BulletSpeed)
        {
            s += "Bullet Speed";
            nCol = craftablePrefab.bulletSpeedMaterial.color;
        }
        
        if (bonusType == BonusType.Range)
        {
            s += "Range";
            nCol = craftablePrefab.bulletSpeedMaterial.color;
        }

        //s += bonusAmount;
        
        var maxLimitTotal = LevelManager.instance.currentLevel.maxGateUpgradeTotal;
        if (bonusType == BonusType.FireRate) {
            if (bonusAmount > maxLimitTotal * .1f)
                bonusAmount = maxLimitTotal * .1f;
        }
        else {
            if (bonusAmount > maxLimitTotal)
                bonusAmount = maxLimitTotal;
        }
        
        gateText.text = s;
        var sign = "+";
        sign = bonusAmount < 0 ? "-" : "+";
        if (!giveBrick)
        {
            var bonusDisplay = bonusAmount;
            bonusDisplay *= 10;
            bonusText.text = bonusDisplay.ToString("F0");
        }
        displayBrickRenderer.material.SetColor("_BaseColor", nCol);
        
        CalculatePercentage();
    }
    
    private void ChangeGateColor(Color color) {
        foreach (var gr in gateRenderers) {
            // gr.material.DOColor(color, .2f);
            gateImage.DOColor(color, .2f);
        }

        if (!giveBrick) return;
        if (_complete) return;
        displayBrickRenderer.gameObject.SetActive(false);
        //displayBrickRenderer.material.DOColor(color, .2f);
        hitFx.Play();
    }

    private void OnTriggerEnter(Collider other) {
        if (!other.transform.CompareTag($"Player")) return;
        ChangeGateColor(disableColor);
        if (giveBrick) return;
        if (Player.Instance.lastUpgradeTime +  SettingsManager.Instance.gateCooldown > Time.time) return;
        Player.Instance.lastUpgradeTime = Time.time;
        
        GivePlayerBonus();
        GateComplete();
    }

    public void BulletHit(float amount) {
        ShowHitText();

        if (!giveBrick)
        {
            IncreaseBonus();   
            hitFx.Play();
            transform.DOComplete();
            transform.DOScale(Vector3.one * 1.1f, .07f).SetLoops(2, LoopType.Yoyo);
            return;
        }
        hitFx.Play();
        for (int i = 0; i < (int)amount; i++) {
            AddBrick();
        }

        displayBrickRenderer.transform.DOScale(Vector3.one * 110, .07f).SetLoops(2, LoopType.Yoyo);
    }

    void IncreaseBonus() {
        var effect = Player.Instance.firePower;
        var maxLimit = LevelManager.instance.currentLevel.maxGateUpgradeByFire;
        var maxLimitTotal = LevelManager.instance.currentLevel.maxGateUpgradeTotal;
        if (effect > maxLimit)
            effect = maxLimit;
        if (bonusType == BonusType.FireRate) {
            bonusAmount += .1f * effect;
            if (bonusAmount > maxLimitTotal * .1f)
                bonusAmount = maxLimitTotal * .1f;
        }
        else {
            bonusAmount += effect;
            if (bonusAmount > maxLimitTotal)
                bonusAmount = maxLimitTotal;
        }

        if (bonusAmount is < .1f and > -.1f) bonusAmount = 0;
        var sign = bonusAmount < 0 ? "" : "+";
        var displayBonus = bonusAmount * 10;
        bonusText.text = sign + displayBonus.ToString("F0") ;

        SetGateColor();
    }

    void ShowHitText() {
        hitText.DOComplete();
        hitText.gameObject.SetActive(true);
        hitTextContent.text = "+"+ Player.Instance.firePower.ToString("F0");
        hitText.position = hitTextStart.position;
        hitText.DOLocalMoveY(hitText.localPosition.y + .5f, .15f).OnComplete(() => {
            hitText.gameObject.SetActive(false);
        });
    }
    
    private void SetGateColor() {
        if (giveBrick) return;
        var mat = greenMat;
        var col = greenColor;
        if (bonusAmount >= 0)
        {
            mat = greenMat;
            col = greenColor;
        }
        else
        {
            mat = redMat;
            col = redColor;
        }

        foreach (var gr in gateRenderers)
        {
            gr.material = mat;
        }
        gateImage.color = col;
        roadImage.color = col;
    }

    private void AddBrick() {
        DOTween.Complete(this);
        var now= fillImages[1].fillAmount;
        _currentHits++;
        var t = (float)_currentHits / totalHp;

        var newFillAmount = t;
        var q = now;
        DOTween.To(() => q, x => q = x, newFillAmount,.1f).OnUpdate(() => {
            fillImages[1].fillAmount= q;
        });
        
        if (_currentHits >= totalHp)
        {
            GateComplete();
            return;
        }
        CalculatePercentage();
        growFx.Play();
    }
    
    private void CalculatePercentage() {
        if (!giveBrick) return;
        var p = (float)_currentHits / totalHp;
        fillPercentage = p * 100 + 5;

        if (giveBrick) percentage.text = fillPercentage.ToString("F0") + "%";
        brickParent.localScale = initialDisplayBrickScale * p * 1.2f;
    }

    private bool _complete;
    private CraftableBrick _brickInstance;
    private void GateComplete() {
        if (_complete) return;
        _complete = true;
        gateArea.SetActive(false);
        buffFx.Play();
        FadeImage();
        
        //Invoke(nameof(HideGate),.25f);
        
        if (giveBrick)
        {
            Invoke(nameof(HideGate),.25f);
        }
        else
        {
            HideGate();
        }
        
        if (!giveBrick) return;
        var gateTransform = transform;
        var pos = gateTransform.position;
        pos.y = 3; 
        _brickInstance = Instantiate(craftablePrefab, spawnTransform.position, spawnTransform.rotation);
        _brickInstance.transform.localScale = spawnTransform.localScale;
        _brickInstance.transform.DOScale(Vector3.one,.5f);
        _brickInstance.transform.DORotate(craftablePrefab.transform.eulerAngles, .25f);
        _brickInstance.SetBonus(bonusType, bonusAmount);
        displayBrickRenderer.enabled = false;
        
        pos.y = 0;
        pos.z += 2;
        _brickInstance.transform.DOJump(pos, 4, 1, .75f).OnComplete(() =>
        {
            Invoke(nameof(GoToConveyor),.25f);
        });        
    }

    void GoToConveyor() {
        var gateTransform = transform;
        var pos = gateTransform.position;
        pos.x = -4.7f;
        pos.y = 0;
        pos.z += 7f;
        _brickInstance.transform.DOJump(pos, 4, 1, .5f).OnComplete(() => {
            _brickInstance.GoForward(); 
        });
    }

    void FadeImage() {
        foreach (var fi in fillImages) {
            fi.DOFade(0, 2);
        }
    }

    void HideGate() {
        buffFx.Play();
        buffFx.transform.SetParent(null);
        gameObject.SetActive(false);
    }

    void GivePlayerBonus() {
        var right = false;
        Slot parentSlot;
        
        if (bonusAmount < 0) bonusAmount = 0;
        if (bonusType == BonusType.FirePower) {
            Player.Instance.IncreaseFirePower(bonusAmount, out parentSlot);
        }
        if (bonusType == BonusType.FireRate) {
            Player.Instance.IncreaseFireRate(bonusAmount, false, out parentSlot);
            Player.Instance.IncreaseFireRate(bonusAmount, true,  out parentSlot);
        }
        
        if (bonusType == BonusType.Range) {
            Player.Instance.ModifyRange(bonusAmount, false, out parentSlot);
            Player.Instance.ModifyRange(bonusAmount, true,  out parentSlot);
        }
        
        //Car upgrades
        if (bonusType == BonusType.BulletSize) {
            Player.Instance.ModifyBulletSize(bonusAmount, out parentSlot);
        }

        if (bonusType == BonusType.BulletSpeed) {
            Player.Instance.ModifyBulletSpeed(bonusAmount, out parentSlot);
        }
    }
}
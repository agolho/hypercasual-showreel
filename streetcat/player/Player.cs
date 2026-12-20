using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Animancer;
using DG.Tweening;
using Interfaces;
using Managers;
using OnOffAI;
using StateMachine.PlayerStates;
using UnityEngine;


[Serializable]
public class PlayerStats
{
    public float hp = 5;
    [HideInInspector] public float currentHp;
    public float damage = 1;
    public float attackSpeed = 1;
    public float chanceToCriticalHit = 1;
    public float chanceToExtraResource = 1;
    
    public WeaponType equippedWeaponType = WeaponType.None;
    public ArmorType equippedArmorType = ArmorType.None;
    public int bodyArmorLevel = 0;
    public int helmetArmorLevel = 0;
    public int kneesArmorLevel = 0;
    
    [Header("Drone Settings")]
    public int droneDamage = 1;
    public float droneAttackSpeed = 1;
    
    [Header("Attack Speed Settings")]
    public int attackSpeedStepAmount = 100;
    public float minimumAttackSpeedInSeconds = .5f;
    public float maximumAttackSpeedInSeconds = 2.5f;


    public void Initialize()
    {
        currentHp = hp;
    }
    
    public void EquipWeapon(WeaponType weaponType)
    {
        equippedWeaponType = weaponType;
        GameManager.Instance.settings.weaponSettings.GetWeaponStats(weaponType, out var damageModifier, out var attackSpeedModifier);
        IncreaseDamagePercentage(damageModifier);
        ModifyAttackSpeedPercentage(attackSpeedModifier);
    }

    public void UnEquipWeapon(WeaponType weaponType)
    {
        equippedWeaponType = WeaponType.None;
        GameManager.Instance.settings.weaponSettings.GetWeaponStats(weaponType, out var damageModifier, out var attackSpeedModifier);
        IncreaseDamagePercentage(-damageModifier);
        ModifyAttackSpeedPercentage(-attackSpeedModifier);
    }
    
    public void EquipArmor(ArmorType armorType)
    {
        equippedArmorType = armorType;
        GameManager.Instance.settings.armorSettings.GetArmorStats(armorType,1, out var hpModifier, out var attackSpeedModifier);
        ModifyHpPercentage(hpModifier);
        ModifyAttackSpeedPercentage(attackSpeedModifier);
    }

    public void UpgradeArmor(ArmorType armorType)
    {
        int armorLevel = 0;
        if (armorType == ArmorType.Body)
        {
            bodyArmorLevel++;
            armorLevel = bodyArmorLevel;
        }

        if (armorType == ArmorType.Helmet)
        {
            helmetArmorLevel++;
            armorLevel = helmetArmorLevel;
        }

        if (armorType == ArmorType.Knees)
        {
            kneesArmorLevel++;
            armorLevel = kneesArmorLevel;
        }
        GameManager.Instance.settings.armorSettings.GetArmorStats(armorType, armorLevel, out var hpModifier, out var attackSpeedModifier);
        ModifyHpPercentage(hpModifier);
        ModifyAttackSpeedPercentage(attackSpeedModifier);
    }
    
    public void ModifyAttackSpeedPercentage(int percentage)
    {
        attackSpeed += attackSpeed * percentage * .01f;
    }
    
    public void IncreaseAttackSpeed(int amount)
    {
        attackSpeed += amount;
    }

    public void IncreaseDamagePercentage(int percentage)
    {
        damage += damage * percentage * .01f;
    }
    
    public void IncreaseDamage(int amount)
    {
        damage += amount;
    }
    
    public void ModifyHpPercentage(int percentage)
    {
        hp += hp * percentage * .01f;
    }
    
    public void IncreaseHp(int amount)
    {
        hp += amount;
    }
    
    public void IncreaseChanceToCriticalHit(int percentage)
    {
        chanceToCriticalHit += chanceToCriticalHit * percentage * .01f;
    }
    
    public void IncreaseChanceToExtraResource(int percentage)
    {
        chanceToExtraResource += chanceToExtraResource * percentage * .01f;
    }
    
    public float GetAttackSpeedInSeconds()
    {
        var stepSize = (maximumAttackSpeedInSeconds - minimumAttackSpeedInSeconds) / attackSpeedStepAmount;
        var speedInSeconds = maximumAttackSpeedInSeconds - (stepSize * attackSpeed);
        if(speedInSeconds < minimumAttackSpeedInSeconds) return minimumAttackSpeedInSeconds;
        return speedInSeconds;
    }
    public float GetAnimationSpeed()
    {
        var attackSpeedParameter = Mathf.Lerp(0,1,attackSpeed/100) + .6f;
        return attackSpeedParameter;
    }

    public void IncreaseSpeed(int amount)
    {
        
    }

    public void IncreaseRangeSpeed(int obj)
    {
    }

    public void IncreaseRangeDamage(int obj)
    {
        
    }

    public void ModifyHp(int i)
    {
        currentHp += i;
        if (currentHp <= 0)
        {
            Player.Instance.Die();
        }
    }

    public int GetDroneDamage()
    {
        return droneDamage;
    }

    public void ResetStats()
    {
        currentHp = hp;
    }
}
public class Player : MonoBehaviour, IDamageable
{
    public static Player Instance;
    public PlayerState CurrentState { get; set; }
    [HideInInspector] public PlayerModel playerModel;
    private readonly Dictionary<Type, PlayerState> mStates = new Dictionary<Type, PlayerState>();
    [SerializeField] private List<StateData> mTaskList = new List<StateData>();
    [SerializeField] private List<AI> attackingAIList = new List<AI>();

    [Header("FXs")] 
    [SerializeField] private ParticleSystem hitFX;
    [SerializeField] private Transform hitFXTransform;
    
    public bool playerInitialized;
    public PlayerStats playerStats = new PlayerStats();

    [Header("FightComponents")] 
    [SerializeField] private PlayerDamager catDamager;
    [SerializeField] private GameObject playerWeapon;
    [SerializeField] private HealthBar healthBar;
    private void Awake()
    {
        Instance = this;
    }
    
    public void InitializePlayer()
    {
        if (playerInitialized) return;
        GetAndInitializeModel();
        GetPlayerMovement().Initialize(this);
        InitializeStates();
        
        EventManager.AddTaskEvent += OnNewTaskEvent;
        EventManager.RemoveTaskEvent += OnRemoveTaskEvent;
        StartGameWithInitialState();
        playerStats.Initialize();
        playerInitialized = true;
    }

    public void StartWithSavedPosition(Vector3 sp)
    {
        transform.position = (Vector3)sp;
        Invoke(nameof(HideLoadingScreenAfterPlayerIsPositioned),.5f);
    }
    
    void HideLoadingScreenAfterPlayerIsPositioned()
    {
        UIManager.Instance.HideLoadingScreen();
    }
    
    public void SetPlayerSavedPosition(Vector3 pos, bool defaultPos = false)
    {
        if (defaultPos) pos = transform.position;
        DataManager.SaveData("PlayerSavedPosition", pos);
    }

    private void Update()
    {
        CurrentState?.OnUpdate();
    }

    private void GetAndInitializeModel()
    {
        playerModel = GetComponentInChildren<PlayerModel>();
        playerModel.Init();
    }

    public AnimancerComponent PlayerAnimancer() => playerModel.ModelAnimancer();
    public PlayerMovement GetPlayerMovement() => playerModel.GetPlayerMovement();

    private string cachedAnimationTrigger = "";
    
    private void StartGameWithInitialState()
    {
        CurrentState = GetState<FreeRoamState>();
        CurrentState.EnterState(new FreeStateData());
    }

    private void InitializeStates()
    {
        mStates.Clear();
        var allStates = GetComponents<PlayerState>();
        foreach (PlayerState state in allStates)
        {
            mStates[state.GetType()] = state;
            state.player = this;
        }
    }

    #region StateTransitions

    private void ChangeState(StateData stateData)
    {
        CurrentState.ExitState();
        CurrentState = stateData.PlayerState;
        CurrentState.EnterState(stateData);
    }

    public T GetState<T>() where T : PlayerState
    {
        if (mStates.ContainsKey(typeof(T)))
        {
            return (T)mStates[typeof(T)];
        }

        return null;
    }

    #endregion

    #region Task List
    private void OnNewTaskEvent(StateData stateData)
    {
        AddToTaskList(stateData); 
        
        if(stateData.PlayerState != CurrentState) 
            ChangeState(stateData);
    }

    private void OnRemoveTaskEvent(StateData stateData)
    {
        if(stateData == null) Debug.LogWarning("RemoveTaskEvent raised with no state data");
        if (stateData != null)
        {
            RemoveFromTaskList(stateData);
            if(mTaskList.Count > 0) CheckState(mTaskList[^1]);
            else
            {
                CheckState(new FreeStateData());
            }
        }
    }

    public Transform GetPlayerResourceTargetTransform()
    {
        return transform;
    }

    private void CheckState(StateData stateData)
    {
        if (stateData.PlayerState == CurrentState)
        {
            CurrentState.RefreshState(stateData);
            return;
        }
        ChangeState(stateData);
    }

    private void AddToTaskList(StateData stateData)
    {
        mTaskList.Add(stateData);
        CheckState(stateData);
    }

    private void RemoveFromTaskList(StateData stateData)
    {
        mTaskList.Remove(stateData);
    }
    
    #endregion

    #region FightEvents

    private bool _hasAIsFollowing;
    public void AddToAttackingAIList(AI ai)
    {
        if(!attackingAIList.Contains(ai))
            attackingAIList.Add(ai);
        InvokeFightStartEvent();
        UpdateDroneEnemyList();
    }

    public void RemoveFromAttackingAIList(AI ai)
    {
        if(attackingAIList.Contains(ai))
            attackingAIList.Remove(ai);
        InvokeFightEndEvent();
        UpdateDroneEnemyList();

    }

    void InvokeFightStartEvent()
    {
        if(_hasAIsFollowing) return;
        _hasAIsFollowing = true;
        EventManager.OnPlayerEnterFightArea.Invoke();   
    }

    void InvokeFightEndEvent()
    {
        if(attackingAIList.Count > 0) return;
        _hasAIsFollowing = false;
        EventManager.OnPlayerExitFightArea.Invoke();
        Invoke(nameof(StartHealing),2f);
    }

    private void StartHealing()
    {
        healRoutine = StartCoroutine(Heal(1));
    }

    public void EnableDamager()
    {
        catDamager.gameObject.SetActive(true);
    }
    #endregion


    public void PlayerWeaponUpgrade()
    {
        playerModel.transform.DOLocalMoveY(.5f, .15f).OnComplete(() =>
        {
            playerModel.transform.DOMoveY(0, .1f);
        });
        
        playerWeapon.SetActive(true);
        playerWeapon.transform.DOScale(Vector3.one * 1.5f, .15f).OnComplete(() =>
        {
            playerWeapon.transform.DOScale(Vector3.one, .1f);
        });
        Invoke(nameof(HideWeapon),1.5f);
    }

    void HideWeapon()
    {
        playerWeapon.transform.DOScale(Vector3.one * .1f, .15f).OnComplete(() =>
        {
            playerWeapon.SetActive(false);
        });
    }

    public void DealDamage(int amount)
    {
        
    }

    private Coroutine healRoutine;
    public void TakeDamage(int amount, bool isCritical = false)
    {
        Debug.Log("Player got damaged");
        EventManager.OnPlayerGotHit.Invoke();
        hitFX.transform.position = hitFXTransform.position;
        hitFX.Play();
        healthBar.gameObject.SetActive(true);
        healthBar.UpdateHealthBarOnDamage((int)playerStats.currentHp, amount, (int)playerStats.hp);
        playerStats.ModifyHp(-amount);

        if (attackingAIList.Count > 0) return;
        if(healRoutine != null) StopCoroutine(healRoutine);
        healRoutine = StartCoroutine(Heal(1));
    }
    
    public IEnumerator Heal(int amount)
    {
        yield return new WaitForSeconds(3f);
        while (playerStats.currentHp < playerStats.hp)
        {
            playerStats.ModifyHp(amount);
            healthBar.UpdateHealthBarOnRegen(currentHealth: (int)playerStats.currentHp, maxHealth: (int)playerStats.hp);
            yield return new WaitForSeconds(1f);
        }

        yield return new WaitForSeconds(2);
        healthBar.gameObject.SetActive(false);
    }
    
    public void Die()
    {
        Debug.Log("Player died");
        EventManager.OnPlayerDeath.Invoke();
        LevelManager.Instance.Reload();
        healthBar.gameObject.SetActive(false);
        EventManager.OnPlayerExitFightArea.Invoke();
        ResetPlayer();
    }

    public void ResetPlayer()
    {
        playerStats.ResetStats();
        SetPlayerSavedPosition(Vector3.zero);
        transform.position = Vector3.zero;
        mTaskList = new List<StateData>();
        attackingAIList = new List<AI>();
        StartGameWithInitialState();
        ShowPlayer();
    }

    public void HidePlayer()
    {
        //playerModel.gameObject.SetActive(false);
    }

    void ShowPlayer()
    {
        playerModel.gameObject.SetActive(true);
    }

    public void RePositionPlayerToLastSavedPosition()
    {
        
    }

    public void RewardArmor(ArmorType rewardArmorType)
    {
        
    }


    #region Drone
    [SerializeField] private List<AttackDrone> attackDrones = new List<AttackDrone>();
    public void RegisterDrone(AttackDrone attackDrone, out List<AI> attackingAiList)
    {
        attackDrones.Add(attackDrone);
        attackingAiList = attackingAIList;
    }
    
    private void UpdateDroneEnemyList()
    {
        foreach (var drone in attackDrones.ToList()) {
            drone.UpdateAttackList(attackingAIList);
        }
    }

    #endregion


    public void UnregisterDrone(AttackDrone attackDrone)
    {
     
    }
}
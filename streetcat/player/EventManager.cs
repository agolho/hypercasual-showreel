using System;
using StateMachine.CameraStates;
using StateMachine.PlayerStates;
using UnityEngine;
using UnityEngine.Events;

namespace Managers
{
    public static class EventManager 
    {
        public static Action<int> OnFootStep;

        private static Action<StateData> _AddTaskEvent;
        public static event Action<StateData> AddTaskEvent
        {
            add => _AddTaskEvent += value;
            remove => _AddTaskEvent -= value;
        }
        
        private static Action<StateData> _RemoveTaskEvent;
        public static event Action<StateData> RemoveTaskEvent
        {
            add => _RemoveTaskEvent += value;
            remove => _RemoveTaskEvent -= value;
        }
        
        public static UnityEvent<CameraState> CameraStateChangeEvent = new UnityEvent<CameraState>();
        public static UnityEvent<Vector3, int> OnPlayerEnterResourceZone = new UnityEvent<Vector3, int>();
        public static UnityEvent<float> OnPlayerEnterZone = new UnityEvent<float>();
        public static UnityEvent OnPlayerExitZone = new UnityEvent(); 
        public static UnityEvent OnPlayerEnterFightArea = new UnityEvent(); 
        public static UnityEvent OnPlayerExitFightArea = new UnityEvent(); 
        public static UnityEvent OnPlayerGotWeaponUpgrade = new UnityEvent(); 
        public static UnityEvent OnPlayerDeath = new UnityEvent();
        
        // Player Action Events | Mainly for sound effects
        public static  UnityEvent OnPlayerAttack = new UnityEvent();
        public static UnityEvent OnPlayerGotHit = new UnityEvent();
        public static UnityEvent OnEnemyAttack = new UnityEvent();
        public static  UnityEvent<int> OnPlayerCollectTrash = new UnityEvent<int>();
        public static  UnityEvent<int> OnPlayerGiveResource = new UnityEvent<int>();
        //public static UnityEvent OnPlayerUnlockArea = new UnityEvent();
        public static UnityEvent OnPlayerLevelUp = new UnityEvent();
        public static UnityEvent OnUnlockArea = new UnityEvent();
        public static UnityEvent OnUnlockObjects = new UnityEvent();
        
        // Drone Actions Events | Mainly for sound effects
        public static UnityEvent OnDroneSpawn = new UnityEvent();
        public static UnityEvent OnDroneMove = new UnityEvent();
        public static UnityEvent OnDroneAttackStart = new UnityEvent();
        public static UnityEvent OnDroneAttackHit = new UnityEvent();
        
        
        public static void OnAddTaskEvent(StateData data)
        {
            _AddTaskEvent.Invoke(data);
        }

        public static void OnRemoveTaskEvent(StateData data)
        {
            _RemoveTaskEvent.Invoke(data);
        }
    }
}

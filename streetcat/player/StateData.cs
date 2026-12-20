using UnityEngine;

namespace StateMachine.PlayerStates
{
    [System.Serializable]
    public class StateData
    {
        public PlayerState PlayerState;
        public Transform FocusTransform;
        public string AnimationString;
        public MovementType StateMovementType;
    }

    public class CollectStateData: StateData
    {
        public CollectStateData(Transform focusTransform, PlayerState newPlayerState, string triggerString)
        {
            FocusTransform = focusTransform;
            PlayerState = newPlayerState;
            AnimationString = triggerString;
            StateMovementType = MovementType.FocusedMovement;
        }
    }
    public class GiveResourceStateData: StateData
    {
        public GiveResourceStateData()
        {
            PlayerState = Player.Instance.GetState<InteractionResourceState>();
            AnimationString = Constants.GiveResourceString;
            StateMovementType = MovementType.FocusedMovement;
        }
    }
    
    public class FreeStateData: StateData
    {
        public FreeStateData()
        {
            PlayerState = Player.Instance.GetState<FreeRoamState>();
            StateMovementType = MovementType.NormalMovement;
        }
    }
    public class FightStateData: StateData
    {
        public readonly EnemyAgent Enemy;
        public FightStateData(EnemyAgent enemy, string triggerString)
        {
            PlayerState = Player.Instance.GetState<FightState>();
            Enemy = enemy;
            AnimationString = triggerString;
            StateMovementType = MovementType.FightMovement;
        }
    }
}
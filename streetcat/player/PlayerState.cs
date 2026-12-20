using System;
using UnityEngine;

namespace StateMachine.PlayerStates
{
    public abstract class PlayerState : MonoBehaviour
    {
        public Player player;
        
        public abstract void EnterState(StateData stateData);
        public abstract void RefreshState(StateData stateData);
        public abstract void OnUpdate();
        public abstract void ExitState();
        
        protected void AnimatorTrigger(StateData data) 
        {
            player.playerModel.AnimancerTrigger(data);
        }
        protected void AnimatorTrigger(StateData data, float speed) 
        {
            player.playerModel.AnimancerTrigger(data, speed);
        }
    }
}
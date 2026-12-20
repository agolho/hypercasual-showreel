using System;
using System.Collections;
using DG.Tweening;
using Managers;
using Objects;
using UnityEngine;
using UnityEngine.AI;
using OnOffAI;

namespace OnOffAI.EnemyLogic
{
    public abstract class BaseEnemyAI : MonoBehaviour
    {
        protected AI _referenceHolder;
        protected NavMeshAgent _navMeshAgent;
        protected AIModel _aiModel;
        protected EnemyAgentData _data;

        protected Vector3 _initialPosition;
        protected float returnDistanceOriginal = 25f;
        protected float returnDistance;
        protected bool hasReturned = true;
        protected Target detectedTarget;

        protected Coroutine chaseTargetCoroutine;
        protected Coroutine returnToInitialPositionCoroutine;
        protected Coroutine lookAtTargetCoroutine;

        public Action ReleaseBehaviour;
        private float random = 2f;

        public virtual void Initialize(AI referenceHolder)
        {
            _referenceHolder = referenceHolder;
            _navMeshAgent = referenceHolder.NavMeshAgent;
            _aiModel = referenceHolder.AiModel;
        }

        public AIModel GetModel()
        {
            return _aiModel;
        }

        public EnemyAgent GetEnemyAgent()
        {
            return GetComponent<EnemyAgent>();
        }

        public virtual void Setup(EnemyAgentData data)
        {
            _data = data;
            FetchData(data);
            SetupModel(true);
            _aiModel.animator.Rebind();
            if (_data.isActive)
            {
                GetDetectionSphere().gameObject.SetActive(true);
            }
            else
            {
                TurnOffAllDetection();
            }
            _initialPosition = transform.position;
            returnDistanceOriginal = _data.chaseDistance;
            returnDistance = returnDistanceOriginal;
            _navMeshAgent.enabled = true;
        }

        public abstract void SetupModel(bool state);

        public void CheckIfShouldRelease()
        {
            if (_data.isVisible) return;
            Release();
        }

        public void Release()
        {
            ReleaseBehaviour?.Invoke();
            ReleaseBehaviour = null;
            StopAllCoroutines();
            TurnOffAllDetection();
            SetupModel(false);
            transform.position = _initialPosition;
            hasReturned = true;
            _navMeshAgent.enabled = false;
        }

        public void TurnOffAllDetection()
        {
            GetDetectionSphere().gameObject.SetActive(false);
            GetLittleDetectionSphere().gameObject.SetActive(false);
            GetDetectionCone().gameObject.SetActive(false);
        }

        public void Incapacitate()
        {
            _navMeshAgent.SetDestination(transform.position);
            _aiModel.animator.Rebind();
            _aiModel.animator.SetTrigger("DieTrigger");
            _aiModel.animator.SetBool("Die", true);
            KillAllCoroutines();
            TurnOffAllDetection();
        }

        public void Respawn()
        {
            _aiModel.animator.SetBool("Die", false);
        }

        public void CompleteRespawn()
        {
            GetDetectionSphere().gameObject.SetActive(true);
        }

        protected virtual void Update()
        {
            if (_navMeshAgent != null && _navMeshAgent.enabled)
                AnimatorBlendVelocity();
        }

        public virtual void TargetDetected(Target target)
        {
            KillAllCoroutines();
            if (hasReturned)
                _initialPosition = transform.position;
            hasReturned = false;
            GetDetectionSphere().gameObject.SetActive(false);
            GetLittleDetectionSphere().gameObject.SetActive(false);
            ChaseTargetLogic(target);
        }

        protected virtual void ChaseTargetLogic(Target target)
        {
            RunCodeForSeconds(() => LookAtTarget(target), 0.35f, () => ChaseTarget(target));
        }

        public virtual void TargetInCone(Target target)
        {
            KillAllCoroutines();
            detectedTarget = target;
            GetDetectionCone().gameObject.SetActive(false);
            Attack(target);
            Player.Instance.AddToAttackingAIList(_referenceHolder);
        }

        public virtual void TargetOutCone(Target target)
        {
            KillAllCoroutines();
            detectedTarget = null;
            EndAttack(target);
            OutOfConeLogic(target);
        }

        protected virtual void OutOfConeLogic(Target target)
        {
            if (target.isAlive)
            {
                TargetDetected(target);
            }
            else
            {
                TargetKilled();
            }
        }

        protected abstract void Attack(Target target);
        protected abstract void EndAttack(Target target);

        public void ChaseTarget(Target target)
        {
            GetDetectionCone().gameObject.SetActive(true);
            LaunchCoroutine(ref chaseTargetCoroutine, ChaseTargetEnumerator(target));
        }

        protected virtual IEnumerator ChaseTargetEnumerator(Target target, bool shouldCheckReturn = true)
        {
            while (target != null && target.isAlive)
            {
                LookAtTarget(target);
                WalkToTarget(target);
                if (shouldCheckReturn)
                    CheckIfShouldReturnToInitialPosition();
                CheckIfShouldRelease();
                DrawDebugLine(target, Color.green);
                yield return new WaitForEndOfFrame();
            }
            if (target == null)
            {
                ReturnToInitialPosition();
            }
            else
            {
                TargetKilled();
            }
        }

        protected void CheckIfShouldReturnToInitialPosition()
        {
            if (Vector3.Distance(transform.position, _initialPosition) < returnDistance) return;
            NewReturnDistance();
            GetDetectionCone().gameObject.SetActive(false);
            ReturnToInitialPosition();
        }

        public void NewReturnDistance()
        {
            returnDistance = returnDistanceOriginal + UnityEngine.Random.Range(-random, random);
        }

        public void ReturnToInitialPosition()
        {
            EventManager.OnPlayerExitFightArea.Invoke();
            KillAllCoroutines();
            if (detectedTarget != null) EndAttack(detectedTarget);
            GetDetectionCone().gameObject.SetActive(false);
            _navMeshAgent.SetDestination(transform.position);
            _aiModel.animator.SetBool("ReturningBack", true);
            Invoke(nameof(Return), 1);
        }

        void Return()
        {
            KillAllCoroutines();
            _aiModel.animator.SetBool("ReturningBack", false);
            _aiModel.animator.SetBool("Laugh", false);
            LaunchCoroutine(ref returnToInitialPositionCoroutine, ReturnToInitialPositionEnumerator());
            Invoke(nameof(ActivateLittleDetectionSphere), 1f);
        }

        void ActivateLittleDetectionSphere()
        {
            GetLittleDetectionSphere().gameObject.SetActive(true);
        }

        protected IEnumerator ReturnToInitialPositionEnumerator()
        {
            while (Vector3.Distance(transform.position, _initialPosition) > 0.1f)
            {
                LookAtTarget(_initialPosition);
                WalkToTarget(_initialPosition);
                CheckIfShouldRelease();
                yield return new WaitForEndOfFrame();
            }
            hasReturned = true;
            GetDetectionSphere().gameObject.SetActive(true);
            GetLittleDetectionSphere().gameObject.SetActive(false);
            GetDetectionCone().gameObject.SetActive(false);
        }

        protected void TargetKilled()
        {
            KillAllCoroutines();
            _aiModel.animator.SetBool("Laugh", true);
            _navMeshAgent.SetDestination(transform.position);
            Invoke(nameof(ReturnToInitialPosition), 1f + UnityEngine.Random.Range(1f, 2f));
        }

        protected void AnimatorBlendVelocity()
        {
            var velocityMagnitude = _navMeshAgent.velocity.magnitude;
            var topVelocity = _navMeshAgent.speed;
            var lerpedVelocity = Mathf.InverseLerp(0, topVelocity, velocityMagnitude);
            _aiModel.animator.SetFloat("Blend", lerpedVelocity);
        }

        protected void LookAtTarget(Target target)
        {
            if (target == null) return;
            DrawDebugLine(target, Color.red);
            var position = new Vector3(target.transform.position.x, transform.position.y, target.transform.position.z);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(position - transform.position), 0.05f);
        }

        protected void LookAtTarget(Vector3 target)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(target - transform.position), 0.05f);
        }

        public void WalkToTarget(Target target)
        {
            if (target == null) return;
            if (_navMeshAgent.isOnNavMesh)
                _navMeshAgent.SetDestination(target.transform.position);
        }

        public void WalkToTarget(Vector3 target)
        {
             if (_navMeshAgent.isOnNavMesh)
                _navMeshAgent.SetDestination(target);
        }

        protected void RunCodeForSeconds(Action action, float time, Action callback = null)
        {
            StartCoroutine(RunCodeForSecondsEnumerator(action, time, callback));
        }

        protected void KillAllCoroutines()
        {
            if (chaseTargetCoroutine != null) StopCoroutine(chaseTargetCoroutine);
            if (returnToInitialPositionCoroutine != null) StopCoroutine(returnToInitialPositionCoroutine);
            if (lookAtTargetCoroutine != null) StopCoroutine(lookAtTargetCoroutine);
        }

        protected IEnumerator RunCodeForSecondsEnumerator(Action action, float time, Action callback = null)
        {
            var startTime = Time.time;
            while (Time.time < startTime + time)
            {
                action();
                yield return new WaitForEndOfFrame();
            }
            callback?.Invoke();
        }

        protected void LaunchCoroutine(ref Coroutine coroutine, IEnumerator enumerator)
        {
            if (coroutine != null) StopCoroutine(coroutine);
            coroutine = StartCoroutine(enumerator);
        }

        public void AttackFinished()
        {
            if (detectedTarget != null)
            {
                TargetOutCone(detectedTarget);
            }
            else
            {
                ReturnToInitialPosition();
            }
        }

        protected void DrawDebugLine(Target target, Color color)
        {
            if (_referenceHolder == null || !_referenceHolder.debug) return;
            if (!target) return;
            Debug.DrawLine(transform.position, target.transform.position, color, 0.01f);
        }

        public void FetchData(EnemyAgentData data)
        {
            float cd = data.chaseDistance / 2;
            float dsr = data.detectionSphereRadius;
            float ldsr = data.littleDetectionSphereRadius;

            SetSpheres(cd, dsr, ldsr);
        }

        private void SetSpheres(float cd, float dsr, float ldsr)
        {
            _referenceHolder.ChaseSphere.localScale = new Vector3(cd, cd, cd);
            GetDetectionSphere().transform.localScale = new Vector3(dsr, dsr, dsr);
            GetLittleDetectionSphere().transform.localScale = new Vector3(ldsr, ldsr, ldsr);
        }

        // Virtual getters for detection objects to allow overrides
        protected virtual DetectionSphere GetDetectionSphere() => _referenceHolder.DetectionSphere;
        protected virtual LittleDetectionSphere GetLittleDetectionSphere() => _referenceHolder.LittleDetectionSphere;
        protected virtual DetectionCone GetDetectionCone() => _referenceHolder.DetectionCone;
        protected virtual Damager GetDamager() => _referenceHolder.Damager;
    }
}

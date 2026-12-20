using System.Collections;
using OnOffAI;
using UnityEngine;

namespace OnOffAI.EnemyLogic
{
    public class DasherAI : BaseEnemyAI
    {
        Coroutine dasherAttackCoroutine;
        Coroutine terminateDasherAttackCoroutine;

        public override void SetupModel(bool state)
        {
            _aiModel.transform.localScale = state ? Vector3.one * 1.3f : Vector3.one;
            foreach (var weapon in _referenceHolder.DasherWeapons)
            {
                weapon.gameObject.SetActive(state);
            }
            if (state) return;
            _navMeshAgent.speed = 2;
            _navMeshAgent.angularSpeed = 120;
            ToggleFX(false);
            _navMeshAgent.acceleration = 8;
        }

        protected override DetectionCone GetDetectionCone() => _referenceHolder.DasherDetectionCone;
        protected override Damager GetDamager() => _referenceHolder.DasherDamager;

        protected override void Attack(Target target)
        {
            _referenceHolder.DasherDecal.gameObject.SetActive(true);
            _navMeshAgent.SetDestination(transform.position);
            _navMeshAgent.speed = 35;
            _navMeshAgent.acceleration = 20;
            _navMeshAgent.angularSpeed = 99999;
            InitiateAttack(target);
            RunCodeForSeconds(() => LookAtTarget(target), 1f, () =>
            {
                LaunchCoroutine(ref dasherAttackCoroutine, DasherAttackEnumerator());
                LaunchCoroutine(ref terminateDasherAttackCoroutine, TerminateDasherAttackEnumerator());
            });
        }

        IEnumerator DasherAttackEnumerator()
        {
            yield return new WaitForSeconds(0.5f);
            foreach (var weapon in _referenceHolder.DasherWeapons)
            {
                weapon.Attack();
            }
            yield return new WaitForSeconds(0.5f);
            GetDamager().gameObject.SetActive(true);
            var transformPosition = transform.position + Vector3.up * 0.5f;
            var range =  6f;
            var ray = new Ray(transformPosition, transform.forward);
            RaycastHit hit = default;
            if (Physics.Raycast(ray, out hit, range, _referenceHolder.ObstacleLayer))
            {
                Debug.DrawLine(transformPosition, hit.point, Color.red, 1f);
                _navMeshAgent.SetDestination(hit.point);
            }
            else
            {
                _navMeshAgent.SetDestination(transform.forward * range + transformPosition);
            }
            ToggleFX(true);
            while (Vector3.Distance(transform.position, _navMeshAgent.destination) > 0.2f)
            {
                yield return new WaitForEndOfFrame();
            }
            DasherAttackFinished();
        }

        IEnumerator TerminateDasherAttackEnumerator()
        {
            yield return new WaitForSeconds(5f);
            if (dasherAttackCoroutine == null) yield break;
            StopCoroutine(dasherAttackCoroutine);
            dasherAttackCoroutine = null;
            terminateDasherAttackCoroutine = null;
            DasherAttackFinished();
        }

        void DasherAttackFinished()
        {
            _navMeshAgent.angularSpeed = 120;
            GetDamager().gameObject.SetActive(false);
            _navMeshAgent.SetDestination(transform.position);
            _navMeshAgent.speed = 2;
            _navMeshAgent.acceleration = 8;
            dasherAttackCoroutine = null;
            foreach (var weapon in _referenceHolder.DasherWeapons)
            {
                weapon.AttackEnd();
            }
            EndAttack(detectedTarget);
            Invoke(nameof(TurnOffFX), 0.4f);
        }

        void TurnOffFX()
        {
            ToggleFX(false);
        }

        void ToggleFX(bool state)
        {
            foreach (var fx in _referenceHolder.DasherWeaponsFX)
            {
                fx.SetActive(state);
            }
        }

        private void InitiateAttack(Target target)
        {
            _aiModel.animator.SetBool("dasher", true);
        }

        protected override void EndAttack(Target target)
        {
            _aiModel.animator.SetBool("dasher", false);
        }
    }
}

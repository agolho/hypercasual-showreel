using DG.Tweening;
using OnOffAI;
using UnityEngine;

namespace OnOffAI.EnemyLogic
{
    public class JumperAI : BaseEnemyAI
    {
        public override void SetupModel(bool state)
        {
            _aiModel.transform.localScale = state ? Vector3.one * 1.3f : Vector3.one;
            if (state) return;
            _navMeshAgent.speed = 2;
            _referenceHolder.JumperDamager.transform.parent = transform;
        }

        protected override DetectionCone GetDetectionCone() => _referenceHolder.ArcherDetectionCone;
        protected override Damager GetDamager() => _referenceHolder.JumperDamager;

        protected override void Attack(Target target)
        {
            var position = target.transform.position + Vector3.up * 0.1f;
            var decal = _referenceHolder.JumperDecal;
            var damager = GetDamager();

            decal.transform.position = position;
            decal.transform.rotation = Quaternion.LookRotation(Vector3.up);
            decal.gameObject.SetActive(true);
            decal.transform.parent = null;
            damager.transform.parent = null;
            damager.transform.position = position;
            _navMeshAgent.SetDestination(transform.position);
            _navMeshAgent.enabled = false;
            InitiateAttack(target);
            _navMeshAgent.speed = 5;
            RunCodeForSeconds(() =>
            {
                position = target.transform.position + Vector3.up * 0.1f;
                decal.transform.position = position;
                damager.transform.position = position;
                LookAtTarget(decal.transform.position);
            }, 1f, () =>
            {
                var duration = 0.7f;
                Invoke(nameof(JumpDecal), duration);
                transform.DOJump(position, 0f, 1, duration).SetEase(Ease.InQuint).OnComplete(() =>
                {
                    _navMeshAgent.speed = 2;
                    decal.transform.parent = transform;
                    damager.transform.parent = transform;
                    damager.transform.localEulerAngles = Vector3.zero;
                    _navMeshAgent.enabled = true;
                    _navMeshAgent.SetDestination(transform.position);
                    EndAttack(target);
                });
            });
        }

        void JumpDecal()
        {
            GetDamager().gameObject.SetActive(true);
        }

        private void InitiateAttack(Target target)
        {
            _aiModel.animator.SetBool("jumper", true);
        }

        protected override void EndAttack(Target target)
        {
            _aiModel.animator.SetBool("jumper", false);
        }
    }
}

using System;
using System.Collections.Generic;
using OnOffAI;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using QFSW.MOP2;

namespace OnOffAI.EnemyLogic
{
    public class BomberAI : BaseEnemyAI
    {
        private int counter = 3;

        public override void SetupModel(bool state)
        {
            _aiModel.transform.localScale = state ? Vector3.one * 1.3f : Vector3.one;
            _referenceHolder.BomberWeapon.SetActive(state);
        }

        protected override DetectionCone GetDetectionCone() => _referenceHolder.ArcherDetectionCone;
        protected override Damager GetDamager() => _referenceHolder.ArcherDamager;

        public void Shoot()
        {
            var _bomb = MasterObjectPooler.Instance.GetObject("BombPool");
            if (detectedTarget != null)
                _bomb.GetComponent<Bomb>().Explode(detectedTarget.transform.position + detectedTarget.transform.forward * 0.5f, _referenceHolder.BomberParticles.transform.position, 1f);
            else
                _bomb.GetComponent<Bomb>().Explode(transform.position + transform.forward * 2f, _referenceHolder.BomberParticles.transform.position, 1f); // Fallback

            _referenceHolder.BomberParticles.Play();
        }

        protected override void Attack(Target target)
        {
             _navMeshAgent.SetDestination(transform.position);
            if (UnityEngine.Random.Range(0, 100) > 90)
            {
                AttackSequence(target);
                return;
            }
            if (Vector3.Distance(transform.position, target.transform.position) > 3f)
            {
                AimAndThrow(target, transform.position + Vector3.up * 2f);
                return;
            }

             var location = transform.position + Vector3.up * 3f;

            var directionLeft = (transform.position - Vector3.left * 3 - location).normalized;
            var directionRight = (transform.position - Vector3.right * 3 - location).normalized;
            var directionBack = (transform.position - Vector3.back * 3 - location).normalized;

            var rayLeft = new Ray(location, directionLeft);
            var rayRight = new Ray(location, directionRight);
            var rayBack = new Ray(location, directionBack);

            RaycastHit hitLeft = default;
            RaycastHit hitRight = default;
            RaycastHit hitBack = default;

            List<Vector3> availableLocations = new List<Vector3>();

            GetAvailableLocations(rayLeft, hitLeft, availableLocations);
            GetAvailableLocations(rayRight, hitRight, availableLocations);
            GetAvailableLocations(rayBack, hitBack, availableLocations);

            if (availableLocations.Count == 0)
            {
                GoBehindTheTarget(target, TargetDetected);
            }
            else
            {
                Vector3 vector3;
                if (availableLocations.Count >= 2)
                {
                    vector3 = GetClosestPointToInitialPosition(availableLocations);
                    if (UnityEngine.Random.Range(0, 100) > 80)
                    {
                        availableLocations.Remove(vector3);
                        vector3 = availableLocations[UnityEngine.Random.Range(0, availableLocations.Count)];
                    }
                }
                else
                {
                    vector3 = availableLocations[0];
                }
                _navMeshAgent.SetDestination(vector3);
                _navMeshAgent.speed = 10;
                _aiModel.animator.SetTrigger("Roll");

                RunCodeForSeconds(() => LookAtTarget(vector3), 1f, () =>
                {
                    _navMeshAgent.speed = 2;
                    _navMeshAgent.SetDestination(transform.position);
                    location -= Vector3.up * 2f;
                    AimAndThrow(target, location);
                });
            }
        }

        private void AttackSequence(Target target)
        {
            var time = 3f;
            InitiateAttack(target);
            RunCodeForSeconds(() => LookAtTarget(target), time, null);
        }

        private void AimAndThrow(Target target, Vector3 location)
        {
             var direction = (target.transform.position - location).normalized;
            var ray = new Ray(location, direction);
            RaycastHit hit = default;
            if (Physics.Raycast(ray, out hit, 10f))
            {
                if (hit.collider.TryGetComponent<Target>(out var targetHit))
                {
                    AttackSequence(targetHit);
                }
                else
                {
                    GoBehindTheTarget(target, TargetDetected);
                }
            }
            else
            {
                GoBehindTheTarget(target, TargetDetected);
            }
            Debug.DrawLine(location, location + direction * 10f, Color.red, 1f);
        }

        void GoBehindTheTarget(Target target, Action<Target> callback)
        {
             if (counter > 0)
            {
                counter--;
                callback?.Invoke(target);
                return;
            }
            counter = 3;
            var position = transform.position;
            var direction = (target.transform.position - position).normalized;
            var location = target.transform.position + direction;
            Debug.DrawLine(location, location + Vector3.up * 10f, Color.red, 1f);
            _navMeshAgent.SetDestination(location);
            var distance = Vector3.Distance(position, location);
            RunCodeForSeconds(() => LookAtTarget(location), distance, () =>
            {
                _navMeshAgent.SetDestination(transform.position);
                AttackSequence(target);
            });
        }

        void GetAvailableLocations(Ray rayLeft, RaycastHit hitLeft, List<Vector3> availableLocations)
        {
            if (Physics.Raycast(rayLeft, out hitLeft, 10f))
            {
                if (hitLeft.collider.TryGetComponent<NavMeshSurface>(out var target))
                {
                    availableLocations.Add(hitLeft.point);
                }
            }
        }

        public Vector3 GetClosestPointToInitialPosition(List<Vector3> availableLocations)
        {
            var closestLocation = availableLocations[0];
            var closestDistance = Vector3.Distance(_initialPosition, closestLocation);
            foreach (var location in availableLocations)
            {
                var distance = Vector3.Distance(_initialPosition, location);
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestLocation = location;
                }
            }
            return closestLocation;
        }

        private void InitiateAttack(Target target)
        {
            _aiModel.animator.SetBool("bomber", true);
        }

        protected override void EndAttack(Target target)
        {
            _aiModel.animator.SetBool("bomber", false);
        }
    }
}

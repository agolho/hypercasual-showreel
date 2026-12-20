using System;
using System.Collections;
using DG.Tweening;
using QFSW.MOP2;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Objects
{
    public class ObjectData
    {
        public TrashCanData TrashCanData;
        public ResourceAreaDataHolder ResourceAreaDatas;
        public UpgradeAreaData UpgradeAreaData;
        public ExchangeAreaData ExchangeAreaData;
        public SellerAreaData SellerAreaData;
        public TeleportAreaData TeleportAreaData;
        public RewardedData RewardedData;
        public EnemyAgentData EnemyData;
        public FriendlyAgentData FriendlyData;
    }

    public class OmniBehaviour: MonoBehaviour
    {
        GameObject _instance;
        [HideInInspector] public GameObject cosmeticObject;
        [HideInInspector] public string uniqueId;
        protected bool _isVisible;
        
        private void Start()
        {
            AddVisibilityBehaviour();
            Initialise();
        }

        public void AddVisibilityBehaviour() => gameObject.AddComponent<VisibilityBehaviour>().Initialise(transform);
        
        public virtual void Initialise() {
        }

        #region Visibility
        public virtual void OnVisible()
        {
            if(_isVisible) return;
            _isVisible = true;
            GetCosmetics();
            SetupCosmetics();
        }
        public virtual void OnInvisible()
        {
            if(!_isVisible) return;
            _isVisible = false;
            ReleaseCosmetics();
        }
        #endregion
    
        protected virtual void JumpResource(ResourceTypes resourceType, 
            float duration, Transform origin, Transform destination, Ease ease, bool collectableBehaviour, float offsetMagnitude)
        {
            //var temp = Pooler.CollectableResourcePool.GetObjectComponent<TrashCanCollectable>(origin.position);
            var temp = MasterObjectPooler.Instance.GetObject("CollectableResourcePool", origin.position, Quaternion.identity)
                .GetComponent<TrashCanCollectable>();
            temp.OnSpawn(resourceType);
            var ogScale = temp.transform.localScale;
            var destinationOffset = destination.position;
            destinationOffset.y += .35f;

            var offset = Random.insideUnitCircle * offsetMagnitude;
            destinationOffset.x += offset.x;
            destinationOffset.z += offset.y;
            temp.transform.DOScale(ogScale * .9f, duration * .5f).SetEase(Ease.OutBack).SetDelay(duration * .5f);
            temp.transform.DOJump(destinationOffset, 1f, 1, duration)
                .SetEase(ease)
                .OnComplete(() => { OnJumpComplete(collectableBehaviour, temp, destination); });
        }

        private void OnJumpComplete(bool collectableBehaviour, TrashCanCollectable temp, Transform destination)
        {
            if (collectableBehaviour)
            {
                StartCoroutine(TakeResourceToTarget(temp, destination));
            }
            else
            {
                ReleaseResourceObject(temp);
            }
        }

        IEnumerator TakeResourceToTarget(TrashCanCollectable temp, Transform destination)
        {
            var dist = Vector3.Distance(temp.transform.position, destination.position);
            if (dist < .5f)
            {
                ReleaseResourceObject(temp);
                yield break;
            }

            yield return new WaitForSeconds(.25f);
            
            temp.transform.DOMove(destination.position, .2f)
                .OnComplete(() =>
                {
                    ReleaseResourceObject(temp);
                });
        }
    
        void ReleaseResourceObject(TrashCanCollectable temp)
        {
            //Pooler.CollectableResourcePool.Release(temp.gameObject);
            MasterObjectPooler.Instance.Release(temp.gameObject, "CollectableResourcePool");
        }

        public virtual void Unlock()
        {
        
        }
    
        public virtual void GetCosmetics()
        {
        }
        public virtual void ReleaseCosmetics()
        {
        }

        public virtual void SetupCosmetics()
        {
        }

    
        public virtual void Setup(ObjectData data)
        {
        }

        public virtual void UpdateData(ObjectData data)
        {
        }
    
        public GameObject GetCosmeticObject()
        {
            return cosmeticObject;
        }
    
        // TODO: State
        // TODO: State logic
        // TODO: Save & Load
        // TODO: Player interaction consequences
        // TODO: Track state
    }

    public class OmniObject : MonoBehaviour
    {
        public virtual void Setup()
        {
        }
        public virtual void Setup(ObjectData data)
        {
        }
        public virtual void AddMyBehaviour(OmniPrefab omniPrefab)
        {
        }
        public virtual void SetMyBehaviourData(OmniPrefab omniPrefab)
        {
        }
        public virtual void Initialize()
        {
        }
        public virtual void Refresh(bool isVisible)
        {
        
        }
        public virtual void OnEditorGetCosmetic(ObjectData data)
        {
        }
    }
}
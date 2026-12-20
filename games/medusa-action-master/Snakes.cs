using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using Utility.InverseKinematics;
using Action = System.Action;

public class Snakes : MonoBehaviour {
	public static Snakes Instance;
	[Header("Components")]
	[SerializeField] private Animator[] snakeAnimators;
	public Rigidbody[] attachPoints;
	public int snakeIndex;
	public bool attackEnabled = true;
	
	[Header("Snake Settings")]
	[SerializeField] [Range(.1f, 1f)] private float attackCooldown;
	private float lastAttackTime;
	
	[Header("Snake Bones")]
	[SerializeField] private Transform[] bones1;
	[SerializeField] private Transform[] bones2;
	[SerializeField] private Transform[] bones3;
	[SerializeField] private Transform[] bones4;
	[SerializeField] private Transform[] bones5;
	[SerializeField] private Transform[] bones6;
	private readonly Transform[][] bonesArrayTransforms = new Transform[6][];
	private readonly Vector3[][] bonesArrayPositions = new Vector3[6][];
	private Vector3 firstBone;

	[Header("Hit Effects")]
	[SerializeField] private ParticleSystem dust;
	[SerializeField] private ParticleSystem bite;
	[SerializeField] private ParticleSystem love;
	[SerializeField] private ParticleSystem electric;

	public Dictionary<Skills, Action> effectsDictionary = new Dictionary<Skills, Action>();
	private void Awake(){
		Instance = this;
	}
	private void Start(){ BuildDict(); }
	void BuildDict(){
		effectsDictionary = new Dictionary<Skills, Action>() {
			{Skills.Stone, StoneHitEffect},
			{Skills.Melee, MeleeHitEffect},
			{Skills.Love, LoveHitEffect},
			{Skills.Electric, ElectricHitEffect}
		};
	}
	public void GetSnakeStartOffsets(){
		var cache = new[] { bones1,bones2,bones3,bones4,bones5,bones6 };
		for (var i = 0; i < 6; i++){
			bonesArrayTransforms[i] = cache[i];
		}
		for (var i = 0; i < 6; i++){
			bonesArrayPositions[i] = new[] {
				cache[i][0].position, 
				cache[i][1].position,
				cache[i][2].position,
				cache[i][3].position,
				cache[i][4].position,
			};
		}
	}

	public void Attack(Vector3 attackTargetPosition, Enemy enemy, bool isEnemy, Transform attackTransform){
		var pos = attackTransform.position;
		pos.z -= 1;
		if (!attackEnabled) return;
		if (Time.time < lastAttackTime + attackCooldown) return;
		lastAttackTime = Time.time;
		attackEnabled = false;
		snakeAnimators[snakeIndex].enabled = false;
		const float dur = 0.5f;
		StartCoroutine(ShowHitEffect(dur * .2f, pos));
		if(isEnemy) StartCoroutine(EnemyHitAnimation(dur * .2f, enemy));

		SnakesForward(pos, dur);
		/*
		bonesArrayTransforms[0][snakeIndex].transform.DOMove(attackTargetPosition, dur).OnComplete(() => {
			bonesArrayTransforms[0][snakeIndex].transform.DOMove(bonesArrayPositions[0][snakeIndex], dur).OnComplete(() => {
				StartCoroutine(DelayedIndexIncrement(0));
			});
		});
		*/
	}
	private void SnakesForward(Vector3 attackTargetPosition, float dur){
		Vector3.Lerp(bonesArrayTransforms[0][snakeIndex].transform.position, attackTargetPosition, 0.7f);
		bonesArrayTransforms[0][snakeIndex].transform.DOMove(attackTargetPosition, dur);
	}
	private IEnumerator DelayedIndexIncrement(float dur){
		yield return new WaitForSeconds(dur);
		attackEnabled = true;
		snakeAnimators[snakeIndex].enabled = true;
		snakeIndex++;
		if (snakeIndex == snakeAnimators.Length) snakeIndex = 0;
	}
	public void GetBackToPosition(float dur){
		for (int i = 0; i < bones1.Length; i++){
			bonesArrayTransforms[0][i].transform.DOMove(bonesArrayPositions[0][i], dur);
		}
		StartCoroutine(DelayedIndexIncrement(dur));
	}
	private IEnumerator ShowHitEffect(float wait, Vector3 position){
		yield return new WaitForSeconds(wait);
		effectPosition = position;
		effectsDictionary[Player.Instance.activeSkill]();
	}
	private Vector3 effectPosition;
	void StoneHitEffect(){
		dust.transform.position = effectPosition;
		dust.Play();
	}	
	void MeleeHitEffect(){
		bite.transform.position = effectPosition;
		bite.Play();
	}	
	void LoveHitEffect(){
		love.transform.position = effectPosition;
		love.Play();
	}
	void ElectricHitEffect(){
		electric.transform.position = effectPosition;
		electric.Play();
	}
	private IEnumerator EnemyHitAnimation(float wait, Enemy enemy){
		yield return new WaitForSeconds(wait);
		enemy.TriggerHitAnimation();
	}
}

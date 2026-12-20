using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

public class EnemyAnimationAuthoring : MonoBehaviour
{
    public float IdleDuration;
    public float WalkDuration;
    public int IdleFrames;
    public int WalkFrames;
    public float AttackDuration;
    public int AttackFrames;
    [Range(0.1f, 0.9f)] public float AttackHitPhase = 0.5f;

    class AnimationBaker : Baker<EnemyAnimationAuthoring>
    {
        public override void Bake(EnemyAnimationAuthoring authoring)
        {
            var entity = GetEntity(TransformUsageFlags.Dynamic);
            AddComponent(entity, new EnemyAnimation
            {
                IdleDuration = authoring.IdleDuration,
                WalkDuration = authoring.WalkDuration,
                IdleFrames = authoring.IdleFrames,
                WalkFrames = authoring.WalkFrames,
                WalkWeight = 1f,
                AttackDuration = authoring.AttackDuration,
                AttackFrames = authoring.AttackFrames,
                AttackHitPhase = authoring.AttackHitPhase
            });
            AddComponent(entity, new EnemyAnimationFrames
            {
                Value = new float4(0, authoring.IdleFrames, 1, authoring.IdleFrames + authoring.WalkFrames)
            });
            AddComponent<EnemyAttackWeight>(entity);
        }
    }
}

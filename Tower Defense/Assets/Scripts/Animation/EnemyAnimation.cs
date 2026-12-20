using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

public struct EnemyAnimation : IComponentData
{
    public float IdleTime;
    public float WalkTime;
    public float IdleDuration;
    public float WalkDuration;
    public int IdleFrames;
    public int WalkFrames;
    public float WalkWeight;
    public float AttackDuration;
    public int AttackFrames;
    public float AttackHitPhase;
}

[MaterialProperty("_AnimationFrames")]
public struct EnemyAnimationFrames : IComponentData
{
    public float4 Value;
}

[MaterialProperty("_AttackWeight")]
public struct EnemyAttackWeight : IComponentData
{
    public float Value;
}

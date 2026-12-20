using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(FixedStepSimulationSystemGroup))]
public partial struct EnemyAnimationSystem : ISystem
{
    [BurstCompile]
    [WithOptions(EntityQueryOptions.IgnoreComponentEnabledState)]
    partial struct AnimateJob : IJobEntity
    {
        public float DeltaTime;

        void Execute(ref EnemyAnimation animation, ref EnemyAnimationFrames frames,
            ref EnemyAttackWeight attackWeight, in AttackProgress attack, in PhysicsVelocity velocity,
            EnabledRefRO<CanMove> moving, EnabledRefRO<AttackingState> attacking)
        {
            animation.IdleTime = (animation.IdleTime + DeltaTime) % animation.IdleDuration;
            animation.WalkTime = (animation.WalkTime + DeltaTime) % animation.WalkDuration;

            // Blend over 0.25 seconds, including when the state changes mid-transition.
            float target = moving.ValueRO && math.lengthsq(velocity.Linear) > 0.04f ? 1f : 0f;
            animation.WalkWeight += math.clamp(target - animation.WalkWeight,
                -DeltaTime / 0.25f, DeltaTime / 0.25f);

            float attackTarget = attacking.ValueRO ? 1f : 0f;
            attackWeight.Value += math.clamp(attackTarget - attackWeight.Value,
                -DeltaTime / 0.25f, DeltaTime / 0.25f);

            frames.Value = new float4(
                animation.IdleTime / animation.IdleDuration * (animation.IdleFrames - 1),
                animation.IdleFrames + animation.WalkTime / animation.WalkDuration * (animation.WalkFrames - 1),
                animation.WalkWeight,
                animation.IdleFrames + animation.WalkFrames +
                math.saturate(attack.Elapsed / animation.AttackDuration) * (animation.AttackFrames - 1));
        }
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        state.Dependency = new AnimateJob { DeltaTime = SystemAPI.Time.DeltaTime }
            .ScheduleParallel(state.Dependency);
    }
}

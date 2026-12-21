using Latios.Kinemation;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(FixedStepSimulationSystemGroup))]
[UpdateBefore(typeof(TransformSystemGroup))]
public partial struct EnemyAnimationSystem : ISystem
{
    [BurstCompile]
    partial struct AnimateJob : IJobEntity
    {
        public float DeltaTime;
        [ReadOnly] public ComponentLookup<CanMove> Moving;
        [ReadOnly] public ComponentLookup<AttackingState> Attacking;
        [ReadOnly] public ComponentLookup<AttackProgress> Attacks;
        [ReadOnly] public ComponentLookup<PhysicsVelocity> Velocities;

        void Execute(ref EnemyAnimation animation, in LocalToWorld transform,
            RefRO<OptimizedSkeletonHierarchyBlobReference> hierarchy,
            RefRW<OptimizedSkeletonState> skeletonState,
            DynamicBuffer<OptimizedBoneTransform> bones,
            DynamicBuffer<OptimizedBoneInertialBlendState> blends)
        {
            if (!animation.Clips.IsCreated || !Moving.HasComponent(animation.Enemy))
                return;

            bool attacking = Attacking.IsComponentEnabled(animation.Enemy);
            bool walking = Moving.IsComponentEnabled(animation.Enemy) &&
                math.lengthsq(Velocities[animation.Enemy].Linear) > 0.04f;
            int clipId = attacking ? 2 : walking ? 1 : 0;
            bool changed = animation.CurrentClip != clipId;
            bool first = animation.CurrentClip < 0;
            if (changed)
            {
                animation.CurrentClip = clipId;
                animation.Time = 0;
            }

            ref var clip = ref animation.Clips.Value.clips[clipId];
            animation.Time = attacking ? Attacks[animation.Enemy].Elapsed : clip.LoopToClipTime(animation.Time + DeltaTime);
            var skeleton = new OptimizedSkeletonAspect(in transform, hierarchy, skeletonState,
                ref bones, ref blends, default);
            clip.SamplePose(ref skeleton, animation.Time, 1f);

            if (changed && !first && !skeleton.needsHistorySync)
            {
                skeleton.StartNewInertialBlend(math.max(animation.PreviousDeltaTime, 0.001f), 0.25f);
                animation.BlendTime = 0;
            }
            if (animation.BlendTime < 0.25f && !skeleton.needsHistorySync)
            {
                animation.BlendTime += DeltaTime;
                skeleton.InertialBlend(animation.BlendTime);
            }
            skeleton.EndSamplingAndSync();
            animation.PreviousDeltaTime = DeltaTime;
        }
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        state.Dependency = new AnimateJob
        {
            DeltaTime = SystemAPI.Time.DeltaTime,
            Moving = SystemAPI.GetComponentLookup<CanMove>(true),
            Attacking = SystemAPI.GetComponentLookup<AttackingState>(true),
            Attacks = SystemAPI.GetComponentLookup<AttackProgress>(true),
            Velocities = SystemAPI.GetComponentLookup<PhysicsVelocity>(true)
        }.ScheduleParallel(state.Dependency);
    }
}

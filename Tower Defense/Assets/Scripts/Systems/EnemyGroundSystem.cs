using Unity.Burst;
using Unity.Entities;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;

[UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
[UpdateAfter(typeof(PhysicsSystemGroup))]
[UpdateBefore(typeof(StartAttackAtTowerSystem))]
public partial struct EnemyGroundSystem : ISystem
{
    // The enemy capsule is 1.44 units tall, and the ground is at Y = 0.
    public const float Height = 0.72f;

    [BurstCompile]
    [WithAll(typeof(MoveSpeed))]
    partial struct KeepOnGroundJob : IJobEntity
    {
        void Execute(ref LocalTransform transform, ref PhysicsVelocity velocity)
        {
            transform.Position.y = Height;
            velocity.Linear.y = 0f;
        }
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        state.Dependency = new KeepOnGroundJob().ScheduleParallel(state.Dependency);
    }
}

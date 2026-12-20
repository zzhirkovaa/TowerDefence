using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

[UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
[UpdateAfter(typeof(StartAttackAtTowerSystem))]
public partial struct AttackTowerSystem : ISystem
{
    [BurstCompile]
    [WithAll(typeof(AttackingState))]
    partial struct AttackJob : IJobEntity
    {
        public Entity Tower;
        public float3 TowerPosition;
        public float DeltaTime;
        public ComponentLookup<TowerHealth> Health;
        public EntityCommandBuffer CommandBuffer;

        void Execute(Entity enemy, ref AttackProgress progress, ref PhysicsVelocity velocity,
            ref LocalTransform transform, in EnemyAnimation animation)
        {
            velocity = new PhysicsVelocity();
            var direction = TowerPosition - transform.Position;
            direction.y = 0;
            transform.Rotation = quaternion.LookRotationSafe(direction, math.up());

            float previousTime = progress.Elapsed;
            progress.Elapsed += DeltaTime;
            // One hit at the impact point of each animation loop.
            float hitTime = animation.AttackDuration * animation.AttackHitPhase;
            if (previousTime < hitTime && progress.Elapsed >= hitTime)
            {
                var health = Health[Tower];
                health.Current = math.max(0, health.Current - 2);
                Health[Tower] = health;
                progress.Hits++;
            }

            if (progress.Elapsed >= animation.AttackDuration)
            {
                if (progress.Hits >= 5)
                    CommandBuffer.DestroyEntity(enemy);
                else
                    progress.Elapsed -= animation.AttackDuration;
            }
        }
    }

    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<TowerTarget>();
        state.RequireForUpdate<TowerHealth>();
        state.RequireForUpdate<EndFixedStepSimulationEntityCommandBufferSystem.Singleton>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var tower = SystemAPI.GetSingletonEntity<TowerTarget>();
        var job = new AttackJob
        {
            Tower = tower,
            TowerPosition = SystemAPI.GetComponent<LocalTransform>(tower).Position,
            DeltaTime = SystemAPI.Time.DeltaTime,
            Health = SystemAPI.GetComponentLookup<TowerHealth>(),
            CommandBuffer = SystemAPI.GetSingleton<EndFixedStepSimulationEntityCommandBufferSystem.Singleton>()
                .CreateCommandBuffer(state.WorldUnmanaged)
        };
        // All attackers write the same tower health, so this job runs sequentially.
        state.Dependency = job.Schedule(state.Dependency);
    }
}

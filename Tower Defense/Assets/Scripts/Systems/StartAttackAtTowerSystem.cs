using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Physics;
using Unity.Physics.Systems;

[UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
[UpdateAfter(typeof(PhysicsSystemGroup))]
public partial struct StartAttackAtTowerSystem : ISystem
{
    [BurstCompile]
    struct StartAttackJob : ITriggerEventsJob
    {
        [ReadOnly] public ComponentLookup<TowerTarget> Towers;
        public ComponentLookup<CanMove> Moving;
        public ComponentLookup<RestingState> Resting;
        public ComponentLookup<AttackingState> Attacking;
        public ComponentLookup<AttackProgress> Progress;
        public ComponentLookup<PhysicsVelocity> Velocities;
        public ComponentLookup<PhysicsMassOverride> MassOverrides;

        public void Execute(TriggerEvent triggerEvent)
        {
            var a = triggerEvent.EntityA;
            var b = triggerEvent.EntityB;
            if (Towers.HasComponent(a) && Attacking.HasComponent(b))
                StartAttack(b);
            else if (Towers.HasComponent(b) && Attacking.HasComponent(a))
                StartAttack(a);
        }

        void StartAttack(Entity enemy)
        {
            if (Attacking.IsComponentEnabled(enemy))
                return;

            Moving.SetComponentEnabled(enemy, false);
            Resting.SetComponentEnabled(enemy, false);
            Attacking.SetComponentEnabled(enemy, true);
            Progress[enemy] = new AttackProgress();
            Velocities[enemy] = new PhysicsVelocity();
            MassOverrides[enemy] = new PhysicsMassOverride { IsKinematic = 1, SetVelocityToZero = 1 };
        }
    }

    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<TowerTarget>();
        state.RequireForUpdate<SimulationSingleton>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var job = new StartAttackJob
        {
            Towers = SystemAPI.GetComponentLookup<TowerTarget>(true),
            Moving = SystemAPI.GetComponentLookup<CanMove>(),
            Resting = SystemAPI.GetComponentLookup<RestingState>(),
            Attacking = SystemAPI.GetComponentLookup<AttackingState>(),
            Progress = SystemAPI.GetComponentLookup<AttackProgress>(),
            Velocities = SystemAPI.GetComponentLookup<PhysicsVelocity>(),
            MassOverrides = SystemAPI.GetComponentLookup<PhysicsMassOverride>()
        };
        state.Dependency = job.Schedule(SystemAPI.GetSingleton<SimulationSingleton>(), state.Dependency);
    }
}

using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;

[UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
[UpdateBefore(typeof(PhysicsSystemGroup))]
public partial struct MoveToTowerSystem : ISystem
{
    [BurstCompile]
    [WithOptions(EntityQueryOptions.IgnoreComponentEnabledState)]
    partial struct MoveToTowerJob : IJobEntity
    {
        public float3 TowerPosition;
        public float DeltaTime;
        public FlowFieldSettings Field;
        [ReadOnly] public NativeArray<FlowFieldCell> Cells;

        void Execute(ref LocalTransform transform, ref PhysicsVelocity velocity,
            in MoveSpeed speed, ref Stamina stamina,
            EnabledRefRW<CanMove> moving, EnabledRefRW<RestingState> resting)
        {
            if (!moving.ValueRO || Cells.Length == 0 || Field.GoalIndex < 0)
                return;

            var position = transform.Position;
            var x = (int)math.floor((position.x - Field.Origin.x) / Field.CellSize);
            var z = (int)math.floor((position.z - Field.Origin.y) / Field.CellSize);
            if (x < 0 || x >= Field.Width || z < 0 || z >= Field.Height)
            {
                velocity.Linear = float3.zero;
                return;
            }

            var index = z * Field.Width + x;
            var cell = Cells[index];
            if (cell.Blocked != 0 || cell.Cost == int.MaxValue)
            {
                velocity.Linear = float3.zero;
                return;
            }

            float3 target;
            if (index == Field.GoalIndex)
            {
                target = new float3(TowerPosition.x, position.y, TowerPosition.z);
            }
            else
            {
                var nextX = x + (int)cell.Direction.x;
                var nextZ = z + (int)cell.Direction.y;
                target = new float3(
                    Field.Origin.x + (nextX + 0.5f) * Field.CellSize,
                    position.y,
                    Field.Origin.y + (nextZ + 0.5f) * Field.CellSize);
            }

            var offset = target - position;
            var distance = math.length(offset);
            if (distance <= speed.ReachDistance || DeltaTime <= 0f)
            {
                velocity.Linear = float3.zero;
                return;
            }

            var direction = offset / distance;
            var moveSpeed = math.min(speed.Value, (distance - speed.ReachDistance) / DeltaTime);
            velocity.Linear = direction * moveSpeed;
            velocity.Angular = float3.zero;
            transform.Rotation = quaternion.LookRotationSafe(direction, math.up());
            stamina.Current = math.max(0f, stamina.Current - stamina.DrainPerSecond * DeltaTime);
            if (stamina.Current <= 0f)
            {
                moving.ValueRW = false;
                resting.ValueRW = true;
                velocity.Linear = float3.zero;
            }
        }
    }

    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<TowerTarget>();
        state.RequireForUpdate<MoveSpeed>();
        state.RequireForUpdate<FlowFieldSettings>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var towerEntity = SystemAPI.GetSingletonEntity<TowerTarget>();
        var job = new MoveToTowerJob
        {
            TowerPosition = SystemAPI.GetComponent<LocalTransform>(towerEntity).Position,
            DeltaTime = SystemAPI.Time.DeltaTime,
            Field = SystemAPI.GetSingleton<FlowFieldSettings>(),
            Cells = SystemAPI.GetSingletonBuffer<FlowFieldCell>(true).AsNativeArray()
        };
        state.Dependency = job.ScheduleParallel(state.Dependency);
    }
}

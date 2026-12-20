using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;

[UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
[UpdateAfter(typeof(PhysicsSystemGroup))]
[UpdateAfter(typeof(EnemyGroundSystem))]
[UpdateBefore(typeof(StartAttackAtTowerSystem))]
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
        [ReadOnly] public CollisionWorld World;

        void Execute(Entity enemy, ref LocalTransform transform, ref PhysicsVelocity velocity,
            in MoveSpeed speed, ref Stamina stamina, ref EnemyNavigation navigation,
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

            int index = z * Field.Width + x;
            var towerOffset = new float3(TowerPosition.x - position.x, 0, TowerPosition.z - position.z);
            float towerDistance = math.length(towerOffset);
            float3 target;
            if (index == Field.GoalIndex)
            {
                navigation.NextCell = -1;
                target = position + towerOffset;
            }
            else
            {
                int next = navigation.NextCell;
                // Advance as soon as the enemy enters its target cell; never crowd around a single center.
                if (!Walkable(next) || next == index || (Walkable(index) && Cells[next].Cost != Cells[index].Cost - 1) ||
                    math.distancesq(position, Center(next, position.y)) < 0.12f * 0.12f ||
                    math.distancesq(position, Center(next, position.y)) > 4f * Field.CellSize * Field.CellSize)
                {
                    if (Walkable(index))
                    {
                        var cell = Cells[index];
                        next = index + (int)cell.Direction.x + (int)cell.Direction.y * Field.Width;
                    }
                    else
                    {
                        // A collision can push an enemy into a cell marked blocked by the grid.
                        next = NearestWalkableNeighbor(x, z, position);
                    }
                    navigation.NextCell = next;
                }

                if (!Walkable(next))
                {
                    velocity.Linear = float3.zero;
                    return;
                }
                target = Center(next, position.y);
            }

            var offset = target - position;
            float distance = math.length(offset);
            if (distance <= speed.ReachDistance || DeltaTime <= 0f)
            {
                velocity.Linear = float3.zero;
                return;
            }

            var pathDirection = offset / distance;
            if (towerDistance < 2.5f)
            {
                // The open space immediately around the tower allows a direct approach.
                var direct = math.normalizesafe(towerOffset, pathDirection);
                var obstacleFilter = new CollisionFilter { BelongsTo = 1u << 1, CollidesWith = 1u };
                if (!World.SphereCast(position, 0.43f, direct, towerDistance, obstacleFilter, QueryInteraction.IgnoreTriggers))
                    pathDirection = direct;
            }
            var direction = AvoidNeighbors(enemy, position, pathDirection, towerOffset, towerDistance);
            var desiredVelocity = direction * math.min(speed.Value, distance / DeltaTime);
            navigation.Steering = math.lerp(navigation.Steering, desiredVelocity, math.saturate(DeltaTime * 10f));
            velocity.Linear = navigation.Steering;
            velocity.Linear.y = 0;
            velocity.Angular = float3.zero;
            // A smooth turn prevents an instant 180-degree flip at a cell boundary.
            if (math.lengthsq(navigation.Steering) > 0.04f)
                transform.Rotation = math.slerp(transform.Rotation,
                    quaternion.LookRotationSafe(navigation.Steering, math.up()), math.saturate(DeltaTime * 6f));

            stamina.Current = math.max(0f, stamina.Current - stamina.DrainPerSecond * DeltaTime);
            if (stamina.Current <= 0f)
            {
                moving.ValueRW = false;
                resting.ValueRW = true;
                navigation.Steering = float3.zero;
                velocity.Linear = float3.zero;
            }
        }

        bool Walkable(int index) => index >= 0 && index < Cells.Length &&
            Cells[index].Blocked == 0 && Cells[index].Cost != int.MaxValue;

        float3 Center(int index, float y) => new float3(
            Field.Origin.x + (index % Field.Width + 0.5f) * Field.CellSize, y,
            Field.Origin.y + (index / Field.Width + 0.5f) * Field.CellSize);

        int NearestWalkableNeighbor(int x, int z, float3 position)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int nx = x + dx;
                int nz = z + dz;
                if (nx < 0 || nx >= Field.Width || nz < 0 || nz >= Field.Height)
                    continue;
                int index = nz * Field.Width + nx;
                if (!Walkable(index))
                    continue;
                float distance = math.distancesq(position, Center(index, position.y));
                if (distance < bestDistance)
                {
                    best = index;
                    bestDistance = distance;
                }
            }
            return best;
        }

        float3 AvoidNeighbors(Entity enemy, float3 position, float3 pathDirection,
            float3 towerOffset, float towerDistance)
        {
            var neighbors = new NativeList<DistanceHit>(Allocator.Temp);
            var enemyFilter = new CollisionFilter { BelongsTo = 1u << 1, CollidesWith = 1u << 1 };
            World.OverlapSphere(position, 1.3f, ref neighbors, enemyFilter);
            float3 separation = float3.zero;
            bool blockedAhead = false;
            foreach (var hit in neighbors)
            {
                if (hit.Entity == enemy)
                    continue;
                var away = position - World.Bodies[hit.RigidBodyIndex].WorldFromBody.pos;
                away.y = 0;
                float distance = math.length(away);
                if (distance < 0.001f || distance > 1.65f)
                    continue;
                var awayDirection = away / distance;
                separation += awayDirection * math.saturate((1.4f - distance) / 0.5f);
                if (distance < 1.55f && math.dot(-awayDirection, pathDirection) > 0.45f)
                    blockedAhead = true;
            }
            neighbors.Dispose();

            var direction = pathDirection;
            if (blockedAhead && towerDistance < 2.8f)
            {
                // Circle around an occupied side of the tower instead of pushing into the queue.
                var forward = math.normalizesafe(towerOffset, pathDirection);
                float side = (enemy.Index & 1) == 0 ? 1f : -1f;
                var tangent = math.cross(math.up(), forward) * side;
                direction = forward * 0.65f + tangent;
            }
            else
            {
                // Outside the attack area, separate sideways while keeping progress along the route.
                separation -= pathDirection * math.dot(separation, pathDirection);
            }
            direction = math.normalizesafe(direction + separation * 0.35f, pathDirection);

            // Local steering must not send enemies through a fence.
            var obstacleFilter = new CollisionFilter { BelongsTo = 1u << 1, CollidesWith = 1u };
            if (World.SphereCast(position, 0.43f, direction, 0.35f, obstacleFilter, QueryInteraction.IgnoreTriggers))
                return pathDirection;
            return direction;
        }
    }

    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<TowerTarget>();
        state.RequireForUpdate<MoveSpeed>();
        state.RequireForUpdate<FlowFieldSettings>();
        state.RequireForUpdate<PhysicsWorldSingleton>();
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
            Cells = SystemAPI.GetSingletonBuffer<FlowFieldCell>(true).AsNativeArray(),
            World = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld
        };
        state.Dependency = job.ScheduleParallel(state.Dependency);
    }
}

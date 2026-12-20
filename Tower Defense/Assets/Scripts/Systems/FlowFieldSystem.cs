using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;

[UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
[UpdateAfter(typeof(PhysicsSystemGroup))]
[UpdateBefore(typeof(MoveToTowerSystem))]
public partial struct FlowFieldSystem : ISystem
{
    const int Width = 32;
    const int Height = 24;
    const float CellSize = 1.25f;
    static readonly float2 Origin = new float2(-18f, -15f);

    bool _built;
    int _staticBodyCount;
    int _towerCell;

    public void OnCreate(ref SystemState state)
    {
        var field = state.EntityManager.CreateEntity(typeof(FlowFieldSettings));
        state.EntityManager.SetComponentData(field, new FlowFieldSettings
        {
            Width = Width,
            Height = Height,
            CellSize = CellSize,
            Origin = Origin,
            GoalIndex = -1
        });
        state.EntityManager.AddBuffer<FlowFieldCell>(field);
        state.RequireForUpdate<TowerTarget>();
        state.RequireForUpdate<PhysicsWorldSingleton>();
    }

    public void OnUpdate(ref SystemState state)
    {
        var tower = SystemAPI.GetSingletonEntity<TowerTarget>();
        var towerPosition = SystemAPI.GetComponent<LocalTransform>(tower).Position;
        var world = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
        var towerCell = CellIndex(towerPosition);

        if (_built && _towerCell == towerCell && _staticBodyCount == world.NumStaticBodies)
            return;

        state.Dependency.Complete();
        _towerCell = towerCell;
        _staticBodyCount = world.NumStaticBodies;
        _built = true;

        var fieldEntity = SystemAPI.GetSingletonEntity<FlowFieldSettings>();
        var cells = state.EntityManager.GetBuffer<FlowFieldCell>(fieldEntity);
        cells.ResizeUninitialized(Width * Height);
        var filter = new CollisionFilter
        {
            BelongsTo = 1u << 1,
            CollidesWith = 1u << 0,
            GroupIndex = 0
        };

        for (var z = 0; z < Height; z++)
        for (var x = 0; x < Width; x++)
        {
            var center = new float3(Origin.x + (x + 0.5f) * CellSize, 1f,
                Origin.y + (z + 0.5f) * CellSize);
            var blocked = world.CheckBox(center, quaternion.identity,
                new float3(0.7f, 0.6f, 0.7f), filter, QueryInteraction.IgnoreTriggers);
            cells[z * Width + x] = new FlowFieldCell
            {
                Cost = int.MaxValue,
                Direction = float2.zero,
                Blocked = (byte)(blocked ? 1 : 0)
            };
        }

        var goal = NearestWalkable(cells, towerCell);
        var settings = state.EntityManager.GetComponentData<FlowFieldSettings>(fieldEntity);
        settings.GoalIndex = goal;
        state.EntityManager.SetComponentData(fieldEntity, settings);
        if (goal < 0)
            return;

        var queue = new Queue<int>();
        cells[goal] = new FlowFieldCell { Cost = 0, Blocked = 0, Direction = float2.zero };
        queue.Enqueue(goal);

        var dx = new[] { 1, -1, 0, 0 };
        var dz = new[] { 0, 0, 1, -1 };
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            var x = current % Width;
            var z = current / Width;
            for (var i = 0; i < 4; i++)
            {
                var nx = x + dx[i];
                var nz = z + dz[i];
                if (nx < 0 || nx >= Width || nz < 0 || nz >= Height)
                    continue;

                var next = nz * Width + nx;
                var cell = cells[next];
                if (cell.Blocked != 0 || cell.Cost != int.MaxValue)
                    continue;

                cell.Cost = cells[current].Cost + 1;
                cell.Direction = new float2(-dx[i], -dz[i]);
                cells[next] = cell;
                queue.Enqueue(next);
            }
        }
    }

    static int CellIndex(float3 position)
    {
        var x = (int)math.floor((position.x - Origin.x) / CellSize);
        var z = (int)math.floor((position.z - Origin.y) / CellSize);
        return x < 0 || x >= Width || z < 0 || z >= Height ? -1 : z * Width + x;
    }

    static int NearestWalkable(DynamicBuffer<FlowFieldCell> cells, int target)
    {
        if (target < 0)
            return -1;
        if (cells[target].Blocked == 0)
            return target;

        var tx = target % Width;
        var tz = target / Width;
        var best = -1;
        var bestDistance = int.MaxValue;
        for (var i = 0; i < cells.Length; i++)
        {
            if (cells[i].Blocked != 0)
                continue;
            var distance = math.abs(i % Width - tx) + math.abs(i / Width - tz);
            if (distance < bestDistance)
            {
                best = i;
                bestDistance = distance;
            }
        }
        return best;
    }
}

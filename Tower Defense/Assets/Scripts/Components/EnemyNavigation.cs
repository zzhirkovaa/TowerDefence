using Unity.Entities;
using Unity.Mathematics;

// The next cell stays selected until the enemy enters it.
public struct EnemyNavigation : IComponentData
{
    public int NextCell;
    public float3 Steering;
}

using Unity.Entities;
using Unity.Mathematics;

public struct FlowFieldSettings : IComponentData
{
    public int Width;
    public int Height;
    public float CellSize;
    public float2 Origin;
    public int GoalIndex;
}

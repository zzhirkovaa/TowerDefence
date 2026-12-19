using Unity.Entities;
using Unity.Mathematics;

public struct FlowFieldCell : IBufferElementData
{
    public int Cost;
    public float2 Direction;
    public byte Blocked;
}

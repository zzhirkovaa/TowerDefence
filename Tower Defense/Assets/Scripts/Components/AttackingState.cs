using Unity.Entities;

public struct AttackingState : IComponentData, IEnableableComponent
{
}

public struct AttackProgress : IComponentData
{
    public float Elapsed;
    public int Hits;
}

public struct AttackTiming : IComponentData
{
    public float Duration;
    public float HitPhase;
}

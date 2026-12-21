using Latios.Kinemation;
using Unity.Entities;

public struct EnemyAnimation : IComponentData
{
    public BlobAssetReference<SkeletonClipSetBlob> Clips;
    public Entity Enemy;
    public int CurrentClip;
    public float Time;
    public float BlendTime;
    public float PreviousDeltaTime;
}

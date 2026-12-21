using Latios.Authoring;
using Latios.Kinemation;
using Latios.Kinemation.Authoring;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

public class EnemyAnimationAuthoring : MonoBehaviour
{
    public GameObject Enemy;
    public AnimationClip Idle;
    public AnimationClip Walk;
    public AnimationClip Attack;
}

[TemporaryBakingType]
struct EnemyAnimationBakeItem : ISmartBakeItem<EnemyAnimationAuthoring>
{
    SmartBlobberHandle<SkeletonClipSetBlob> clips;
    Entity enemy;

    public bool Bake(EnemyAnimationAuthoring authoring, IBaker baker)
    {
        if (authoring.Enemy == null || authoring.Idle == null || authoring.Walk == null || authoring.Attack == null)
            return false;

        enemy = baker.GetEntity(authoring.Enemy, TransformUsageFlags.Dynamic);
        baker.AddComponent<EnemyAnimation>(baker.GetEntity(TransformUsageFlags.Dynamic));
        var configs = new NativeArray<SkeletonClipConfig>(3, Allocator.Temp);
        configs[0] = new SkeletonClipConfig { clip = authoring.Idle, settings = SkeletonClipCompressionSettings.kDefaultSettings };
        configs[1] = new SkeletonClipConfig { clip = authoring.Walk, settings = SkeletonClipCompressionSettings.kDefaultSettings };
        configs[2] = new SkeletonClipConfig { clip = authoring.Attack, settings = SkeletonClipCompressionSettings.kDefaultSettings };
        clips = baker.RequestCreateBlobAsset(baker.GetComponent<Animator>(), configs);
        return true;
    }

    public void PostProcessBlobRequests(EntityManager manager, Entity entity)
    {
        manager.SetComponentData(entity, new EnemyAnimation
        {
            Clips = clips.Resolve(manager), Enemy = enemy, CurrentClip = -1, BlendTime = 0.25f
        });
    }
}

class EnemyAnimationBaker : SmartBaker<EnemyAnimationAuthoring, EnemyAnimationBakeItem> { }

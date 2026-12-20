using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Runs only in the editor. The generated mesh and textures are shared by all entities.
public static class EnemyAnimationBaking
{
    const string Root = "Assets/Feyloom/";
    const string Output = "Assets/EnemyAnimationData/";
    const int Width = 1024;
    const int Fps = 30;

    [MenuItem("Tools/Tower Defense/Bake Enemy Animations")]
    public static void Bake()
    {
        string modelPath = Root + "Skeleton_Necromancer/Mesh/SKM_Skeleton_Necromancer.fbx";
        string idlePath = Root + "Animations/Sad Idle.fbx";
        string walkPath = Root + "Animations/Walking.fbx";
        string attackPath = Root + "Animations/Standing Melee Attack Kick Ver. 1.fbx";
        ConfigureImport(modelPath);
        ConfigureImport(idlePath);
        ConfigureImport(walkPath);
        ConfigureImport(attackPath);
        var idle = LoadClip(idlePath);
        var walk = LoadClip(walkPath);
        var attack = LoadClip(attackPath);
        var model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
        model.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            var animator = model.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
                throw new InvalidOperationException("Enemy model needs a valid Humanoid avatar.");
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skin == null) throw new InvalidOperationException("No skinned mesh found.");
            var mesh = new Mesh();
            skin.BakeMesh(mesh);
            var count = mesh.vertexCount;
            var rows = Mathf.CeilToInt(count / (float)Width);
            var idleFrames = Mathf.CeilToInt(idle.length * Fps) + 1;
            var walkFrames = Mathf.CeilToInt(walk.length * Fps) + 1;
            var attackFrames = Mathf.CeilToInt(attack.length * Fps) + 1;
            var totalFrames = idleFrames + walkFrames + attackFrames;
            var height = rows * (totalFrames + 1);
            if (height > SystemInfo.maxTextureSize) throw new InvalidOperationException("Animation texture too large.");
            var positions = new Texture2D(Width, height, TextureFormat.RGBAHalf, false, true);
            var normals = new Texture2D(Width, height, TextureFormat.RGBAHalf, false, true);
            positions.filterMode = normals.filterMode = FilterMode.Point;
            var pos = new Color[Width * height];
            var norm = new Color[pos.Length];
            // Match the original enemy collider: roughly 1.4 units tall, centered at its origin.
            var initial = mesh.vertices.Select(v => model.transform.InverseTransformPoint(skin.transform.TransformPoint(v))).ToArray();
            var bounds = new Bounds(initial[0], Vector3.zero);
            foreach (var v in initial) bounds.Encapsulate(v);
            var center = bounds.center;
            float scale = 1.4f / bounds.size.y;
            var animationBounds = new Bounds(Vector3.zero, Vector3.zero);
            float hitPhase = 0.5f;
            float longestKick = 0f;
            Sample(idle, idleFrames, 0);
            Sample(walk, walkFrames, idleFrames);
            Sample(attack, attackFrames, idleFrames + walkFrames);
            Array.Copy(pos, (totalFrames - 1) * rows * Width, pos, totalFrames * rows * Width, rows * Width);
            Array.Copy(norm, (totalFrames - 1) * rows * Width, norm, totalFrames * rows * Width, rows * Width);
            positions.SetPixels(pos); positions.Apply(false, true);
            normals.SetPixels(norm); normals.Apply(false, true);
            var indices = new Vector2[count];
            var vertices = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                indices[i] = new Vector2(i % Width, i / Width);
                vertices[i] = new Vector3(pos[i].r, pos[i].g, pos[i].b);
            }
            mesh.vertices = vertices;
            mesh.uv2 = indices;
            mesh.bounds = animationBounds;
            if (!AssetDatabase.IsValidFolder(Output.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets", "EnemyAnimationData");
            Save(mesh, "EnemyMesh.asset");
            Save(positions, "Positions.asset");
            Save(normals, "Normals.asset");
            var material = new Material(Shader.Find("TowerDefense/EnemyAnimation"));
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Skeleton_Necromancer/Textures/T_Skeleton_Necromancer_Base_color.tga"));
            material.SetTexture("_Positions", AssetDatabase.LoadAssetAtPath<Texture2D>(Output + "Positions.asset"));
            material.SetTexture("_Normals", AssetDatabase.LoadAssetAtPath<Texture2D>(Output + "Normals.asset"));
            material.SetFloat("_RowsPerFrame", rows);
            Save(material, "EnemyMaterial.mat");
            var prefab = PrefabUtility.LoadPrefabContents("Assets/Prefabs/Enemy.prefab");
            try
            {
                prefab.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Output + "EnemyMesh.asset");
                prefab.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Output + "EnemyMaterial.mat");
                var authoring = prefab.GetComponent<EnemyAnimationAuthoring>() ?? prefab.AddComponent<EnemyAnimationAuthoring>();
                authoring.IdleDuration = idle.length;
                authoring.WalkDuration = walk.length;
                authoring.IdleFrames = idleFrames;
                authoring.WalkFrames = walkFrames;
                authoring.AttackDuration = attack.length;
                authoring.AttackFrames = attackFrames;
                authoring.AttackHitPhase = hitPhase;
                PrefabUtility.SaveAsPrefabAsset(prefab, "Assets/Prefabs/Enemy.prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            AssetDatabase.SaveAssets();
            Debug.Log($"Practice 7 baked: {count} vertices, idle {idleFrames}, walk {walkFrames}, attack {attackFrames}, hit phase {hitPhase}, bounds {animationBounds}");

            void Sample(AnimationClip clip, int frames, int offset)
            {
                var graph = PlayableGraph.Create();
                try
                {
                    graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    var playable = AnimationClipPlayable.Create(graph, clip);
                    var output = AnimationPlayableOutput.Create(graph, "Animation", animator);
                    output.SetSourcePlayable(playable);
                    graph.Play();
                    for (int f = 0; f < frames; f++)
                    {
                        playable.SetTime(clip.length * f / (frames - 1));
                        graph.Evaluate(0);
                        if (clip == attack)
                        {
                            // The kick reaches its target at maximum horizontal foot extension.
                            var hips = animator.GetBoneTransform(HumanBodyBones.Hips).position;
                            var left = animator.GetBoneTransform(HumanBodyBones.LeftFoot).position - hips;
                            var right = animator.GetBoneTransform(HumanBodyBones.RightFoot).position - hips;
                            left.y = right.y = 0;
                            float extension = Mathf.Max(left.sqrMagnitude, right.sqrMagnitude);
                            if (extension > longestKick)
                            {
                                longestKick = extension;
                                hitPhase = Mathf.Clamp(f / (float)(frames - 1), 0.1f, 0.9f);
                            }
                        }
                        skin.BakeMesh(mesh);
                        var v = mesh.vertices;
                        var n = mesh.normals;
                        for (int i = 0; i < count; i++)
                        {
                            var p = (model.transform.InverseTransformPoint(skin.transform.TransformPoint(v[i])) - center) * scale;
                            var normal = model.transform.InverseTransformDirection(skin.transform.TransformDirection(n[i]));
                            int index = (offset + f) * rows * Width + i;
                            pos[index] = new Color(p.x, p.y, p.z, 1);
                            norm[index] = new Color(normal.x, normal.y, normal.z, 1);
                            animationBounds.Encapsulate(p);
                        }
                    }
                }
                finally { graph.Destroy(); }
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(model); }
    }

    static void ConfigureImport(string path)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        importer.animationType = ModelImporterAnimationType.Human;
        importer.animationCompression = ModelImporterAnimationCompression.Off;
        importer.optimizeGameObjects = false;
        importer.SaveAndReimport();
    }

    static AnimationClip LoadClip(string path) => AssetDatabase.LoadAllAssetsAtPath(path)
        .OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));

    static void Save(UnityEngine.Object asset, string name)
    {
        var path = Output + name;
        var existing = AssetDatabase.LoadMainAssetAtPath(path);
        if (existing == null) AssetDatabase.CreateAsset(asset, path);
        else { EditorUtility.CopySerialized(asset, existing); UnityEngine.Object.DestroyImmediate(asset); }
    }
}

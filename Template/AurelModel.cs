using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace LegendaryLovers;

internal static class AurelModel
{
    private struct Pose
    {
        internal Vector3 Position;
        internal Quaternion Rotation;

        internal Pose(BinaryReader reader)
        {
            Position = ReadVector(reader);
            Rotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        }
    }

    private static Pose[][] frames;
    private static float frameRate;
    internal static float WalkSpeed { get; private set; }
    internal static float Height { get; private set; }

    internal static GameObject Build(Transform staging)
    {
        Shader shader = Shader.Find("HDRP/Lit");
        if (shader == null)
            throw new InvalidOperationException("The game's HDRP/Lit shader was unavailable.");

        var root = new GameObject(LoverRuntime.MobName);
        root.transform.SetParent(staging, false);
        var visual = new GameObject("Animated armor");
        visual.transform.SetParent(root.transform, false);
        visual.transform.localScale = Vector3.one * LoverRuntime.MobScale;

        using var stream = typeof(AurelModel).Assembly.GetManifestResourceStream("LegendaryLovers.Aurel.mesh")
            ?? throw new FileNotFoundException("Embedded Aurel model is missing.");
        using var reader = new BinaryReader(stream);
        if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "AWLK")
            throw new InvalidDataException("The mesh does not contain the walk rig.");

        int boneCount = reader.ReadInt32();
        int frameCount = reader.ReadInt32();
        int partCount = reader.ReadInt32();
        frameRate = reader.ReadSingle();
        WalkSpeed = reader.ReadSingle() * LoverRuntime.MobScale;
        Height = reader.ReadSingle() * LoverRuntime.MobScale;

        var bones = new Transform[boneCount];
        var bindPoses = new Matrix4x4[boneCount];
        for (int i = 0; i < boneCount; i++)
        {
            var bone = new GameObject(ReadName(reader)).transform;
            bone.SetParent(visual.transform, false);
            var bind = new Pose(reader);
            bindPoses[i] = Matrix4x4.TRS(bind.Position, bind.Rotation, Vector3.one).inverse;
            bones[i] = bone;
        }

        frames = new Pose[frameCount][];
        for (int frame = 0; frame < frameCount; frame++)
        {
            frames[frame] = new Pose[boneCount];
            for (int bone = 0; bone < boneCount; bone++)
                frames[frame][bone] = new Pose(reader);
        }

        var palette = new Dictionary<Color, Material>();
        for (int part = 0; part < partCount; part++)
        {
            string name = ReadName(reader);
            int vertexCount = reader.ReadInt32();
            int submeshCount = reader.ReadInt32();
            var positions = new Vector3[vertexCount];
            var normals = new Vector3[vertexCount];
            var weights = new BoneWeight[vertexCount];
            for (int v = 0; v < vertexCount; v++)
            {
                positions[v] = ReadVector(reader);
                normals[v] = ReadVector(reader);
                weights[v] = new BoneWeight
                {
                    boneIndex0 = reader.ReadInt32(), weight0 = reader.ReadSingle(),
                    boneIndex1 = reader.ReadInt32(), weight1 = reader.ReadSingle(),
                    boneIndex2 = reader.ReadInt32(), weight2 = reader.ReadSingle(),
                    boneIndex3 = reader.ReadInt32(), weight3 = reader.ReadSingle()
                };
            }

            var mesh = new Mesh
            {
                name = name,
                vertices = positions,
                normals = normals,
                boneWeights = weights,
                bindposes = bindPoses,
                subMeshCount = submeshCount
            };

            var materials = new Material[submeshCount];
            for (int submesh = 0; submesh < submeshCount; submesh++)
            {
                Vector3 value = ReadVector(reader);
                var color = new Color(value.x, value.y, value.z);
                if (!palette.TryGetValue(color, out Material material))
                {
                    material = new Material(shader);
                    material.SetColor("_BaseColor", color);
                    material.SetFloat("_Metallic", 0f);
                    material.SetFloat("_Smoothness", 0f);
                    palette.Add(color, material);
                }
                materials[submesh] = material;

                var indices = new int[reader.ReadInt32()];
                for (int i = 0; i < indices.Length; i++)
                    indices[i] = reader.ReadInt32();
                mesh.SetTriangles(indices, submesh, false);
            }

            mesh.RecalculateBounds();
            var child = new GameObject(name);
            child.transform.SetParent(visual.transform, false);
            var renderer = child.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.sharedMaterials = materials;
            renderer.bones = bones;
            renderer.rootBone = visual.transform;
            renderer.localBounds = new Bounds(new Vector3(0f, 0.95f, 0f), new Vector3(1.7f, 2.4f, 2f));
        }

        var mob = root.AddComponent<WalkingMob>();
        mob.Bind(bones);
        ApplyWalkPose(bones, 0);
        return root;
    }

    internal static void ApplyWalkPose(Transform[] bones, float distance)
    {
        float cursor = Mathf.Repeat(distance / WalkSpeed * frameRate, frames.Length - 1);
        int first = Mathf.FloorToInt(cursor);
        float fraction = cursor - first;
        Pose[] before = frames[first];
        Pose[] after = frames[first + 1];
        for (int i = 0; i < bones.Length; i++)
        {
            bones[i].SetLocalPositionAndRotation(
                Vector3.Lerp(before[i].Position, after[i].Position, fraction),
                Quaternion.Slerp(before[i].Rotation, after[i].Rotation, fraction));
        }
    }

    private static Vector3 ReadVector(BinaryReader reader) =>
        new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

    private static string ReadName(BinaryReader reader) =>
        Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadUInt16()));
}

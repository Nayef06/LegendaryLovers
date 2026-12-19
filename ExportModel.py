"""Export Walk.fbx as a skinned Unity mesh and a sampled walk cycle."""
import bpy
from mathutils import Matrix, Vector
from pathlib import Path
from statistics import median
import struct

ROOT = Path(__file__).resolve().parent
CLIP = ROOT.parent / "Walk.fbx"
OUTPUT = ROOT / "Template" / "Aurel.mesh"
UNITY_AXES = Matrix(((1, 0, 0), (0, 0, 1), (0, -1, 0)))

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(CLIP))
scene = bpy.context.scene
rig, = (obj for obj in scene.objects if obj.type == "ARMATURE")
parts = sorted((obj for obj in scene.objects if obj.type == "MESH"), key=lambda obj: obj.name)
bones = list(rig.data.bones)
indices = {bone.name: index for index, bone in enumerate(bones)}
action = rig.animation_data.action
start, end = map(int, action.frame_range)
frame_rate = scene.render.fps / scene.render.fps_base
assert len(parts) == 23 and end > start and frame_rate > 0

def evaluated_points(obj, graph):
    evaluated = obj.evaluated_get(graph)
    return (evaluated.matrix_world @ vertex.co for vertex in evaluated.data.vertices)

poses = []
foot_heights = []
stride_samples = []
previous_feet = {}
peak_height = 0
for frame in range(start, end + 1):
    scene.frame_set(frame)
    graph = bpy.context.evaluated_depsgraph_get()
    poses.append([rig.matrix_world @ rig.pose.bones[bone.name].matrix for bone in bones])
    peak_height = max(peak_height, max(point.z for point in evaluated_points(bpy.data.objects["01   Helm"], graph)))
    for side in (".L", ".R"):
        tip = bpy.data.objects["14   Toe" + side]
        contact_height = min(point.z for point in evaluated_points(tip, graph))
        forward = -(rig.matrix_world @ rig.pose.bones["Toe" + side].head).y
        if side in previous_feet:
            previous_height, previous_forward = previous_feet[side]
            velocity = (previous_forward - forward) * frame_rate
            if abs(previous_height - contact_height) < .002 and .2 < velocity < .8:
                stride_samples.append(velocity)
                foot_heights.append(contact_height)
        previous_feet[side] = contact_height, forward

assert len(stride_samples) > 30, "Could not identify the planted phases of the walk"
floor = median(foot_heights)
speed = median(stride_samples)
assert max((a.translation - b.translation).length for a, b in zip(poses[0], poses[-1])) < .002
assert max(a.to_quaternion().rotation_difference(b.to_quaternion()).angle for a, b in zip(poses[0], poses[-1])) < .02

scene.frame_set(start)
bind_poses = [rig.matrix_world @ bone.matrix_local for bone in bones]

def unity_pose(matrix):
    position, rotation, scale = matrix.decompose()
    assert max(abs(axis - 1) for axis in scale) < .001
    position.z -= floor
    position = UNITY_AXES @ position
    rotation = (UNITY_AXES @ rotation.to_matrix() @ UNITY_AXES.transposed()).to_quaternion()
    return (*position, rotation.x, rotation.y, rotation.z, rotation.w)

def weights_for(obj, vertex):
    weights = sorted((g.weight, indices[obj.vertex_groups[g.group].name]) for g in vertex.groups if g.weight > 0)
    assert 0 < len(weights) <= 4
    total = sum(weight for weight, _ in weights)
    return tuple((index, weight / total) for weight, index in reversed(weights)) + ((0, 0.),) * (4 - len(weights))

with OUTPUT.open("wb") as stream:
    def write(fmt, *values):
        stream.write(struct.pack("<" + fmt, *values))

    def write_name(name):
        data = name.encode("utf-8")
        write("H", len(data))
        stream.write(data)

    stream.write(b"AWLK")
    write("IIIfff", len(bones), len(poses), len(parts), frame_rate, speed, peak_height - floor)
    for bone, bind_pose in zip(bones, bind_poses):
        write_name(bone.name)
        write("7f", *unity_pose(bind_pose))
    for pose in poses:
        for matrix in pose:
            write("7f", *unity_pose(matrix))

    for obj in parts:
        mesh = obj.data
        mesh.calc_loop_triangles()
        vertices = []
        vertex_indices = {}
        submeshes = [[] for _ in mesh.materials]
        normal_transform = obj.matrix_world.to_3x3().inverted().transposed()
        for triangle in mesh.loop_triangles:
            for loop_index in reversed(triangle.loops):
                vertex_index = mesh.loops[loop_index].vertex_index
                normal = mesh.corner_normals[loop_index].vector
                key = vertex_index, tuple(normal)
                if key not in vertex_indices:
                    vertex = mesh.vertices[vertex_index]
                    position = obj.matrix_world @ vertex.co
                    position.z -= floor
                    position = UNITY_AXES @ position
                    direction = UNITY_AXES @ (normal_transform @ normal).normalized()
                    vertex_indices[key] = len(vertices)
                    vertices.append((position, direction, weights_for(obj, vertex)))
                submeshes[triangle.material_index].append(vertex_indices[key])

        write_name(obj.name)
        write("II", len(vertices), len(submeshes))
        for position, normal, weights in vertices:
            write("6f", *position, *normal)
            for index, weight in weights:
                write("If", index, weight)
        for material, triangles in zip(mesh.materials, submeshes):
            write("fffI", *material.diffuse_color[:3], len(triangles))
            write("I" * len(triangles), *triangles)

print(f"Wrote {len(parts)} skinned meshes and {len(poses)} poses at {frame_rate:g} fps.")
print(f"Unscaled walking speed {speed:.3f} m/s, height {peak_height-floor:.3f} m.")

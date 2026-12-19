import bpy, bmesh, math, os, sys
from mathutils import Vector

OUT = sys.argv[sys.argv.index("--") + 1]

# Proportions were measured in pixels on the reference picture: x=212 is the centre line, y=418 the lowest point.
K = 0.005
def X(px): return (px - 212) * K
def Z(py): return (418 - py) * K + 0.2

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

# ---------- materials ----------
def lin(c): return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
MATS = {}
def material(name, hexcol, rough, emit=0.0, cull=False):
    srgb = [int(hexcol[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    col = [lin(c) for c in srgb] + [1]
    b.inputs["Base Color"].default_value = col
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = col
        b.inputs["Emission Strength"].default_value = emit
    m.use_backface_culling = cull
    MATS[name] = (m, srgb)
    return m
SHELL = material("Robot_Shell", "E6E9F2", 0.32)
GRAY = material("Robot_Gray", "B9C0D3", 0.40)
VISOR = material("Robot_Visor", "17384F", 0.10)
CYAN = material("Robot_Cyan", "5FF0F5", 0.35, emit=0.8)
LINE = material("Robot_Outline", "1B1B36", 0.9, cull=True)

# ---------- helpers ----------
root = bpy.data.objects.new("Robot_Root", None)
scene.collection.objects.link(root)

def add(name, verts, faces, mat, pivot=(0, 0, 0), parent=None, outward=None):
    pivot = Vector(pivot)
    me = bpy.data.meshes.new(name)
    me.from_pydata([Vector(v) - pivot for v in verts], [], faces)
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-6, edges=bm.edges)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if outward is not None:
        if sum((f.normal * f.calc_area() for f in bm.faces), Vector()).dot(Vector(outward)) < 0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.materials.append(mat)
    o = bpy.data.objects.new(name, me)
    scene.collection.objects.link(o)
    o.parent = parent or root
    o.location = pivot - (Vector(parent["pivot"]) if parent else Vector())
    o["pivot"] = pivot
    return o

def outline(o, t=0.013):
    """Ink line: the same surface pushed outwards and turned inside out, so only its far side is drawn."""
    me = o.data.copy(); me.name = o.name + "_Outline"
    nrm = [v.normal.copy() for v in me.vertices]
    for v, n in zip(me.vertices, nrm): v.co += n * t
    me.flip_normals()
    me.materials.clear(); me.materials.append(LINE)
    h = bpy.data.objects.new(me.name, me)
    scene.collection.objects.link(h)
    h.parent = o
    h.visible_shadow = False
    return h

class SuperEllipsoid:
    """Front silhouette has exponent p, the depth profile exponent q."""
    def __init__(s, c, a, b, h, p, q): s.c, s.a, s.b, s.h, s.p, s.q = Vector(c), a, b, h, p, q
    def gauge(s, d):
        f = (abs(d[0] / s.a) ** s.p + abs(d[2] / s.h) ** s.p) ** (s.q / s.p)
        return (f + abs(d[1] / s.b) ** s.q) ** (1 / s.q)
    def front(s, x, z):
        f = (abs((x - s.c.x) / s.a) ** s.p + abs((z - s.c.z) / s.h) ** s.p) ** (s.q / s.p)
        return Vector((x, s.c.y - s.b * max(0, 1 - f) ** (1 / s.q), z))
    def normal(s, P):
        d = P - s.c; e = 1e-4; n = Vector()
        for i in range(3):
            u = Vector(); u[i] = e
            n[i] = s.gauge(d + u) - s.gauge(d - u)
        return n.normalized()
    def mesh(s, n):
        V, F = [], []
        for ax in range(3):
            for sg in (-1, 1):
                base = len(V)
                for i in range(n + 1):
                    for j in range(n + 1):
                        u, v = math.tan((i / n - .5) * math.pi / 2), math.tan((j / n - .5) * math.pi / 2)
                        d = [0, 0, 0]; d[ax] = sg; d[(ax + 1) % 3] = u; d[(ax + 2) % 3] = v
                        d = Vector((d[0] * s.a, d[1] * s.b, d[2] * s.h))
                        V.append(s.c + d / s.gauge(d))
                for i in range(n):
                    for j in range(n):
                        k = base + i * (n + 1) + j
                        F.append((k, k + 1, k + n + 2, k + n + 1))
        return V, F

def revolve(profile, seg, depth=1.0, frame=None):
    V, F = [], []
    for r, z in profile:
        for k in range(seg):
            t = 2 * math.pi * k / seg
            p = Vector((r * math.sin(t), -r * depth * math.cos(t), z))
            V.append(frame(p) if frame else p)
    for i in range(len(profile) - 1):
        for k in range(seg):
            a, b = i * seg + k, i * seg + (k + 1) % seg
            F.append((a, b, b + seg, a + seg))
    return V, F

def patch(outline2d, centre, surf, rings, lift):
    """Fill a star-shaped 2D outline (x,z) with rings laid on a surface; lift(r) is the height off it."""
    cx, cz = centre; n = len(outline2d)
    def on(x, z, h):
        P = surf.front(x, z); return P + surf.normal(P) * h
    V = [on(cx, cz, lift(0))]; F = []
    for i in range(1, rings + 1):
        r = math.sin(i / rings * math.pi / 2)
        V += [on(cx + (x - cx) * r, cz + (z - cz) * r, lift(r)) for x, z in outline2d]
    for k in range(n): F.append((0, 1 + k, 1 + (k + 1) % n))
    for i in range(rings - 1):
        for k in range(n):
            a, b = 1 + i * n + k, 1 + i * n + (k + 1) % n
            F.append((a, b, b + n, a + n))
    return V, F

def tube(path, rad, sides, normals):
    n = len(path); V, F = [], []
    for i, P in enumerate(path):
        T = (path[(i + 1) % n] - path[i - 1]).normalized()
        N = (normals[i] - T * normals[i].dot(T)).normalized(); B = T.cross(N)
        V += [P + (N * math.cos(a) + B * math.sin(a)) * rad for a in (2 * math.pi * s / sides for s in range(sides))]
    for i in range(n):
        for s in range(sides):
            a, b = i * sides + s, i * sides + (s + 1) % sides
            c = ((i + 1) % n) * sides
            F.append((a, b, c + (s + 1) % sides, c + s))
    return V, F

def rounded(poly, n, smooth):
    """Resample a closed polygon evenly and soften its corners."""
    def resample(p):
        L = [0]
        for i in range(len(p)): L.append(L[-1] + (Vector(p[(i + 1) % len(p)]) - Vector(p[i])).length)
        out, j = [], 0
        for k in range(n):
            t = L[-1] * k / n
            while L[j + 1] < t: j += 1
            f = (t - L[j]) / max(1e-9, L[j + 1] - L[j])
            out.append(tuple(Vector(p[j]).lerp(Vector(p[(j + 1) % len(p)]), f)))
        return out
    p = resample(poly)
    for _ in range(smooth):
        p = [tuple((Vector(p[i - 1]) + Vector(p[i]) * 2 + Vector(p[(i + 1) % n])) / 4) for i in range(n)]
    return resample(p)

# ---------- head ----------
HZ = Z(127)
NECK = (0, 0, Z(214))
hs = SuperEllipsoid((0, 0, HZ), 120 * K, 92 * K, 85 * K, 3.3, 2.5)
head = add("Head", *hs.mesh(14), SHELL, NECK)
outline(head)

cap = add("Head_Cap", *SuperEllipsoid((0, 0.01, Z(50)), 45 * K, 52 * K, 27 * K, 3, 2.6).mesh(10), GRAY, (0, 0, Z(50)), head)
outline(cap)
for side, s in (("L", -1), ("R", 1)):
    c = (s * 117 * K, 0.0, Z(128))
    ear = add(f"Ear_{side}", *SuperEllipsoid(c, 27 * K, 36 * K, 34 * K, 2.8, 2.8).mesh(10), GRAY, c, head)
    outline(ear)

# ---------- visor ----------
VZ, VA, VH, LIFT = Z(133), 103 * K, 64 * K, 0.022
def visor_edge(g=1.0, n=72, p=3.4):
    out = []
    for k in range(n):
        t = 2 * math.pi * k / n; c, s = math.cos(t), math.sin(t)
        r = (abs(c) ** p + abs(s) ** p) ** (-1 / p)
        out.append((VA * g * r * c, VZ + VH * g * r * s))
    return out
visor = add("Visor", *patch(visor_edge(), (0, VZ), hs, 12, lambda r: LIFT * (1 - r ** 7) ** .5 - .003),
            VISOR, (0, hs.front(0, VZ).y, VZ), head, outward=(0, -1, 0))
E = [hs.front(x, z) for x, z in visor_edge(1.0, 80)]
N = [hs.normal(p) for p in E]
add("Visor_Rim", *tube([p + n * .002 for p, n in zip(E, N)], .0125, 8, N), LINE, (0, hs.front(0, VZ).y, VZ), head)
MATS["Robot_Outline"][0]

# ---------- face ----------
def face_part(name, poly, centre):
    V, F = patch(poly, centre, hs, 5, lambda r: LIFT + .010 * (1 - r ** 3) ** .5 - .004)
    P = hs.front(*centre)
    return add(name, V, F, CYAN, P, head, outward=(0, -1, 0))

for side, s in (("L", -1), ("R", 1)):
    cx, zb, w, h = s * 52 * K, Z(144), 23 * K, 30 * K
    top = [(cx + w * math.cos(t), zb + h * math.sin(t)) for t in (math.pi * k / 40 for k in range(41))]
    bot = [(cx + w * u, zb + 5 * K * (1 - u * u)) for u in (-1 + 2 * k / 24 for k in range(1, 24))]
    face_part(f"Eye_{side}", rounded(top + bot, 44, 3), (cx, zb + h * .5))
mz, mw, mh = Z(161), 15 * K, 17 * K
m = [(mw * math.cos(t), mz - mh * math.sin(t)) for t in (math.pi * k / 30 for k in range(31))]
face_part("Mouth", rounded(m + [(-mw + 2 * mw * k / 16, mz) for k in range(1, 16)], 32, 2), (0, mz - mh * .42))

# ---------- body ----------
BD = 0.86
TOP, MID, LOW, R = Z(219), Z(283), Z(418), 102 * K
def body_r(z):
    if z >= MID: return R * max(0, 1 - ((z - MID) / (TOP - MID)) ** 2.5) ** (1 / 2.3)
    return R * max(0, 1 - ((MID - z) / (MID - LOW)) ** 2.15) ** (1 / 1.85)
prof = []
for i in range(27):
    a = math.pi * i / 26
    z = MID - math.cos(a) * (MID - LOW) if a < math.pi / 2 else MID - math.cos(a) * (TOP - MID)
    prof.append((body_r(z), z))
body = add("Body", *revolve(prof, 44, BD), SHELL, (0, 0, MID))
outline(body)

neck_prof = [(0, Z(200)), (38 * K, Z(200)), (45 * K, Z(208)), (47 * K, Z(216)), (45 * K, Z(224)), (38 * K, Z(231)), (0, Z(231))]
neck = add("Neck", *revolve(neck_prof, 32, .9), GRAY, (0, 0, Z(216)))
outline(neck)

# ---------- chest line: level at the sides, one step down at the front, unbroken round the back ----------
def body_pt(t, z):
    r = body_r(z); return Vector((r * math.sin(t), -r * BD * math.cos(t), z))
def body_n(t, z):
    e = 1e-3
    n = (body_pt(t + e, z) - body_pt(t - e, z)).cross(body_pt(t, z + e) - body_pt(t, z - e))
    return n.normalized() if n.dot(body_pt(t, z) - Vector((0, 0, z))) > 0 else -n.normalized()
hi, lo, t0 = Z(333), Z(348), math.radians(31)
R0 = body_r(hi)
flat = [(-t0 * R0, hi), (-t0 * R0, lo), (t0 * R0, lo), (t0 * R0, hi)]
flat = [(x / R0, z) for x, z in flat]
keys = [(-math.pi + i * (math.pi - t0) / 30, hi) for i in range(31)]
def seg(a, b, n): return [(a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n) for i in range(1, n + 1)]
keys += seg((-t0, hi), (-t0, lo), 5) + seg((-t0, lo), (t0, lo), 20) + seg((t0, lo), (t0, hi), 5)
keys += [(t0 + i * (math.pi - t0) / 30, hi) for i in range(1, 30)]
add("ChestLine", *tube([body_pt(t, z) for t, z in keys], .0115, 8, [body_n(t, z) for t, z in keys]), CYAN, (0, 0, hi))

# ---------- arms: slim at the shoulder, full at the hand, pivot at the shoulder ----------
for side, s in (("L", -1), ("R", 1)):
    A, B = Vector((s * 93 * K, 0, Z(238))), Vector((s * 142 * K, -0.03, Z(381)))
    L = (B - A).length; ax = (B - A) / L
    u = Vector((0, 1, 0)).cross(ax).normalized(); w = ax.cross(u)
    def frame(p, A=A, ax=ax, u=u, w=w, L=L, s=s):
        t = p.z / L
        bow = Vector((s, 0, 0)) * 0.045 * math.sin(math.pi * t)
        return A + ax * p.z + u * p.x + w * p.y + bow
    P = []
    for i in range(21):
        t = (1 - math.cos(math.pi * i / 20)) / 2
        P.append((27 * K * (4 * t * (1 - t)) ** .5 * (0.72 + 0.46 * t), t * L))
    arm = add(f"Arm_{side}", *revolve(P, 24, .95, frame), SHELL, A + ax * .08)
    outline(arm)

# ---------- report, save, export ----------
tris = 0
for o in scene.objects:
    if o.type == "MESH":
        o.data.calc_loop_triangles(); tris += len(o.data.loop_triangles)
print("TRIS", tris, "OBJECTS", len(scene.objects))

# ---------- preview ----------
sc = scene
sc.render.engine = "BLENDER_EEVEE_NEXT"
sc.view_settings.view_transform = "Standard"
sc.render.resolution_x, sc.render.resolution_y = 800, 900
w = bpy.data.worlds.new("W"); w.use_nodes = True; sc.world = w
w.node_tree.nodes["Background"].inputs[0].default_value = (.80, .84, .92, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = .62
def light(name, kind, loc, e, size=2):
    d = bpy.data.lights.new(name, kind); d.energy = e
    if kind == "AREA": d.size = size
    o = bpy.data.objects.new(name, d); sc.collection.objects.link(o)
    o.location = loc; o.rotation_euler = (Vector((0, 0, 1.2)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    return o
extras = [light("Key", "AREA", (-2.6, -3.6, 4.2), 130, 2.2), light("Rim", "AREA", (3, 2.5, 3), 70, 2)]
cd = bpy.data.cameras.new("Cam"); cd.lens = 70; cam = bpy.data.objects.new("Cam", cd); sc.collection.objects.link(cam)
sc.camera = cam; extras.append(cam)
for name, az, el in (("front", 0, 0), ("three_quarter", 35, 10), ("side", 90, 0), ("back", 180, 8)):
    a, e = math.radians(az), math.radians(el); T = Vector((0, 0, 1.18)); D = 5.6
    cam.location = T + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * D
    cam.rotation_euler = (T - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, f"v2_{name}.png"); bpy.ops.render.render(write_still=True)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "robot_model_v2.blend"))

# Unity reads FBX colours as sRGB, while Blender writes its linear values unchanged.
for mat, srgb in MATS.values():
    b = mat.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = srgb + [1]
    if b.inputs["Emission Strength"].default_value: b.inputs["Emission Color"].default_value = srgb + [1]
for o in extras: bpy.data.objects.remove(o)
for o in scene.objects:
    if "pivot" in o: del o["pivot"]
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "robot_model_v2.fbx"), apply_scale_options="FBX_SCALE_ALL",
                         object_types={"MESH", "EMPTY"}, mesh_smooth_type="OFF", bake_anim=False)
print("DONE")

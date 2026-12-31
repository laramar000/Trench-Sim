#!/usr/bin/env python3
"""Graphics stage G3 (revised 2026-10-24): builds the four unit figures (client/assets/units/*.glb).

Each figure starts from the MakeHuman base body (CC0 1.0, github.com/makehumancommunity/makehuman at commit MAKEHUMAN
below), posed with MakeHuman's own skeleton and weights, reduced to about 1,400 triangles, and dressed with
equipment made for this project (greatcoat skirt, helmet, rifle, shield, banner...). One 128x128 PS1-style texture per
figure: part colours with grime noise and ambient occlusion baked in, cut to 15-bit colour, drawn with nearest
filtering. Each figure stands on y = 0, faces +z and is exactly 1.2" tall. The seat colour is never baked in: the
parts the client paints with it (sash, mantle, shield face, pennant) are one untextured node named "Accent".

Run: python3 -m pip install bpy==5.1.2 (Python 3.11 to 3.13), then python3 tools/art/make_figures.py. It fetches the
MakeHuman body, skeleton and shape files once (git sparse checkout into tools/art/.makehuman, not committed), then runs
Blender once per figure. The texture bake is not byte-for-byte repeatable, so a rerun gives the same shapes with
slightly different texture pixels.
"""
import os, subprocess, sys
FIGURES = ("rifleman", "skirmisher", "shield", "standard", "trench-pilgrim", "stigmatic-nun", "ecclesiastic-prisoner", "war-prophet", "castigator", "reliquary-walker", "sanctified-giant", "yeoman", "shock-trooper", "lieutenant", "blind-marksman", "trench-cleric", "combat-engineer", "mechanized-heavy-infantry", "combat-medic", "holy-warrior", "heretic-trooper", "heretic-priest", "brand-sworn-heavy-infantry", "anti-tank-hunter", "ammunition-monk", "battlefield-sister", "observer", "witchburner", "corpse-guard", "bloated-lord")   # "pilgrim" is built with --figure until a unit uses it
MAKEHUMAN = "a8bc2d54ff0ac92e78ff71431b1023eda42bf482"
HERE = os.path.dirname(os.path.abspath(__file__))
if len(sys.argv) < 4 or sys.argv[-4] != "--figure":
    mh = os.path.join(HERE, ".makehuman")
    if not os.path.isdir(os.path.join(mh, "makehuman", "data", "rigs")):
        subprocess.run(["git", "clone", "-q", "--filter=blob:none", "--no-checkout", "https://github.com/makehumancommunity/makehuman", mh], check=True)
        subprocess.run(["git", "-C", mh, "sparse-checkout", "set", "makehuman/data/3dobjs", "makehuman/data/rigs", "makehuman/data/targets/macrodetails"], check=True)
        subprocess.run(["git", "-C", mh, "checkout", "-q", MAKEHUMAN], check=True)
    out = os.path.abspath(os.path.join(HERE, "..", "..", "client", "assets", "units"))
    for name in FIGURES:
        subprocess.run([sys.executable, os.path.abspath(__file__), "--figure", name, out, mh], check=True)
        subprocess.run([sys.executable, os.path.join(HERE, "pack_glb.py"), os.path.join(out, name + ".glb")], check=True)
    sys.exit(0)
# Builds one modelled figure (Body textured PSX-style + untextured Accent) in headless Blender.
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Euler, Matrix
role, outdir, mhdir = sys.argv[-3], sys.argv[-2], sys.argv[-1]
# "<name>-bare": the figure standing at ease with nothing in its hands, for the page to give it the weapons it carries
# (docs/art-pipeline.md, "Weapons"). Only the figures that ask for BARE have one.
BARE = role.endswith("-bare"); role = role.removesuffix("-bare")
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import makehuman_body as human
bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene
scn.cycles.seed = 0

def lin(h): return tuple(((int(h[i:i+2],16)/255+0.055)/1.055)**2.4 for i in (0,2,4))
def mat(name, hexc, noise=0.25, scale=40.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]; rgb = lin(hexc)
    tex = nt.nodes.new("ShaderNodeTexNoise"); tex.inputs["Scale"].default_value = scale; tex.inputs["Detail"].default_value = 6
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (*[c*(1-noise) for c in rgb], 1)
    ramp.color_ramp.elements[1].color = (*[min(1, c*(1+noise*0.6)) for c in rgb], 1)
    nt.links.new(tex.outputs["Fac"], ramp.inputs["Fac"]); nt.links.new(ramp.outputs["Color"], b.inputs["Base Color"])
    return m
def spattered(name, hexc, blood="5a0f0c", mud="4a4034", spots=0.34, scale=22.0):
    # cloth spattered with blood (noise below `spots`), muddier towards the bottom of each part (generated z)
    m = mat(name, hexc, 0.12); nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    base = b.inputs["Base Color"].links[0].from_socket
    n = nt.nodes.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = 3
    r = nt.nodes.new("ShaderNodeValToRGB"); r.color_ramp.interpolation = 'CONSTANT'
    r.color_ramp.elements[0].color = (*lin(blood), 1); r.color_ramp.elements[1].position = spots; r.color_ramp.elements[1].color = (1, 1, 1, 1)
    nt.links.new(n.outputs["Fac"], r.inputs["Fac"])
    mul = nt.nodes.new("ShaderNodeMix"); mul.data_type = 'RGBA'; mul.blend_type = 'MULTIPLY'; mul.inputs["Factor"].default_value = 1
    nt.links.new(base, mul.inputs[6]); nt.links.new(r.outputs["Color"], mul.inputs[7])
    tc = nt.nodes.new("ShaderNodeTexCoord"); sep = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs["From Min"].default_value = 0.0; mr.inputs["From Max"].default_value = 0.35
    mr.inputs["To Min"].default_value = 0.85; mr.inputs["To Max"].default_value = 0.0; nt.links.new(sep.outputs["Z"], mr.inputs["Value"])
    n2 = nt.nodes.new("ShaderNodeTexNoise"); n2.inputs["Scale"].default_value = 30
    mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = 'RGBA'; mix.inputs[7].default_value = (*lin(mud), 1)
    prod = nt.nodes.new("ShaderNodeMath"); prod.operation = 'MULTIPLY'
    nt.links.new(mr.outputs["Result"], prod.inputs[0]); nt.links.new(n2.outputs["Fac"], prod.inputs[1])
    nt.links.new(prod.outputs["Value"], mix.inputs["Factor"]); nt.links.new(mul.outputs[2], mix.inputs[6])
    nt.links.new(mix.outputs[2], b.inputs["Base Color"])
    return m
M = {k: mat(k, *v) for k, v in {
 "coat": ("5a5040",), "trousers": ("4a4436",), "skin": ("d6ae8c", 0.04), "helmet": ("4c5048",),
 "leather": ("4a3020",), "wood": ("6a4a2c", 0.3, 8), "metal": ("3a3a3c",), "iron": ("55555a", 0.35, 20),
 "boots": ("2a2420",), "dark": ("141210", 0.05), "brass": ("8a6a2a", 0.1), "bone": ("c8bca0", 0.15),
 "cloth": ("3e3a34",), "hood": ("5e5646", 0.18), "glow": ("e0b050", 0.05), "accent": ("d0d0d0", 0.0), "accentcloth": ("d0d0d0", 0.0),
 "robe": ("3e3428", 0.3), "rags": ("6a5c46", 0.3), "rope": ("7e6c48", 0.2, 60), "blood": ("4e1610", 0.2),
 "mannequin": ("cfc4b0", 0.03), "stone": ("7a7468", 0.3, 16)}.items()}   # the mannequin head: smooth pale plaster, no face (2026-11-03)
M.update({"habit": spattered("habit", "d8d0bc", spots=0.36, scale=7.0), "plate": mat("plate", "7a7c80", 0.3, 18),
          "gauntlet": spattered("gauntlet", "7a1a14", spots=0.5, scale=40),
          "blade": spattered("blade", "9a9ca0", spots=0.42, scale=9),
          "flesh": spattered("flesh", "9c7a6a", spots=0.36, scale=9),      # the Ecclesiastic Prisoner (2026-11-03)
          "rust": mat("rust", "6a4630", 0.35, 14), "bomb": mat("bomb", "4a5430", 0.2, 10),
          "charge": mat("charge", "8a1812", 0.15, 12),
          "rubber": mat("rubber", "2c2a27", 0.02, 6), "mail": mat("mail", "4c4e52", 0.5, 70), "gilt": mat("gilt", "9a7a32", 0.2, 20), "icon": mat("icon", "6a4a2a", 0.4, 14),
          "hull": spattered("hull", "6e5e4c", blood="5a0f0c", mud="4a3a2a", spots=0.4, scale=6.0),   # the Reliquary Walker (2026-11-03)
          "tunic": spattered("tunic", "6e6040", spots=0.22, scale=9), "breeches": mat("breeches", "625636", 0.3, 16),   # the Trench Pilgrim's WW1 kit (2026-11-03)
          "puttee": mat("puttee", "4a4630", 0.3, 30), "webbing": mat("webbing", "a49468", 0.25, 24),
          "maskcloth": mat("maskcloth", "5e5e48", 0.3, 30), "glass": mat("glass", "4e5a4c", 0.05, 8), "bezel": mat("bezel", "6e7072", 0.2, 20),
          "gmk": mat("gmk", "3a3c30", 0.2, 20), "can": mat("can", "4b4c4d", 0.2, 20), "lens": mat("lens", "b8a878", 0.08, 8),   # the WWI gas mask (2026-11-03)
          "cloak": spattered("cloak", "46553a", spots=0.25, scale=8),   # the Blind Marksman's cloak (2026-11-03)
          "greatcoat": spattered("greatcoat", "55603f", spots=0.22, scale=9),   # the Lieutenant's greatcoat (2026-11-03)
          "assault": spattered("assault", "4c4f47", spots=0.25, scale=9),   # the Shock Trooper's dark grey kit (2026-11-03)
          "gore": spattered("gore", "5a2a1e", spots=0.55, scale=12), "pale": spattered("pale", "d8ccb8", spots=0.4, scale=10),
          "brute": spattered("brute", "c8a294", spots=0.45, scale=7), "skirt": spattered("skirt", "4e5642", spots=0.3, scale=8),
          "vestment": spattered("vestment", "bdae86", blood="5a0f0c", mud="3a3026", spots=0.34, scale=7), "olive": mat("olive", "6e7a48", 0.3, 18),   # the Trench Cleric (2026-11-04)
          "parchment": mat("parchment", "dccca2", 0.1, 20),
          "engarmour": mat("engarmour", "808c6c", 0.3, 16),
          "engplate": mat("engplate", "8e9184", 0.35, 18)})   # the Sanctified Giant (2026-11-03)   # the Castigator   # the War Prophet's anti-tank charge (2026-11-03)   # the Stigmatic Nun (2026-11-03)
# Faceless heads (visual pass Stage 1, 2026-10-27): every figure wears a plain hood of matte canvas over a smooth,
# featureless head (no eyes, nose or mouth); the figures are told apart by silhouette, kit and pose.
FACE_SCALE = 1.12   # the plain head fills the space of the MakeHuman face
FACE_BOX = None
NECK = None
FISTS = {}   # with mitts: each gloved fist's centre and its forearm's direction, so a weapon sits in the hand
BODY_BUDGET = None   # a figure of a larger class sets its body's triangle budget (docs/art-pipeline.md section 3)
TEX_SIZES = None   # and its texture sizes by module name; else 128 for the body and 64 for each module
ACCENT_PAINT = None   # a figure's marks on its Accent parts: f(point) -> a factor on the baked grey shading (dirt, folds, wrap lines)
ACCENT_LIFT = None   # how far the dirt and folds painted on a figure's seat-colour cloth are lifted: f(point) -> 0 (as painted) .. 1 (the plain colour)
PAINT = None   # a figure painted by hand (PSX style, the Combat Engineer 2026-11-10): paint(material, point, normal, ao, tx, ty) -> sRGB, per texel
HEAD_SEGS, HEAD_RINGS = 14, 11   # the low-poly head: about 280 triangles
def head_frame(eyes, headp, headtop):
    # the head's own frame (across, up, forward), used to size and place the plain head
    mid = (eyes[0] + eyes[1]) / 2
    ax = (eyes[0] - eyes[1]); sep = ax.length or 0.062; ax.normalize()
    if ax.x < 0: ax = -ax
    up = headtop - headp; up = (up - ax * up.dot(ax)).normalized()
    fwd = ax.cross(up)
    if fwd.y > 0: fwd = -fwd
    W = sep * 32 / 11.5 * FACE_SCALE; Hh = W * 1.35   # MakeHuman's face is longer than wide
    global FACE_BOX; FACE_BOX = dict(mid=mid, ax=ax, up=up, fwd=fwd, u0=-16.25 / 32 * W, z0=-(1 - 14 / 32) * Hh, w=W, h=Hh)

# Modules (docs/art-pipeline.md): every part is added to the module being built (module("Helmet") and so on); each module
# is exported as its own mesh node with its own texture, so the game can show, hide or swap it. Body and Accent always
# exist; the older figures put everything in Body.
MODULES = {"Body": [], "Accent": []}
body, accent = MODULES["Body"], MODULES["Accent"]
CUR = "Body"
def module(name):
    global CUR; CUR = name; MODULES.setdefault(name, [])
RIGID = False   # while True, parts added belong to the face (a mask's fittings): they turn whole with the head (dynamic_warp)
def add(o, m):
    if RIGID: _whole(o)
    o.data.materials.append(M[m]); MODULES["Accent" if m in ("accent", "accentcloth") else CUR].append(o); return o
def _whole(o):
    at = o.data.attributes.get("headrigid") or o.data.attributes.new("headrigid", 'FLOAT', 'POINT')
    for d in at.data: d.value = 1.0
def skin(verts, edges, radii, m, subdiv=1):
    me = bpy.data.meshes.new("s"); me.from_pydata(verts, edges, [])
    o = bpy.data.objects.new("s", me); scn.collection.objects.link(o)
    o.modifiers.new("skin", "SKIN").use_smooth_shade = True
    for i, r in enumerate(radii): o.data.skin_vertices[0].data[i].radius = r if isinstance(r, tuple) else (r, r)
    o.data.skin_vertices[0].data[0].use_root = True
    if subdiv: o.modifiers.new("sub", "SUBSURF").levels = subdiv
    return add(o, m)
def chain(pts, radii, m, subdiv=1):
    return skin([tuple(p) for p in pts], [(i, i+1) for i in range(len(pts)-1)], radii, m, subdiv)
def sphere(loc, r, m, scale=(1,1,1), seg=12, rings=8):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=rings, radius=r, location=loc)
    o = bpy.context.object; o.scale = scale; bpy.ops.object.shade_smooth(); return add(o, m)
def bar(a, b, w, m, sides=6):
    a, b = Vector(a), Vector(b); v = b-a
    bpy.ops.mesh.primitive_cylinder_add(vertices=sides, radius=w, depth=v.length, location=(a+b)/2)
    o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0,0,1)).rotation_difference(v)
    return add(o, m)
def box(loc, size, m, rot=(0,0,0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot); o = bpy.context.object; o.scale = size; return add(o, m)
def pleat(o, folds, deep):
    # Folds in a hung cloth (2026-12-21, the owner: "do a pass on all of the cloth"): ridges pressed outward, deepening
    # from the pinned top to the hem, and remembered in the "fold" attribute (-1 trough .. 1 ridge) so the bake paints
    # them too. Outward only, so nothing sinks into what the cloth lies on.
    from mathutils import noise as nz
    me = o.data
    if not me.vertices: return
    zs = [v.co.z for v in me.vertices]; top, low = max(zs), min(zs)
    long_ = min(1.0, max(0.0, (top - low - 0.2) / 0.55))   # a short skirt or apron hardly folds: pressed deep it ballooned
    deep *= long_
    cx = sum(v.co.x for v in me.vertices) / len(zs); cy = sum(v.co.y for v in me.vertices) / len(zs)
    wide = max(v.co.x for v in me.vertices) - min(v.co.x for v in me.vertices)
    round_ = max(v.co.y for v in me.vertices) - min(v.co.y for v in me.vertices) > wide * 0.5   # a tube or cape, else a flat panel
    me.update(); ns = [v.normal.copy() for v in me.vertices]
    at = me.attributes.get("fold") or me.attributes.new("fold", 'FLOAT', 'POINT')
    for i, v in enumerate(me.vertices):
        a = math.atan2(v.co.x - cx, v.co.y - cy) * folds if round_ else (v.co.x - cx) / max(wide, 0.05) * folds * 1.6
        w = math.sin(a + 2.2 * nz.noise(Vector((v.co.x * 5, v.co.y * 5, v.co.z * 1.5))))
        ramp = min(1.0, max(0.0, (top - v.co.z) / max(0.05, (top - low) * 0.55)))
        out = Vector((ns[i].x, ns[i].y, 0.0))
        if out.length > 1e-4: v.co += out.normalized() * (deep * ramp * (0.5 + 0.5 * w))
        at.data[i].value = w * (0.35 + 0.65 * ramp) * (0.4 + 0.6 * long_)
def drape(o, pinned, colliders, frames=60, tris=None, thick=0.008, bend=0.3, folds=11, deep=0.016):
    # Cloth by simulation (owner, 2026-11-03: hand-shaped cloth looked wrong): the cloth hangs from its pinned vertices
    # under gravity and settles on the colliders (the posed body), then is frozen, reduced to `tris` and given thickness.
    # The cloth must start clear of the colliders.
    g = o.vertex_groups.new(name="pin"); g.add(pinned, 1.0, 'REPLACE')
    added = []
    for c in colliders:
        added.append((c, c.modifiers.new("col", "COLLISION"))); c.collision.thickness_outer = 0.014; c.collision.cloth_friction = 20
    cl = o.modifiers.new("cloth", "CLOTH"); st = cl.settings
    st.vertex_group_mass = "pin"; st.quality = 8; st.mass = 0.15; st.air_damping = 3.0
    st.tension_stiffness = st.compression_stiffness = 12; st.bending_stiffness = bend
    cl.collision_settings.use_self_collision = True; cl.collision_settings.self_distance_min = 0.006   # no folds through itself
    cl.collision_settings.distance_min = 0.012; cl.point_cache.frame_start = 1; cl.point_cache.frame_end = frames
    scn.frame_start, scn.frame_end = 1, frames
    for f in range(1, frames + 1): scn.frame_set(f)
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_apply(modifier=cl.name)
    for c, m in added: c.modifiers.remove(m)
    if (g := o.vertex_groups.get("pin")) is not None: o.vertex_groups.remove(g)
    import bmesh as _bm   # iron out crumples, but only inside: smoothing an open edge would pull a hem or panel in
    bm = _bm.new(); bm.from_mesh(o.data); inner = [v.index for v in bm.verts if not v.is_boundary]; bm.free()
    gi = o.vertex_groups.new(name="inner"); gi.add(inner, 1.0, 'REPLACE')
    sm = o.modifiers.new("sm", "SMOOTH"); sm.factor = 0.5; sm.iterations = 3; sm.vertex_group = "inner"; bpy.ops.object.modifier_apply(modifier="sm")
    o.vertex_groups.remove(o.vertex_groups["inner"])
    scn.frame_set(1)
    pleat(o, folds, deep)
    if tris:
        n = sum(len(f.vertices) - 2 for f in o.data.polygons)
        if n > tris:
            d = o.modifiers.new("d", "DECIMATE"); d.ratio = tris / n; bpy.ops.object.modifier_apply(modifier="d")
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode='OBJECT')   # the reduction can flip a face
    bpy.ops.object.shade_smooth()
    sol = o.modifiers.new("sol", "SOLIDIFY"); sol.thickness = thick; sol.use_rim = False   # no rim: half the cost, a hairline edge at this size
    sol.offset = 1.0   # thickness grows outward, away from what the cloth lies on (no clipping)
    return o
def cloth_cone(cx, cy, z_top, z_bot, r_top, r_bot, m, sy=0.8, keep=None, ragged=0.0, rnd=None, tris=200, thick=0.01,
               extra=(), stand=None, segs=24, rows=8, frames=50, mono=True):
    segs, rows, tris = int(segs * 1.6), int(rows * 1.5), int(tris * 2.4) if tris else tris
    # A tube of cloth (robe, habit, hood, mantle, cape) round (cx, cy) from z_top down to z_bot, laid out clear of the
    # body (each ring ray-cast onto it from outside, never narrower than the ring above, so it hangs over the legs),
    # then hung from its top ring by drape(). keep(angle, z) cuts openings: angle 0 is the front (-y), +pi/2 is +x.
    # stand=(centre, radius): a stand-in head to drape over where the figure has none; removed afterwards.
    hb = bpy.data.objects["human"]
    verts, faces, prev = [], [], [0.0] * segs
    for j in range(rows + 1):
        t = j / rows; z = z_top + (z_bot - z_top) * t; r0 = r_top + (r_bot - r_top) * t
        for i in range(segs):
            a = 2 * math.pi * i / segs; d = Vector((math.sin(a), -sy * math.cos(a), 0)); u = d.normalized(); ax = Vector((cx, cy, z))
            r = r0 * d.length
            ok, loc, *_ = hb.ray_cast(ax + u * 1.0, -u)
            if ok and (loc - ax).to_2d().length < r * 1.6:   # not an arm held out
                r = max(r, (loc - ax).to_2d().length + 0.012)
            if mono: r = max(r, prev[i]); prev[i] = r   # mono=False: a cape that may follow the back in
            p_ = ax + u * r
            if j == rows and ragged: p_.z += rnd.uniform(0.0, ragged)
            verts.append(tuple(p_))
    for j in range(rows):
        for i in range(segs):
            a = 2 * math.pi * (i + 0.5) / segs; z = z_top + (z_bot - z_top) * (j + 0.5) / rows
            if keep is not None and not keep(a, z): continue
            i2 = (i + 1) % segs; faces.append((j * segs + i, (j + 1) * segs + i, (j + 1) * segs + i2, j * segs + i2))   # facing out: it collides right as a collider
    used = sorted({v for f in faces for v in f}); at = {v: k for k, v in enumerate(used)}
    me = bpy.data.meshes.new("cloth"); me.from_pydata([verts[v] for v in used], [], [tuple(at[v] for v in f) for f in faces])
    o = bpy.data.objects.new("cloth", me); scn.collection.objects.link(o)
    col = [hb, *extra]
    if stand is not None:
        bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=stand[1], location=tuple(stand[0])); st_ = bpy.context.object; col.append(st_)
    drape(o, [at[i] for i in range(segs) if i in at], col, frames=frames, tris=tris, thick=thick)
    if stand is not None: bpy.data.objects.remove(st_)
    return add(o, "accentcloth" if m == "accent" else m)   # seat-colour cloth: painted as cloth (accent_cloth)
def cloth_panel(top, length, m, out=Vector((0, -1, 0)), extra=(), cols=6, rows=10, ragged=0.0, rnd=None, tris=40, thick=0.008, frames=50, bend=0.3):
    # A hanging panel (tabard, flap) from its top edge (a list of points), laid out in front of the body and of `extra`
    # (along `out`), then hung from that edge by drape().
    col = [bpy.data.objects["human"], *extra]
    if length > 0.45 and m != "mail":   # only a long panel takes finer cloth: a small one crumpled with it
        cols, rows, tris = int(cols * 1.6), int(rows * 1.4), int(tris * 2.6) if tris else tris
    tl, tr = Vector(top[0]), Vector(top[-1]); verts = []
    for j in range(rows + 1):
        for i in range(cols + 1):
            p_ = tl + (tr - tl) * (i / cols) - Vector((0, 0, length * j / rows))
            if j > 0:
                for c_ in col:
                    ok, loc, *_ = c_.ray_cast(p_ + out * 0.6, -out)
                    if ok and (loc - p_).dot(out) > -0.012: p_ = p_ + out * ((loc - p_).dot(out) + 0.014)
                if j == rows and ragged: p_.z += rnd.uniform(0.0, ragged)
            verts.append(tuple(p_))
    faces = [(j * (cols + 1) + i, j * (cols + 1) + i + 1, (j + 1) * (cols + 1) + i + 1, (j + 1) * (cols + 1) + i) for j in range(rows) for i in range(cols)]
    me = bpy.data.meshes.new("panel"); me.from_pydata(verts, [], faces)
    o = bpy.data.objects.new("panel", me); scn.collection.objects.link(o)
    drape(o, list(range(cols + 1)), col, frames=frames, tris=tris, thick=thick, bend=bend, folds=7, deep=0.0 if m == "mail" else 0.012)
    for v in o.data.vertices: v.co += out * 0.016   # clear of the thickness the cloth under it grew outward
    return add(o, "accentcloth" if m == "accent" else m)
FRONT = lambda w: (lambda a, z: abs(math.remainder(a, 2 * math.pi)) > math.radians(w))   # keep(): open at the front


DATA = os.path.join(mhdir, "makehuman", "data")
FLOOR = 0.8168
def P(x, y, h): return Vector((x, y, h - FLOOR))      # a point h metres above the floor
def lift(v): return Vector((v.x, v.y, v.z + FLOOR))

# Dynamic poses (2026-11-12, the owner: "more dynamic and less static"). A figure's pose() may call legs() for its
# stance; TWIST turns the shoulders against the hips and LOOK turns the head on the neck (degrees, positive to the
# figure's left), both applied to the finished, painted figure (dynamic_warp, at the end of this file).
RIG_PTS = {}   # the main body's posed joints (human_body), for the ragdoll skeleton
# Ragdoll (Jason, 2026-11-24, "Implement ragdoll"): the figures exported with a skeleton and skin weights, so the game
# can let them go limp when they fall Out of Action. One figure at a time, each shown to the owner before the next.
# Every figure with a MakeHuman body of its own; not the Reliquary Walker (its body is the martyr on its wheel), which
# tips over as before.
RAGDOLL = {"rifleman", "skirmisher", "shield", "standard", "trench-pilgrim", "stigmatic-nun", "ecclesiastic-prisoner", "war-prophet",
           "castigator", "sanctified-giant", "yeoman", "shock-trooper", "lieutenant", "blind-marksman", "trench-cleric", "combat-engineer",
           "mechanized-heavy-infantry", "combat-medic", "holy-warrior", "heretic-trooper", "heretic-priest", "brand-sworn-heavy-infantry",
           "assault-beast", "wretched", "night-commando", "chorister", "reliquary-walker", "bombard-witch", "goetic-warlock", "sin-eater", "scripture-guardian", "barbed-wire-banshee"}
WEAPON_PER_VERTEX = {"goetic-warlock"}   # a figure whose Weapon module is its own limbs (arm spikes, claws on both hands and feet): skinned vertex by vertex, not to one forearm
GROUND = 0.0   # how far legs() raised the ground to the feet (the pelvis stays where the painters expect it)
TWIST = 0.0
LOOK = 0.0
TEX_MOST = {}   # a figure's own ceiling for a module's texture (2,048 px unless said)
TEX_CAP = {}    # the same, without lifting its floor of 1,024 px
WARP = None   # a figure's own warp(module name, point) -> point of the finished, painted figure, before TWIST and LOOK
HIPS = None; HEAD_AXIS = None
def sstep(t): t = max(0.0, min(1.0, t)); return t * t * (3 - 2 * t)
def legs(r, L, R, drop=0.0, heel=None):
    # A stance by inverse kinematics: each foot at (x, y, degrees its toes turn out), flat on the ground; heel={"R": 0.06}
    # lifts that heel, the foot on its toes. The ground rises (GROUND) until the straighter leg just reaches it, and by
    # drop more for a crouch; the knees bend the way the toes point.
    global GROUND
    heel = heel or {}; tg = {"L": L, "R": R}; J = {}
    for s in tg:
        hip = human.world(r, f"upperleg01.{s}", "head"); kn = human.world(r, f"lowerleg01.{s}", "head"); an = human.world(r, f"foot.{s}", "head")
        J[s] = (hip, (kn - hip).length, (an - kn).length, an.z)
    def need(s):   # how far the ground must rise for this leg, nearly straight, to reach its foot
        hip, T, S, az = J[s]; d = math.hypot(tg[s][0] - hip.x, tg[s][1] - hip.y)
        return hip.z - math.sqrt(max(1e-4, (0.985 * (T + S)) ** 2 - d * d)) - az - heel.get(s, 0.0)
    GROUND = max(0.0, need("L"), need("R")) + drop
    for s in tg:
        hip, T, S, az = J[s]; x, y, toe = tg[s]; toe = math.radians(toe) * (1 if s == "L" else -1)
        f = Vector((math.sin(toe), -math.cos(toe), 0)); A = Vector((x, y, az + GROUND + heel.get(s, 0.0)))
        v = A - hip; D = min(v.length, 0.999 * (T + S)); u = v.normalized()
        a = (T * T - S * S + D * D) / (2 * D); h = math.sqrt(max(0.0, T * T - a * a))
        b = f - u * f.dot(u); b = b.normalized() if b.length > 1e-6 else Vector((0, -1, 0))
        K = hip + u * a + b * h
        for bn in ("upperleg01", "upperleg02"): human.aim(r, f"{bn}.{s}", K)
        for bn in ("lowerleg01", "lowerleg02"): human.aim(r, f"{bn}.{s}", A)
        human.aim(r, f"foot.{s}", Vector((A.x, A.y, az + GROUND - 0.09)) + f * 0.16)
def human_body(pose, coat=True, dress=None, head="hood", mitts=None, shape="male-young-averagemuscle-averageweight", tris=800):
    body, rig = human.load(DATA, ((f"macrodetails/universal-{shape}.target", 1.0),))
    for s in ("L", "R"):      # legs together, straight
        x = 0.1 if s == "L" else -0.1
        for b in ("upperleg01", "upperleg02"): human.aim(rig, f"{b}.{s}", P(x, 0.0, 0.47))
        for b in ("lowerleg01", "lowerleg02"): human.aim(rig, f"{b}.{s}", P(x, 0.02, 0.08))
        human.aim(rig, f"foot.{s}", P(x*1.05, -0.14, -0.01))   # the sole flat on the ground, heel and toes alike
    pose(rig)
    hands = {s: lift(human.world(rig, f"wrist.{s}", "head")) for s in ("L", "R")}
    elbows = {s: lift(human.world(rig, f"lowerarm01.{s}", "head")) for s in ("L", "R")}
    eyes = [lift(human.world(rig, f"eye.{s}", "head")) for s in ("L", "R")]
    headp = lift(human.world(rig, "head", "head")); headtop = lift(human.world(rig, "head", "tail"))
    global NECK; NECK = lift(human.world(rig, "neck01", "head"))   # the neck's root, for headgear that sits on it
    global JOINTS; JOINTS = {f"{b}.{s}": lift(human.world(rig, f"{b}.{s}", "head")) for s in ("L", "R")
                             for b in ("upperarm01", "lowerarm01", "wrist", "upperleg01", "lowerleg01", "foot")}   # landmarks for painted figures
    global HIPS, HEAD_AXIS; HIPS = (JOINTS["upperleg01.L"] + JOINTS["upperleg01.R"]) / 2; HEAD_AXIS = (headtop - NECK).normalized()
    if not RIG_PTS:   # ragdoll skeleton (2026-11-24): the first (main) body's posed joints, for rig_figure()
        RIG_PTS.update({k: v.copy() for k, v in JOINTS.items()}); RIG_PTS.update(neck=NECK.copy(), headtop=headtop.copy(), hips=HIPS.copy())
    faces = human.bake_pose(body, rig)
    body.location.z = FLOOR; bpy.context.view_layer.objects.active = body
    bpy.ops.object.select_all(action='DESELECT'); body.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
    head_frame(eyes, headp, headtop)
    order = {"head": "hood", "hand": "skin", "foot": "boots", "shin": "cloth", "thigh": "trousers", "torso": "coat", **(dress or {})}
    slots = list(dict.fromkeys(order.values()))
    for m in slots: body.data.materials.append(M[m])
    for f, p in zip(body.data.polygons, faces): f.material_index = slots.index(order[p])
    if coat:   # the uniform sits a little proud of the body
        out = {i for f, p in zip(body.data.polygons, faces) if p in ("torso", "thigh") for i in f.vertices}
        for v in body.data.vertices:
            if v.index in out: v.co += v.normal * 0.012
    # The sculpted MakeHuman head (sockets, lips, ears) turns to jagged shards at this budget, so it is swapped for a
    # clean low-poly head of the same size, like a PS1 character's: a smooth, featureless skull with a tapered jaw and
    # a neck, both in the hood's canvas. Sized from the MakeHuman head in the head's own frame.
    fb = FACE_BOX; mid = fb["mid"]
    hv = [body.data.vertices[i].co.copy() for i in {i for f, p in zip(body.data.polygons, faces) if p == "head" for i in f.vertices}]
    loc = [((v - mid).dot(fb["ax"]), (v - mid).dot(fb["up"]), (v - mid).dot(fb["fwd"])) for v in hv]
    eye_band = [q for q in loc if abs(q[1]) < 0.02]
    top = max(q[1] for q in loc)
    front = max(q[2] for q in eye_band if abs(q[0]) < 0.015); back = min(q[2] for q in eye_band)
    half_w = max(abs(q[0]) for q in eye_band)
    chin = min(q[1] for q in loc if q[2] > front - 0.035 and abs(q[0]) < 0.02)
    neck_lo = min(q[1] for q in loc)
    import bmesh as _bm
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='DESELECT'); bpy.ops.object.mode_set(mode='OBJECT')
    bc = (top + chin) / 2; rh = (top - chin) / 2; cc = (front + back) / 2; rd = (front - back) / 2; rw = half_w * 0.95
    def inside_head(f):   # any face of the eye sockets weighted to other bones would poke through the plain head
        q = sum((body.data.vertices[i].co for i in f.vertices), Vector()) / len(f.vertices) - mid
        a_, b_, c_ = q.dot(fb["ax"]), q.dot(fb["up"]), q.dot(fb["fwd"])
        # the head's column above the chin too: jaw and neck faces hidden inside the plain head still darken its baked
        # occlusion
        return ((a_ / (rw * 1.3)) ** 2 + ((b_ - bc) / (rh * 1.15)) ** 2 + ((c_ - cc) / (rd * (1.5 if c_ > cc else 1.15))) ** 2 <= 1
                or (b_ > chin and abs(a_) < rw * 1.3 and back - 0.02 < c_ < front + 0.05))
    # with mitts, the fingers (which decimate to spikes) go too, for gloved hands made below
    for f, p in zip(body.data.polygons, faces): f.select = p == "head" or inside_head(f) or (mitts is not None and p == "hand")
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.delete(type='FACE'); bpy.ops.object.mode_set(mode='OBJECT')
    if mitts is not None:
        # a gloved hand: a flattened fist along the forearm with a thumb, closed round whatever it holds
        for s in ("L", "R"):
            w = hands[s]; d = (w - elbows[s]).normalized(); q = Vector((0, 0, 1)).rotation_difference(d)
            FISTS[s] = (w + d * 0.045, d)
            g = sphere(tuple(w + d * 0.045), 1, mitts, seg=8, rings=6)
            g.scale = (0.036, 0.03, 0.055); g.rotation_mode = 'QUATERNION'; g.rotation_quaternion = q
            side = d.cross(Vector((0, 0, 1))).normalized() * (1 if s == "L" else -1)
            t = sphere(tuple(w + d * 0.03 + side * 0.03 - Vector((0, 0.02, 0))), 1, mitts, seg=6, rings=4)
            t.scale = (0.014, 0.014, 0.03); t.rotation_mode = 'QUATERNION'; t.rotation_quaternion = q
            for o in (g, t): o.vertex_groups.new(name="head").add(list(range(len(o.data.vertices))), 1.0, 'REPLACE')
    def frame(a_, b_, c_): return mid + fb["ax"] * a_ + fb["up"] * b_ + fb["fwd"] * c_
    if head is not None:   # head=None: headgear hides the whole head (a capirote), so none is built
        bpy.ops.mesh.primitive_uv_sphere_add(segments=HEAD_SEGS, ring_count=HEAD_RINGS, radius=1)
        h = bpy.context.object
        for v in h.data.vertices:
            x, y, z = v.co.x, -v.co.y, v.co.z                         # y forward
            w = 1 - 0.3 * max(0.0, -z) ** 1.4                         # the jaw narrows to the chin
            d = 1 - 0.18 * max(0.0, -z) ** 1.2 * max(0.0, -y)         # and the back of the jaw tucks in
            yy = abs(y) ** 0.8 * (1 if y >= 0 else -1) if y > 0 else y   # a fuller, flatter face at the front
            a_, c_ = x * rw * w, cc + yy * rd * d
            v.co = frame(a_, bc + z * rh, c_)
        bpy.ops.object.shade_smooth(); add(h, head)
        # the neck: from under the jaw down into the collar
        nb = chin + 0.15 * rh
        bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=1, depth=1, end_fill_type='NOTHING')
        n = bpy.context.object
        for v in n.data.vertices:
            zz = nb if v.co.z > 0 else neck_lo
            v.co = frame(v.co.x * rw * 0.46, zz, cc - rd * 0.05 + (-v.co.y) * rd * 0.5)
        bpy.ops.object.shade_smooth(); add(n, head)
        for o in (h, n): o.vertex_groups.new(name="head").add(list(range(len(o.data.vertices))), 1.0, 'REPLACE')
    d = body.modifiers.new("d", "DECIMATE"); d.ratio = tris / sum(len(p.vertices)-2 for p in body.data.polygons)
    bpy.context.view_layer.objects.active = body; bpy.ops.object.modifier_apply(modifier="d")
    bpy.ops.object.select_all(action='DESELECT'); body.select_set(True); bpy.context.view_layer.objects.active = body
    bpy.ops.object.shade_smooth()
    globals()["body"].append(body)
    return hands, headp, headtop

# ---- the four generic figures (rifleman, skirmisher, shield, standard), painted PSX look (2026-11-10) ----
# Generic stand-ins for several units each (catalog.json), so neutral: WWI trench kit in the Principality's grimdark
# palette, no faction emblems. Each a smooth low-poly body in the WWI service dress (ww1_paint), toeless boot hulls,
# a blank mannequin face or an enclosed helm; solid only for the silhouette.
WW1_DRESS = {"foot": "boots", "shin": "puttee", "thigh": "breeches", "torso": "tunic"}
def generic_palette(**kw):   # WW1 plus the common kit, a khaki greatcoat, a steel helmet and the plain face
    return psx_palette(**{**KIT, **WW1, **dict(coat="5a5038", coatd="3a3324", coatl="746a4c", helmet="4c5048", helmetd="2e312c",
                                               helmetl="6c7268", mannequin="cfc4b0", mannequind="a49a88"), **kw})
def psx_greatcoat(bot=0.5, tris=80):
    # a knee-length greatcoat skirt, closed, draped in its own node (Coat, 128 px); the tunic skirt under it (hidden) is
    # removed. Returns paint(C, base, p, n, ao) for it: belted top, a buttoned overlap, long folds, blood and a muddy hem.
    under = [o for o in MODULES["Body"] if o.name.startswith("cloth")]
    prev = CUR; module("Coat")
    coat = cloth_cone(0, 0.005, 0.99, bot, 0.17, 0.23, "greatcoat", sy=0.82, tris=tris, thick=0.012, extra=under, rows=6)
    for o in under: MODULES["Body"].remove(o); bpy.data.objects.remove(o)
    module(prev)
    # the hem's height near p: the nearest bottom-edge vertices across the ground (hem_line's angle bins fail where the
    # closed skirt sags in between the legs)
    import bmesh as _bm
    from mathutils.kdtree import KDTree
    bm = _bm.new(); bm.from_mesh(coat.data); lows = [v.co.copy() for v in bm.verts if v.is_boundary and v.co.z < 0.9]; bm.free()
    kd = KDTree(len(lows))
    for i, v in enumerate(lows): kd.insert(Vector((v.x, v.y, 0)), i)
    kd.balance()
    def hem(p): return sum(lows[i].z for _, i, _ in kd.find_n(Vector((p.x, p.y, 0)), 3)) / 3
    def paint(C, base, p, n, ao):
        if base != "greatcoat": return None
        x, y, z = p
        if z > 0.972: return C["ink"] if z < 0.978 else psx_lit(C["webbing"], n, ao, p=p)   # under the belt
        if y < 0:
            b = psx_dot(p, [Vector((0.05, y, bz)) for bz in (0.9, 0.78, 0.66)], C, 0.0075)
            if b is not None: return b
            if abs(x - 0.025) < 0.0035 and z > hem(p) + 0.01: return C["ink"]   # the overlap's edge
        if y > 0 and abs(x) < 0.004 and z < hem(p) + 0.2: return C["ink"]   # the back vent
        from mathutils import noise as _nz
        h = z - hem(p)
        if h < 0.007: return C["ink"]
        if h < 0.028 + 0.012 * _nz.noise(p * 20): return psx_lit(C["coatd"].lerp(C["mud"], 0.5), n, ao, p=p)   # the muddy hem
        b = psx_blood(C, p, 0.08 * max(0.0, 1 - h / 0.3))
        if b is not None: return b
        f = (math.degrees(math.atan2(x, -y)) / 40.0 + _nz.noise(Vector((x * 4, y * 4, z * 2))) * 0.25) % 1.0   # long folds
        c = C["coatd"] if f < 0.08 else (C["coatl"] if f < 0.13 and n.dot(PSX_LIGHT) > 0.2 else C["coat"])
        return psx_lit(c, n, max(ao, 0.6), grime=0.2 * max(0.0, 1 - h / 0.12), p=p, mud=C["mud"])   # no black pit between the legs
    return paint
def psx_brodie(hp, top):
    # the steel helmet: a shallow dome on a wide brim, in the current module; returns paint(C, base, p, n, ao) for it
    hc = Vector((hp.x, hp.y - 0.008, top.z - 0.075))
    sphere(tuple(hc + Vector((0, 0, 0.03))), 0.125, "helmet", (1, 1.08, 0.62), seg=10, rings=6)
    bpy.ops.mesh.primitive_cone_add(vertices=12, radius1=0.168, radius2=0.12, depth=0.022, location=tuple(hc + Vector((0, 0, 0.03))))
    bpy.context.object.scale = (1, 1.08, 1); add(bpy.context.object, "helmet")
    def paint(C, base, p, n, ao):
        if base != "helmet": return None
        q = p - hc; r = Vector((q.x, q.y / 1.08)).length
        if n.z < -0.5: return C["dark"]                                                        # under the brim
        if r > 0.158: return C["ink"]                                                          # the rolled rim
        if q.z < 0.046 and r > 0.118: return C["ink"] if r < 0.124 else psx_lit(C["helmetl"] if r > 0.15 else C["helmet"], n, ao, metal=True, p=p)   # the brim
        b = psx_dot(p, [hc + Vector((0, 0, 0.03 + 0.125 * 0.62))], C, 0.009, m="brass")       # the crown rivet
        if b is not None: return b
        s = n.dot(PSX_LIGHT)
        c = C["helmetl"] if s > 0.62 else (C["helmet"] if s > 0.0 else C["helmetd"])
        from mathutils import noise as _nz
        if _nz.noise(p * 26) > 0.55: c = C["rust"]                                             # chips down to rust
        return psx_lit(c, n, ao, p=p)
    return paint
def plain_face(C, base, p, n, ao):   # the blank mannequin face: smooth pale plaster
    if base != "mannequin": return None
    return psx_lit(C["mannequin"] if n.dot(PSX_LIGHT) > 0.0 else C["mannequind"], n, ao, p=p)
def chain_paint(*fs):   # the first figure part painter that answers
    def paint(base, p, n, ao):
        for f in fs:
            r = f(base, p, n, ao)
            if r is not None: return r
        return None
    return paint
def ww1_rifle(hr, hl, back=0.25, ahead=0.42, bayonet=0.2):
    # a bolt-action rifle through both fists, in the current module: stock, fore-end, barrel, bolt, magazine, bayonet
    d = (hl - hr).normalized(); butt, muz = hr - d * back, hl + d * ahead
    side = d.cross(Vector((0, 0, 1))).normalized()
    bar(butt, hr + d * 0.2, 0.028, "wood", sides=6); bar(hr + d * 0.2, muz - d * 0.1, 0.02, "wood", sides=6)
    bar(hr + d * 0.06, muz, 0.01, "metal", sides=4)
    bar(hr + d * 0.1, hr + d * 0.1 + side * 0.05 + Vector((0, 0, 0.01)), 0.008, "metal", sides=3)   # bolt handle
    bar(hr, hr + d * 0.12 - Vector((0, 0, 0.03)), 0.016, "metal", sides=4)                           # magazine and trigger guard
    if bayonet: bar(muz, muz + d * bayonet, 0.006, "iron", sides=3)
def arm_mark(s, a0, a1, t):
    # a landmark on the outside of a limb (side s, from joint a0 towards a1, t along): (surface point, out, along); out
    # points away from the torso's axis, so a sleeve patch is painted on the outer side whatever the pose
    human_ = bpy.data.objects["human"]
    j0 = JOINTS[f"{a0}.{s}"]; j1 = FISTS[s][0] - FISTS[s][1] * 0.045 if a1 == "wrist" and s in FISTS else JOINTS[f"{a1}.{s}"]
    pt = j0 + (j1 - j0) * t; al = (j1 - j0).normalized()
    out = Vector((pt.x, pt.y + 0.02, 0)); out = (out - al * out.dot(al)).normalized()
    ok, at, *_ = human_.ray_cast(pt + out * 0.5, -out)
    return (at if ok else Vector((9, 9, 9))), out, al
def generic_detail(C, coat=None, patch=None, stripes=None, hc=None):
    # Detail pass (2026-11-10) for the generic figures in greatcoats (Rifleman, Shield-bearer, Standard-bearer). Returns
    # paint(base, p, n, ao) (None: not here): on the coat skirt (coat: its object) a crisp front edge with a worn light
    # lip, hip pocket flaps with a button and a stitched edge, a buttoned half-belt behind, a darned patch, mud thrown up
    # the skirt; on the tunic shoulder straps with a brass button, a sleeve patch (patch=(side, shape, colour key), shape
    # bar/disc/diamond/triangle) and wound stripes (stripes=side) on the forearm; mud blots up the legs; on the steel
    # helmet (hc: its centre, as psx_brodie) chin-strap lugs, a dent and a worn rim.
    from mathutils import noise as _nz
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    seam = C["coatd"].lerp(C["ink"], 0.45)
    hem = None
    if coat is not None:   # the hem's height near p, as psx_greatcoat: the nearest bottom-edge vertices across the ground
        import bmesh as _bm
        from mathutils.kdtree import KDTree
        bm = _bm.new(); bm.from_mesh(coat.data); lows = [v.co.copy() for v in bm.verts if v.is_boundary and v.co.z < 0.9]; bm.free()
        kd = KDTree(len(lows))
        for i, v in enumerate(lows): kd.insert(Vector((v.x, v.y, 0)), i)
        kd.balance()
        def hem(p): return sum(lows[i].z for _, i, _ in kd.find_n(Vector((p.x, p.y, 0)), 3)) / 3
    PATCH = arm_mark(patch[0], "upperarm01", "lowerarm01", 0.3) if patch else None
    STRIPE = arm_mark(stripes, "lowerarm01", "wrist", 0.4) if stripes else None
    def on_mark(p, n, mk):   # (across, along) on a limb landmark's outer face, or None
        at, out, al = mk
        if n.dot(out) < 0.25 or (p - at).length > 0.06: return None
        q = p - at; return q.dot(al.cross(out)), q.dot(al)
    def paint(base, p, n, ao):
        x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        if base == "greatcoat" and hem is not None:
            h = z - hem(p)
            if h < 0.04 or z > 0.972: return None   # the hem and the belt: psx_greatcoat's
            if y < 0 and 0.019 < x < 0.037 and z < 0.965:   # the front edge: the overlap's ink edge and its worn lip
                return C["ink"] if x < 0.026 else lit(C["coatl"], n, ao, p=p)
            for sx in (-1, 1):   # the hip pocket flaps, a button on each, a shadow under the flap
                u, v = x * sx - 0.125, z - 0.855
                if y < 0.0 and abs(u) < 0.046 and -0.026 < v < 0.02:
                    if v < -0.018: return lit(C["coatd"], n, ao, p=p) if abs(u) < 0.04 else None
                    if abs(u) > 0.039 or abs(v) > 0.013: return C["ink"]
                    b = psx_dot(p, [Vector((sx * 0.125, y, 0.85))], C, 0.0065)
                    if b is not None: return b
                    return lit(C["coatl"] if s_ > -0.1 else C["coat"], n, ao, p=p)
            if y > 0.02 and abs(x) < 0.115 and abs(z - 0.928) < 0.02:   # the half-belt across the back, buttoned at each end
                if abs(z - 0.928) > 0.014 or abs(x) > 0.108: return C["ink"]
                b = psx_dot(p, [Vector((sx * 0.088, y, 0.928)) for sx in (-1, 1)], C, 0.0075)
                if b is not None: return b
                return lit(C["coatl"] if z > 0.93 and s_ > -0.2 else C["coat"], n, ao, p=p)
            if y > 0.02 and abs(x - 0.085) < 0.034 and abs(z - 0.72) < 0.03:   # a darned patch, its stitches round it
                if abs(x - 0.085) > 0.028 or abs(z - 0.72) > 0.024: return seam
                return lit(C["clothd"].lerp(C["coat"], 0.5), n, ao, p=p)
            if h < 0.16 and _nz.noise(p * Vector((24, 24, 12)) + Vector((7, 3, 1))) > 0.38 + h * 2.2:   # mud thrown up the skirt, in blots
                return lit(C["mud"] if _nz.noise(p * 40) > -0.2 else C["coatd"].lerp(C["mud"], 0.6), n, ao, p=p)
            return None
        if base == "helmet" and hc is not None:
            q = p - hc; r = math.hypot(q.x, q.y / 1.08)
            if n.z < -0.5: return None
            b = psx_dot(p, [hc + Vector((sx * 0.118, 0, 0.056)) for sx in (-1, 1)], C, 0.0085)   # the chin-strap lugs
            if b is not None: return b
            if q.z < 0.046 and 0.15 < r < 0.158: return C["ironl"] if s_ > 0.0 else C["helmet"]   # the worn rim
            if q.z > 0.046:
                dd = (q - Vector((0.045, -0.07, 0.085))).length   # a dent on the crown, light on its lower rim, dark in its hollow
                if dd < 0.024: return lit(C["helmetd"] if q.z > 0.083 else C["helmetl"], n, ao, p=p)
                if 0.046 < q.z < 0.056 and r > 0.11: return C["helmetd"]   # the crown's foot, in the brim's shadow
            return None
        if base == "tunic":
            if PATCH is not None:
                m = on_mark(p, n, PATCH)
                if m is not None:
                    u, v = m; shp, ck = patch[1], patch[2]
                    f = {"bar": max(abs(u) / 0.024, abs(v) / 0.014), "disc": math.hypot(u, v) / 0.019,
                         "diamond": (abs(u) + abs(v)) / 0.024, "triangle": max(abs(v) / 0.016, (abs(u) * 1.6 + v) / 0.026)}[shp]
                    if f < 1.0: return C["ink"] if f > 0.78 else lit(C[ck], n, ao, p=p)
            if STRIPE is not None:
                m = on_mark(p, n, STRIPE)
                if m is not None and abs(m[1]) < 0.022 and (abs(m[0] - 0.009) < 0.0055 or abs(m[0] + 0.009) < 0.0055):
                    return C["brassl"] if s_ > 0.2 else C["brass"]
            for sx in (1, -1):   # shoulder straps from the collar out to the shoulder, a brass button at the collar end
                sh = JOINTS["upperarm01.L" if sx > 0 else "upperarm01.R"]
                if n.z > 0.4 and z > sh.z - 0.03 and abs(x) > 0.05:
                    dd, tt = segd(Vector((x, y, 0)), Vector((sx * 0.06, sh.y, 0)), Vector((sh.x, sh.y, 0)))
                    if dd < 0.019:
                        if dd > 0.014 or tt > 0.97: return C["ink"]
                        if tt < 0.24 and dd < 0.01: return C["brassl"] if s_ > 0.6 else C["brass"]
                        return lit(C["tunicl"] if s_ > 0.5 else C["tunic"], n, ao, p=p)
        if base in ("breeches", "puttee") and z < 0.62 and z > 0.16:   # mud splashed up the legs, in blots, thicker low and on the knees
            k_ = (0.62 - z) / 0.45 + (0.25 if n.y < -0.4 else 0.0) - (0.35 if z < 0.43 else 0.0)   # sparing on the puttees' turns
            if _nz.noise(p * Vector((18, 18, 10)) + Vector((3, 1, 7))) > 0.52 - k_ * 0.3:
                return lit(C["mud"] if _nz.noise(p * 40) > -0.3 else C["breechesd"].lerp(C["mud"], 0.5), n, ao, p=p)
        return None
    return paint
def rifleman():
    # Rifleman (the generic line rifle: Sharpshooter, Marksman): standing at port arms, the rifle across the body with
    # its bayonet fixed, a steel helmet, a knee-length greatcoat, a pack with a blanket roll; a sash across the chest
    # and over the shoulder in the seat colour (Accent). Painted PSX look (2026-11-10): ww1_paint for the tunic,
    # webbing, breeches, puttees, boots and gloves; the greatcoat skirt draped (Coat). Solid only for the silhouette:
    # Helmet (the steel helmet), Back (pack), Weapon (rifle), Accent (sash).
    # Detail pass (2026-11-10): the sash (it lay inside the body) is now a flat band laid round the torso, over the left
    # shoulder; a water bottle, bayonet scabbard and haversack hang outside the coat (Hip); a mess tin and an entrenching
    # tool on the pack (Back); a sling under the rifle, its butt plate, bands and bolt painted; generic_detail's coat
    # pockets, half-belt, patch and mud, shoulder straps, a sleeve patch, wound stripes and the helmet's lugs and dent.
    global BODY_BUDGET, TEX_SIZES, PAINT, HEAD_SEGS, HEAD_RINGS
    BODY_BUDGET = 800; TEX_SIZES = {"Body": 1024, "Coat": 1024, "Helmet": 512, "Back": 512, "Weapon": 512, "Hip": 512}; HEAD_SEGS, HEAD_RINGS = 12, 9
    from mathutils import noise as _nz
    def pose(r):
        # (2026-11-12, dynamic) doubling forward: a long stride off the back foot, leaning into it
        legs(r, L=(0.13, -0.26, 6), R=(-0.14, 0.22, 28), heel={"R": 0.06})
        human.aim(r, "spine03", P(0, -0.1, 1.4))
        human.reach(r, "R", P(-0.24, 0.02, 1.08), P(-0.07, -0.24, 1.0))
        human.reach(r, "L", P(0.26, -0.12, 1.14), P(0.1, -0.32, 1.29))
    global TWIST, LOOK; TWIST, LOOK = -10, 16
    hands, hp, top = human_body(pose, dress=WW1_DRESS, head="mannequin", mitts="leather", shape="male-young-averagemuscle-minweight")
    surf = ww1_uniform(bands=False); toeless_feet()
    coat = psx_greatcoat(); coat_o = MODULES["Coat"][0]
    hb = bpy.data.objects["human"]
    def csurf(o_, d_, out=0.0):   # the outermost point of the body or the coat seen from o_ along d_, out from it
        best = None
        for ob in (hb, coat_o):
            ok, at, *_ = ob.ray_cast(o_, d_)
            if ok and (best is None or (at - o_).length < (best - o_).length): best = at
        return (best if best is not None else o_ + d_ * 0.8) - d_ * out
    module("Helmet"); helm = psx_brodie(hp, top); hc = Vector((hp.x, hp.y - 0.008, top.z - 0.075))
    module("Back")
    box((0, 0.075, 1.18), (0.2, 0.09, 0.22), "cloth")                                    # pack, blanket roll on top
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.04, depth=0.26, location=(0, 0.075, 1.32), rotation=(0, math.pi / 2, 0))
    add(bpy.context.object, "rags")
    TIN = Vector((0.0, 0.128, 1.19)); box(tuple(TIN), (0.1, 0.02, 0.075), "metal")       # a mess tin strapped to the pack's back
    ET = Vector((-0.112, 0.075, 1.05))                                                     # an entrenching tool down the pack's side
    box(tuple(ET), (0.014, 0.07, 0.08), "iron"); bar(ET + Vector((0, 0, 0.04)), ET + Vector((0, 0, 0.27)), 0.011, "wood", sides=4)
    module("Weapon")
    hr, hl = FISTS["R"][0], FISTS["L"][0]; ww1_rifle(hr, hl)
    d = (hl - hr).normalized(); butt, muz = hr - d * 0.25, hl + d * 0.42
    side = d.cross(Vector((0, 0, 1))).normalized(); dn = d.cross(side).normalized()
    if dn.y > 0: dn = -dn                                                                  # the rifle's underside, away from the chest
    sl0, sl1 = butt + d * 0.06 + dn * 0.03, muz - d * 0.12 + dn * 0.022                   # the sling, slack under the rifle
    slm = (sl0 + sl1) / 2 + dn * 0.05
    bar(sl0, slm, 0.006, "leather", sides=3); bar(slm, sl1, 0.006, "leather", sides=3)
    module("Hip")
    CANT = csurf(Vector((1.0, 0.0, 0.86)), Vector((-1, 0, 0))) + Vector((0.024, 0, 0))   # an enamel water bottle in a webbing carrier, left hip
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.05, depth=0.036, location=tuple(CANT), rotation=(0, math.pi / 2, 0))
    o = bpy.context.object; o.scale = (1, 0.82, 1); add(o, "cloth")
    bar(CANT + Vector((0, 0, 0.036)), CANT + Vector((0, 0, 0.058)), 0.01, "brass", sides=5)
    SC0 = csurf(Vector((1.0, 0.075, 0.96)), Vector((-1, 0, 0)), 0.014); SC1 = csurf(Vector((1.0, 0.13, 0.71)), Vector((-1, 0, 0)), 0.016)
    bar(SC0, SC1, 0.012, "leather", sides=4)                                               # the bayonet scabbard behind it
    bar(SC1, SC1 + (SC1 - SC0).normalized() * 0.03, 0.009, "brass", sides=4)
    HV = csurf(Vector((-1.0, 0.0, 0.86)), Vector((1, 0, 0))) + Vector((-0.028, 0, 0))     # the haversack on the right hip
    HA = 0.12; box(tuple(HV), (0.05, 0.19, 0.15), "olive", rot=(0, HA, 0))
    module("Body")
    # the sash (Accent): a flat band round the torso in a tilted plane, from the right hip over the left shoulder; each
    # point found from inside the torso outwards, so the arms in front never catch it
    lo_, hi_ = Vector((-0.15, 0.0, 0.98)), Vector((0.12, 0.0, 1.47))
    c_ = (lo_ + hi_) / 2; u_ = (hi_ - lo_).normalized(); v_ = Vector((0, 1, 0)); nrm = u_.cross(v_).normalized()
    K = 20; ring = []
    for i in range(K):
        f_ = 2 * math.pi * i / K; dr = u_ * math.cos(f_) + v_ * math.sin(f_)
        ok, at, nn, _ = hb.ray_cast(c_, dr)
        ring.append((at if ok else c_ + dr * 0.15) + dr * 0.016)
    me = bpy.data.meshes.new("sash")
    me.from_pydata([tuple(q + nrm * s * 0.024) for q in ring for s in (-1, 1)], [], [(2 * i, 2 * ((i + 1) % K), 2 * ((i + 1) % K) + 1, 2 * i + 1) for i in range(K)])
    o = bpy.data.objects.new("sash", me); scn.collection.objects.link(o); o.modifiers.new("sol", "SOLIDIFY").thickness = 0.008
    for f in me.polygons: f.use_smooth = True
    add(o, "accentcloth")
    C = generic_palette(olive="5e6440", olived="3c4029", olivel="7a8058", enamel="3e4a3a", patch="7a2a1e", tinl="70726c")
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    gen = generic_detail(C, coat_o, patch=("R", "bar", "patch"), stripes="L", hc=hc)
    def detail(base, p, n, ao):   # the new kit (None: not one of these)
        x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        def lt(c_, metal=False, grime=0.0): return lit(c_, n, ao, metal, grime, p)
        if base == "cloth" and (p - CANT).length < 0.075:   # the bottle: a webbing carrier, its straps crossing, dark enamel showing
            q = p - CANT; r_ = math.hypot(q.y / 0.82, q.z)
            if abs(n.x) > 0.6:
                if r_ > 0.046: return C["ink"]
                if abs(q.y) < 0.007 or abs(q.z) < 0.007: return lt(C["webbing"])
                return lt(C["enamel"] if s_ > 0.0 else C["metal"], metal=True)
            if abs(q.z + 0.012) < 0.008: return C["ink"] if abs(q.z + 0.012) > 0.005 else lt(C["webbing"])
            return lt(C["webbingd"] if s_ > 0.3 else C["webbingd"].lerp(C["ink"], 0.3), grime=0.2)
        if base == "brass" and (p - CANT).length < 0.09: return C["brassl"] if s_ > 0.4 else C["brass"]
        if base in ("leather", "brass") and segd(p, SC0, SC1 + (SC1 - SC0).normalized() * 0.03)[0] < 0.03:   # the scabbard: a webbing frog, a brass chape
            if base == "brass": return C["brassl"] if s_ > 0.3 else C["brass"]
            t = segd(p, SC0, SC1)[1]
            if t < 0.2: return C["ink"] if abs(t - 0.2) < 0.03 else lt(C["webbing"])
            return lt(C["leatherl"] if s_ > 0.55 else C["leather"])
        if base == "olive":   # the haversack: a flap with an ink edge, a brass stud, two buckled straps, a stencilled number block
            q = p - HV; ca, sa = math.cos(HA), math.sin(HA); q = Vector((q.x * ca - q.z * sa, q.y, q.x * sa + q.z * ca))
            if q.z < -0.071 or abs(abs(q.y) - 0.095) < 0.005: return C["ink"]
            if abs(q.z - 0.02) < 0.004: return C["ink"]                                                     # the flap's edge
            if abs(abs(q.y) - 0.05) < 0.011 and q.z > -0.03:
                if abs(abs(q.y) - 0.05) > 0.007: return C["ink"]
                return C["brassl"] if abs(q.z + 0.01) < 0.008 else lt(C["leather"])
            if q.z < 0.0 and abs(q.y) < 0.026 and q.z > -0.05 and n.x < -0.5:                              # a pale stencilled block
                return lt(C["olived"]) if abs(q.y) > 0.02 or q.z < -0.044 or q.z > -0.006 else lt(C["pale"])
            return lt(C["olivel"] if q.z > 0.02 and s_ > 0.1 else (C["olive"] if s_ > -0.2 else C["olived"]), grime=0.2)
        if base == "metal" and (p - TIN).length < 0.09:   # the mess tin, a webbing strap round it
            q = p - TIN
            if abs(q.x) < 0.012: return C["ink"] if abs(q.x) > 0.008 else lt(C["webbing"])
            if max(abs(q.x) - 0.05, abs(q.z) - 0.0375) > -0.004: return C["ink"]
            return lt(C["tinl"] if s_ > 0.5 else C["tin"], metal=True)
        if base in ("iron", "wood") and (p - ET).length < 0.3 and x < -0.1:   # the entrenching tool: a bright worn edge, a strap
            q = p - ET
            if base == "wood": return C["ink"] if abs(q.z - 0.2) < 0.008 else psx_kit(C, "wood", p, n, ao)
            if abs(q.z - 0.012) < 0.012: return C["ink"] if abs(q.z - 0.012) > 0.008 else lt(C["webbing"])
            if q.z < -0.03 or abs(q.y) > 0.03: return C["ironl"]
            return lt(C["rust"] if _nz.noise(p * 30) > 0.4 else C["iron"], metal=True)
        if base in ("wood", "metal", "iron", "leather") and segd(p, butt, muz + d * 0.2)[0] < 0.1:   # the rifle
            t = (p - hr).dot(d)
            if base == "leather": return lt(C["leatherl"] if s_ > 0.5 else C["leather"])
            if base == "wood":
                if (p - butt).dot(d) < 0.018: return C["brassl"] if s_ > 0.3 else C["brass"]                   # the butt plate
                for tb in (0.42, (muz - hr).dot(d) - 0.14):                                                 # barrel bands
                    if abs(t - tb) < 0.012: return C["ink"] if abs(t - tb) > 0.008 else lt(C["metall"], metal=True)
                if abs(t + 0.12) < 0.005: return C["woodd"]                                                 # the stock's joint
                return psx_kit(C, base, p, n, ao)
            if base == "metal" and t < 0.14: return C["ink"] if abs(t - 0.06) < 0.005 else lt(C["metall"] if s_ > 0.3 else C["metal"], metal=True)
            if base == "iron": return lt(C["ironl"] if s_ > 0.2 else C["iron"], metal=True)               # the bayonet, bright
        return None
    PAINT = ww1_paint(C, extra=chain_paint(lambda b, p, n, ao: plain_face(C, b, p, n, ao), gen, lambda b, p, n, ao: helm(C, b, p, n, ao),
                                           lambda b, p, n, ao: coat(C, b, p, n, ao), detail))
def skirmisher():
    # Skirmisher (the generic light trooper: Skirmisher, Runner): leaning into a run, a short carbine held low, a
    # close canvas hood with a long tail over a blank mannequin face, a stick grenade in the belt; a short shoulder cape
    # in the seat colour (Accent). Painted PSX look (2026-11-10): ww1_paint for the tunic, webbing, breeches, puttees,
    # boots, gloves and satchel; the hood painted on the head in its own node (Helmet, 128 px: the face opening, its
    # rolled edge, folds). Solid only for the silhouette: Helmet (the hooded head, the hood's tail), Weapon (carbine,
    # grenade), Accent (cape).
    # Detail pass (2026-11-10): a brass clasp at the cape's throat (Helmet), a second grenade and the carbine's sling
    # (Weapon), a water bottle and a sheathed trench knife (Hip); a cartridge bandolier, a bloodied field dressing on the
    # left forearm, a knee patch, the hood's crown seam, side patch, eyelets and tail tie, generic_detail's sleeve patch,
    # wound stripes and mud; the carbine's butt plate, band and bolt painted.
    global BODY_BUDGET, TEX_SIZES, PAINT, HEAD_SEGS, HEAD_RINGS
    BODY_BUDGET = 820; TEX_SIZES = {"Body": 1024, "Helmet": 512, "Weapon": 512, "Hip": 512, "Kit": 512}; HEAD_SEGS, HEAD_RINGS = 12, 9
    from mathutils import noise as _nz
    def pose(r):
        # (2026-11-12, dynamic) stalking forward in a crouch, knees bent, the head turned to one side
        legs(r, L=(0.15, -0.28, 10), R=(-0.16, 0.2, 35), drop=0.07, heel={"R": 0.05})
        human.aim(r, "spine03", P(0, -0.16, 1.4)); human.aim(r, "neck01", P(0, -0.24, 1.6))
        human.reach(r, "R", P(-0.25, -0.05, 1.0), P(-0.1, -0.3, 0.98))
        human.reach(r, "L", P(0.24, -0.2, 1.05), P(0.08, -0.42, 1.08))
    global TWIST, LOOK; TWIST, LOOK = 12, -22
    hands, hp, top = human_body(pose, dress=WW1_DRESS, head="hood", mitts="leather", shape="male-young-averagemuscle-minweight")
    surf = ww1_uniform(bands=False); toeless_feet()
    fb = FACE_BOX
    head_ = next(o for o in MODULES["Body"] if o.name.startswith("Sphere") and o.data.materials[0].name == "hood")
    module("Helmet"); MODULES["Body"].remove(head_); MODULES["Helmet"].append(head_)
    back = fb["mid"] - fb["fwd"] * 0.1 + fb["up"] * 0.02   # the hood's tail, from the back of the head down the back
    chain([back, back - fb["fwd"] * 0.07 - Vector((0, 0, 0.1)), back - fb["fwd"] * 0.09 - Vector((0, 0, 0.2))], [0.035, 0.022, 0.012], "hood", subdiv=0)
    # the shoulder cape: a short flared tube lofted round the neck and shoulders along the leaning spine, each ring
    # ray-cast onto the body from outside, never narrower than the ring above
    hb = bpy.data.objects["human"]
    ax = (NECK - (JOINTS["upperleg01.L"] + JOINTS["upperleg01.R"]) / 2).normalized()
    u_ = Vector((1, 0, 0)); v_ = ax.cross(u_).normalized(); K = 14; prev = [0.0] * K; verts = []
    for t_, r0 in ((0.02, 0.07), (-0.05, 0.16), (-0.13, 0.21)):
        c0 = NECK + ax * t_
        for i in range(K):
            a_ = 2 * math.pi * i / K; d_ = u_ * math.sin(a_) + v_ * math.cos(a_) * 0.85; dn = d_.normalized()
            ok, loc, *_ = hb.ray_cast(c0 + dn * 0.6, -dn)
            r = r0 * d_.length
            if ok and (loc - c0).length < 0.3: r = max(r, (loc - c0).length + 0.016)
            r = max(r, prev[i]); prev[i] = r; verts.append(tuple(c0 + dn * r))
    me = bpy.data.meshes.new("cape"); me.from_pydata(verts, [], [(j * K + i, j * K + (i + 1) % K, (j + 1) * K + (i + 1) % K, (j + 1) * K + i) for j in range(2) for i in range(K)])
    o = bpy.data.objects.new("cape", me); scn.collection.objects.link(o); o.modifiers.new("sol", "SOLIDIFY").thickness = 0.012
    for f in me.polygons: f.use_smooth = True
    add(o, "accentcloth")
    # detail pass (2026-11-10): a brass clasp closing the cape at the throat
    cf = Vector(verts[K // 2]).lerp(Vector(verts[K + K // 2]), 0.45); co_ = (cf - (NECK + ax * -0.02)); co_ = (co_ - ax * co_.dot(ax)).normalized()
    CLASP = cf + co_ * 0.012
    sphere(tuple(CLASP), 0.02, "brass", (1, 1, 1), seg=8, rings=4); o = MODULES["Helmet"][-1]
    o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(co_); o.scale = (1, 1, 0.4)
    module("Weapon")
    hr, hl = FISTS["R"][0], FISTS["L"][0]
    ww1_rifle(hr, hl, back=0.18, ahead=0.2, bayonet=0.15)                                # a short carbine
    g = surf(-0.12, 0.99, out=0.035)                                                      # the stick grenade in the belt
    bar(g - Vector((0, 0, 0.07)), g + Vector((0, 0, 0.03)), 0.009, "wood", sides=4)
    bar(g + Vector((0, 0, 0.03)), g + Vector((0, 0, 0.085)), 0.022, "iron", sides=6)
    # detail pass (2026-11-10): a second grenade tucked in the belt at the left, the carbine's sling, slack under it
    g2 = surf(0.075, 0.99, out=0.035); gd = Vector((0.25, 0, 1)).normalized()
    bar(g2 - gd * 0.07, g2 + gd * 0.03, 0.009, "wood", sides=4); bar(g2 + gd * 0.03, g2 + gd * 0.085, 0.022, "iron", sides=6)
    d = (hl - hr).normalized(); butt, muz = hr - d * 0.18, hl + d * 0.2
    side = d.cross(Vector((0, 0, 1))).normalized(); dn = d.cross(side).normalized()
    if dn.z > 0: dn = -dn
    sl0, sl1 = butt + d * 0.05 + dn * 0.028, muz - d * 0.06 + dn * 0.02; slm = (sl0 + sl1) / 2 + dn * 0.05
    bar(sl0, slm, 0.006, "leather", sides=3); bar(slm, sl1, 0.006, "leather", sides=3)
    module("Hip")
    skirts_ = [o for o in MODULES["Body"] if o.name.startswith("cloth")]
    def surf2(o_, d_, out=0.012):   # the outermost point of the body or the tunic skirt seen from o_ along d_
        best = None
        for ob in (hb, *skirts_):
            ok, at, *_ = ob.ray_cast(o_, d_)
            if ok and (best is None or (at - o_).length < (best - o_).length): best = at
        return (best if best is not None else o_ + d_ * 0.9) - d_ * out
    CANT = surf2(Vector((1.0, 0.01, 0.87)), Vector((-1, 0, 0)), 0.0) + Vector((0.022, 0, 0))   # a squat water bottle on the left hip
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.045, depth=0.034, location=tuple(CANT), rotation=(0, math.pi / 2, 0))
    o = bpy.context.object; o.scale = (1, 0.85, 1); add(o, "cloth")
    bar(CANT + Vector((0, 0, 0.032)), CANT + Vector((0, 0, 0.052)), 0.009, "brass", sides=5)
    KN = surf2(Vector((0.13, -1.0, 0.93)), Vector((0, 1, 0)), 0.012); kd = Vector((0.35, -0.15, -1)).normalized()   # a trench knife in its sheath, front left
    bar(KN, KN + kd * 0.15, 0.011, "leather", sides=4); bar(KN - kd * 0.06, KN, 0.009, "wood", sides=4)
    kx = kd.cross(Vector((0, -1, 0))).normalized(); bar(KN - kx * 0.022, KN + kx * 0.022, 0.006, "brass", sides=3)
    module("Kit")
    # a leather cartridge bandolier from the left shoulder (under the cape) across the chest to the right hip: a flat
    # band laid on the front of the torso in a tilted plane, each point found from inside the torso outwards
    hips_ = (JOINTS["upperleg01.L"] + JOINTS["upperleg01.R"]) / 2; tc_ = (NECK + hips_) / 2
    blo, bhi = Vector((-0.16, tc_.y, 0.99)), Vector((0.12, (NECK.y + tc_.y) / 2, 1.42))
    bc = (blo + bhi) / 2; bu = (bhi - blo).normalized(); bv = Vector((0, -1, 0)); bv = (bv - bu * bv.dot(bu)).normalized(); bn = bu.cross(bv).normalized()
    strip = []
    for i in range(9):
        f_ = math.pi * i / 8; dr = bu * math.cos(f_) + bv * math.sin(f_)
        ok, at, *_ = hb.ray_cast(bc, dr)
        strip.append((at if ok else bc + dr * 0.15) + dr * 0.014)
    me = bpy.data.meshes.new("bandolier")
    me.from_pydata([tuple(q + bn * s * 0.022) for q in strip for s in (-1, 1)], [], [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(8)])
    o = bpy.data.objects.new("bandolier", me); scn.collection.objects.link(o); o.modifiers.new("sol", "SOLIDIFY").thickness = 0.008
    for f in me.polygons: f.use_smooth = True
    add(o, "olive")
    module("Body")
    C = generic_palette(hood="5a5442", hoodd="3a3628", hoodl="776f58", bandage="b8ae94", bandaged="867c66", patch="5a5a30",
                        knee="4a4a36", kneed="2e2e22")
    def lit(c, n, ao, p=None, metal=False): return psx_lit(c, n, ao, metal, p=p, mud=C["mud"])
    def hood(base, p, n, ao):
        if base != "hood": return None
        q = p - fb["mid"]; a, u, f = q.dot(fb["ax"]), q.dot(fb["up"]), q.dot(fb["fwd"])
        if f > 0.0:
            e = (a / 0.052) ** 2 + ((u + 0.01) / 0.075) ** 2
            if e < 1.0:   # the face in the opening, shadowed under the hood's brow
                if e > 0.86: return C["ink"]
                return lit(C["mannequind"] if u > 0.03 or n.dot(PSX_LIGHT) < 0.1 else C["mannequin"], n, ao, p=p)
            if e < 1.5:   # the rolled edge, the drawstring's two eyelets under the chin
                for ex in (-0.022, 0.022):
                    if math.hypot(a - ex, u + 0.098) < 0.008: return C["ink"] if math.hypot(a - ex, u + 0.098) > 0.0045 else C["brassl"]
                return lit(C["hoodl"] if n.dot(PSX_LIGHT) > 0.3 else C["hood"], n, ao, p=p)
            if e < 1.62: return C["ink"]
        # detail pass (2026-11-10): a seam over the crown and down the back, a stitched patch on the left side, the tail's tie
        if abs(a) < 0.0055 and u > -0.02 and f < 0.06 and (p - back).length > 0.04: return C["hoodd"].lerp(C["ink"], 0.5)
        if abs(a - 0.075) < 0.03 and abs(u - 0.02) < 0.026 and f < 0.02:
            if abs(a - 0.075) > 0.024 or abs(u - 0.02) > 0.02: return C["hoodd"].lerp(C["ink"], 0.5)
            return lit(C["patch"], n, ao, p=p)
        tl = segd(p, back, back - fb["fwd"] * 0.07 - Vector((0, 0, 0.1)))
        if tl[0] < 0.05 and abs(tl[1] - 0.55) < 0.07: return C["ink"] if abs(tl[1] - 0.55) > 0.045 else lit(C["webbing"], n, ao, p=p)
        fo = (math.atan2(a, -f) * 3.0 + _nz.noise(p * 12) * 0.8) % 1.0                       # folds drawn back from the face
        return lit(C["hoodd"] if fo < 0.15 else C["hood"], n, ao, p=p)
    gen = generic_detail(C, patch=("R", "triangle", "patch"), stripes="R")
    KNEE = JOINTS["lowerleg01.R"]
    def detail(base, p, n, ao):   # the new kit and painted details (None: not here)
        x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        def lt(c_, metal=False): return lit(c_, n, ao, p=p, metal=metal)
        if base == "brass" and (p - CLASP).length < 0.04:   # the clasp: a rim, a raised boss
            r_ = (p - CLASP).length; return C["ink"] if 0.011 < r_ < 0.014 else (C["brassl"] if s_ > 0.3 else C["brass"])
        if base == "cloth" and (p - CANT).length < 0.07:   # the bottle: felt cover, a stitched seam, a strap over it
            q = p - CANT
            if abs(q.y) < 0.006 and q.z > 0: return C["ink"] if abs(q.y) > 0.0035 else lt(C["leather"])
            if abs(n.x) > 0.6: return C["ink"] if math.hypot(q.y / 0.85, q.z) > 0.041 else lt(C["clothl"] if s_ > 0.4 else C["cloth"])
            return lt(C["clothd"] if abs(q.x) < 0.003 else C["cloth"])
        if base == "brass" and (p - CANT).length < 0.08: return C["brassl"] if s_ > 0.4 else C["brass"]
        if (p - KN).length < 0.2 and base in ("leather", "wood", "brass") and segd(p, KN - kd * 0.06, KN + kd * 0.15)[0] < 0.03:   # the knife
            t = (p - KN).dot(kd)
            if base == "brass": return C["brassl"] if s_ > 0.2 else C["brass"]
            if base == "wood": return C["ink"] if abs(t + 0.03) < 0.004 else psx_kit(C, "wood", p, n, ao)
            if t > 0.13: return C["metall"]                                                        # the sheath's chape
            return C["ink"] if abs(t - 0.04) < 0.005 else lt(C["leatherl"] if s_ > 0.4 else C["leather"])
        if base in ("wood", "iron") and (min((p - g).length, (p - g2).length) < 0.11):   # the grenades: a ringed iron head, a brass cap
            gg, dd_ = (g, Vector((0, 0, 1))) if (p - g).length < (p - g2).length else (g2, gd)
            t = (p - gg).dot(dd_)
            if base == "wood": return C["brassl"] if t < -0.062 else (C["ink"] if abs(t + 0.02) < 0.004 else psx_kit(C, "wood", p, n, ao))
            if abs(t - 0.058) < 0.006 or abs(t - 0.033) < 0.004: return C["ink"]
            return lt(C["ironl"] if s_ > 0.5 else C["metal"], metal=True)
        if base in ("wood", "metal", "iron", "leather") and segd(p, butt, muz + d * 0.15)[0] < 0.09:   # the carbine
            t = (p - hr).dot(d)
            if base == "leather": return lt(C["leatherl"] if s_ > 0.5 else C["leather"])
            if base == "wood":
                if (p - butt).dot(d) < 0.016: return C["brassl"] if s_ > 0.3 else C["brass"]
                if abs(t - (muz - hr).dot(d) + 0.12) < 0.011: return C["ink"] if abs(t - (muz - hr).dot(d) + 0.12) > 0.007 else lt(C["metall"], True)
                return psx_kit(C, "wood", p, n, ao)
            if base == "metal" and t < 0.13: return C["ink"] if abs(t - 0.055) < 0.005 else lt(C["metall"] if s_ > 0.3 else C["metal"], True)
            if base == "iron": return lt(C["ironl"] if s_ > 0.2 else C["iron"], True)
        if base == "breeches" and (p - KNEE).length < 0.07 and n.y < -0.2:   # a knee patch sewn over a tear
            q = p - KNEE
            if abs(q.x) < 0.04 and abs(q.z) < 0.04:
                if abs(q.x) > 0.033 or abs(q.z) > 0.033: return C["kneed"]
                return lt(C["knee"])
        if base == "tunic" and y > 0.02 and abs(x) < 0.06 and 0.895 < z < 0.97:   # a webbing pouch hung behind the belt: a flap, a brass stud
            if abs(x) > 0.052 or z < 0.903: return C["ink"]
            if abs(z - 0.94) < 0.004: return C["ink"]
            if abs(x) < 0.007 and abs(z - 0.932) < 0.007: return C["brassl"]
            return lt(C["webbingl"] if z > 0.94 else C["webbing"])
        if base == "tunic":
            side_, along, ad = psx_arm(p)
            if side_ == "L" and ad < 0.06 and (abs(x) > 0.16 or y < -0.17) and 1.4 < along < 1.68 and z > 0.9:   # a field dressing round the left forearm, blood soaked through
                if along < 1.42 or along > 1.66: return C["ink"]
                if _nz.noise(p * 16 + Vector((2, 5, 1))) > 0.38: return C["blood"]
                return lt(C["bandaged"] if (along * 30) % 1.0 < 0.25 else C["bandage"])
        if base == "olive":   # the bandolier (leather): pockets, each a flap with a brass stud
            q = p - bc; f_ = math.atan2(q.dot(bv), q.dot(bu)) / math.pi; w_ = q.dot(bn)
            if abs(w_) > 0.022: return C["ink"]
            k = (f_ * 7) % 1.0
            if 0.15 < f_ < 0.9 and n.dot((p - bc).normalized()) > 0.3:
                if k < 0.12 or k > 0.88: return C["ink"]
                if abs(w_) < 0.007 and abs(k - 0.62) < 0.1: return C["brassl"] if s_ > 0.0 else C["brass"]
                if k < 0.45: return C["ink"] if k > 0.38 else lt(C["leatherl"])
            return lt(C["leather"])
        return None
    PAINT = ww1_paint(C, extra=chain_paint(hood, detail, gen))
def shield():
    # Shield-bearer (the generic shield wall: Bulwark, Shieldbearer): an enclosed iron bucket helm (no head under it),
    # rounded iron pauldrons, a knee-length greatcoat, a breastplate; a tall planked shield held out on the left arm, its
    # face in the seat colour (Accent) with two iron bands and a boss, a spiked mace raised in the right. Painted PSX look
    # (2026-11-10): ww1_paint for the tunic, webbing, breeches, puttees, boots and gloves; the breastplate, the helm's
    # eye slit, breaths and rivets, the pauldrons' lames and the shield's planks and rim painted; the greatcoat skirt
    # draped (Coat). Solid only for the silhouette: Helmet (helm, pauldrons), Shield (board, bands, boss), Weapon (mace),
    # Accent (the shield's face).
    # Detail pass (2026-11-10): a rondel dagger and a belt pouch outside the coat (Hip); the helm's side seams and rivet
    # rows, rust run down from its rivets, a dent; buckled straps over the pauldrons, worn lame edges; the shield's bands
    # riveted, the boss ringed, hack marks on the rim; the mace's leather grip, collar and head seam; the breastplate
    # scratched, rusted and dented, buckled side straps; generic_detail's coat pockets, half-belt, patch and mud.
    global BODY_BUDGET, TEX_SIZES, PAINT
    BODY_BUDGET = 760; TEX_SIZES = {"Body": 1024, "Coat": 1024, "Helmet": 512, "Shield": 512, "Weapon": 512, "Hip": 512}
    from mathutils import noise as _nz
    def pose(r):
        # (2026-11-12, dynamic) braced behind the shield, the shield foot forward, the mace drawn back to strike
        legs(r, L=(0.14, -0.3, 0), R=(-0.2, 0.2, 50), drop=0.05)
        human.aim(r, "spine03", P(0, -0.08, 1.4))
        human.reach(r, "L", P(0.3, -0.1, 1.12), P(0.16, -0.32, 1.05))
        human.reach(r, "R", P(-0.36, 0.06, 1.42), P(-0.34, 0.02, 1.66))
    global TWIST, LOOK; TWIST, LOOK = -16, 0
    hands, hp, top = human_body(pose, dress=WW1_DRESS, head=None, mitts="leather", shape="male-young-averagemuscle-averageweight")
    ww1_uniform(bands=False); toeless_feet()
    coat = psx_greatcoat(); coat_o = MODULES["Coat"][0]
    hb = bpy.data.objects["human"]
    def csurf(o_, d_, out=0.0):   # the outermost point of the body or the coat seen from o_ along d_, out from it
        best = None
        for ob in (hb, coat_o):
            ok, at, *_ = ob.ray_cast(o_, d_)
            if ok and (best is None or (at - o_).length < (best - o_).length): best = at
        return (best if best is not None else o_ + d_ * 0.8) - d_ * out
    module("Hip")
    RD = csurf(Vector((-0.11, -1.0, 0.95)), Vector((0, 1, 0)), 0.014); rdd = Vector((-0.3, -0.12, -1)).normalized()   # the rondel dagger, front right
    bar(RD, RD + rdd * 0.17, 0.011, "leather", sides=4); bar(RD - rdd * 0.07, RD, 0.008, "wood", sides=4)
    for k_ in (0.0, -0.075): sphere(tuple(RD + rdd * k_), 0.017, "brass", (1, 1, 0.35), seg=6, rings=3)   # its two rondels
    PO = csurf(Vector((-1.0, -0.05, 0.9)), Vector((1, 0, 0))) + Vector((-0.024, 0, 0))   # a leather belt pouch on the right hip
    box(tuple(PO), (0.045, 0.1, 0.085), "leather", rot=(0, 0.12, 0))
    module("Helmet")
    c = Vector((hp.x, hp.y, top.z - 0.09))
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.125, depth=0.32, location=tuple(c - Vector((0, 0, 0.03)))); add(bpy.context.object, "iron")   # down onto the shoulders: no gap at the neck
    sphere(tuple(c + Vector((0, 0, 0.13))), 0.125, "iron", (1, 1, 0.35), seg=12, rings=4)
    pads = arm_plates("L", ["iron"]) + arm_plates("R", ["iron"])   # the pauldrons: three lames down each posed arm
    module("Shield")
    hl = hands["L"]; sc = Vector((hl.x, hl.y - 0.07, 0.85))
    box(tuple(sc), (0.42, 0.04, 0.78), "wood")
    box((hl.x, hl.y - 0.095, 0.87), (0.36, 0.012, 0.7), "accentcloth")
    for bz in (0.6, 1.14): box((hl.x, hl.y - 0.105, bz), (0.37, 0.012, 0.04), "iron")   # two iron bands and a boss: no emblem, it stands in for several units
    sphere((hl.x, hl.y - 0.1, 0.87), 0.05, "iron", (1, 0.55, 1), seg=8, rings=4)
    # detail pass (2026-11-10): a vertical strap between the bands, a flange under the boss, iron corner brackets
    fy = hl.y - 0.105
    box((hl.x, fy, 0.87), (0.04, 0.01, 0.5), "iron")
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.068, depth=0.01, location=(hl.x, fy - 0.006, 0.87), rotation=(math.pi / 2, 0, 0)); add(bpy.context.object, "iron")
    CORNERS = [Vector((hl.x + sx * 0.165, fy, 0.87 + sz * 0.335)) for sx in (-1, 1) for sz in (-1, 1)]
    for cq in CORNERS:
        sx, sz = (1 if cq.x > hl.x else -1), (1 if cq.z > 0.87 else -1)
        box(tuple(cq - Vector((sx * 0.03, 0, 0))), (0.085, 0.01, 0.024), "iron"); box(tuple(cq - Vector((0, 0, sz * 0.03))), (0.024, 0.01, 0.085), "iron")
    module("Weapon")
    hr = hands["R"]; up = Vector((0, 0, 1)); mh = hr + up * 0.34
    bar(hr - up * 0.12, hr + up * 0.3, 0.017, "wood")
    sphere(tuple(mh), 0.055, "iron", seg=8, rings=6)
    for a in range(6):
        o = Vector((math.cos(a), math.sin(a), 0)) * 0.055
        bar(mh + o * 0.5, mh + o * 1.4, 0.014, "metal", sides=3)
    module("Body")
    C = generic_palette()
    def lit(c, n, ao, metal=False, p=None): return psx_lit(c, n, ao, metal, 0.0, p, C["mud"])
    def iron(n): s = n.dot(PSX_LIGHT); return C["ironl"] if s > 0.62 else (C["iron"] if s > -0.2 else C["irond"])
    def helm(base, p, n, ao):
        if base != "iron": return None
        q = p - c
        if q.to_2d().length < 0.15 and -0.2 < q.z < 0.2:   # the bucket helm
            if q.z > 0.12:   # the crown plate: a cross of riveted straps
                if abs(q.x) < 0.012 or abs(q.y) < 0.012: return C["ink"] if max(abs(q.x), abs(q.y)) < 0.016 and min(abs(q.x), abs(q.y)) > 0.008 else lit(C["irond"], n, ao, True, p)
                return lit(iron(n), n, ao, True, p)
            if q.z < -0.115: return C["ink"] if abs(q.z + 0.118) < 0.004 else lit(C["irond"], n, ao, True, p)   # the gorget under a seam
            if abs(q.z - 0.115) < 0.006: return C["ink"]                                           # the crown seam
            if abs(q.z - 0.107) < 0.004 and n.dot(PSX_LIGHT) > -0.2: return lit(C["ironl"], n, ao, True, p)   # its worn lip
            RIV = [c + Vector((0.125 * math.sin(k * math.pi / 4), -0.125 * math.cos(k * math.pi / 4), 0.095)) for k in range(8)]
            SEAMR = [c + Vector((sx * 0.125, 0, rz)) for sx in (-1, 1) for rz in (0.045, -0.005, -0.055)]   # the side seams' rivet rows
            r_ = psx_dot(p, RIV + SEAMR, C, 0.008, m="iron")
            if r_ is not None: return r_
            if abs(q.y) < 0.011 and abs(q.x) > 0.1 and q.z < 0.09: return C["ink"] if abs(q.y) < 0.004 else lit(C["irond"], n, ao, True, p)   # the side seams, plate over plate
            for rp in RIV + SEAMR:   # rust run down from each rivet
                e_ = p - rp
                if -0.06 * (0.6 + 0.4 * _nz.noise(rp * 9)) < e_.z < -0.012 and Vector((e_.x, e_.y)).length < 0.0055: return lit(C["rust"], n, ao, False, p)
            if q.y < 0:
                if abs(q.z - 0.02) < 0.016 and abs(q.x) < 0.1 and abs(q.x) > 0.008:              # the eye slits, a nose bar between
                    return C["ink"] if abs(q.z - 0.02) > 0.011 else C["dark"]
                if abs(q.z - 0.042) < 0.005 and abs(q.x) < 0.1: return lit(C["ironl"], n, ao, True, p)   # the brow's light edge over the slits
                if abs(q.x) < 0.012 and q.z < 0.1: return C["ink"] if abs(q.x) > 0.008 else lit(C["ironl"], n, ao, True, p)   # the front ridge
                if q.x < -0.03 and -0.09 < q.z < -0.02 and (q.x * 90) % 1.0 < 0.35 and (q.z * 90) % 1.0 < 0.35: return C["dark"]   # breaths
                dd = math.hypot(q.x - 0.06, q.z + 0.06)   # a dent on the left cheek: dark in the hollow, light on its lower lip
                if dd < 0.022: return lit(C["irond"] if q.z > -0.062 else C["ironl"], n, ao, True, p)
            elif q.z < 0.1:   # the back: a riveted seam down the middle, its plate edge catching the light
                if abs(q.x) < 0.012: return C["ink"] if abs(q.x) < 0.004 else C["ironl"]
                r_ = psx_dot(p, [c + Vector((0.022, 0.125, rz)) for rz in (0.06, 0.0, -0.06)], C, 0.007, m="iron")
                if r_ is not None: return r_
            if _nz.noise(p * 24) > 0.5: return lit(C["rust"] if _nz.noise(p * 70) > 0 else C["rustd"], n, ao, False, p)
            return lit(iron(n) if q.y < 0 else C["iron"], n, ao, True, p)   # the back kept readable, not black
        pl_, t_, a_, ins_, off_ = plate_at(p, pads)
        if off_ < 0.02 and -0.1 < t_ < 1.1:   # the pauldrons: three lames down the arm, a rivet at each end, a buckled strap over the top
            if ins_: return C["dark"]
            if abs(a_) * math.pi / 180 * pl_[4] < 0.014 and (pl_ is pads[0] or pl_ is pads[3]):   # the strap along the top plate, its buckle
                if abs(a_) * math.pi / 180 * pl_[4] > 0.01: return C["ink"]
                if abs(t_ - 0.35) < 0.1: return C["ink"] if abs(t_ - 0.35) > 0.064 else C["brassl"]
                return lit(C["leatherl"] if n.dot(PSX_LIGHT) > 0.5 else C["leather"], n, ao, p=p)
            r_ = plate_rim(p, pads)
            if r_ == "ink": return C["ink"]
            if r_ == "rivet": return C["brassl"]
            if r_ == "edge" and n.dot(PSX_LIGHT) > -0.3: return lit(C["ironl"], n, ao, True, p)   # each lame's worn lower edge
            if _nz.noise(p * 26 + Vector((4, 0, 0))) > 0.55: return lit(C["rust"], n, ao, False, p)
            return lit(iron(n), n, ao, True, p)
        return None
    def board(base, p, n, ao):
        if base != "wood" or (p - sc).length > 0.5 or abs(p.x - sc.x) > 0.23: return None
        q = p - sc
        if abs(q.x) > 0.19 or abs(q.z) > 0.37:   # the iron rim, hacked and nicked bright in places
            if abs(q.x) > 0.205 or abs(q.z) > 0.385: return C["ink"]
            if _nz.noise(p * Vector((30, 30, 30)) + Vector((1, 2, 3))) > 0.5: return C["ironl"]
            return lit(iron(n), n, ao, True, p)
        r_ = psx_dot(p, [sc + Vector((sx * 0.197, q.y, sz * 0.12)) for sx in (-1, 1) for sz in (-3, -1, 1, 3)], C, 0.007, m="brass")
        if r_ is not None: return r_
        if (q.x + 0.21) % 0.07 < 0.005: return C["ink"]                                         # planks
        if q.y > 0 and abs(q.x) < 0.03 and abs(q.z - 0.02) < 0.05:   # the hand grip's iron straps behind
            return C["ink"] if abs(q.x) > 0.024 or abs(q.z - 0.02) > 0.044 else lit(iron(n), n, ao, True, p)
        if q.y > 0 and abs(abs(q.z) - 0.2) < 0.022: return C["ink"] if abs(abs(q.z) - 0.2) > 0.016 else lit(C["leather"], n, ao, p=p)   # arm straps
        return psx_kit(C, "wood", p, n, ao)
    def fittings(base, p, n, ao):   # the shield's bands (riveted) and boss (ringed); the mace's head
        if base not in ("metal", "iron"): return None
        s_ = n.dot(PSX_LIGHT)
        if (p - mh).length < 0.12:
            if base == "metal": return lit(C["ironl"] if s_ > 0.3 else C["iron"], n, ao, True, p)          # the flanges, bright edged
            return C["ink"] if abs((p - mh).z) < 0.005 else psx_kit(C, "iron", p, n, ao)                     # the head, a forge seam round it
        if (p - sc).length > 0.55: return None
        bo = Vector((hl.x, hl.y - 0.1, 0.87))
        r2 = math.hypot(p.x - bo.x, p.z - bo.z)
        if r2 < 0.047 and p.y < fy - 0.0118:   # the boss: a dark ring at its foot, a hot highlight up and to the left
            if r2 > 0.042: return C["ink"]
            if math.hypot(p.x - bo.x + 0.014, p.z - bo.z - 0.014) < 0.01: return C["ironl"]
            return lit(iron(n), n, ao, True, p)
        if r2 < 0.072 and p.y < fy:   # the flange: an ink rim, six rivets round it
            if r2 > 0.063: return C["ink"]
            r_ = psx_dot(p, [Vector((bo.x + 0.054 * math.cos(k * math.pi / 3), p.y, bo.z + 0.054 * math.sin(k * math.pi / 3))) for k in range(6)], C, 0.0055, m="iron")
            if r_ is not None: return r_
            return lit(C["irond"] if r2 < 0.047 else iron(n), n, ao, True, p)
        if abs(p.x - hl.x) < 0.024 and abs(p.z - 0.87) < 0.26 and p.y < fy + 0.004 and min(abs(p.z - 0.6), abs(p.z - 1.14)) > 0.02:   # the vertical strap, riveted
            if abs(p.x - hl.x) > 0.016: return C["ink"]
            r_ = psx_dot(p, [Vector((hl.x, p.y, 0.87 + k * 0.08)) for k in (-3, -2, 2, 3)], C, 0.0055, m="iron")
            if r_ is not None: return r_
            return lit(C["ironl"] if p.x < hl.x - 0.008 and s_ > -0.3 else iron(n), n, ao, True, p)
        for cq in CORNERS:   # the corner brackets: a rivet in each arm, a bright worn edge
            q = p - cq
            if abs(q.x) < 0.12 and abs(q.z) < 0.12 and p.y < fy + 0.004 and min(abs(p.z - 0.6), abs(p.z - 1.14)) > 0.02:
                sx, sz = (1 if cq.x > hl.x else -1), (1 if cq.z > 0.87 else -1)
                r_ = psx_dot(p, [cq - Vector((sx * 0.05, 0, 0)), cq - Vector((0, 0, sz * 0.05)), cq], C, 0.0055, m="iron")
                if r_ is not None: return r_
                if abs(q.x) > 0.008 and abs(q.z) > 0.008 and min(abs(q.x - sx * 0.0115), abs(q.z - sz * 0.0115)) < 0.003: return C["ink"]
                return lit(C["ironl"] if q.z * sz > 0.004 or q.x * sx > 0.004 else iron(n), n, ao, True, p)
        for bz in (0.6, 1.14):
            q = p - Vector((hl.x, hl.y - 0.105, bz))
            if abs(q.z) < 0.03 and abs(q.x) < 0.2:
                if abs(q.z) > 0.016 or abs(q.x) > 0.178: return C["ink"]
                r_ = psx_dot(p, [Vector((hl.x + k * 0.058, p.y, bz)) for k in range(-3, 4)], C, 0.0065, m="iron")
                if r_ is not None: return r_
                if q.z > 0.009 and s_ > -0.4: return lit(C["ironl"], n, ao, True, p)
                if _nz.noise(p * 28) > 0.5: return lit(C["rust"], n, ao, False, p)
                return lit(iron(n), n, ao, True, p)
        return psx_kit(C, "iron", p, n, ao)
    def haft(base, p, n, ao):   # the mace's haft: a leather grip bound round it, an iron collar under the head
        if base != "wood" or (p - hr).length > 0.45 or abs(p.x - hr.x) > 0.05: return None
        t = p.z - hr.z
        if 0.27 < t < 0.3: return lit(iron(n), n, ao, True, p)
        if -0.1 < t < 0.08:
            fr = (t * 45 + math.atan2(p.x - hr.x, p.y - hr.y) / (2 * math.pi)) % 1.0
            return C["ink"] if fr < 0.2 else lit(C["leatherl"] if fr > 0.75 else C["leather"], n, ao, p=p)
        return psx_kit(C, "wood", p, n, ao)
    def kit(base, p, n, ao):   # the dagger and the pouch
        s_ = n.dot(PSX_LIGHT)
        if (p - RD).length < 0.26 and base in ("leather", "wood", "brass") and segd(p, RD - rdd * 0.08, RD + rdd * 0.17)[0] < 0.03:
            if base == "brass": return C["ink"] if n.dot(rdd) ** 2 < 0.2 else (C["brassl"] if s_ > 0.2 else C["brass"])
            if base == "wood": return C["ink"] if abs((p - RD).dot(rdd) + 0.035) < 0.004 else psx_kit(C, "wood", p, n, ao)
            t = (p - RD).dot(rdd)
            return C["metall"] if t > 0.15 else (C["ink"] if abs(t - 0.05) < 0.005 else lit(C["leatherl"] if s_ > 0.4 else C["leather"], n, ao, p=p))
        if base == "leather" and (p - PO).length < 0.1:
            q = p - PO; ca, sa = math.cos(0.12), math.sin(0.12); q = Vector((q.x * ca - q.z * sa, q.y, q.x * sa + q.z * ca))
            if q.z < -0.038 or abs(q.y) > 0.046: return C["ink"]
            if abs(q.z - 0.012) < 0.004: return C["ink"]
            if abs(q.y) < 0.007 and abs(q.z) < 0.008: return C["brassl"]
            return lit(C["leatherl"] if q.z > 0.012 else C["leather"], n, ao, p=p)
        return None
    def chest(base, p, n, ao):   # the breastplate over the tunic: a ridge, a rolled neck edge, rivets, two lames
        if base != "tunic": return None
        x, y, z = p
        side_, along, ad = psx_arm(p)
        if y > -0.05 or ad < 0.075 and abs(x) > 0.13: return None
        top_ = 1.38 - 3.0 * x * x
        if abs(x) > 0.15 or not (1.03 <= z < top_): return None
        ed = min(z - 1.03, top_ - z, 0.15 - abs(x))
        if ed < 0.008: return C["ink"]
        r_ = psx_dot(p, [Vector((sx * 0.12, y, rz)) for sx in (-1, 1) for rz in (1.1, 1.22)], C, 0.0065)
        if r_ is not None: return r_
        if 0.15 - abs(x) < 0.03 and abs(z - 1.2) < 0.014:   # buckled side straps
            if abs(z - 1.2) > 0.01: return C["ink"]
            return C["brassl"] if 0.15 - abs(x) > 0.02 else lit(C["leather"], n, ao, p=p)
        for L_ in (1.12, 1.07):
            if abs(z - L_) < 0.004: return C["ink"]
        dd = math.hypot(x + 0.06, z - 1.25)   # a dent below the right collarbone
        if dd < 0.02: return lit(C["irond"] if z > 1.25 else C["ironl"], n, ao, True, p)
        if _nz.noise(p * 22 + Vector((9, 9, 9))) > 0.56: return lit(C["rust"] if _nz.noise(p * 60) > 0 else C["rustd"], n, ao, False, p)
        cc = C["ironl"] if (ed < 0.016 and z > 1.28) or abs(x) < 0.006 else iron(n)
        return lit(cc, n, ao, True, p)
    gen = generic_detail(C, coat_o, patch=None)
    PAINT = ww1_paint(C, extra=chain_paint(helm, board, haft, kit, fittings, chest, gen, lambda b, p, n, ao: coat(C, b, p, n, ao)))
def standard():
    # Standard-bearer (the generic banner and lamp: Banner Carrier, Lamp Keeper): a tall pole held upright, its pennant
    # in the seat colour (Accent), a lantern hung from the crossbar, a brass finial; a steel helmet over a blank mannequin
    # face and a knee-length greatcoat. Painted PSX look (2026-11-10): ww1_paint for the tunic, webbing, breeches,
    # puttees, boots and gloves; the greatcoat skirt draped (Coat); the lantern's lit panes and frame, the pole's grain
    # and brass painted. Solid only for the silhouette: Helmet (the steel helmet), Weapon (pole, lantern), Accent.
    # Detail pass (2026-11-10): the lantern's corner posts, peaked cap and bale, brass caps on the crossbar's end and two
    # cord tassels under the finial (Weapon); an oil flask on the left hip, a blanket roll across the small of the back
    # (Hip); the pole's brass ferrules, leather grip
    # wraps and iron shoe, the lantern's sooty cap and hanger chain painted; a whistle on its lanyard, generic_detail's coat
    # pockets, half-belt, patch and mud, shoulder straps, a sleeve patch, wound stripes and the helmet's lugs and dent.
    global BODY_BUDGET, TEX_SIZES, PAINT, HEAD_SEGS, HEAD_RINGS
    BODY_BUDGET = 820; TEX_SIZES = {"Body": 1024, "Coat": 1024, "Helmet": 512, "Weapon": 512, "Hip": 512}; HEAD_SEGS, HEAD_RINGS = 12, 9
    from mathutils import noise as _nz
    def pose(r):
        # (2026-11-12, dynamic) striding out, chest up, looking back to the men behind
        legs(r, L=(0.12, 0.2, 25), R=(-0.13, -0.24, 5), heel={"L": 0.06})
        human.reach(r, "R", P(-0.24, -0.02, 1.08), P(-0.15, -0.2, 1.02))
        human.reach(r, "L", P(0.12, -0.18, 1.2), P(-0.1, -0.22, 1.36))
    global TWIST, LOOK; TWIST, LOOK = 8, 30
    hands, hp, top = human_body(pose, dress=WW1_DRESS, head="mannequin", mitts="leather", shape="male-young-averagemuscle-minweight")
    ww1_uniform(bands=False); toeless_feet()
    coat = psx_greatcoat(); coat_o = MODULES["Coat"][0]
    hb = bpy.data.objects["human"]
    module("Helmet"); helm = psx_brodie(hp, top); hc = Vector((hp.x, hp.y - 0.008, top.z - 0.075))
    module("Hip")
    best = None   # the oil flask on the left hip, outside the coat
    for ob in (hb, coat_o):
        ok, at, *_ = ob.ray_cast(Vector((1.0, -0.01, 0.87)), Vector((-1, 0, 0)))
        if ok and (best is None or at.x > best.x): best = at
    FL = (best if best is not None else Vector((0.2, -0.01, 0.87))) + Vector((0.033, 0, 0))
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.03, depth=0.1, location=tuple(FL)); add(bpy.context.object, "metal")
    bar(FL + Vector((0, 0, 0.05)), FL + Vector((0, 0, 0.072)), 0.011, "wood", sides=4)   # its stopper
    ok, bk, *_ = hb.ray_cast(Vector((0, 1.0, 1.06)), Vector((0, -1, 0)))   # a blanket roll strapped across the small of the back
    BR = (bk if ok else Vector((0, 0.12, 1.06))) + Vector((0, 0.036, 0))
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.036, depth=0.3, location=tuple(BR), rotation=(0, math.pi / 2, 0)); add(bpy.context.object, "rags")
    module("Weapon")
    x, y = FISTS["R"][0].x, FISTS["R"][0].y
    base, tip = Vector((x, y, 0.05 + GROUND)), Vector((x, y, 2.0))   # its shoe on the ground the stance stands on
    bar(base, tip, 0.017, "wood")
    sphere(tuple(tip + Vector((0, 0, 0.03))), 0.035, "brass", seg=8, rings=5)
    bar(tip + Vector((0, 0, 0.03)), tip + Vector((0, 0, 0.15)), 0.01, "brass", sides=4)
    # the crossbar and pennant hang outward from the bearer's right (2026-11-12): over the body they hid the head from
    # the front; the pennant is a swallow-tailed cloth in slow waves, so its baked shading shows folds
    bar(tip - Vector((0, 0, 0.05)), tip - Vector((0.42, 0, 0.05)), 0.008, "wood", sides=4)
    me = bpy.data.meshes.new("pennant"); zt, zb, NU, NV = tip.z - 0.05, tip.z - 0.65, 6, 6
    def pen(i, j):   # i along the crossbar from the pole, j down the cloth
        u, v = i / NU, j / NV; low = zb + 0.15 * (1 - abs(2 * u - 1))
        return (x - 0.42 * u, y + 0.045 * v * math.sin(u * 7.5 + v * 2.0), zt + (low - zt) * v)
    me.from_pydata([pen(i, j) for j in range(NV + 1) for i in range(NU + 1)], [],
                   [(j * (NU + 1) + i, j * (NU + 1) + i + 1, (j + 1) * (NU + 1) + i + 1, (j + 1) * (NU + 1) + i) for j in range(NV) for i in range(NU)])
    for f in me.polygons: f.use_smooth = True
    o = bpy.data.objects.new("pennant", me); scn.collection.objects.link(o)
    o.modifiers.new("sol", "SOLIDIFY").thickness = 0.012; add(o, "accentcloth")
    L = tip - Vector((0.42, 0, 0)); lc = L - Vector((0, 0, 0.27))
    bar(L - Vector((0, 0, 0.05)), L - Vector((0, 0, 0.2)), 0.004, "metal", sides=3)
    box(tuple(lc), (0.07, 0.07, 0.1), "glow")
    box(tuple(L - Vector((0, 0, 0.21))), (0.09, 0.09, 0.02), "iron"); box(tuple(L - Vector((0, 0, 0.33))), (0.09, 0.09, 0.02), "iron")
    # detail pass (2026-11-10): corner posts, a peaked cap, a brass cap on the crossbar's end, two tassels under the finial
    for sx in (-1, 1):
        for sy in (-1, 1): bar(lc + Vector((sx * 0.038, sy * 0.038, -0.055)), lc + Vector((sx * 0.038, sy * 0.038, 0.055)), 0.006, "iron", sides=3)
    bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.058, radius2=0.012, depth=0.045, location=tuple(L - Vector((0, 0, 0.178))), rotation=(0, 0, math.pi / 4))
    add(bpy.context.object, "iron")
    sphere(tuple(L - Vector((0, 0, 0.05))), 0.014, "brass", seg=6, rings=4)
    TAS = [tip + Vector((sx * 0.026, -0.012, -0.02)) for sx in (-1, 1)]
    for t0 in TAS:
        t1 = t0 + Vector((0.006 * (1 if t0.x > x else -1), 0, -0.13)); bar(t0, t1, 0.0045, "rope", sides=3)
        bar(t1, t1 - Vector((0, 0, 0.04)), 0.012, "rope", sides=5)
    module("Body")
    C = generic_palette(glowd="a07028", glowl="fff0b0", ochre="8a6a2a", pewter="6e706a", pewterl="9a9c94", soot="1e1c1a")
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    gen = generic_detail(C, coat_o, patch=("L", "disc", "ochre"), stripes="R", hc=hc)
    def lantern(base, p, n, ao):
        s_ = n.dot(PSX_LIGHT)
        if base == "glow":   # lit panes behind an iron frame and a cross bar
            q = p - lc; u = q.x if abs(n.x) < 0.5 else q.y
            if abs(u) > 0.028 or abs(q.z) < 0.004: return C["ink"]
            return C["glowl"] if abs(u) < 0.012 and q.z > 0 else (C["glow"] if q.z > -0.03 else C["glowd"])
        if base == "rope":   # the tassels: gilt cord, a bound head, frayed ends
            t1 = min(TAS, key=lambda t0: (p - t0).length)
            if p.z < t1.z - 0.16: return C["giltd"] if (math.atan2(p.x - t1.x, p.y - t1.y) * 4) % 1.0 < 0.35 else C["gilt"]
            if p.z < t1.z - 0.135: return C["ink"] if abs(p.z - (t1.z - 0.145)) < 0.005 else (C["giltl"] if s_ > 0.2 else C["gilt"])
            return C["giltl"] if s_ > 0.4 else C["gilt"]
        if (p - lc).length < 0.2 and base in ("iron", "brass"):   # the lantern's frame and cap: sooty above, rivets at the plate corners
            q = p - lc
            if base == "brass": return C["brassl"] if s_ > 0.3 else C["brass"]
            if q.z > 0.075: return lit(C["soot"] if _nz.noise(p * 40) > -0.2 else C["irond"], n, ao, True, p)
            if abs(abs(q.z) - 0.06) < 0.012:
                r_ = psx_dot(p, [lc + Vector((sx * 0.038, sy * 0.038, q.z)) for sx in (-1, 1) for sy in (-1, 1)], C, 0.006, m="brass")
                if r_ is not None: return r_
                return C["ink"] if abs(abs(q.z) - 0.06) > 0.009 else lit(C["ironl"] if s_ > 0.2 else C["iron"], n, ao, True, p)
            return lit(C["ironl"] if s_ > 0.4 else C["irond"], n, ao, True, p)
        if base == "rags":   # the blanket roll: rolled ends, two buckled straps, a grey stripe woven in
            q = p - BR
            if abs(n.x) > 0.6: return C["ink"] if (math.hypot(q.y, q.z) * 150) % 1.0 < 0.3 else lit(C["rags"], n, ao, p=p)
            if abs(abs(q.x) - 0.09) < 0.013:
                if abs(abs(q.x) - 0.09) > 0.009: return C["ink"]
                return C["brassl"] if q.y > 0.02 and abs(q.z) < 0.012 else lit(C["leather"], n, ao, p=p)
            if abs(abs(q.x) - 0.125) < 0.006: return lit(C["ragsd"], n, ao, p=p)
            return lit(C["ragsd"] if math.sin(q.x * 140 + _nz.noise(p * 20)) > 0.75 else C["rags"], n, ao, grime=0.2, p=p)
        if base == "metal" and (p - FL).length < 0.09:   # the oil flask: pewter, a strap round it, a stamped band
            q = p - FL
            if abs(q.z) < 0.008: return C["ink"] if abs(q.z) > 0.005 else lit(C["leather"], n, ao, p=p)
            if abs(q.z - 0.042) < 0.004 or abs(q.z + 0.046) < 0.004: return C["ink"]
            return lit(C["pewterl"] if s_ > 0.45 else C["pewter"], n, ao, True, p)
        if base == "wood" and (p - FL).length < 0.12: return lit(C["wood"], n, ao, p=p)
        if base == "metal" and (p - L).length < 0.25:   # the hanger: a chain of links
            return C["ink"] if (p.z * 70) % 1.0 < 0.3 else lit(C["metall"], n, ao, True, p)
        if base == "wood" and abs(p.x - x) < 0.03 and abs(p.y - y) < 0.03:   # the pole: an iron shoe, brass ferrules, leather grips where the hands hold it
            z = p.z
            if z < 0.14 + GROUND: return lit(C["ironl"] if s_ > 0.2 else C["iron"], n, ao, True, p)
            if abs(z - 0.14 - GROUND) < 0.012 or abs(z - (tip.z - 0.075)) < 0.014: return C["ink"] if abs(z - 0.14 - GROUND) > 0.009 and z < 1 else (C["brassl"] if s_ > 0.2 else C["brass"])
            for hz in (FISTS["R"][0].z, FISTS["L"][0].z):
                if abs(z - hz) < 0.13:   # wider than the fist, so the binding shows above and below it
                    fr = (z * 50 + math.atan2(p.x - x, p.y - y) / (2 * math.pi)) % 1.0
                    return C["ink"] if fr < 0.18 else lit(C["leatherl"] if fr > 0.7 else C["leather"], n, ao, p=p)
            return psx_kit(C, "wood", p, n, ao)
        if base == "wood" and abs(p.z - (tip.z - 0.05)) < 0.03:   # the crossbar: grain, a brass band at the pole
            return C["brass"] if abs(p.x - x) < 0.05 else psx_kit(C, "wood", p, n, ao)
        if base in ("brass", "iron", "metal", "wood"): return psx_kit(C, base, p, n, ao)
        return None
    def whistle(base, p, n, ao):   # a whistle on a lanyard, from the left shoulder strap to the left breast pocket
        if base != "tunic" or p.y > 0: return None
        dd, t = segd(Vector((p.x, p.z, 0)), Vector((0.12, 1.42, 0)), Vector((0.07, 1.27, 0)))
        if dd < 0.006: return lit(C["pale"], n, ao, p=p)
        q = Vector((p.x - 0.068, p.z - 1.255))
        if abs(q.x) < 0.012 and abs(q.y) < 0.022: return C["ink"] if abs(q.x) > 0.008 or abs(q.y) > 0.018 else (C["brassl"] if q.y > 0 else C["brass"])
        return None
    PAINT = ww1_paint(C, extra=chain_paint(lambda b, p, n, ao: plain_face(C, b, p, n, ao), gen, lambda b, p, n, ao: helm(C, b, p, n, ao),
                                           lambda b, p, n, ao: coat(C, b, p, n, ao), lantern, whistle))

def robe_and_tabard(rnd):
    # long robe with a torn hem
    robe = cloth_cone(0, 0, 0.98, 0.12, 0.165, 0.21, "robe", sy=0.8, ragged=0.1, rnd=rnd, tris=150, thick=0.012)
    # rope belt, knot and rosary ending in a small cross
    bpy.ops.mesh.primitive_torus_add(major_radius=0.165, minor_radius=0.016, major_segments=20, minor_segments=4, location=(0, 0, 0.98))
    t = bpy.context.object; t.scale = (1, 0.78, 1); add(t, "rope")
    chain([(0.07, -0.135, 0.97), (0.08, -0.15, 0.8)], [0.014, 0.012], "rope", subdiv=0)
    for i in range(6): sphere((-0.06 + i*0.004, -0.14 - i*0.006, 0.95 - i*0.04), 0.012, "bone", seg=6, rings=4)
    box((-0.036, -0.18, 0.67), (0.012, 0.012, 0.07), "bone"); box((-0.036, -0.18, 0.685), (0.045, 0.012, 0.012), "bone")
    # tabard down the front, ragged at the bottom, with a bone cross
    y0, y1 = -0.135, -0.2
    cloth_panel([(-0.1, y0, 1.38), (0.1, y0, 1.38)], 0.9, "accent", extra=[robe], ragged=0.08, rnd=rnd, tris=16, thick=0.01)
    box((0, -0.19, 1.05), (0.045, 0.016, 0.34), "bone"); box((0, -0.186, 1.15), (0.17, 0.016, 0.045), "bone")

def ww1_uniform(tunic="tunic", band="webbing", bands=True):
    # The WWI service dress (the Trench Pilgrim, then the Principality, 2026-11-03), on a body dressed with the tunic,
    # breeches, puttee and boots materials: loose wool (breeches ballooning at the sides of the thigh, a tunic a size
    # too big), the tunic's skirt below the belt and a pale band at the top of each puttee. Returns surf(x, z, front,
    # out): a point on the body's front (or back) at (x, z), a little proud of it, for kit laid on the uniform.
    human_ = bpy.data.objects["human"]
    for v in human_.data.vertices:   # loose wool: breeches ballooning at the thigh, a tunic a size too big
        z = v.co.z
        if 0.45 < z < 0.86: v.co += v.normal * 0.03 * math.sin(math.pi * (z - 0.45) / 0.41) * abs(v.normal.x) ** 1.5   # out at the sides, low on the thigh
        elif 0.98 <= z < 1.42: v.co += v.normal * 0.012
    def surf(x, z, front=True, out=0.012):   # a point on the body's front (or back) at (x, z), a little proud of it
        d_ = 1 if front else -1
        ok, loc, *_ = human_.ray_cast(Vector((x, -1.0 * d_, z)), Vector((0, d_, 0)))
        return (loc if ok else Vector((x, -0.15 * d_, z))) + Vector((0, -out * d_, 0))
    # the tunic's skirt below the belt, hanging over the breeches
    cloth_cone(0, 0, 1.0, 0.82, 0.15, 0.165, tunic, sy=0.8, tris=50, thick=0.01, rows=4)
    # a pale band at the top of each puttee (bands=False: a kneeling figure, whose shins are not upright)
    for x in ((-0.1, 0.1) if bands else ()):   # each band found on its own leg, wherever the pose put it
        f_, b_ = human_.ray_cast(Vector((x, -1, 0.42)), Vector((0, 1, 0))), human_.ray_cast(Vector((x, 1, 0.42)), Vector((0, -1, 0)))
        y_ = (f_[1].y + b_[1].y) / 2 if f_[0] and b_[0] else 0.01
        o_, i_ = human_.ray_cast(Vector((x * 6, y_, 0.42)), Vector((-x / abs(x), 0, 0))), human_.ray_cast(Vector((0, y_, 0.42)), Vector((x / abs(x), 0, 0)))
        cx_ = (o_[1].x + i_[1].x) / 2 if o_[0] and i_[0] else x
        r_ = max(abs(o_[1].x - cx_) if o_[0] else 0.05, (b_[1].y - f_[1].y) / 2 if f_[0] and b_[0] else 0.05) + 0.006
        bpy.ops.mesh.primitive_torus_add(major_radius=r_, minor_radius=0.011, major_segments=8, minor_segments=3, location=(cx_, y_, 0.42))
        add(bpy.context.object, band)
    return surf
def boots(m="leather", top=0.15):
    # Laced ankle boots over each posed foot (the Lieutenant, owner 2026-11-03: "add boots", then "add more detail"):
    # one smooth boot lofted heel to toe along the foot's own direction (a shaft round the ankle, the instep sloping
    # down to a rounded toe cap), on a welted sole with a heel block, laces across the instep and a seam round the toe
    # cap; the shaft hugs the ankle. In their own node (Boots), out of the body's decimation.
    import bmesh as _bm
    hb = bpy.data.objects["human"]; prev = CUR; module("Boots")
    # sections heel (u 0) to toe (u 1): (u, width, height above the sole); arcs over the foot
    SEC = [(0.0, 0.66, top), (0.1, 0.88, top), (0.28, 0.94, top - 0.012), (0.42, 0.96, 0.08), (0.58, 0.96, 0.064),
           (0.74, 0.92, 0.054), (0.88, 0.78, 0.045), (1.0, 0.36, 0.032)]   # owner: trim, not clown shoes
    K, SOLE = 8, 0.02
    for sx in (-1, 1):
        fp = [v.co for v in hb.data.vertices if v.co.z < 0.05 and v.co.x * sx > 0.02]
        if not fp: continue
        heel = max(fp, key=lambda v: v.y); toe = min(fp, key=lambda v: v.y)
        d = Vector((toe.x - heel.x, toe.y - heel.y, 0)); L = d.length * 0.92; d.normalize(); side = Vector((-d.y, d.x, 0))
        H = Vector((heel.x, heel.y, 0)) - d * 0.004
        W = max(abs((v - H).dot(side)) for v in fp) * 2 * 0.9
        sh_ = H + d * (L * 0.16)
        # the leg's own centre where it enters the boot: the boot is moved so its shaft sits square under it
        g = Vector((sh_.x, sh_.y, top - 0.01)); hits = {}
        for nm, dd in (("x+", Vector((1, 0, 0))), ("x-", Vector((-1, 0, 0))), ("y+", Vector((0, 1, 0))), ("y-", Vector((0, -1, 0)))):
            ok_, at_, *_ = hb.ray_cast(g + dd * 0.12, -dd)
            if ok_: hits[nm] = at_
        if len(hits) == 4:
            lc = Vector(((hits["x+"].x + hits["x-"].x) / 2, (hits["y+"].y + hits["y-"].y) / 2, 0))
            H = H + (lc - Vector((sh_.x, sh_.y, 0))); sh_ = H + d * (L * 0.16)   # the ankle, found by rays at the shaft's top and below it: the shaft hugs it
        rs = []
        for z_ in (top - 0.03, top):
            for dd in (side, -side, d, -d):
                ok_, at_, *_ = hb.ray_cast(Vector((sh_.x, sh_.y, z_)) + dd * 0.1, -dd)
                if ok_: rs.append(abs((at_ - Vector((sh_.x, sh_.y, z_))).dot(dd)))
        ra = min(max(rs) if rs else W * 0.32, W * 0.36) + 0.008
        sec = [(u, min(w, 2 * ra / W) if u < 0.3 else w, h) for u, w, h in SEC]
        verts, faces = [], []
        for u, w, h in sec:
            c = H + d * (u * L); ex = 0.15 if u < 0.3 else 0.8   # the shaft's sides rise straight to its top
            for k in range(K + 1):
                a_ = math.pi * k / K
                verts.append(tuple(c + side * (math.cos(a_) * W * w / 2) + Vector((0, 0, SOLE + (h - SOLE) * math.sin(a_) ** ex))))
        for j in range(len(sec) - 1):
            for k in range(K):
                faces.append((j * (K + 1) + k, j * (K + 1) + k + 1, (j + 1) * (K + 1) + k + 1, (j + 1) * (K + 1) + k))
        for j in (0, len(sec) - 1):   # close heel and toe
            faces.append(tuple(j * (K + 1) + k for k in range(K + 1)))
        me = bpy.data.meshes.new("boot"); me.from_pydata(verts, [], faces)
        bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
        for f in me.polygons: f.use_smooth = True
        o = bpy.data.objects.new("boot", me); scn.collection.objects.link(o); add(o, m)
        # the welted sole, a little proud of the upper all round, and a heel block
        out = [H + d * (u * L) + side * (W * w / 2 + 0.003) for u, w, h in sec] + [H + d * (L + 0.003)] +               [H + d * (u * L) - side * (W * w / 2 + 0.003) for u, w, h in reversed(sec)] + [H - d * 0.003]
        sm = bpy.data.meshes.new("sole"); sm.from_pydata([tuple(q + Vector((0, 0, SOLE))) for q in out], [], [list(range(len(out)))])
        so = bpy.data.objects.new("sole", sm); scn.collection.objects.link(so); sl = so.modifiers.new("sol", "SOLIDIFY"); sl.thickness = SOLE; sl.offset = 1.0 if sm.polygons[0].normal.z < 0 else -1.0
        add(so, "dark")
        box(tuple(H + d * (L * 0.12) + Vector((0, 0, 0.006))), (W * 0.7, L * 0.22, 0.012), "dark", rot=(0, 0, math.atan2(d.y, d.x) + math.pi / 2))
        def top_at(u, k):   # a point on the upper at section position u (interpolated) and arc step k
            for (u0, w0, h0), (u1, w1, h1) in zip(sec, sec[1:]):
                if u0 <= u <= u1:
                    t = (u - u0) / (u1 - u0); w, h = w0 + (w1 - w0) * t, h0 + (h1 - h0) * t; break
            a_ = math.pi * k
            return H + d * (u * L) + side * (math.cos(a_) * W * w / 2) + Vector((0, 0, SOLE + (h - SOLE) * math.sin(a_) ** 0.8 + 0.004))
        for u in (0.3, 0.38, 0.46):   # laces criss-crossed up the instep, eyelets at the ends
            l_, r_ = top_at(u, 0.36), top_at(u + 0.06, 0.64)
            bar(l_, r_, 0.004, "dark", sides=3); bar(top_at(u, 0.64), top_at(u + 0.06, 0.36), 0.004, "dark", sides=3)
        seam = [top_at(0.76, k) for k in (0.05, 0.25, 0.5, 0.75, 0.95)]
        for a2, b2 in zip(seam, seam[1:]): bar(a2, b2, 0.0035, "dark", sides=3)   # the toe cap's seam
    # the body's own feet, hidden in the boots, would poke through them at the heel and toe: removed
    bm = _bm.new(); bm.from_mesh(hb.data)
    _bm.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z < top - 0.01], context='FACES')
    bm.to_mesh(hb.data); bm.free()
    module(prev)
def ww1_webbing(surf):
    # belt webbing on the WWI uniform: belt, braces over the shoulders, four ammunition pouches, breast pocket flaps,
    # buttons and a bayonet scabbard on the left hip
    human_ = bpy.data.objects["human"]
    fr_, bk_ = surf(0, 1.0), surf(0, 1.0, front=False)
    ok, lx, *_ = human_.ray_cast(Vector((1, 0, 1.0)), Vector((-1, 0, 0)))
    rx = (lx.x if ok else 0.17) + 0.026; ry = (bk_.y - fr_.y) / 2 + 0.014
    bpy.ops.mesh.primitive_torus_add(major_radius=1, minor_radius=0.016, major_segments=12, minor_segments=3, location=(0, (fr_.y + bk_.y) / 2, 1.0))
    o = bpy.context.object
    for v in o.data.vertices:   # the ring stretched round the waist, the strap's own thickness kept
        k = Vector((v.co.x, v.co.y, 0)); n = k.normalized(); v.co = Vector((n.x * rx, n.y * ry, v.co.z)) + (k - n)
    add(o, "webbing")
    for x in (-0.13, -0.065, 0.065, 0.13):
        box(tuple(surf(x, 0.985, out=0.03)), (0.05, 0.035, 0.06), "webbing")
    for x in (-0.09, 0.09):   # braces up the chest, over the shoulder and down the back
        ok, sh_, *_ = human_.ray_cast(Vector((x * 1.25, -0.01, 2.0)), Vector((0, 0, -1)))
        sh_ = (sh_ if ok else Vector((x * 1.25, -0.01, 1.45))) + Vector((0, 0, 0.014))
        bar(surf(x, 1.01, out=0.02), surf(x * 1.1, 1.36, out=0.016), 0.011, "webbing", sides=4)
        bar(surf(x * 1.1, 1.36, out=0.016), sh_, 0.011, "webbing", sides=4)
        bar(sh_, surf(x * 1.1, 1.36, front=False, out=0.016), 0.011, "webbing", sides=4)
        bar(surf(x * 1.1, 1.36, front=False, out=0.016), surf(x, 1.01, front=False, out=0.02), 0.011, "webbing", sides=4)
        box(tuple(surf(x * 0.85, 1.29, out=0.01)), (0.07, 0.012, 0.028), "tunic")   # breast pocket flap
    for z in (1.31, 1.21, 1.11):
        box(tuple(surf(0, z, out=0.008)), (0.016, 0.01, 0.016), "brass")
    bar(Vector((0.17, 0.05, 0.97)), Vector((0.19, 0.1, 0.68)), 0.016, "leather", sides=4)   # bayonet scabbard

# ---- the painted PSX look, shared (2026-11-10, after the Combat Engineer, which keeps its own copy) ----
# The owner wants every figure as a PSX / PS2-era figure (Silent Hill 3, Shenmue): a smooth low-poly body with the
# clothes, straps, buttons, plates, creases and grime painted texel by texel (PAINT), with dark outlines and hard
# shading bands; solid shapes only where the silhouette needs them.
PSX_LIGHT = Vector((-0.35, -0.55, 0.76)).normalized()
def psx_palette(**kw):   # hex colours, lifted a little: the game's light is dim
    return {k: Vector(tuple(min(1.0, int(h[i:i + 2], 16) / 255 * 1.25) for i in (0, 2, 4))) for k, h in kw.items()}
def segd(p, a, b):   # distance from p to segment ab, and how far along it (0..1)
    ab = b - a; t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared)); return (p - (a + ab * t)).length, t
def psx_lit(c, n, ao, metal=False, grime=0.0, p=None, mud=None):   # three hard light bands, a hot metal glint, mottling, grime
    from mathutils import noise as _nz
    s = n.dot(PSX_LIGHT)
    k = 1.2 if s > 0.62 else (1.0 if s > 0.0 else 0.74)
    if metal and s > 0.86: k = 1.55
    k *= 0.7 if ao < 0.5 else (0.86 if ao < 0.75 else 1.0)
    if p is not None:
        k *= 1.0 + 0.04 * _nz.noise(p * 34.0) + 0.035 * _nz.noise(p * 130.0) + 0.05 * _nz.noise(p * 7.0)   # grain and broad stains (2026-11-12, the 1024 px bodies show them)
        if grime > 0 and mud is not None and _nz.noise(p * 9.0 + Vector((5, 5, 5))) > 0.5 - grime: c = c.lerp(mud, 0.55)
    return Vector([min(1.0, v * k) for v in c])
def psx_arm(p):   # (side, distance along the arm 0 shoulder .. 1 elbow .. 2 wrist, distance to its axis) of the nearer arm
    best = None
    for s in ("L", "R"):
        wr = FISTS[s][0] - FISTS[s][1] * 0.045 if s in FISTS else JOINTS[f"wrist.{s}"]
        d1, t1 = segd(p, JOINTS[f"upperarm01.{s}"], JOINTS[f"lowerarm01.{s}"]); d2, t2 = segd(p, JOINTS[f"lowerarm01.{s}"], wr)
        d, t = (d1, t1) if d1 < d2 else (d2, 1 + t2)
        if best is None or d < best[2]: best = (s, t, d)
    return best
def psx_dot(p, pts, C, r=0.0075, m="brass"):   # a rivet or button: ink rim, light top-left
    for q in pts:
        e = p - q; dd = e.length
        if dd < r: return C[m + "l"] if (e.z > 0.002 and e.x < 0) else C[m]
        if dd < r + 0.004: return C["ink"]
    return None
def toeless_feet(m="boots", foot=None):
    # each foot swapped for its convex hull, a toeless boot shape (the boots themselves are painted on). foot(co, side)
    # picks a foot's vertices for a pose whose feet are not flat on the floor (the kneeling Blind Marksman)
    import bmesh as _bm
    human_ = bpy.data.objects["human"]
    if foot is None: foot = lambda co, sx: co.z < JOINTS["foot.L" if sx > 0 else "foot.R"].z + 0.02 and co.x * sx > 0   # below the ankle (0.1 standing; higher in a legs() stance or on its toes)
    for sx in (1, -1):
        bm = _bm.new()
        for v in human_.data.vertices:
            if foot(v.co, sx): bm.verts.new(v.co.copy())
        r_ = _bm.ops.convex_hull(bm, input=bm.verts)
        _bm.ops.delete(bm, geom=[g for g in r_["geom_interior"] if isinstance(g, _bm.types.BMVert)], context='VERTS')
        _bm.ops.dissolve_limit(bm, angle_limit=math.radians(8), verts=bm.verts, edges=bm.edges)
        me = bpy.data.meshes.new("boot"); bm.to_mesh(me); bm.free()
        for f in me.polygons: f.use_smooth = True
        o = bpy.data.objects.new("boot", me); scn.collection.objects.link(o); add(o, m)
    bm = _bm.new(); bm.from_mesh(human_.data)
    _bm.ops.delete(bm, geom=[f for f in bm.faces if all(foot(v.co + Vector((0, 0, 0.005)), 1) or foot(v.co + Vector((0, 0, 0.005)), -1) for v in f.verts)], context='FACES')
    bm.to_mesh(human_.data); bm.free()
# colours for the common kit beyond WW1's (the Pilgrims' painted figures, 2026-11-10)
KIT = dict(rope="7e6c48", roped="45391f", gilt="9a7a32", giltd="5e4a1a", giltl="d0b060", boned="7e735e", bonel="d8ccb0",
           blood="5e140d", bloodd="3a0c08", rust="6a4630", rustd="452a1a", rustl="8a5c3a", stone="6e685c", stoned="47423a",
           stonel="8e8878", charge="8a1812", charged="560e0a", chargel="b0281e", mannequin="cfc4b0", mannequind="9a9282",
           parchment="d4c49a", parchmentd="a89870", glow="e0b050")
def psx_blood(C, p, dense=0.0):   # spatters of old blood, thicker with dense (None: clean here)
    from mathutils import noise as _nz
    if _nz.noise(p * 13) > 0.66 - dense: return C["bloodd"] if _nz.noise(p * 40) > 0.3 else C["blood"]
    if _nz.noise(p * 70 + Vector((4, 4, 4))) > 0.72 - dense * 0.5: return C["blood"]
    return None
def hem_line(o, cx=0.0, cy=0.0, bins=48):   # a draped robe's ragged hem: hem(p) -> the hem's height below p, by angle round (cx, cy)
    lo = [9.0] * bins
    for v in o.data.vertices:
        b = int((math.atan2(v.co.x - cx, -(v.co.y - cy)) / (2 * math.pi) + 0.5) * bins) % bins; lo[b] = min(lo[b], v.co.z)
    for _ in range(bins):   # an empty bin (between vertices, or a slit) takes its neighbour's
        lo = [l if l < 9 else min(lo[i - 1], lo[(i + 1) % bins]) for i, l in enumerate(lo)]
    def hem(p):
        f = (math.atan2(p.x - cx, -(p.y - cy)) / (2 * math.pi) + 0.5) * bins - 0.5; i = math.floor(f); t = f - i
        return lo[i % bins] * (1 - t) + lo[(i + 1) % bins] * t
    return hem
def psx_robe(C, k, p, n, ao, hem, blood=0.0, step=24.0, cx=0.0, cy=0.0):
    # a long robe or skirt (colours k, k+"d", k+"l"): long folds round (cx, cy), old blood thickening to the hem, mud
    # caked along it and an ink line at the ragged edge
    from mathutils import noise as _nz
    a = math.degrees(math.atan2(p.x - cx, -(p.y - cy))); h = p.z - hem(p)
    if h < 0.007: return C["ink"]
    if h < 0.03 + 0.02 * _nz.noise(Vector((a * 0.2, 0, 0))): return psx_lit(C[k + "d"].lerp(C["mud"], 0.6), n, ao)
    b = psx_blood(C, p, blood * max(0.0, 1 - h / 0.4))
    if b is not None: return b
    f = (a / step + _nz.noise(Vector((a * 0.03, 0, p.z * 2))) * 0.3) % 1.0
    c = C[k + "d"] if f < 0.12 else (C[k + "l"] if f < 0.2 and n.dot(PSX_LIGHT) > 0.2 else C[k])
    return psx_lit(c, n, ao, grime=0.45 * max(0.0, 1 - h / 0.25), p=p, mud=C["mud"])
def psx_kit(C, base, p, n, ao):
    # the common solid kit painted: wood grain, iron with rust and a glint, brass and gilt, bone, twisted rope, leather;
    # None: not one of these
    from mathutils import noise as _nz
    s = n.dot(PSX_LIGHT)
    def lit(c, metal=False, grime=0.0): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    if base == "wood":
        g = math.sin(_nz.noise(p * Vector((14, 14, 3))) * 7.0)
        return lit(C["woodd"] if g > 0.9 else (C["woodl"] if s > 0.62 else C["wood"]), grime=0.1)
    if base in ("iron", "metal"):
        if _nz.noise(p * 30) > 0.5: return lit(C["rust"] if _nz.noise(p * 80) > 0 else C["rustd"])
        return lit(C["ironl"] if s > 0.7 else (C[base] if s > -0.3 else C["irond"]), metal=True)
    if base in ("brass", "gilt"):
        return lit(C[base + "l"] if s > 0.5 else (C[base] if s > -0.2 else C["giltd"]), metal=True)
    if base == "bone": return lit(C["bonel"] if s > 0.5 else (C["bone"] if s > -0.2 else C["boned"]), grime=0.2)
    if base == "rope": return C["roped"] if ((p.x + p.y) * 60 + p.z * 90) % 1.0 < 0.3 else lit(C["rope"])
    if base == "leather": return lit(C["leatherl"] if s > 0.6 else C["leather"], grime=0.15)
    if base == "dark": return C["ink"]
    return None
def ww1_painted_mask(glow=False):
    # The WWI gas mask on the canvas hood (the Yeoman, the Shock Trooper, the Heretic Trooper): the face piece painted on
    # the masked head (moved into its own Helmet node), and its fittings solid (2026-12-21, the owner: "make the gas masks
    # look better"): two smoked lenses deep in iron rims, a moulded snout, a ribbed filter can on the chin, a valve, and
    # straps with buckles round the head. glow: the lenses burn (the texels marked as glowing). Leaves the Helmet module
    # current; its last part is the filter can's face. MASK holds the can's far end. Returns paint(C, base, p, n, ao).
    global MASK
    fb = FACE_BOX; mc = fb["mid"] - fb["fwd"] * 0.048 - fb["up"] * 0.02   # the mask's centre, as ww1_gas_mask()
    head_ = next(o for o in MODULES["Body"] if o.name.startswith("Sphere") and o.data.materials[0].name == "hood")   # the plain head human_body() made
    module("Helmet")
    MODULES["Body"].remove(head_); MODULES["Helmet"].append(head_); _whole(head_)
    global RIGID; RIGID = True
    head_.data.update(); bpy.context.view_layer.update()   # its vertices were moved by hand: refresh before ray casting
    def face(a_, u_):   # the masked face's surface at (across, up) from the mask's centre
        o_ = mc + fb["ax"] * a_ + fb["up"] * u_
        ok_, at_, *_ = head_.ray_cast(o_ + fb["fwd"] * 0.4, -fb["fwd"])
        return at_ if ok_ else o_ + fb["fwd"] * 0.05
    def turned(o, axis): o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(axis); return o
    def ring_(at, r, minor, axis, m, n=14):
        bpy.ops.mesh.primitive_torus_add(major_radius=r, minor_radius=minor, major_segments=n, minor_segments=5, location=tuple(at))
        return add(turned(bpy.context.object, axis), m)
    def disc(at, r, depth, axis, m, n=12):
        bpy.ops.mesh.primitive_cylinder_add(vertices=n, radius=r, depth=depth, location=tuple(at))
        return add(turned(bpy.context.object, axis), m)
    EYES = []
    for sg in (-1, 1):   # the eyepieces, toed out: a barrel set into the cloth, a heavy rim, the lens sunk inside it
        ed = (fb["fwd"] + fb["ax"] * (sg * 0.34)).normalized(); e0 = face(sg * 0.038, 0.028)
        disc(e0, 0.031, 0.022, ed, "bezel", n=14)
        ring_(e0 + ed * 0.012, 0.029, 0.0065, ed, "bezel")
        disc(e0 + ed * 0.012, 0.0235, 0.005, ed, "glass", n=14)
        EYES.append((e0 + ed * 0.0145, ed))
    dn = (fb["fwd"] * 0.85 - fb["up"] * 0.5).normalized()
    s0 = face(0.0, -0.058) - fb["fwd"] * 0.014; s1 = s0 + dn * 0.05
    _cone(s0, s1, 0.047, 0.031, "gmk", sides=12)                          # the snout, from the cheeks to the mount
    ring_(s1, 0.031, 0.006, dn, "bezel", n=12)                             # the threaded collar
    can1 = s1 + dn * 0.064
    disc(s1 + dn * 0.032, 0.042, 0.062, dn, "can", n=14)                   # the filter can
    for t_ in (0.012, 0.032, 0.052): ring_(s1 + dn * t_, 0.043, 0.0042, dn, "can")   # its pressed ribs
    disc(can1 + dn * 0.003, 0.033, 0.006, dn, "can", n=12)                  # the perforated face
    v0 = face(0.0, -0.098)
    disc(v0 + fb["fwd"] * 0.006, 0.015, 0.016, fb["fwd"], "bezel", n=8)     # the outlet valve under the snout
    rot = (0, 0, math.atan2(fb["fwd"].x, -fb["fwd"].y))
    for u_ in (0.042, -0.05):   # the straps round the back of the head, laid on it, a buckle where each leaves the face piece
        pts = []
        for k in range(7):
            t = math.pi * k / 6; o_ = fb["ax"] * math.cos(t) - fb["fwd"] * math.sin(t); far = mc + fb["up"] * u_ + o_ * 0.3
            ok_, at_, *_ = head_.ray_cast(far, -o_)
            if ok_: pts.append(at_ + o_ * 0.004)
        for a_, b_ in zip(pts, pts[1:]): bar(a_, b_, 0.006, "webbing", sides=4)
        if len(pts) > 1:
            for e_ in (pts[0], pts[-1]): box(tuple(e_), (0.01, 0.018, 0.02), "bezel", rot=rot)
    MASK = can1; RIGID = False
    snout = s0
    def paint(C, base, p, n, ao):
        def lit(c, n, ao, metal=False, p=None): return psx_lit(c, n, ao, metal, 0.0, p, C["mud"])
        from mathutils import noise as _nz
        s_ = n.dot(PSX_LIGHT)
        if base == "glass":   # smoked glass: dark, paler at its foot, one slanting streak of sky (no pupil, no white disc)
            e1, ed = min(EYES, key=lambda e_: (p - e_[0]).length); q = p - e1; q -= ed * q.dot(ed)
            a_, u_ = q.dot(fb["ax"]), q.dot(fb["up"]); r_ = q.length
            streak = abs(u_ - a_ * 0.9 - 0.007) < 0.0028 and r_ < 0.017
            if glow:
                if r_ > 0.02: return (*C["lensd"], 1.0)
                return (*(C["lensl"] if streak else (C["lensd"] if u_ < -0.008 else C["lens"])), 1.0)
            if r_ > 0.02: return C["ink"]
            if streak: return C["lensl"]
            return C["lens"] if u_ < -0.006 - a_ * 0.3 else C["lensd"]
        if base == "bezel":   # bare iron, rubbed bright on top, dark underneath
            if _nz.noise(p * 60) > 0.55: return lit(C["mud"], n, ao, p=p)
            return lit(C["metall"] if s_ > 0.45 else (C["metal"] if s_ > -0.2 else C["irond"]), n, ao, metal=True, p=p)
        if base == "gmk":   # the snout: proofed cloth gathered into rubber, seamed down the middle
            q = p - s0
            if abs(q.dot(fb["ax"])) < 0.0035 or (q.dot(dn) * 90) % 1.0 < 0.14: return C["ink"]
            return lit(C["mask"] if s_ > 0.1 else C["maskd"], n, ao, p=p)
        if base == "can":   # the filter: drab painted tin, a stencilled band, chipped to iron, its face drilled
            q = p - s1; t = q.dot(dn)
            if t > 0.063 and n.dot(dn) > 0.7:
                e = q - dn * t; r_ = e.length
                if r_ > 0.026: return lit(C["metall"], n, ao, metal=True, p=p)
                a_, u_ = e.dot(fb["ax"]) * 130, e.dot(dn.cross(fb["ax"])) * 130
                return C["ink"] if math.hypot(a_ % 1.0 - 0.5, u_ % 1.0 - 0.5) < 0.3 else lit(C["iron"], n, ao, metal=True, p=p)
            if _nz.noise(p * 70) > 0.5: return lit(C["metal"], n, ao, metal=True, p=p)
            if 0.038 < t < 0.047: return lit(C["webbingl"], n, ao, p=p)
            return lit(C["ironl"] if s_ > 0.5 else (C["iron"] if s_ > -0.2 else C["irond"]), n, ao, metal=True, p=p)
        if base == "hood":
            q = p - mc; a, u, f = q.dot(fb["ax"]), q.dot(fb["up"]), q.dot(fb["fwd"])
            if f > -0.01:
                dd = min(math.hypot(a - ex, u - 0.028) for ex in (-0.038, 0.038))
                if dd < 0.041: return C["ink"] if dd < 0.037 else lit(C["maskd"], n, ao, p=p)
                e = (a / 0.088) ** 2 + ((u + 0.015) / 0.122) ** 2
                if e < 1.0:   # the proofed-cloth face piece: an ink edge, a seam down the middle, creases at the cheeks
                    if e > 0.86: return C["ink"]
                    if 0.7 < e < 0.77 and (math.atan2(a, u) * 14) % 1.0 < 0.55: return lit(C["webbingd"], n, ao, p=p)   # the edge stitching
                    if abs(a) < 0.004 and u > 0.05: return C["ink"]
                    c = C["maskd"] if math.sin(a * 220 + u * 60) > 0.85 and abs(a) > 0.05 else C["mask"]
                    return lit(c, n, ao, p=p)
            for su in (0.042, -0.05):   # the straps painted under the solid ones
                if abs(u - su) < 0.011 and f < 0.02: return C["ink"] if abs(u - su) > 0.007 else lit(C["webbing"], n, ao, p=p)
            return lit(C["hood"], n, ao, p=p)
        return None
    return paint
WW1 = dict(tunic="5a5236", tunicd="383321", tunicl="756c4a", breeches="534b31", breechesd="35301f", puttee="4f4a36",
           putteed="302d20", pale="8a7d58", webbing="7e7250", webbingd="4e4632", webbingl="a09369", boot="2a241d",
           bootl="463c30", sole="151310", lace="6a5e48", glove="30261c", glovel="4c3d2e", leather="3e2d1f",
           leatherl="5e4632", brass="7a6533", brassl="a48d52", ink="14120e", mud="3a3125", blood="4a1510", wood="4f3a26",
           woodd="35261a", woodl="6a4e32", metal="3b3c3a", metall="5c5e5c", iron="4b4c4d", ironl="6e7072", irond="2c2d2e",
           cloth="56503e", clothd="38342a", clothl="6e6650", rags="5c5040", ragsd="3a3228", dark="191714", bone="b8ac90",
           tin="4a4c48")
def ww1_paint(C, extra=None, satchel="leather", hips=True):   # hips=False: no satchel, water bottle or scabbard
    # The WWI service dress painted by body region (the Trench Pilgrim and the Yeoman): a tunic with a standing collar,
    # buttoned front, breast and skirt pockets, sleeves with cuffs; belt webbing with four ammunition pouches and braces;
    # baggy breeches with creases, puttees wound up the shin under a pale tape, laced boots, leather gloves; a satchel on
    # the right hip, a water bottle and the bayonet scabbard on the left; the pack and blanket roll on the back, the
    # rifle. extra(base, p, n, ao) paints a figure's own parts first (None: not its part).
    from mathutils import noise as _nz
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    nz_ = NECK.z
    seam = C["tunicd"].lerp(C["ink"], 0.4)   # stitched seams and pocket edges, softer than the ink outlines
    skirts = [o for o in MODULES["Body"] if o.name.startswith("cloth")]
    hem = min((v.co.z for o in skirts for v in o.data.vertices), default=0.82)
    def kit(base, p, n, ao):   # the solid kit
        x, y, z = p
        if base == "wood":
            g = math.sin(_nz.noise(p * Vector((14, 14, 3))) * 7.0)
            return lit(C["woodd"] if g > 0.9 else (C["woodl"] if n.dot(PSX_LIGHT) > 0.62 else C["wood"]), n, ao, p=p)
        if base in ("metal", "iron", "dark"):
            return lit(C["metall"] if n.dot(PSX_LIGHT) > 0.7 else C[base if base != "dark" else "metal"], n, ao, metal=True, p=p)
        if base == "cloth" and y > 0.02:   # the pack: a flap with an ink edge, two webbing straps with buckles
            if abs(abs(x) - 0.06) < 0.013 and z < 1.29:
                if abs(abs(x) - 0.06) > 0.009: return C["ink"]
                if abs(z - 1.2) < 0.012: return C["brassl"] if n.dot(PSX_LIGHT) > 0.3 else C["brass"]
                return lit(C["webbing"], n, ao, p=p)
            if abs(z - 1.235) < 0.004 and n.y > 0.5: return C["ink"]
            if abs(abs(x) - 0.1) < 0.004 or z < 1.075: return lit(C["clothd"], n, ao, p=p)   # the seams, the soiled bottom
            return lit(C["clothl"] if z > 1.235 and n.y > 0.5 else C["cloth"], n, ao, grime=0.15, p=p)
        if base == "rags":   # the blanket roll: rolled ends, two straps
            if abs(n.x) > 0.6:
                r = math.hypot(y - 0.075, z - 1.32); return C["ink"] if (r * 160) % 1.0 < 0.3 else lit(C["rags"], n, ao, p=p)
            if abs(abs(x) - 0.08) < 0.012: return C["ink"] if abs(abs(x) - 0.08) > 0.008 else lit(C["webbing"], n, ao, p=p)
            return lit(C["ragsd"] if math.sin(x * 140 + _nz.noise(p * 20)) > 0.7 else C["rags"], n, ao, p=p)
        c = C.get(base, C["cloth"])
        return lit(c, n, ao, base in ("brass",), p=p)
    def paint(m, p, n, ao, tx, ty):
        x, y, z = p.x, p.y, p.z
        base = m.split(".")[0]
        if extra is not None:
            r = extra(base, p, n, ao)
            if r is not None: return r
        if base == "leather" and min((p - FISTS[s][0]).length for s in FISTS) < 0.08:   # gloves: dark leather, a knuckle seam
            s = "L" if (p - FISTS["L"][0]).length < (p - FISTS["R"][0]).length else "R"; fc, fd = FISTS[s]
            along = (p - fc).dot(fd)
            if along < -0.03: return lit(C["leather"], n, ao, p=p)                             # the cuff
            return C["ink"] if abs(along - 0.012) < 0.004 else lit(C["glovel"] if n.dot(PSX_LIGHT) > 0.7 else C["glove"], n, ao, p=p)
        if base not in ("tunic", "breeches", "puttee", "boots"): return kit(base, p, n, ao)
        if z < 0.16:   # the laced ankle boots
            if z < 0.022: return lit(C["sole"], n, ao, p=p)
            if z < 0.03 or z > 0.142: return C["ink"]
            xc = JOINTS["foot.L" if x > 0 else "foot.R"].x
            c = C["boot"]
            if n.y < -0.35 and n.z > 0.15 and abs(x - xc) < 0.02 and z > 0.045:
                fr = (z * 75) % 1.0
                c = C["lace"] if abs(abs(x - xc) - abs(fr - 0.5) * 0.034) < 0.0035 else C["dark"]
            elif n.z > 0.6: c = C["bootl"]
            return lit(c, n, ao, grime=0.2, p=p)
        if base in ("puttee", "breeches") and z < 0.43:   # puttees wound up the shin, the pale tape at the top
            if z > 0.4: return C["ink"] if z > 0.425 or z < 0.404 else lit(C["pale"], n, ao, p=p)
            kx = JOINTS["lowerleg01.L" if x > 0 else "lowerleg01.R"]
            fr = (z * 20 + math.atan2(x - kx.x, y - kx.y) * 0.25) % 1.0
            c = C["ink"] if fr < 0.16 else (C["putteed"] if fr < 0.34 else C["puttee"])
            return lit(c, n, ao, grime=0.3 * (1 - z / 0.43), p=p)
        # the satchel (right hip), water bottle and bayonet scabbard (left), painted where they hang
        if hips and x < -0.1 and n.x < -0.3 and 0.76 < z < 0.95 and -0.08 < y < 0.07:
            if z > 0.935 or z < 0.775 or y < -0.065 or y > 0.055: return C["ink"]
            if z > 0.885: return C["ink"] if z < 0.89 else lit(C[satchel + "l" if satchel + "l" in C else satchel], n, ao, p=p)
            if abs(y + 0.005) < 0.006 and 0.86 < z < 0.885: return C["brass"]
            return lit(C[satchel], n, ao, grime=0.2, p=p)
        if hips and x > 0.1 and n.x > 0.3:
            r = math.hypot(y - 0.0, z - 0.86)
            if r < 0.052:
                if r > 0.046: return C["ink"]
                if z > 0.895 and abs(y) < 0.01: return C["metall"]
                return lit(C["clothd"] if (y + z * 0.3) * 60 % 1.0 < 0.15 else C["cloth"], n, ao, p=p)   # the cloth-covered bottle
            d_, t_ = segd(Vector((0, y, z)), Vector((0, 0.06, 0.97)), Vector((0, 0.11, 0.66)))
            if d_ < 0.017 and y > 0.0:
                if d_ > 0.013: return C["ink"]
                return lit(C["metall"] if t_ > 0.9 else C["leather"], n, ao, metal=t_ > 0.9, p=p)
        side_, along, ad = psx_arm(p)
        on_arm = ad < 0.075 and (abs(x) > 0.16 or y < -0.16 or z > 1.41) and z > 1.0
        if base in ("breeches", "puttee") or (z < hem + 0.004 and not on_arm):   # baggy breeches, creased
            w = math.sin(z * 38 + x * 25 + _nz.noise(p * 9) * 2.5) * (0.6 + 0.4 * _nz.noise(p * 4 + Vector((2, 0, 0))))
            c = C["breechesd"] if w > 0.72 else C["breeches"]
            if 0.62 < w <= 0.72: c = C["breeches"].lerp(C["breechesd"], 0.5)
            if z < 0.5 and n.y < -0.4: c = c.lerp(C["mud"], 0.35)   # muddy knees
            return lit(c, n, ao, grime=0.2 * max(0.0, (0.6 - z) / 0.2), p=p)
        if on_arm:   # sleeves: a shoulder seam, creases at the elbow, a cuff
            if along > 1.82: return C["ink"] if along < 1.85 else lit(C["tunicd"], n, ao, p=p)
            if abs(along - 0.15) < 0.025 and ad > 0.045: return seam
            c = C["tunicd"] if 0.82 < along < 1.25 and math.sin(along * 60 + ad * 80) > 0.8 else C["tunic"]
            return lit(c, n, ao, p=p)
        front = y < 0
        if abs(abs(x) - (0.09 + (z - 1.0) * 0.03)) < 0.0135 and 1.0 < z:   # the braces, up the chest, over the shoulder, down the back
            return C["ink"] if abs(abs(x) - (0.09 + (z - 1.0) * 0.03)) > 0.0085 else lit(C["webbing"], n, ao, p=p)
        if front and 0.955 < z < 1.045 and (0.04 < abs(x) < 0.09 or 0.105 < abs(x) < 0.155):   # four ammunition pouches
            u = abs(x) - (0.065 if abs(x) < 0.1 else 0.13)
            if abs(u) > 0.018 or z < 0.962 or z > 1.038: return C["ink"]
            if abs(z - 1.018) < 0.0035: return C["ink"]
            if abs(u) < 0.005 and abs(z - 1.01) < 0.005: return C["brassl"]
            return lit(C["webbingl"] if z > 1.018 else C["webbing"], n, ao, p=p)
        if 0.97 < z < 1.03:   # the belt and its brass clasp
            if z < 0.975 or z > 1.025: return C["ink"]
            if front and abs(x) < 0.03: return C["ink"] if abs(x) > 0.025 else (C["brassl"] if n.dot(PSX_LIGHT) > 0.4 else C["brass"])
            return lit(C["webbing"], n, ao, p=p)
        if z < 0.97:   # the tunic's skirt: front edge, buttons, pockets, hem
            if z < hem + 0.012: return C["ink"]
            if front and abs(x) < 0.005: return seam
            if front and 0.035 < abs(x) < 0.14 and 0.85 < z < 0.955:
                if abs(abs(x) - 0.0875) > 0.045 or z < 0.858: return seam
                if 0.919 < z < 0.926: return seam
                if z > 0.925: return lit(C["tunicl"], n, ao, p=p)
            f = (math.degrees(math.atan2(x, -y)) / 26.0 + _nz.noise(Vector((x * 3, y * 3, z * 3))) * 0.4) % 1.0   # long folds
            c = C["tunicd"] if f < 0.1 else (C["tunicl"] if f < 0.15 else C["tunic"])
            return lit(c, n, ao, grime=0.25 * max(0.0, (0.9 - z) / 0.08), p=p)
        if z > nz_ - 0.035:   # the standing collar, a brass badge each side
            if z < nz_ - 0.029: return C["ink"]
            if front and abs(abs(x) - 0.045) < 0.008: return C["brass"]
            return lit(C["tunicd"] if n.dot(PSX_LIGHT) < 0.4 else C["tunic"], n, ao, p=p)
        if front:
            b = psx_dot(p, [Vector((0, y, bz)) for bz in (1.32, 1.22, 1.12)] + [Vector((sx * 0.085, y, 1.285)) for sx in (-1, 1)], C, 0.007)
            if b is not None: return b
            if abs(x) < 0.005: return seam                                                        # the buttoned front
            if 0.045 < abs(x) < 0.125 and 1.18 < z < 1.31:                                      # breast pockets, flapped
                if abs(abs(x) - 0.085) > 0.033 or z > 1.303 or z < 1.187: return seam
                if abs(z - 1.268) < 0.0035: return C["ink"]
                if abs(abs(x) - 0.085) < 0.003 and z < 1.268: return C["tunicd"]                 # the box pleat
                return lit(C["tunicl"] if z > 1.268 else C["tunic"], n, ao, p=p)
        if not front and abs(x) < 0.004: return seam                                         # the back seam
        return lit(C["tunic"], n, ao, p=p)
    return paint

def trench_pilgrim():
    # Trench Pilgrim: the template infantry figure of docs/art-pipeline.md (2026-11-03). An original figure in the
    # setting's genre, not a copy of any official miniature or artwork. The owner's change (2026-11-03): a WWI trench
    # soldier rather than a robed pilgrim, keeping only the capirote in place of a helmet. Painted PSX look
    # (2026-11-10, as the Combat Engineer): a smooth low-poly body in the WWI service dress, its short tunic skirt
    # draped, toeless boot hulls, and the tunic, webbing (belt, braces, four pouches), pockets, buttons, breeches,
    # puttees with a pale tape, laced boots, gloves, satchel, water bottle and bayonet scabbard painted (ww1_paint).
    # Solid only for the silhouette: Helmet (the capirote: a sackcloth cone on an iron base with a painted blood cross,
    # rivets and a prayer strip under a wax seal), Back (pack with a rolled blanket), Weapon (bolt-action rifle with
    # fixed bayonet, at port arms), Accent (the capirote band, seat colour).
    global BODY_BUDGET, TEX_SIZES, PAINT; BODY_BUDGET = 900; TEX_SIZES = {"Body": 1024, "Helmet": 512, "Weapon": 512, "Back": 512, "Hip": 512}
    from mathutils import noise as _nz
    def pose(r):
        # (2026-11-12, dynamic) charging: a long stride, bent into it, the rifle thrust forward
        legs(r, L=(0.13, -0.3, 5), R=(-0.14, 0.24, 30), drop=0.03, heel={"R": 0.07})
        human.aim(r, "spine03", P(0, -0.16, 1.4))
        human.reach(r, "R", P(-0.24, 0.0, 1.06), P(-0.08, -0.26, 0.98))
        human.reach(r, "L", P(0.25, -0.16, 1.12), P(0.1, -0.38, 1.22))
    global TWIST, LOOK; TWIST, LOOK = -12, 8
    hands, hp, top = human_body(pose, dress={"foot": "boots", "shin": "puttee", "thigh": "breeches", "torso": "tunic"}, head=None, mitts="leather",
                                shape="male-young-averagemuscle-minweight")   # lean, under a capirote that hides the head
    ww1_uniform(bands=False)   # the loose wool and the tunic's skirt; the puttee tapes are painted
    toeless_feet()
    module("Helmet")
    # the capirote (the owner's choice, 2026-11-03): a tall stiff cone of sackcloth on a rigid iron casing over the
    # head and neck (owner: "metallic"), flaring to a rim; a seat-colour band round the foot of the cone
    c = Vector((hp.x, hp.y - 0.005, top.z))
    bpy.ops.mesh.primitive_cone_add(vertices=12, radius1=0.075, radius2=0.0, depth=0.46, location=tuple(c + Vector((0, 0, 0.17))))
    o = bpy.context.object; o.scale = (1, 1.15, 1); add(o, "hood")
    bpy.ops.mesh.primitive_cone_add(vertices=12, radius1=0.125, radius2=0.08, depth=0.22, location=tuple(c + Vector((0, 0, -0.17))))
    o = bpy.context.object; o.scale = (1, 1.15, 1); add(o, "iron")
    bpy.ops.mesh.primitive_torus_add(major_radius=0.079, minor_radius=0.011, major_segments=10, minor_segments=3, location=tuple(c + Vector((0, 0, -0.055))))
    bpy.context.object.scale = (1, 1.15, 1); add(bpy.context.object, "accent")
    # detail pass (2026-11-10): two scripture strips hung from wax seals down the casing's front right, lying on its slope
    STRIPS = []
    for ang_ in (-40, -64):
        u_ = Vector((-math.sin(math.radians(-ang_)), -math.cos(math.radians(-ang_)) * 1.15, 0)).normalized()
        t_ = Vector((-u_.y, u_.x, 0)); ell = 1 / math.hypot(u_.x, u_.y / 1.15)   # the casing is 1.15 times deeper than wide
        a_, b_ = c + u_ * (0.088 * ell + 0.005) + Vector((0, 0, -0.1)), c + u_ * (0.133 * ell + 0.004) + Vector((0, 0, -0.3 + (ang_ + 40) * 0.0012))
        me = bpy.data.meshes.new("strip"); me.from_pydata([tuple(a_ - t_ * 0.014), tuple(a_ + t_ * 0.014), tuple(b_ + t_ * 0.013), tuple(b_ - t_ * 0.013)], [], [(0, 1, 2, 3)])
        o = bpy.data.objects.new("strip", me); scn.collection.objects.link(o); o.modifiers.new("sol", "SOLIDIFY").thickness = 0.003; add(o, "parchment")
        bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.017, depth=0.01, location=tuple(a_ + u_ * 0.005))
        o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(u_); add(o, "charge")
        STRIPS.append((a_, b_, u_))
    module("Back")
    # a canvas pack between the shoulders with a blanket rolled across the top
    box((0, 0.075, 1.18), (0.2, 0.09, 0.22), "cloth")
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.04, depth=0.26, location=(0, 0.075, 1.32), rotation=(0, math.pi / 2, 0))
    add(bpy.context.object, "rags")
    TIN = Vector((0.0, 0.132, 1.135))
    box(tuple(TIN), (0.11, 0.022, 0.075), "metal")                                               # the mess tin strapped on the pack
    module("Weapon")
    hr, hl = hands["R"] + Vector((0, -0.04, -0.02)), hands["L"] + Vector((0, -0.04, -0.02))
    d = (hl - hr).normalized(); butt, muz = hr - d*0.24, hl + d*0.42
    side = d.cross(Vector((0, -1, 0))).normalized()
    bar(butt, hr + d*0.22, 0.028, "wood", sides=6); bar(hr + d*0.22, muz - d*0.1, 0.02, "wood", sides=6)
    bar(hr + d*0.08, muz, 0.01, "metal", sides=4)
    bar(hr + d*0.12, hr + d*0.12 + side*0.05 - Vector((0, 0.02, 0)), 0.008, "metal", sides=3)    # bolt handle
    bar(hr + d*0.02, hr + d*0.14, 0.016, "metal", sides=4)                                       # magazine and trigger guard
    bar(muz, muz + d*0.22, 0.006, "iron", sides=3)                                               # bayonet
    sl0, sl1 = butt + d * 0.05 - side * 0.026, hl + d * 0.12 - side * 0.02                      # the sling, sagging under the rifle
    slm = (sl0 + sl1) / 2 - Vector((0, 0, 0.05))
    bar(sl0, slm, 0.006, "leather", sides=3); bar(slm, sl1, 0.006, "leather", sides=3)
    module("Hip")
    skirts_ = [o for o in MODULES["Body"] if o.name.startswith("cloth")]
    human_ = bpy.data.objects["human"]
    def surf(o_, d_):   # the outermost point of the body or the tunic skirt seen from o_ along d_
        best = None
        for ob in (human_, *skirts_):
            ok, at, *_ = ob.ray_cast(o_, d_)
            if ok and (best is None or (at - o_).length < (best - o_).length): best = at
        return (best if best is not None else o_ + d_ * 0.9) - d_ * 0.012
    ROS = surf(Vector((0.125, -1.0, 0.95)), Vector((0, 1, 0)))                                   # a wooden rosary cross on a cord from the belt
    RX = ROS + Vector((0.0, -0.01, -0.11))
    bar(ROS + Vector((0, 0, 0.03)), RX + Vector((0, 0, 0.02)), 0.004, "rope", sides=3)
    bar(RX + Vector((0, 0, 0.025)), RX - Vector((0, 0, 0.035)), 0.007, "wood", sides=4)
    bar(RX - Vector((0.018, 0, 0.0)), RX + Vector((0.018, 0, 0.0)), 0.007, "wood", sides=4)
    KN = surf(Vector((-1.0, 0.0, 0.37)), Vector((1, 0, 0)))                                      # a trench knife pushed into the right puttee
    bar(KN + Vector((0, 0, -0.01)), KN + Vector((0, 0, 0.07)), 0.009, "wood", sides=4)
    bar(KN + Vector((0, -0.016, 0.0)), KN + Vector((0, 0.016, 0.0)), 0.005, "iron", sides=3)
    module("Body")
    C = psx_palette(**{**KIT, **WW1, **dict(hood="5e5646", hoodd="3c362a", hoodl="7a705a", rust="5a3a24")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    # detail pass (2026-11-10): landmarks for the painted shoulder straps, the pilgrim's sleeve badge and a mended knee
    ok_, PATCH, *_ = human_.ray_cast(JOINTS["upperarm01.L"] + (JOINTS["lowerarm01.L"] - JOINTS["upperarm01.L"]) * 0.38 + Vector((0.6, 0, 0)), Vector((-1, 0, 0)))
    if not ok_: PATCH = Vector((9, 9, 9))
    ok_, MEND, *_ = human_.ray_cast(Vector((-0.095, -1.0, 0.6)), Vector((0, 1, 0)))
    if not ok_: MEND = Vector((9, 9, 9))
    def detail(base, p, n, ao):   # the new kit and the painted details over the uniform (None: not here)
        x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        def lt(c_, metal=False, grime=0.0): return lit(c_, n, ao, metal, grime, p)
        if base == "parchment":   # the scripture strips: paper with rows of writing, a darker torn foot
            a_, b_, u_ = min(STRIPS, key=lambda s: segd(p, s[0], s[1])[0]); ax_ = (b_ - a_).normalized(); t = (p - a_).dot(ax_)
            ac = (p - a_).dot(Vector((-u_.y, u_.x, 0)))
            if abs(ac) > 0.011 or t > (b_ - a_).length - 0.014: return C["parchmentd"]
            if t > 0.035 and (t * 30) % 1.0 < 0.34 and abs(ac) < 0.0075: return C["ink"].lerp(C["parchmentd"], 0.4)   # lines of script
            return lt(C["parchmentd"].lerp(C["parchment"], 0.6))
        if base == "charge":   # the wax seals, a light top
            return C["charged"] if s_ > 0.55 else C["bloodd"]
        if base == "metal" and (p - TIN).length < 0.09:   # the mess tin, a strap round it
            q = p - TIN
            if abs(q.x) < 0.012: return C["ink"] if abs(q.x) > 0.008 else lt(C["webbing"])
            return lt(C["tin"] if s_ > 0.5 else C["metal"], metal=True)
        if base in ("wood", "metal", "iron") and (p - hr).length < 0.75 and segd(p, butt, muz + d * 0.22)[0] < 0.06:   # the rifle
            t = (p - hr).dot(d)
            if base == "wood":
                if (p - butt).dot(d) < 0.014: return C["brassl"] if s_ > 0.3 else C["brass"]                     # the butt plate
                for tb in (0.45, (muz - hr).dot(d) - 0.14):                                                   # barrel bands
                    if abs(t - tb) < 0.011: return C["ink"] if abs(t - tb) > 0.008 else lt(C["metall"], metal=True)
                return psx_kit(C, base, p, n, ao)
            return None
        if base == "leather" and segd(p, sl0, slm)[0] < 0.014 or base == "leather" and segd(p, slm, sl1)[0] < 0.014:   # the sling
            return lt(C["leatherl"] if s_ > 0.5 else C["leather"])
        if base in ("rope", "wood") and (p - RX).length < 0.16:   # the rosary
            return psx_kit(C, base, p, n, ao)
        if base in ("wood", "iron") and (p - KN).length < 0.1:   # the trench knife
            return psx_kit(C, base, p, n, ao)
        if base == "tunic":
            q = p - PATCH
            if n.x > 0.2 and abs(q.y) < 0.03 and abs(q.z) < 0.03:   # the pilgrim's badge: a red cross on bone, stitched on
                if max(abs(q.y), abs(q.z)) > 0.024: return C["ink"]
                if min(abs(q.y), abs(q.z)) < 0.0065 and max(abs(q.y), abs(q.z)) < 0.018: return C["charged"]
                return lt(C["bone"])
            for sx in (1, -1):   # shoulder straps from the collar out to the shoulder, a brass button at the collar end
                sh = JOINTS["upperarm01.L" if sx > 0 else "upperarm01.R"]
                if n.z > 0.4 and z > sh.z - 0.03 and abs(x) > 0.05:
                    dd, tt = segd(Vector((x, y, 0)), Vector((sx * 0.06, sh.y, 0)), Vector((sh.x, sh.y, 0)))
                    if dd < 0.019:
                        if dd > 0.014 or tt > 0.97: return C["ink"]
                        if tt < 0.22 and dd < 0.009: return C["brassl"] if s_ > 0.6 else C["brass"]
                        return lt(C["tunicl"] if s_ > 0.5 else C["tunic"])
        if base in ("breeches", "tunic") and z < 1.0:
            q = p - MEND; qa, qz = q.x * 0.98 - q.z * 0.2, q.z * 0.98 + q.x * 0.2   # a mended patch on the right knee, set askew
            if n.y < -0.3 and abs(qa) < 0.032 and abs(qz) < 0.028:
                if abs(qa) > 0.025 or abs(qz) > 0.021: return C["ink"]
                return lt(C["rags"])
            if _nz.noise(p * 10 + Vector((2, 7, 1))) > 0.6: return C["bloodd"] if _nz.noise(p * 25) > 0.25 else C["blood"]   # old blood, in blots
        return None
    def capirote(base, p, n, ao):
        q = p - c
        if base not in ("hood", "iron") or q.to_2d().length > 0.17: return None
        a = math.degrees(math.atan2(q.x, -q.y))   # 0 at the front, + to his left
        if base == "hood":   # coarse sackcloth: a stitched seam down the back, stains, grime towards the foot
            if abs(abs(a) - 180) < 9:
                return C["ink"] if abs(abs(a) - 180) > 6 or (q.z * 90) % 1.0 < 0.35 else lit(C["hoodd"], n, ao, p=p)
            c_ = C["hoodd"] if (q.z * 70 + _nz.noise(p * 20) * 2) % 1.0 < 0.12 else C["hood"]
            if _nz.noise(p * 14 + Vector((3, 1, 2))) > 0.45: c_ = c_.lerp(C["mud"], 0.45)
            return lit(C["hoodl"] if n.dot(PSX_LIGHT) > 0.62 and c_ is C["hood"] else c_, n, ao, p=p)
        if n.z < -0.9: return C["dark"]
        # the iron casing: a riveted rim, riveted seams, rust; the blood cross daubed on the front, the prayer strip
        if q.z < -0.258:
            if q.z > -0.264: return C["ink"]
            for k in range(6):
                if abs(math.remainder(a - (30 + 60 * k), 360)) < 3.2 and abs(q.z + 0.271) < 0.005: return C["brassl"] if q.z > -0.271 else C["brass"]
            return lit(C["irond"], n, ao, metal=True, p=p)
        wob = _nz.noise(p * 60) * 0.004
        if q.y < 0 and ((abs(q.x + wob) < 0.012 and -0.215 < q.z < -0.085) or (abs(q.x) < 0.042 and abs(q.z + 0.125 + wob) < 0.011)):
            return C["blood"] * (0.8 if _nz.noise(p * 80) > 0.3 else 1.0)
        if q.y < 0 and -0.245 < q.z < -0.2 and any(abs(q.x - dx) < 0.003 for dx in (-0.007, 0.004, 0.009)) and q.z > -0.2 - (0.03 + 0.012 * math.sin(q.x * 700)): return C["blood"]   # drips
        if q.x > 0.05 and n.x > 0.4 and abs(q.y + 0.025) < 0.02 and -0.2 < q.z < -0.07:   # the prayer strip, its wax seal
            if math.hypot(q.y + 0.025, q.z + 0.085) < 0.014: return C["blood"] if math.hypot(q.y + 0.025, q.z + 0.085) < 0.011 else C["ink"]
            if abs(q.y + 0.025) > 0.016 or q.z < -0.196: return C["ink"]
            if (q.z * 110) % 1.0 < 0.3 and abs(q.y + 0.025) < 0.011 and _nz.noise(p * 200) > -0.2: return C["ink"]   # scripture
            return lit(C["bone"], n, ao, p=p)
        for sa in (-62, 62, 180):   # riveted seams
            if abs(math.remainder(a - sa, 360)) < 1.6: return C["ink"]
            if abs(math.remainder(a - sa - 4, 360)) < 2.6 and (q.z * 40) % 1.0 < 0.25: return C["brass"]
        rs = _nz.noise(p * 18 + Vector((7, 0, 0))) + max(0.0, -0.2 - q.z) * 3   # rust, heavier towards the rim
        c_ = C["rust"] if rs > 0.45 else (C["ironl"] if n.dot(PSX_LIGHT) > 0.75 else C["iron"])
        return lit(c_, n, ao, p=p)
    PAINT = ww1_paint(C, extra=lambda base, p, n, ao: capirote(base, p, n, ao) or detail(base, p, n, ao))

def yeoman():
    # Yeoman (2026-11-03, first figure of the Principality, class A, 25 mm): an original WWI line infantryman in the
    # setting's genre, on the owner's WWI uniform references, not a copy of any miniature or artwork. Painted PSX look
    # (2026-11-10, as the Combat Engineer): a smooth low-poly body in the WWI service dress (ww1_paint: tunic, webbing,
    # breeches, puttees, boots, gloves, haversack, water bottle, scabbard, the respirator bag on the chest and the
    # entrenching tool on the back), its short tunic skirt draped, toeless boot hulls. The WWI gas mask is painted on the
    # canvas hood (the face piece, two big metal-rimmed eyepieces with fogged blank lenses, the straps round the back);
    # only its squat filter drum on the chin is solid (Helmet). The steel helmet painted in the seat colour (Accent);
    # advancing, the rifle levelled at the hip with its bayonet fixed (Weapon); the pack and blanket roll (Back).
    # Detail pass (2026-11-10): the respirator bag and the entrenching tool made solid, a water bottle, bayonet scabbard,
    # rifle sling and mess tin added (Hip, Weapon, Back); chevron, battalion patch, shoulder straps and mud painted.
    global BODY_BUDGET, TEX_SIZES, PAINT, HEAD_SEGS, HEAD_RINGS
    BODY_BUDGET = 820; TEX_SIZES = {"Body": 1024, "Helmet": 512, "Weapon": 512, "Back": 512, "Hip": 512}; HEAD_SEGS, HEAD_RINGS = 12, 9
    from mathutils import noise as _nz
    def pose(r):
        # (2026-11-12, dynamic) driving forward at the double, bent low over the levelled rifle
        legs(r, L=(0.12, -0.32, 5), R=(-0.13, 0.26, 25), drop=0.03, heel={"R": 0.08})
        human.aim(r, "spine03", P(0, -0.16, 1.4))
        human.reach(r, "R", P(-0.22, 0.06, 1.0), P(-0.12, -0.12, 0.93))   # right fist on the grip at the hip
        human.reach(r, "L", P(0.2, -0.2, 1.08), P(0.05, -0.42, 1.03))     # left hand forward under the stock
    global TWIST, LOOK; TWIST, LOOK = -12, 10
    hands, hp, top = human_body(pose, dress={"foot": "boots", "shin": "puttee", "thigh": "breeches", "torso": "tunic"}, head="hood",
                                mitts="leather", shape="male-young-averagemuscle-minweight")
    ww1_uniform(bands=False)   # the loose wool and the tunic's skirt; the puttee tapes are painted
    toeless_feet()
    mask = ww1_painted_mask()   # leaves the Helmet module current
    # the steel helmet: a shallow dome with a wide flat brim, painted in the seat colour so the camera above sees it
    hc = Vector((hp.x, hp.y - 0.012, top.z - 0.075))
    sphere(tuple(hc + Vector((0, 0.0, 0.03))), 0.125, "accent", (1, 1.08, 0.72), seg=10, rings=6)
    bpy.ops.mesh.primitive_cone_add(vertices=12, radius1=0.165, radius2=0.12, depth=0.025, location=tuple(hc + Vector((0, 0, 0.03))))
    bpy.context.object.scale = (1, 1.08, 1); add(bpy.context.object, "accent")
    module("Back")
    box((0, 0.075, 1.18), (0.2, 0.09, 0.22), "cloth")                                    # pack, blanket roll on top
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.04, depth=0.26, location=(0, 0.075, 1.32), rotation=(0, math.pi / 2, 0))
    add(bpy.context.object, "rags")
    # detail pass (2026-11-10): a mess tin strapped to the pack's back
    TIN = Vector((0.0, 0.13, 1.14))
    box(tuple(TIN), (0.1, 0.02, 0.07), "metal")
    module("Weapon")
    # the rifle levelled at the hip: the butt back under the right forearm, the bayonet pointing ahead
    hr, hl = FISTS["R"][0], FISTS["L"][0]
    d = (hl - hr).normalized(); butt, muz = hr - d * 0.26, hl + d * 0.32
    side = d.cross(Vector((0, 0, 1))).normalized()
    bar(butt, hr + d * 0.2, 0.028, "wood", sides=6); bar(hr + d * 0.2, muz - d * 0.1, 0.02, "wood", sides=6)
    bar(hr + d * 0.06, muz, 0.01, "metal", sides=4)
    bar(hr + d * 0.1, hr + d * 0.1 + side * 0.05 + Vector((0, 0, 0.01)), 0.008, "metal", sides=3)   # bolt handle
    bar(hr, hr + d * 0.12 - Vector((0, 0, 0.03)), 0.016, "metal", sides=4)                           # magazine and trigger guard
    bar(muz, muz + d * 0.22, 0.006, "iron", sides=3)                                                  # bayonet
    sl0, sl1 = butt + d * 0.06 - Vector((0, 0, 0.026)), muz - d * 0.14 - Vector((0, 0, 0.02))      # the sling, sagging under the rifle
    slm = (sl0 + sl1) / 2 - Vector((0, 0, 0.06))
    bar(sl0, slm, 0.006, "leather", sides=3); bar(slm, sl1, 0.006, "leather", sides=3)
    module("Hip")
    skirts_ = [o for o in MODULES["Body"] if o.name.startswith("cloth")]
    human_ = bpy.data.objects["human"]
    def surf(o_, d_, out=0.012):   # the outermost point of the body or the tunic skirt seen from o_ along d_
        best = None
        for ob in (human_, *skirts_):
            ok, at, *_ = ob.ray_cast(o_, d_)
            if ok and (best is None or (at - o_).length < (best - o_).length): best = at
        return (best if best is not None else o_ + d_ * 0.9) - d_ * out
    CANT = surf(Vector((1.0, 0.0, 0.86)), Vector((-1, 0, 0)), 0.0) + Vector((0.02, 0, 0))   # the felt-covered water bottle on the left hip
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.05, depth=0.036, location=tuple(CANT), rotation=(0, math.pi / 2, 0))
    o = bpy.context.object; o.scale = (1, 0.82, 1); add(o, "cloth")
    bar(CANT + Vector((0, 0, 0.036)), CANT + Vector((0, 0, 0.058)), 0.01, "brass", sides=5)          # its cork and cap
    SC0 = surf(Vector((1.0, 0.065, 0.95)), Vector((-1, 0, 0)), 0.016); SC1 = SC0 + Vector((0.008, 0.05, -0.25))
    bar(SC0, SC1, 0.012, "leather", sides=4)                                                           # the bayonet scabbard behind it
    bar(SC1, SC1 + (SC1 - SC0).normalized() * 0.03, 0.009, "brass", sides=4)                         # its chape
    RESP = surf(Vector((0.05, -1.0, 1.215)), Vector((0, 1, 0)), 0.0) + Vector((0, -0.018, 0))       # the respirator bag on the chest, solid now
    box(tuple(RESP), (0.11, 0.04, 0.09), "cloth", rot=(0.2, 0, 0))
    ET = surf(Vector((0.06, 1.0, 0.85)), Vector((0, -1, 0)), 0.0) + Vector((0, 0.012, 0))         # the entrenching tool hung on the belt behind, solid now
    box(tuple(ET), (0.075, 0.014, 0.085), "iron")
    bar(ET + Vector((0, 0.004, 0.04)), ET + Vector((0, 0.01, 0.17)), 0.011, "wood", sides=4)
    module("Body")
    C = psx_palette(**{**WW1, **dict(hood="5e5646", hoodd="3c362a", mask="565a44", maskd="383b2c", lens="56665a", lensd="232c26", lensl="c4d4c8",
                                     stripe="a89a74", stripei="5a1e16", tinl="70726c", rust="5a3a24")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    # detail pass (2026-11-10): landmarks for the painted sleeve chevrons and the unit patch
    ok_, CHEV, *_ = human_.ray_cast(JOINTS["upperarm01.L"] + (JOINTS["lowerarm01.L"] - JOINTS["upperarm01.L"]) * 0.55 + Vector((0.6, 0, 0)), Vector((-1, 0, 0)))
    if not ok_: CHEV = Vector((9, 9, 9))
    ok_, UNIT, *_ = human_.ray_cast(JOINTS["upperarm01.R"] + (JOINTS["lowerarm01.R"] - JOINTS["upperarm01.R"]) * 0.2 + Vector((-0.6, 0, 0)), Vector((1, 0, 0)))
    if not ok_: UNIT = Vector((9, 9, 9))
    def detail(base, p, n, ao):   # the new kit and the painted details over the uniform (None: not here)
        x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        def lt(c_, metal=False, grime=0.0): return lit(c_, n, ao, metal, grime, p)
        if base == "cloth" and (p - CANT).length < 0.075:   # the water bottle: felt cover, a stitched seam round it, a strap
            q = p - CANT; r_ = math.hypot(q.y / 0.82, q.z)
            if abs(q.y) < 0.006 and q.z > 0: return C["ink"] if abs(q.y) > 0.0035 else lt(C["leather"])   # the carrier strap
            if abs(n.x) > 0.6:
                if r_ > 0.046: return C["ink"]
                if r_ > 0.04: return C["clothd"]
                return lt(C["clothl"] if s_ > 0.5 else C["cloth"])
            if abs(q.x) < 0.003: return C["clothd"]
            return lt(C["clothl"] if s_ > 0.62 else C["cloth"], grime=0.2)
        if base == "brass" and (p - CANT).length < 0.09: return C["brassl"] if s_ > 0.4 else C["brass"]
        if base in ("iron", "wood") and (p - ET).length < 0.2 and p.y > 0.03:   # the entrenching tool: a worn bright edge, rivets, a webbing carrier
            q = p - ET
            if base == "wood": return C["ink"] if abs(q.z - 0.1) < 0.004 else psx_kit(C, "wood", p, n, ao)
            if abs(q.x) > 0.033 or abs(q.z) > 0.038: return C["ink"]
            if q.z < -0.03 or abs(q.x) > 0.028: return C["ironl"]
            if abs(q.z - 0.012) < 0.012 and abs(q.x) < 0.034:   # the carrier's strap over the blade
                return C["ink"] if abs(q.z - 0.012) > 0.009 else lt(C["webbing"])
            r_ = psx_dot(p, [ET + Vector((sx * 0.016, q.y, 0.03)) for sx in (-1, 1)], C, 0.004, "metal")
            if r_ is not None: return r_
            if _nz.noise(p * 30) > 0.4: return lt(C["rust"] if "rust" in C else C["leather"])
            return lt(C["iron"], metal=True)
        if base == "cloth" and (p - RESP).length < 0.09:   # the respirator bag: flap with a brass stud, stitched edges, a stencilled unit mark
            q = p - RESP; ca, sa = math.cos(0.2), math.sin(0.2)
            q = Vector((q.x, q.y * ca + q.z * sa, -q.y * sa + q.z * ca))   # into the bag's own (tilted) frame
            e1 = sum(1 for k, h in enumerate((0.055, 0.02, 0.045)) if h - abs(q[k]) < 0.005)
            if e1 >= 2: return C["ink"]
            if q.y < 0:
                if abs(q.z - 0.012) < 0.004: return C["ink"]                                            # the flap's edge
                if math.hypot(q.x, q.z - 0.004) < 0.007: return C["brassl"] if q.z > 0.004 else C["brass"]
                if q.z < -0.006 and abs(q.x + 0.025) < 0.012 and abs(q.z + 0.025) < 0.009: return C["stripei"]   # a red unit square
                if 0.055 - abs(q.x) < 0.01 or q.z < -0.035: return lt(C["clothd"])                      # the gusset seams
            return lt(C["clothl"] if q.z > 0.012 and s_ > 0.2 else C["cloth"], grime=0.15)
        if base in ("leather", "brass") and segd(p, SC0, SC1 + (SC1 - SC0).normalized() * 0.03)[0] < 0.03 and (p - hr).length > 0.12:   # the scabbard: a frog loop, a brass chape
            t = segd(p, SC0, SC1)[1]
            if base == "brass": return C["brassl"] if s_ > 0.3 else C["brass"]
            if abs(t - 0.12) < 0.05: return C["ink"] if abs(t - 0.12) > 0.035 else lt(C["webbing"])
            return lt(C["leatherl"] if s_ > 0.55 else C["leather"])
        if base == "metal" and (p - TIN).length < 0.09:   # the mess tin, a webbing strap round it
            q = p - TIN
            if abs(q.x) < 0.012: return C["ink"] if abs(q.x) > 0.008 else lt(C["webbing"])
            if max(abs(q.x) - 0.05, abs(q.z) - 0.035) > -0.004: return C["ink"]
            return lt(C["tinl"] if s_ > 0.5 else C["tin"], metal=True)
        if base in ("wood", "metal", "iron", "leather") and segd(p, butt, muz + d * 0.22)[0] < 0.1 and (p - hr).length < 0.8:   # the rifle
            t = (p - hr).dot(d)
            if base == "leather": return lt(C["leatherl"] if s_ > 0.5 else C["leather"])   # the sling
            if base == "wood":
                if (p - butt).dot(d) < 0.016: return C["brassl"] if s_ > 0.3 else C["brass"]                   # the butt plate
                for tb in (0.4, (muz - hr).dot(d) - 0.13):                                                  # barrel bands
                    if abs(t - tb) < 0.011: return C["ink"] if abs(t - tb) > 0.008 else lt(C["metall"], metal=True)
                if abs(t + 0.13) < 0.004: return C["woodd"]                                                 # the stock's joint
                return psx_kit(C, base, p, n, ao)
            if base == "metal" and t < 0.13: return C["ink"] if abs(t - 0.06) < 0.004 else lt(C["metall"] if s_ > 0.4 else C["metal"], metal=True)
            return None
        if base == "tunic":
            q = p - CHEV
            if n.x > 0.2 and abs(q.y) < 0.034 and -0.03 < q.z < 0.02:   # a lance-corporal's chevron on the left sleeve, worsted tape
                v_ = q.z + abs(q.y) * 0.7
                if abs(v_ + 0.004) < 0.0085: return C["ink"] if abs(v_ + 0.004) > 0.0055 else lt(C["stripe"])
            q = p - UNIT
            if n.x < -0.2 and abs(q.y) + abs(q.z) < 0.03:   # the battalion's patch on the right shoulder: a red diamond
                return C["ink"] if abs(q.y) + abs(q.z) > 0.023 else lt(C["stripei"])
            for sx in (1, -1):   # shoulder straps from the collar out to the shoulder, a brass button at the collar end
                sh = JOINTS["upperarm01.L" if sx > 0 else "upperarm01.R"]
                if n.z > 0.4 and z > sh.z - 0.03 and abs(x) > 0.05:
                    dd, tt = segd(Vector((x, y, 0)), Vector((sx * 0.06, sh.y, 0)), Vector((sh.x, sh.y, 0)))
                    if dd < 0.019:
                        if dd > 0.014 or tt > 0.97: return C["ink"]
                        if tt < 0.22 and dd < 0.009: return C["brassl"] if s_ > 0.6 else C["brass"]
                        return lt(C["tunicl"] if s_ > 0.5 else C["tunic"])
            if y < 0 and 0.972 < z < 1.028 and 0.03 < abs(x) < 0.04 and abs(z - 1.0) < 0.009: return C["ink"] if abs(x) < 0.033 else lt(C["webbingl"])   # the clasp's keepers
            if y < 0 and z > RESP.z:   # the respirator bag's sling, up over the right shoulder
                dd = segd(Vector((x, 0, z)), Vector((RESP.x - 0.045, 0, RESP.z + 0.03)), Vector((-0.15, 0, 1.47)))[0]
                if dd < 0.014: return C["ink"] if dd > 0.009 else lt(C["clothl"] if s_ > 0.4 else C["cloth"])
        if base in ("breeches", "puttee", "tunic") and z < 0.62:   # mud splashed up the legs, in blots, thicker low and on the knees
            k_ = (0.62 - z) / 0.45 + (0.25 if n.y < -0.4 else 0.0)
            if _nz.noise(p * Vector((26, 26, 14)) + Vector((3, 1, 7))) > 0.45 - k_ * 0.3: return lt(C["mud"] if _nz.noise(p * 40) > -0.3 else C["breechesd"].lerp(C["mud"], 0.5))
        return None
    def kit(base, p, n, ao):
        x, y, z = p.x, p.y, p.z
        r = mask(C, base, p, n, ao)
        if r is not None: return r
        r = detail(base, p, n, ao)
        if r is not None: return r
        return None
    PAINT = ww1_paint(C, extra=kit, satchel="cloth")

def shock_trooper():
    # Shock Trooper (2026-11-03, second Principality figure, class A, 25 mm): an original WWI assault trooper in the
    # setting's genre, not a copy of any miniature or artwork, and unlike the Yeoman at a glance (owner: "more distinct"):
    # dark grey assault kit, leather knee pads and tall boots instead of puttees; a deep steel helmet in the seat colour
    # with a bolted iron brow plate; the shared WWI gas mask; iron lames on both shoulders and a chest plate of
    # overlapping lames; a grenade bag at the hip; a big spiked two-handed trench hammer swung up overhead (Assault
    # Drill, Shock Charge). Painted PSX look (2026-11-10, as the Combat Engineer): a smooth low-poly body in the dark grey
    # WWI dress (ww1_paint: tunic, webbing, breeches, gloves), its short tunic skirt draped, toeless boot hulls; the
    # tall boots, knee pads, the chest plate of two riveted lames, the grenade bag and the entrenching tool on the back
    # painted; the gas mask painted on the canvas hood (ww1_painted_mask). Solid only for the silhouette: Helmet (the
    # masked head, the mask's drum, the iron brow plate), Chest (the shoulder lames), Hip (the grenade handles), Weapon
    # (hammer), Accent (the helmet). Detail pass (2026-11-10): the grenade bag (three handles) and a short spade on the
    # back made solid, a water bottle and a boot knife added; armband, rivets, rust, mud and the hammer head painted.
    global BODY_BUDGET, TEX_SIZES, PAINT, HEAD_SEGS, HEAD_RINGS
    BODY_BUDGET = 900; TEX_SIZES = {"Body": 1024, "Helmet": 512, "Chest": 512, "Hip": 512, "Weapon": 512, "Back": 512}; HEAD_SEGS, HEAD_RINGS = 12, 9
    from mathutils import noise as _nz
    def pose(r):
        # (2026-11-12, dynamic) the charge: a long low stride off the back toes, the body wound right round for the blow
        legs(r, L=(0.13, -0.36, 5), R=(-0.15, 0.28, 32), drop=0.05, heel={"R": 0.09})
        human.aim(r, "spine03", P(0, -0.16, 1.4))
        human.reach(r, "R", P(-0.33, 0.02, 1.28), P(-0.22, -0.1, 1.48))   # wound up: the top hand by the right shoulder
        human.reach(r, "L", P(0.16, -0.3, 1.2), P(-0.09, -0.38, 1.3))     # the lower hand across the chest, under the mask
    global TWIST, LOOK; TWIST, LOOK = -22, 16
    hands, hp, top = human_body(pose, dress={"foot": "boots", "shin": "boots", "thigh": "breeches", "torso": "tunic"}, head="hood",
                                mitts="leather", shape="male-young-averagemuscle-minweight")
    ww1_uniform(bands=False)   # the loose wool and the tunic's skirt
    toeless_feet()
    human_ = bpy.data.objects["human"]
    knees = []   # each posed knee, for the painted pads
    for x in (-0.11, 0.11):
        ok, k_, *_ = human_.ray_cast(Vector((x, -1.0, 0.5)), Vector((0, 1, 0)))
        if ok: knees.append(k_)
    skirt = next(o for o in MODULES["Body"] if o.name.startswith("cloth"))
    mask = ww1_painted_mask()   # leaves the Helmet module current
    hc = Vector((hp.x, hp.y - 0.022, top.z - 0.07))
    # the deep helmet: a high dome coming low over the brow, a flared skirt over the ears and neck, in the seat colour
    sphere(tuple(hc + Vector((0, 0.0, 0.03))), 0.122, "accent", (1, 1.1, 0.85), seg=10, rings=7)
    bpy.ops.mesh.primitive_cone_add(vertices=12, radius1=0.15, radius2=0.12, depth=0.06, end_fill_type='NOTHING', location=tuple(hc + Vector((0, 0.012, -0.0))))
    o = bpy.context.object; o.scale = (1, 1.1, 1); o.modifiers.new("sol", "SOLIDIFY").thickness = 0.008; add(o, "accent")
    bf = hc + Vector((0, -0.128, 0.05))   # the brow plate, bolted over the front of the helmet
    box(tuple(bf), (0.15, 0.016, 0.075), "iron", rot=(math.radians(-25), 0, 0))
    for x in (-0.085, 0.085): sphere(tuple(bf + Vector((x, 0.0, 0.0))), 0.014, "metal", seg=6, rings=4)   # its lugs
    module("Chest")
    LAMES = []   # (centre, its across axis, its along axis) of each shoulder plate, for its painted rim and rivets
    for x in (-1, 1):   # iron lames over each shoulder, down onto the upper arm
        ok, sh_, nrm, _ = human_.ray_cast(Vector((0.7 * x, -0.03, 1.85)), Vector((-x, 0, -0.75)).normalized())   # down onto the shoulder
        if not ok: continue
        for k_, (c_, ra_, rb_) in enumerate(((sh_ + nrm * 0.026, 0.074, 0.084), (sh_ + nrm * 0.012 + Vector((0.045 * x, 0, -0.045)), 0.058, 0.07))):
            n_ = nrm if k_ == 0 else (nrm + Vector((0.7 * x, 0, -0.2))).normalized()
            pl = sphere(tuple(c_), 1, "iron", (ra_, rb_, 0.028), seg=16, rings=9)   # a domed plate lying on it
            pl.rotation_mode = 'QUATERNION'; pl.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(n_)
            m3 = pl.rotation_quaternion.to_matrix(); ax_, ay_ = m3.col[0].normalized(), m3.col[1].normalized(); LAMES.append((c_, ax_, ay_))
            ring_ = [c_ + ax_ * (ra_ * 0.97 * math.cos(math.tau * i_ / 18)) + ay_ * (rb_ * 0.97 * math.sin(math.tau * i_ / 18)) for i_ in range(19)]
            for a_, b_ in zip(ring_, ring_[1:]): bar(a_, b_, 0.0065, "iron", sides=5)
            for i_ in range(5):
                t_ = math.tau * (i_ + 0.5) / 5
                sphere(tuple(c_ + ax_ * (ra_ * 0.66 * math.cos(t_)) + ay_ * (rb_ * 0.66 * math.sin(t_)) + n_ * 0.022), 0.0075, "iron", seg=6, rings=4)
    module("Hip")
    # the grenade bag on the left hip, over the tunic skirt (solid since the detail pass, 2026-11-10); three stick
    # grenades' handles stand out of it
    ok, bh, *_ = skirt.ray_cast(Vector((1.0, -0.01, 0.95)), Vector((-1, 0, 0)))
    bag = (bh if ok else Vector((0.18, -0.01, 0.95))) + Vector((0.012, 0, 0))
    SACK = bag + Vector((0.018, -0.004, -0.06))
    sphere(tuple(SACK), 1, "webbing", (0.034, 0.066, 0.075), seg=8, rings=6)
    for k in (-0.026, 0.0, 0.026):
        bar(bag + Vector((0.016, k, -0.03)), bag + Vector((0.03 + abs(k) * 0.3, k * 1.3, 0.08 - abs(k))), 0.007, "wood", sides=4)
        sphere(tuple(bag + Vector((0.03 + abs(k) * 0.3, k * 1.3, 0.08 - abs(k)))), 0.009, "metal", seg=4, rings=3)
    def surf(o_, d_, out=0.012):   # the outermost point of the body or the tunic skirt seen from o_ along d_
        best = None
        for ob in (human_, skirt):
            ok, at, *_ = ob.ray_cast(o_, d_)
            if ok and (best is None or (at - o_).length < (best - o_).length): best = at
        return (best if best is not None else o_ + d_ * 0.9) - d_ * out
    CANT = surf(Vector((-1.0, 0.04, 0.87)), Vector((1, 0, 0)), 0.0) + Vector((-0.02, 0, 0))   # the water bottle on the right hip
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.048, depth=0.036, location=tuple(CANT), rotation=(0, math.pi / 2, 0))
    o = bpy.context.object; o.scale = (1, 0.8, 1); add(o, "cloth")
    bar(CANT + Vector((0, 0, 0.034)), CANT + Vector((0, 0, 0.056)), 0.01, "brass", sides=5)
    kn_, an_ = JOINTS["lowerleg01.R"], JOINTS["foot.R"]; shin = (an_ - kn_).normalized()   # a trench knife pushed into the right boot top
    KN = surf(kn_ + shin * 0.1 + Vector((-1.0, 0, 0)), Vector((1, 0, 0)), 0.006)
    bar(KN, KN + shin * 0.1, 0.012, "leather", sides=4)                                                # the sheath
    bar(KN - shin * 0.06, KN, 0.009, "wood", sides=4)                                                  # the grip
    bar(KN - Vector((0, 0.016, 0)), KN + Vector((0, 0.016, 0)), 0.005, "iron", sides=3)               # the guard
    module("Back")
    SP0 = surf(Vector((0.075, 1.0, 1.02)), Vector((0, -1, 0)), 0.02); SP1 = surf(Vector((-0.075, 1.0, 1.27)), Vector((0, -1, 0)), 0.02)   # the short spade slung across the back
    spd = (SP1 - SP0).normalized()
    bar(SP0 + spd * 0.04, SP1, 0.011, "wood", sides=5)
    box(tuple(SP0), (0.075, 0.012, 0.09), "iron", rot=(0, math.atan2(spd.x, spd.z), 0))
    bar(SP1 - Vector((0.025, 0, -0.012)), SP1 + Vector((0.025, 0, 0.012)), 0.009, "wood", sides=4)   # its T grip
    module("Weapon")
    # the trench hammer swung up overhead: a long haft through both fists, a big iron head with spikes high behind
    hr, hl = FISTS["R"][0], FISTS["L"][0]
    u = (hr - hl).normalized(); top_ = hr + u * 0.36
    bar(hl - u * 0.05, top_, 0.019, "wood", sides=6)   # the butt just past the lower fist, clear of the chest
    side = u.cross(Vector((0, -1, 0))).normalized(); fwd_ = side.cross(u).normalized()
    if fwd_.y > 0: fwd_ = -fwd_
    box(tuple(top_), (0.13, 0.085, 0.085), "iron")
    hd = bpy.context.object; hd.rotation_mode = 'QUATERNION'; hd.rotation_quaternion = Vector((1, 0, 0)).rotation_difference(fwd_)
    HAX = [hd.rotation_quaternion.to_matrix().col[k].normalized() for k in range(3)]   # the head's own axes, for its painted edges
    bar(top_ + fwd_ * 0.065, top_ + fwd_ * 0.08, 0.05, "metal", sides=8)                              # the striking face
    for d_ in (-fwd_, u, -u):
        bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.016, radius2=0.0, depth=0.07, location=tuple(top_ + d_ * 0.08))
        o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d_); add(o, "iron")   # spikes
    module("Body")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **dict(tunic="48493e", tunicd="2b2c25", tunicl="606154", breeches="414237", breechesd="282921",
                    hood="4c4e46", hoodd="303229", mask="4a4e40", maskd="2f3229", lens="56665a", lensd="232c26", lensl="c4d4c8",
                    plate="676b63", plated="3a3d37", platel="969a8f", boot="221d18", bootd="15120f", bootl="3e342a",
                    pad="6e4c30", padd="45301e", padl="8e6842", bag="5a523c", bagd="3a3528", bagl="726a50",
                    rust="5a3a24", rustd="3e2818", band="5e1a14", bandl="7a2a1e", gren="44483a", grend="2a2d24")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def brace(x, z): return abs(abs(x) - (0.09 + (z - 1.0) * 0.03)) < 0.0135 and 1.0 < z   # as ww1_paint's braces
    def detail(base, p, n, ao):   # detail pass (2026-11-10): the solid kit painted part by part (None: not one of these)
        x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        def lt(c_, metal=False, grime=0.0): return lit(c_, n, ao, metal, grime, p)
        if base == "webbing" and (p - SACK).length < 0.1:   # the grenade bag: a drawstring neck, sagging folds, a stencilled mark
            q = p - SACK
            if q.z > 0.05: return C["ink"] if (q.y * 160) % 1.0 < 0.3 else lt(C["bagd"])
            if abs(q.z - 0.045) < 0.005: return C["ink"]
            if n.x > 0.5 and abs(q.y) < 0.018 and abs(q.z + 0.005) < 0.02 and abs(q.y) + abs(q.z + 0.005) < 0.022: return C["band"]   # a red diamond
            if math.sin(q.z * 110 + q.y * 35) > 0.88: return lt(C["bagd"])
            return lt(C["bagl"] if s_ > 0.5 else C["bag"], grime=0.25)
        if base in ("wood", "metal") and (p - SACK).length < 0.17 and p.z > SACK.z:   # the grenades' handles and caps
            if base == "metal": return C["ink"] if s_ < -0.2 else lt(C["gren"] if s_ < 0.5 else C["metall"], metal=True)
            return C["brass"] if p.z < SACK.z + 0.04 else psx_kit(C, "wood", p, n, ao)
        if base in ("cloth", "brass") and (p - CANT).length < 0.08:   # the water bottle: felt cover, a seam round the rim, the cap
            q = p - CANT; r_ = math.hypot(q.y / 0.8, q.z)
            if base == "brass": return C["brassl"] if s_ > 0.4 else C["brass"]
            if abs(n.x) > 0.6:
                if r_ > 0.044: return C["ink"]
                if r_ > 0.038: return C["clothd"]
                return lt(C["clothl"] if s_ > 0.5 else C["cloth"])
            if abs(q.x) < 0.003: return C["clothd"]
            return lt(C["cloth"], grime=0.25)
        if base in ("leather", "wood", "iron") and (p - KN).length < 0.13 and p.z < 0.6:   # the boot knife
            if base == "leather":
                t = (p - KN).dot(shin)
                if t > 0.088: return C["metall"]                                                       # the chape
                return C["ink"] if abs(t - 0.03) < 0.004 else lt(C["leatherl"] if s_ > 0.4 else C["leather"])
            if base == "iron": return C["ironl"] if s_ > 0.3 else C["iron"]
            return C["ink"] if abs((p - KN).dot(shin) + 0.03) < 0.004 else psx_kit(C, "wood", p, n, ao)
        if base in ("wood", "iron") and p.y > 0.05 and segd(p, SP0, SP1)[0] < 0.07 and p.z < 1.4:   # the spade on the back
            q = p - SP0; al = q.dot(spd); ac = q.dot(Vector((spd.z, 0, -spd.x)))
            if base == "wood":
                t_ = (p - SP0).dot(spd)
                if abs(t_ - 0.14) < 0.012: return C["ink"] if abs(t_ - 0.14) > 0.009 else lt(C["leather"])   # its strap
                return psx_kit(C, "wood", p, n, ao)
            if n.y < -0.5: return C["dark"]
            if abs(ac) > 0.033 or abs(al) > 0.041: return C["ink"]
            if abs(ac) > 0.027 or al < -0.034: return C["ironl"]                                       # the worn bright edge
            if abs(ac) < 0.004 and al > -0.005: return C["irond"]                                      # the pressed rib
            if _nz.noise(p * 26) > 0.35: return lt(C["rust"] if _nz.noise(p * 60) > -0.2 else C["rustd"])
            return lt(C["iron"], metal=True)
        if base in ("iron", "metal") and (p - top_).length < 0.16:   # the hammer head: bright worn edges, a weld seam, rivets, rust
            q = p - top_; a_, b_, c_ = (q.dot(HAX[k]) for k in range(3))
            if base == "metal":   # the striking face: a bright worn rim round a dark pitted face
                return C["ironl"] if (p - (top_ + fwd_ * 0.08)).length < 0.03 and s_ > -0.4 else lt(C["iron"], metal=True)
            if abs(a_) > 0.067 or abs(b_) > 0.044 or abs(c_) > 0.044:   # a spike: dark root, bright point
                return C["ironl"] if q.length > 0.1 else lt(C["irond"], metal=True)
            e2 = sorted((0.065 - abs(a_), 0.0425 - abs(b_), 0.0425 - abs(c_)))
            if e2[1] < 0.004: return C["ink"]
            if e2[1] < 0.009: return C["ironl"]                                                        # the worn edges
            if abs(a_ + 0.012) < 0.004: return C["irond"]                                               # a weld seam round it
            other = b_ if abs(c_) > abs(b_) else c_   # across the face this point is on
            for ax_ in (-0.035, 0.03):   # two rivets down the middle of each side face
                dd = math.hypot(a_ - ax_, other)
                if dd < 0.006: return C["metall"]
                if dd < 0.009: return C["ink"]
            if _nz.noise(p * 28) > 0.45: return lt(C["rust"] if _nz.noise(p * 70) > -0.2 else C["rustd"])
            return lt(C["plate"] if s_ < 0.6 else C["platel"], metal=True)
        if base == "wood" and (p - hl).dot(u) < 0.07 and segd(p, hl - u * 0.05, top_)[0] < 0.03:   # a leather grip bound round the haft's foot
            t = (p - hl).dot(u); ang = math.atan2((p - hl).dot(side), (p - hl).dot(fwd_))
            return C["ink"] if (t * 70 + ang / math.pi) % 1.0 < 0.22 else lt(C["leatherl"] if s_ > 0.4 else C["leather"])
        if base == "iron" and z > 1.3 and abs(x) > 0.12 and (p - bf).length > 0.12 and LAMES:   # the shoulder lames: a rolled rim, a lame line, rivets
            c0, ax0, ay0 = min(LAMES, key=lambda l: (p - l[0]).length)
            a_, b_ = (p - c0).dot(ax0) / 0.07, (p - c0).dot(ay0) / 0.08
            rr = math.hypot(a_, b_)
            if rr > 0.88: return C["ink"] if rr > 0.95 else C["platel"]
            for ra, rb in ((0.62, 0.0), (-0.62, 0.0), (0.0, 0.66)):
                dd = math.hypot((a_ - ra) * 0.07, (b_ - rb) * 0.08)
                if dd < 0.0065: return C["brassl"] if (a_ - ra) < 0 else C["brass"]
                if dd < 0.0095: return C["ink"]
            if abs(math.sin((z - 1.42) * 90)) < 0.12: return C["ink"]
            if _nz.noise(p * 30) > 0.5: return lt(C["rust"])
            return lt(C["platel"] if s_ > 0.55 else C["plate"], metal=True)
        if base == "iron" and (p - bf).length < 0.12:   # the brow plate: a light top edge, dark under it, a row of bolts, scratches
            q = p - bf
            if abs(q.x) > 0.066: return C["ink"]
            if n.y < -0.3 and abs(abs(q.x) - 0.045) < 0.007 and abs(q.z) < 0.007: return C["metall"] if q.z > 0 else C["ink"]
            if n.y < -0.3 and abs(q.z - (q.x * 0.6 + 0.01)) < 0.0025 and -0.02 < q.x < 0.025: return C["ironl"]   # a bright scratch
            return lt(C["ironl"] if n.z > 0.5 else (C["irond"] if n.z < -0.3 else C["iron"]), metal=True)
        return None
    def kit(base, p, n, ao):
        x, y, z = p.x, p.y, p.z
        r = mask(C, base, p, n, ao)
        if r is not None: return r
        r = detail(base, p, n, ao)
        if r is not None: return r
        if base == "wood":   # the hammer's haft: iron bands near the lower fist
            t = (p - hl).dot(u)
            for b_ in (0.1, 0.24):
                if abs(t - b_) < 0.014: return C["ink"] if abs(t - b_) > 0.01 else lit(C["ironl"] if n.dot(PSX_LIGHT) > 0.4 else C["iron"], n, ao, metal=True, p=p)
            return None
        if base not in ("tunic", "breeches", "boots"): return None
        side_, along, ad = psx_arm(p)
        on_arm = ad < 0.075 and (abs(x) > 0.16 or y < -0.16 or z > 1.41) and z > 1.0
        if base == "tunic" and not on_arm and brace(x, z):   # the braces with ink edges a texel wide (ww1_paint's thinner ones broke into dashes on the dark wool)
            dd = abs(abs(x) - (0.09 + (z - 1.0) * 0.03))
            if dd > 0.0072: return C["ink"]
            return lit(C["webbingl"] if dd < 0.003 and n.dot(PSX_LIGHT) > 0.3 else C["webbing"], n, ao, p=p)
        if base == "tunic" and y < 0 and 0.955 < z < 1.045 and (0.04 < abs(x) < 0.09 or 0.105 < abs(x) < 0.155):   # the four pouches, tidier lines
            u_ = abs(x) - (0.065 if abs(x) < 0.1 else 0.13)
            if abs(u_) > 0.017 or z < 0.964 or z > 1.036: return C["ink"]
            if abs(z - 1.016) < 0.0045: return C["ink"]
            if abs(u_) < 0.006 and abs(z - 1.006) < 0.006: return C["brassl"] if z > 1.006 else C["brass"]
            return lit(C["webbingl"] if z > 1.016 else C["webbing"], n, ao, p=p)
        if on_arm and side_ == "L" and 0.38 < along < 0.56 and base == "tunic":   # the assault detachment's armband: red, a pale stripe
            if along < 0.395 or along > 0.545: return C["ink"]
            return lit(C["webbingl"] if abs(along - 0.47) < 0.018 else C["band"], n, ao, p=p)
        if base in ("breeches", "boots") and 0.035 < z < 0.6 and not 0.35 < z < 0.41 and _nz.noise(p * Vector((26, 26, 14)) + Vector((3, 1, 7))) > 0.48 - (0.6 - z) * 0.6:   # mud splashed up the legs
            return lit(C["mud"] if _nz.noise(p * 40) > -0.3 else C["breechesd"].lerp(C["mud"], 0.5), n, ao, p=p)
        if z < 0.405:   # the tall boots: pull-on leather to below the knee, creased at the ankle, a strap at the top
            if z < 0.022: return lit(C["sole"], n, ao, p=p)
            if z < 0.03 or z > 0.396: return C["ink"]
            if 0.356 < z < 0.374: return C["ink"] if z < 0.36 or z > 0.37 else lit(C["leatherl"], n, ao, p=p)
            if 0.1 < z < 0.2 and math.sin(z * 260 + x * 40) > 0.75: c = C["bootd"]
            elif n.dot(PSX_LIGHT) > 0.62: c = C["bootl"]
            else: c = C["boot"]
            return lit(c, n, ao, grime=0.3 * max(0.0, (0.2 - z) / 0.17), p=p)
        for k_ in knees:   # the leather knee pads, strapped round the leg
            e = p - k_
            if abs(e.x) < 0.085 and abs(e.y) < 0.12 and abs(e.z) < 0.09:
                if abs(e.z - 0.075) < 0.008 or abs(e.z + 0.07) < 0.008:   # the straps
                    return C["ink"] if abs(abs(e.z) - 0.0725) > 0.005 else lit(C["leather"], n, ao, p=p)
                if e.y < 0.02 and n.y < -0.1:
                    d = (e.x / 0.048) ** 2 + (e.z / 0.062) ** 2
                    if d < 1.0:
                        if d > 0.8: return C["ink"]
                        if math.hypot(e.x, e.z - 0.035) < 0.006: return C["brassl"]
                        c = C["padl"] if e.z > 0.02 and n.dot(PSX_LIGHT) > 0.3 else (C["padd"] if e.z < -0.03 else C["pad"])
                        return lit(c, n, ao, grime=0.25, p=p)
        if z < 0.44 and base != "tunic":   # the breeches bloused over the boot tops
            return lit(C["breechesd"] if math.sin(z * 300 + x * 50) > 0.6 else C["breeches"], n, ao, grime=0.2, p=p)
        top_p = 1.315 - 1.5 * x * x                                       # the chest plate: two riveted lames, the braces over them
        if base == "tunic" and not on_arm and y < 0 and 1.045 < z < top_p and abs(x) < 0.135 and not brace(x, z):
            ed = min(z - 1.045, top_p - z, 0.135 - abs(x))
            if ed < 0.008: return C["ink"]
            RIV = [(sx * 0.112, rz) for sx in (-1, 1) for rz in (1.075, 1.2)] + [(0, 1.29), (-0.05, 1.075), (0.05, 1.075)]
            r_ = psx_dot(p, [Vector((rx, y, rz)) for rx, rz in RIV], C, 0.0065)
            if r_ is not None: return r_
            for rx, rz in RIV:   # rust weeping down from the rivets (detail pass 2026-11-10)
                if abs(x - rx) < 0.005 and rz - 0.045 < z < rz - 0.01 and _nz.noise(Vector((rx * 40, 0, z * 30))) > -0.1: return lit(C["rust"], n, ao, p=p)
            if 1.1 < z < 1.16 and abs(z - 1.13 - (x - 0.04) * 0.5) < 0.0025 and 0.0 < x < 0.08: return C["platel"]   # a bright gouge
            c = C["plate"]
            if abs(z - 1.17) < 0.005: c = C["ink"]
            elif 0 < 1.17 - z < 0.016: c = C["plated"]
            elif 0 < z - 1.17 < 0.008 or (ed < 0.014 and z > 1.25): c = C["platel"]
            elif abs(x) < 0.006: c = C["platel"]                                                     # the ridge
            return lit(c, n, ao, metal=True, p=p)
        return None
    PAINT = ww1_paint(C, extra=kit, hips=False)

def lieutenant():
    # Lieutenant (2026-11-03, third Principality figure, class B, 32 mm): an original WWI-crusader officer on the owner's
    # reference images as cues, not a copy of the miniature, the art or any paint job. A long green greatcoat worn open
    # with broad lapels over a steel breastplate with medals, a Sam Browne belt and cross strap, breeches, puttees and
    # ankle boots; a crested steel helmet in the seat colour (officer_helm) over a mail collar, a blank mannequin face (owner:
    # no gas mask on this one);
    # standing easy, the left fist on the hip, a curved sword resting on the right shoulder, a large oval shield with a
    # patriarchal cross slung on the back (LEADER). Painted PSX look (2026-11-10, as the Combat Engineer): a smooth
    # low-poly body, the greatcoat's long skirt draped, toeless boot hulls; the breastplate with its lames, rivets and
    # medals, the lapels, collar, Sam Browne belt and cross strap, the coat's seams, pockets, buttons and half belt, the
    # map case on the right hip, the breeches, puttees, boots and gloves painted (ww1_paint for the legs and sleeves).
    # Solid only for the silhouette: Coat (the long skirt), Helmet (the crested helm, the mail collar), Back (shield), Weapon
    # (sword), Accent (the helm and the shield's face).
    global BODY_BUDGET, TEX_SIZES, PAINT; BODY_BUDGET = 1000; TEX_SIZES = {"Body": 1024, "Coat": 1024, "Back": 512, "Weapon": 512, "Hip": 512, "Helmet": 512}
    from mathutils import noise as _nz
    def pose(r):
        # (2026-11-12, dynamic) leading the advance: striding out, the sword thrust up and forward, looking back to his men
        legs(r, L=(0.15, -0.28, 8), R=(-0.14, 0.2, 30), heel={"R": 0.06})
        human.aim(r, "spine03", P(0, -0.07, 1.4))
        human.reach(r, "R", P(-0.3, -0.2, 1.3), P(-0.24, -0.5, 1.46))     # the sword arm thrust up and forward
        human.reach(r, "L", P(0.35, 0.06, 1.18), P(0.24, -0.02, 1.02))    # the left fist on the hip
    global TWIST, LOOK; TWIST, LOOK = 12, -24
    hands, hp, top = human_body(pose, dress={"foot": "boots", "shin": "puttee", "thigh": "breeches", "torso": "tunic"}, head="mannequin",
                                mitts="leather", shape="male-young-averagemuscle-averageweight")
    surf = ww1_uniform(bands=False)   # the loose wool and the tunic's skirt; the puttee tapes are painted
    toeless_feet()
    under = [o for o in MODULES["Body"] if o.name.startswith("cloth")]
    hem_t = min(v.co.z for o in under for v in o.data.vertices)
    # the greatcoat's long skirt, worn open at the front, hanging to mid-shin over the tunic skirt; in its own node (Coat),
    # so its texture does not take the chest's texels
    module("Coat")
    coat = cloth_cone(0, 0.005, 0.99, 0.3, 0.18, 0.26, "greatcoat", sy=0.82, keep=FRONT(32), tris=130, thick=0.012, extra=under, rows=8)
    hem_c = min(v.co.z for v in coat.data.vertices)
    module("Helmet")
    c0 = officer_helm()   # the face shows under the brim
    # a mail collar round the neck under the helm, down onto the shoulders
    nz = NECK.z if hasattr(NECK, "z") else c0.z - 0.16
    bpy.ops.mesh.primitive_cone_add(vertices=12, radius1=0.095, radius2=0.064, depth=0.1, end_fill_type='NOTHING', location=(c0.x, c0.y + 0.012, nz + 0.02))
    o = bpy.context.object; o.scale = (1, 0.9, 1); o.modifiers.new("sol", "SOLIDIFY").thickness = 0.01; add(o, "mail")
    module("Back")
    # a large oval shield slung on the back, curved round the body, in the seat colour with an iron rim and a brass
    # patriarchal cross (two bars, the upper shorter) with ball ends
    sc = surf(0.02, 1.18, front=False, out=0.1); t_ = 0.2   # leaning a little
    def L(lx, lz, out=0.0):
        x_, z_ = lx * math.cos(t_) - lz * math.sin(t_), lx * math.sin(t_) + lz * math.cos(t_)
        return sc + Vector((x_, -1.2 * lx * lx + out, z_))
    ring = [(0.17 * math.sin(2 * math.pi * k / 24), 0.3 * math.cos(2 * math.pi * k / 24)) for k in range(24)]
    me = bpy.data.meshes.new("shield"); me.from_pydata([tuple(L(0, 0))] + [tuple(L(a_, b_)) for a_, b_ in ring], [], [(0, 1 + k, 1 + (k + 1) % 24) for k in range(24)])
    sh = bpy.data.objects.new("shield", me); scn.collection.objects.link(sh); sh.modifiers.new("sol", "SOLIDIFY").thickness = 0.016; add(sh, "accent")
    for k in range(0, 24, 2): bar(L(*ring[k], out=0.01), L(*ring[(k + 2) % 24], out=0.01), 0.011, "iron", sides=3)   # the rim
    for a_, b_ in (((0, -0.24), (0, 0.24)), ((-0.07, 0.14), (0.07, 0.14)), ((-0.11, 0.03), (0.11, 0.03))):
        bar(L(*a_, out=0.014), L(*b_, out=0.014), 0.012, "brass", sides=4)
        for e_ in (a_, b_): sphere(tuple(L(*e_, out=0.014)), 0.017, "brass", seg=5, rings=3)
    module("Weapon")
    # the curved sword resting on the right shoulder: the grip through the right fist, the blade up and back
    fr, d = FISTS["R"]; want = Vector((0.0, -0.6, 0.8))   # (2026-11-12) thrust up and forward, no longer resting on the shoulder
    e = (want - d * want.dot(d) * 0.3).normalized(); side = e.cross(Vector((1, 0, 0))).normalized()   # the edge faces forward
    if side.y > 0: side = -side
    base, Lb, w = fr + e * 0.055, 0.5, 0.036
    def at(t, c): return base + e * t - side * (0.18 * (t / Lb) ** 2 * Lb * 0.25) + side * c   # the blade bowed back
    outline = [at(0, w / 2), at(Lb * 0.45, w * 0.55), at(Lb * 0.85, w * 0.6), at(Lb, -w * 0.3), at(Lb * 0.85, -w * 0.4), at(Lb * 0.45, -w / 2), at(0, -w / 2)]
    me = bpy.data.meshes.new("blade"); me.from_pydata([tuple(p_) for p_ in outline], [], [list(range(len(outline)))])
    bl = bpy.data.objects.new("blade", me); scn.collection.objects.link(bl); bl.modifiers.new("sol", "SOLIDIFY").thickness = 0.007; add(bl, "metal")
    gx = e.cross(side).normalized()
    bar(base - gx * 0.045, base + gx * 0.045, 0.009, "brass", sides=4)                    # crossguard
    bar(fr - e * 0.06, fr + e * 0.05, 0.012, "leather", sides=4)                          # grip
    sphere(tuple(fr - e * 0.07), 0.016, "brass", seg=5, rings=3)                          # pommel
    module("Hip")
    # detail pass (2026-11-10): a holstered revolver on the left front hip, the map case on the right made solid
    coat.data.update(); bpy.context.view_layer.update()
    human_ = bpy.data.objects["human"]
    def surf2(o_, d_, out=0.012):   # the outermost point of the body, the tunic skirt or the coat seen from o_ along d_
        best = None
        for ob in (human_, coat, *under):
            ok, at, *_ = ob.ray_cast(o_, d_)
            if ok and (best is None or (at - o_).length < (best - o_).length): best = at
        return (best if best is not None else o_ + d_ * 0.9) - d_ * out
    HOL = surf2(Vector((0.155, -1.0, 0.9)), Vector((0, 1, 0)), 0.0) + Vector((0, -0.02, 0))
    box(tuple(HOL), (0.055, 0.035, 0.12), "leather", rot=(0, math.radians(-12), 0))
    BUTT = HOL + Vector((-0.012, 0.0, 0.075))
    bar(BUTT - Vector((0, 0, 0.02)), BUTT + Vector((-0.012, -0.006, 0.03)), 0.012, "wood", sides=4)   # the revolver's butt out of it
    bar(HOL + Vector((0.01, 0.0, 0.06)), surf2(Vector((0.15, -1.0, 1.0)), Vector((0, 1, 0)), 0.006), 0.006, "leather", sides=3)   # its loop up to the belt
    CASE = surf2(Vector((-1.0, -0.005, 0.885)), Vector((1, 0, 0)), 0.0) + Vector((-0.016, 0, 0))
    box(tuple(CASE), (0.03, 0.13, 0.12), "leather")
    bar(CASE + Vector((0, 0.0, 0.06)), surf2(Vector((-1.0, -0.005, 1.0)), Vector((1, 0, 0)), 0.006), 0.007, "leather", sides=3)   # its strap up to the belt
    BINO = surf2(Vector((-0.095, -1.0, 0.9)), Vector((0, 1, 0)), 0.0) + Vector((0, -0.03, 0))      # a binocular case on the right front of the belt
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.03, depth=0.08, location=tuple(BINO)); add(bpy.context.object, "leather")
    sd_ = Vector((-0.8, -0.6, 0)).normalized()   # the empty scabbard hung from the left hip, down the back of the coat
    SCB = [surf2(Vector((0.0, 0.08, zz)) - sd_ * 1.0, sd_, 0.018) for zz in (0.96, 0.73, 0.5)]
    for a_, b_ in zip(SCB, SCB[1:]): bar(a_, b_, 0.014, "leather", sides=4)
    bar(SCB[-1], SCB[-1] + (SCB[-1] - SCB[-2]).normalized() * 0.04, 0.012, "brass", sides=4)       # its chape
    bar(SCB[0] - (SCB[1] - SCB[0]).normalized() * 0.01, SCB[0] + (SCB[1] - SCB[0]).normalized() * 0.03, 0.017, "brass", sides=4)   # its throat
    module("Body")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **dict(tunic="4e5838", tunicd="2e3521", tunicl="66714a", coat="4e5838", coatd="2e3521", coatl="66714a",
                    plate="5c6062", plated="34363a", platel="8c9092", mannequin="cfc4b0", mannequind="a49a88",
                    leather="4a3020", leatherl="6c4a30", ribbon1="6a1a14", ribbon2="2a3a6a", ribbon3="a49460",
                    mail="3c3e42", maill="5c5e62", steel="8a8c90", steell="b8babc", case="4a3424", casel="6a4c34",
                    steeld="54565a", braid="a48d52", braidd="6a5a30", rust="5a3a24")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def edge(q, h, m1):   # in a box of half-sizes h, local point q: on an edge (within m1 of two faces)
        return sum(1 for k in range(3) if h[k] - abs(q[k]) < m1) >= 2
    def detail(base, p, n, ao):   # detail pass (2026-11-10): the new kit and the painted details (None: not here)
        x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        def lt(c_, metal=False, grime=0.0): return lit(c_, n, ao, metal, grime, p)
        if base in ("leather", "wood") and (p - HOL).length < 0.12 and z < 1.0:   # the holster: flap with a brass stud, stitched edges, the revolver's chequered butt
            if base == "wood": return C["woodl"] if s_ > 0.6 else (C["wood"] if s_ > 0.0 else C["woodd"])
            q = p - HOL; ca, sa = math.cos(math.radians(12)), math.sin(math.radians(12))
            q = Vector((q.x * ca - q.z * sa, q.y, q.x * sa + q.z * ca))
            if abs(q.x) > 0.03 or abs(q.z) > 0.062: return lt(C["leatherl"] if s_ > 0.5 else C["leather"])   # its loop
            if edge(q, (0.0275, 0.0175, 0.06), 0.004): return C["ink"]
            if q.y < 0 and abs(q.z - 0.025) < 0.004: return C["ink"]                                    # the flap's edge
            if q.y < 0 and math.hypot(q.x, q.z - 0.012) < 0.006: return C["brassl"] if q.z > 0.012 else C["brass"]
            if q.y < 0 and 0.0275 - abs(q.x) < 0.008: return lt(C["leatherl"])                          # stitched edge
            return lt(C["leatherl"] if q.z > 0.025 and s_ > 0.3 else C["leather"], grime=0.15)
        if base == "leather" and (p - CASE).length < 0.12 and x < -0.1:   # the map case: a flap, a brass catch, a window of map
            q = p - CASE
            if abs(q.x) > 0.016 or abs(q.y) > 0.066 or abs(q.z) > 0.061: return lt(C["casel"] if s_ > 0.5 else C["case"])   # the strap
            if edge(q, (0.015, 0.065, 0.06), 0.004): return C["ink"]
            if n.x < -0.5:
                if abs(q.z - 0.028) < 0.004: return C["ink"]
                if abs(q.y) < 0.007 and abs(q.z - 0.016) < 0.007: return C["brassl"] if q.z > 0.016 else C["brass"]
                if q.z < 0.0 and abs(q.y) < 0.045 and q.z > -0.045:   # a celluloid window over the map: pale paper, contour lines
                    if abs(q.y) > 0.04 or q.z < -0.04 or q.z > -0.004: return C["ink"]
                    return C["ribbon3"] if (q.y * 0.6 + q.z) * 90 % 1.0 < 0.25 else C["bone"]
            return lt(C["casel"] if q.z > 0.028 else C["case"], grime=0.15)
        if base == "leather" and (p - BINO).length < 0.07:   # the binocular case: a lid with an ink rim and a brass stud
            q = p - BINO
            if abs(q.z - 0.02) < 0.004 or (n.z > 0.6 and math.hypot(q.x, q.y) > 0.025): return C["ink"]
            if q.y < 0 and abs(q.x) < 0.006 and abs(q.z - 0.01) < 0.006: return C["brassl"] if q.z > 0.01 else C["brass"]
            return lt(C["leatherl"] if q.z > 0.02 or s_ > 0.55 else C["leather"])
        if base == "leather" and min(segd(p, a_, b_)[0] for a_, b_ in zip(SCB, SCB[1:])) < 0.03:   # the scabbard: a sling ring, a worn highlight
            t = (p - SCB[0]).length
            if abs(t - 0.06) < 0.008: return C["ink"] if abs(t - 0.06) > 0.005 else C["brass"]
            return lt(C["leatherl"] if s_ > 0.45 else C["leather"])
        if base == "metal" and (p - fr).length > 0.05:   # the blade: a bright edge, a dark spine, a fuller down its first half
            t = (p - base_).dot(e); c_ = (p - base_ - e * t + side * (0.18 * (max(t, 0) / Lb) ** 2 * Lb * 0.25)).dot(side)
            if c_ > w * 0.32: return C["steell"]
            if c_ < -w * 0.36: return lt(C["steeld"], metal=True)
            if t < Lb * 0.6 and abs(c_ + 0.002) < 0.0045: return C["steeld"]
            return lit(C["steell"] if s_ > 0.5 else C["steel"], n, ao, metal=True, p=p)
        if base == "leather" and segd(p, fr - e * 0.06, fr + e * 0.05)[0] < 0.016:   # the grip (not the glove round it): twisted wire binding
            return C["braidd"] if ((p - fr).dot(e) * 160) % 1.0 < 0.4 else lt(C["leatherl"] if s_ > 0.3 else C["leather"])
        if base == "iron" and p.y > 0.05:   # the shield's iron rim: rivets, rust
            if (math.atan2(p.x - sc.x, p.z - sc.z) * 24 / math.pi) % 1.0 < 0.18: return C["ironl"] if s_ > 0.2 else C["ink"]
            if _nz.noise(p * 30) > 0.45: return lt(C["rust"])
            return lt(C["ironl"] if s_ > 0.6 else C["iron"], metal=True)
        if base == "brass" and p.y > 0.05:   # the shield's brass cross: an engraved line down each bar, worn bright
            return C["brassl"] if s_ > 0.55 else (C["braidd"] if s_ < -0.1 else C["brass"])
        if base == "greatcoat" and z < hem_c + 0.07 and _nz.noise(p * Vector((24, 24, 12)) + Vector((1, 5, 2))) > 0.3 - (hem_c + 0.07 - z) * 6:   # mud thrown up on the hem
            return C["ink"] if z < hem_c + 0.008 else lt(C["mud"] if _nz.noise(p * 50) > -0.3 else C["coatd"].lerp(C["mud"], 0.5))
        if base in ("puttee", "boots", "breeches") and z < 0.3 and z > 0.03 and _nz.noise(p * Vector((26, 26, 14)) + Vector((3, 1, 7))) > 0.45 - (0.3 - z) * 1.2:
            return lt(C["mud"] if _nz.noise(p * 40) > -0.3 else C["putteed"].lerp(C["mud"], 0.5))   # mud splashed up the boots and puttees
        if base == "tunic":
            side_, along, ad = psx_arm(p)
            for sx in (1, -1):   # shoulder boards from the collar to the shoulder, two brass rank stars on each
                sh = JOINTS["upperarm01.L" if sx > 0 else "upperarm01.R"]
                if n.z > 0.35 and z > sh.z - 0.035 and abs(x) > 0.05 and x * sx > 0:
                    dd, tt = segd(Vector((x, y, 0)), Vector((sx * 0.06, sh.y, 0)), Vector((sh.x, sh.y, 0)))
                    if dd < 0.02:
                        if dd > 0.0145 or tt > 0.96: return C["ink"]
                        L_ = (Vector((x, y, 0)) - Vector((sx * 0.06, sh.y, 0))).length
                        for st in (0.035, 0.06):
                            if abs(L_ - st) < 0.007 and dd < 0.007: return C["brassl"] if s_ > 0.5 else C["brass"]
                        if tt < 0.12 and dd < 0.006: return C["braid"]                                   # its button
                        return lt(C["coatl"] if s_ > 0.5 else C["coat"])
            if ad < 0.075 and abs(along - 1.7) < 0.06 and (abs(x) > 0.16 or y < -0.16 or z > 1.41) and z > 1.0:   # cuff rank: a band of braid
                return C["braidd"] if abs(along - 1.7) > 0.042 else lt(C["braid"] if s_ > 0.2 else C["braidd"])
            if strap(x, z) < 0.021 and z > 1.03 and y < 0:   # the cross strap's brass stud and stitching
                q2 = Vector((x, z)) - (S0 + (S1 - S0) * 0.3)
                if q2.length < 0.011: return C["brassl"] if q2.y > 0 else C["brass"]
                if q2.length < 0.015: return C["ink"]
            if 0.972 < z < 1.028 and y < 0 and 0.03 < x < 0.07 and any(math.hypot(x - hx_, z - 1.0) < 0.004 for hx_ in (0.04, 0.055)): return C["ink"]   # belt holes
            if 0.972 < z < 1.028 and y < 0 and abs(x + 0.045) < 0.007: return C["ink"] if abs(x + 0.045) > 0.004 else lt(C["leatherl"])   # the keeper
        return None
    base_ = base
    nz_ = NECK.z
    S0, S1 = Vector((0.12, 1.47)), Vector((-0.15, 0.99))   # the cross strap, left shoulder to right hip, front and back (x, z)
    def strap(x, z):
        d_ = S1 - S0; t = max(0.0, min(1.0, (Vector((x, z)) - S0).dot(d_) / d_.length_squared)); return (Vector((x, z)) - (S0 + d_ * t)).length
    def belt(x, y, z, n, ao, p):   # the Sam Browne belt, its brass buckle at the front
        if z < 0.972 or z > 1.028: return C["ink"]
        if y < 0 and abs(x) < 0.026:
            if abs(x) > 0.021 or abs(z - 1.0) > 0.024: return C["ink"]
            return C["dark"] if abs(x) < 0.01 and abs(z - 1.0) < 0.012 else (C["brassl"] if n.dot(PSX_LIGHT) > 0.4 else C["brass"])
        return lit(C["leatherl"] if abs(z - 1.0) < 0.004 else C["leather"], n, ao, p=p)
    def extra(base, p, n, ao):
        x, y, z = p.x, p.y, p.z
        r_ = detail(base, p, n, ao)
        if r_ is not None: return r_
        if base == "mannequin":   # the blank face: smooth pale plaster
            return lit(C["mannequin"] if n.dot(PSX_LIGHT) > 0.0 else C["mannequind"], n, ao, p=p)
        if base == "mail":   # rings in rows
            return C["ink"] if (z * 260) % 1.0 < 0.3 and (math.atan2(x - c0.x, y - c0.y) * 30 + (z * 130 // 1) * 0.5) % 1.0 < 0.4 else lit(C["maill"] if n.dot(PSX_LIGHT) > 0.4 else C["mail"], n, ao, metal=True, p=p)
        if base == "metal" and (p - fr).length > 0.05:   # the blade: a bright edge, a fuller down the middle
            return lit(C["steell"] if n.dot(PSX_LIGHT) > 0.3 else C["steel"], n, ao, metal=True, p=p)
        if base == "greatcoat":   # the coat's long skirt: open front edges, buttons, pockets, the map case, folds, a muddy hem
            a = math.degrees(math.atan2(x, -y)); aa = abs(a)
            if z < hem_c + 0.008: return C["ink"]
            if z > 0.975: return belt(x, y, z, n, ao, p) if z < 1.03 else lit(C["coatd"], n, ao, p=p)
            if aa < 38: return C["ink"] if aa < 34.5 else lit(C["coatl"], n, ao, p=p)               # the front edges
            for bz in (0.92, 0.82, 0.72):
                if a > 0 and (Vector((aa - 42, (z - bz) * 300))).length < 2.8: return C["brassl"] if z > bz else C["brass"]
            if x < -0.15 and n.x < -0.3 and -0.075 < y < 0.065 and 0.82 < z < 0.95:   # the map case on the right hip
                if z > 0.944 or z < 0.826 or y < -0.069 or y > 0.059: return C["ink"]
                if abs(z - 0.915) < 0.003: return C["ink"]
                if abs(y + 0.005) < 0.007 and abs(z - 0.9) < 0.007: return C["brassl"]
                return lit(C["casel"] if z > 0.915 else C["case"], n, ao, p=p)
            if 125 < aa < 129 and z > 0.75: return C["ink"]                                   # side seams
            if aa > 176 and z < hem_c + 0.22: return C["ink"]                                 # the back vent
            if 55 < aa < 95 and 0.86 < z < 0.92 and not (x < -0.15 and z > 0.82):              # pocket flaps
                if z < 0.866 or aa < 57 or aa > 93: return C["ink"]
                return lit(C["coatd"], n, ao, p=p)
            if z < hem_c + 0.04: return lit(C["coatd"], n, ao, grime=0.5, p=p)
            f = (a / 28.0 + _nz.noise(Vector((a * 0.03, 0, z * 2))) * 0.3) % 1.0                  # long folds
            c = C["coatd"] if f < 0.09 else (C["coatl"] if f < 0.14 else C["coat"])
            return lit(c, n, ao, grime=0.35 * max(0.0, (0.6 - z) / 0.3), p=p)
        if base != "tunic": return None
        side_, along, ad = psx_arm(p)
        if ad < 0.075 and (abs(x) > 0.16 or y < -0.16 or z > 1.41) and z > 1.0: return None   # the sleeves: ww1_paint's
        front = y < 0
        if z < 0.97:   # the tunic's skirt in the coat's front opening
            return lit(C["coatd"] if z < hem_t + 0.012 or math.sin(x * 90) > 0.8 else C["coat"], n, ao, p=p)
        if z < 1.03: return belt(x, y, z, n, ao, p)
        if strap(x, z) < 0.021:
            dd = strap(x, z)
            return C["ink"] if dd > 0.016 else lit(C["leatherl"] if dd < 0.004 else C["leather"], n, ao, p=p)
        if z > nz_ - 0.04:   # the coat's turned-up collar
            if z < nz_ - 0.033: return C["ink"]
            return lit(C["coatd"] if n.dot(PSX_LIGHT) < 0.4 else C["coat"], n, ao, p=p)
        if front:
            xi = 0.085 + (z - 1.03) * 0.06; xo = xi + 0.035 + (z - 1.03) * 0.06            # the lapel's inner and outer edges
            if xi - 0.005 < abs(x) < xo + 0.005 and z > 1.03:                              # broad lapels, open to the belt
                if 1.296 < z < 1.318 and 0.1 < x < 0.16:                                   # medal ribbons on the left lapel
                    if z < 1.3 or z > 1.314 or x < 0.104 or x > 0.156: return C["ink"]
                    k = int((x - 0.104) / 0.0174)
                    return C["ink"] if (x - 0.104) % 0.0174 < 0.003 else C[("ribbon1", "ribbon2", "ribbon3")[min(k, 2)]]
                for mx in (0.114, 0.144):                                                   # two medals hanging under them
                    md = math.hypot(x - mx, z - 1.266)
                    if md < 0.013: return C["ink"] if md > 0.0095 else (C["brassl"] if z > 1.268 and x < mx else C["brass"])
                    if abs(x - mx) < 0.005 and 1.276 < z < 1.296: return C["ribbon1"] if abs(x - mx) < 0.003 else C["ink"]
                if abs(x) < xi or abs(x) > xo: return C["ink"]
                if abs(x) < xi + 0.006: return lit(C["coatl"], n, ao, p=p)               # the turned edge catching the light
                return lit(C["coatd"] if z > 1.36 else C["coat"], n, ao, p=p)
            xl = xi + 0.036                                                                 # (the breastplate below fills |x| < xi)
            top_ = 1.4 - 3.0 * x * x
            if abs(x) < xl - 0.036 and 1.03 <= z < top_:                                   # the breastplate
                ed = min(z - 1.03, top_ - z, xl - 0.036 - abs(x))
                if ed < 0.008: return C["ink"]
                r_ = psx_dot(p, [Vector((sx * (xi - 0.018), y, rz)) for sx in (-1, 1) for rz in (1.08, 1.2, 1.32)], C, 0.0065)
                if r_ is not None: return r_
                c = C["plate"]
                for L_ in (1.16, 1.1):                                                       # two lames at the bottom
                    if abs(z - L_) < 0.005: c = C["ink"]
                    elif 0 < L_ - z < 0.014: c = C["plated"]
                if c is C["plate"] and (ed < 0.016 and z > 1.3 or abs(x) < 0.006 and z > 1.16): c = C["platel"]   # rolled top edge, ridge
                return lit(c, n, ao, metal=True, p=p)
        else:
            if abs(x) < 0.004 and z > 1.075: return C["ink"]                                    # the back seam
            if 1.04 < z < 1.075 and abs(x) < 0.1:                                              # the half belt, two buttons
                if z < 1.045 or z > 1.07 or abs(x) > 0.095: return C["ink"]
                if math.hypot(abs(x) - 0.075, z - 1.0575) < 0.007: return C["brass"]
                return lit(C["coatl"], n, ao, p=p)
        if abs(n.x) > 0.94: return C["ink"]                                                    # side seams
        return lit(C["coatl"] if n.dot(PSX_LIGHT) > 0.62 else C["coat"], n, ao, p=p)
    PAINT = ww1_paint(C, extra=extra, hips=False)

def sallet(closed=False, m="accent", k=0.86):
    # The sallet (the owner's references, 2026-11-03; Principality headgear), lofted round the figure's head: a tall
    # egg-shaped skull rising to a ridge from brow to nape, a flat visor front, the eye slit straight across it at eye
    # level, a raised band from the slit round each side to a pivot rivet, a stepped seam down the upper visor, the tail
    # flaring out over the nape, and a brass flame (a little sword) on the right of the brow, in the seat colour.
    # Closed: the face plate comes down to the chin and only the dark slit shows; the head under it is removed (the
    # Yeoman and later figures). Open: the face plate is swung up on the side pivots to rest over the brow (owner) and
    # the plain head, shrunk by k to fit, shows under it (the Lieutenant). Returns the head's centre, for a coif or straps.
    import bmesh as _bm
    heads = [o for o in MODULES["Body"] if o.data.materials and o.data.materials[0].name in ("mannequin", "hood") and len(o.data.vertices) > 40]
    hd_ = max(heads, key=lambda o: max((o.matrix_world @ v.co).z for v in o.data.vertices))
    vs = [hd_.matrix_world @ v.co for v in hd_.data.vertices]
    lo = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs))); hi = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    c0 = (lo + hi) / 2; sw, sd, sh = (hi.x - lo.x) / 2 * k, (hi.y - lo.y) / 2 * k, (hi.z - lo.z) / 2 * k
    if closed:   # nothing shows under a closed helm
        MODULES["Body"].remove(hd_); bpy.data.objects.remove(hd_)
    else:        # the head shrunk to sit inside the helm
        mi = hd_.matrix_world.inverted()
        for v in hd_.data.vertices: v.co = mi @ (c0 + (hd_.matrix_world @ v.co - c0) * k)
    W, F, B = sw + 0.016, sd + 0.018, sd + 0.022
    zs = FACE_BOX["mid"].z + 0.004                     # the slit, at the eyes
    top, bot = c0.z + sh + 0.024, c0.z - sh - 0.006
    U, D = top - zs, zs - bot
    # rings from the crown down: (height, width, front, back, squareness); the slit is the gap between rings 5 and 6
    rings = [(zs + U * 0.94, 0.3, 0.5, 0.52, 2.0), (zs + U * 0.82, 0.62, 0.72, 0.74, 2.2), (zs + U * 0.62, 0.86, 0.9, 0.91, 2.4),
             (zs + U * 0.36, 0.97, 0.98, 0.98, 2.6), (zs + U * 0.12, 1.0, 1.0, 1.0, 2.8), (zs + 0.008, 1.0, 1.0, 1.0, 3.0),
             (zs - 0.008, 1.0, 1.0, 1.0, 3.0), (zs - D * 0.45, 1.0, 0.99, 1.04, 3.4), (zs - D * 0.8, 1.02, 0.98, 1.12, 3.6),
             (bot, 1.05, 0.97, 1.24, 3.6)]
    SEG = 18
    def ring_pt(z, ws, fs, bs, n, a, j):
        s, c = math.sin(a), math.cos(a)
        x = W * ws * math.copysign(abs(s) ** (2 / n), s)
        y = -(F * fs if c > 0 else B * bs) * math.copysign(abs(c) ** (2 / n), c)
        if j >= 8: z -= 0.03 * max(0.0, -c) * (j - 7) / 2   # the tail drops lower at the back
        return Vector((c0.x + x, c0.y + y, z))
    verts = [tuple(ring_pt(*r, 2 * math.pi * i / SEG, j)) for j, r in enumerate(rings) for i in range(SEG)]
    apex = len(verts); verts.append((c0.x, c0.y + 0.004, top))
    faces, plate = [], []
    for j in range(len(rings) - 1):
        for i in range(SEG):
            am = abs(math.remainder(2 * math.pi * (i + 0.5) / SEG, 2 * math.pi))
            q = (j * SEG + i, j * SEG + (i + 1) % SEG, (j + 1) * SEG + (i + 1) % SEG, (j + 1) * SEG + i)
            if not closed and ((j >= 6 and am < math.radians(64)) or (j == 5 and math.radians(58) <= am < math.radians(64))):
                plate.append(q); continue                                         # open: the face plate, raised below
            if j == 5 and am < math.radians(58): continue                        # the eye slit
            faces.append((j * SEG + i, j * SEG + (i + 1) % SEG, (j + 1) * SEG + (i + 1) % SEG, (j + 1) * SEG + i))
    faces += [(apex, (i + 1) % SEG, i) for i in range(SEG)]
    me = bpy.data.meshes.new("sallet"); me.from_pydata(verts, [], faces)
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    sh_ = bpy.data.objects.new("sallet", me); scn.collection.objects.link(sh_)
    def S(a, z, out=0.0):   # a point on the shell at angle a (0 the front) and height z, out from it
        d = Vector((math.sin(a), -math.cos(a), 0)); o_ = Vector((c0.x, c0.y, z))
        ok, at, *_ = sh_.ray_cast(o_ + d, -d)
        return (at if ok else o_ + d * W) + d * out
    sol = sh_.modifiers.new("sol", "SOLIDIFY"); sol.thickness = 0.007; sol.offset = -1.0
    add(sh_, m)
    if plate:   # open: the face plate swung up on the side pivots, resting over the brow
        piv = Vector((c0.x, c0.y, zs + 0.004))
        rot = Matrix.Translation(piv) @ Matrix.Rotation(math.radians(-99), 4, 'X') @ Matrix.Scale(1.02, 4) @ Matrix.Translation(-piv)
        used = sorted({v for f in plate for v in f}); at_ = {v: n for n, v in enumerate(used)}
        pm = bpy.data.meshes.new("visor"); pm.from_pydata([tuple(rot @ Vector(verts[v])) for v in used], [], [tuple(at_[v] for v in f) for f in plate])
        bm = _bm.new(); bm.from_mesh(pm); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(pm); bm.free()
        for f in pm.polygons: f.use_smooth = True
        vo = bpy.data.objects.new("visor", pm); scn.collection.objects.link(vo)
        vs_ = vo.modifiers.new("sol", "SOLIDIFY"); vs_.thickness = 0.007; vs_.offset = -1.0; add(vo, m)
    if closed:   # dark behind the slit
        bk = [S(a, zs, -0.014) for a in [math.radians(x) for x in range(-50, 51, 20)]]
        for a_, b_ in zip(bk, bk[1:]): bar(a_, b_, 0.012, "dark", sides=4)
    for x in (-1, 1):
        bd = [S(x * math.radians(t), zs - 0.014, 0.003) for t in range(60, 141, 20)]
        for a_, b_ in zip(bd, bd[1:]): bar(a_, b_, 0.009, m, sides=4)             # the band round the side
        sphere(tuple(S(x * math.pi / 2, zs + 0.004, 0.006)), 0.011, m, seg=6, rings=4)   # the pivot rivet
    sm = [S(math.radians(16) * (1 - t), zs + 0.012 + (U - 0.02) * t, 0.003) for t in (0, 0.25, 0.5, 0.75, 1.0)]
    for a_, b_ in zip(sm, sm[1:]): bar(a_, b_, 0.006, m, sides=4)                  # the visor's stepped seam
    f0, f1 = S(math.radians(-24), zs + 0.02, 0.006), S(math.radians(-22), zs + 0.085, 0.006)
    bar(f0, f1, 0.008, "brass", sides=4)                                          # the brass flame, a small sword
    bar(S(math.radians(-30), zs + 0.033, 0.007), S(math.radians(-17), zs + 0.033, 0.007), 0.004, "brass", sides=3)
    return c0

def officer_helm(m="accent", k=0.9):
    # The Lieutenant's helmet (the owner, 2026-12-22: the swung-up visor "looks STUPID"): a domed steel helm in the seat
    # colour with a level flared brim edged in iron, a comb from brow to nape with a brass edge, a brass patriarchal
    # cross on the front, hinged cheek plates and a leather chin strap. The face stays open. Built round the head, which
    # is shrunk by k to sit inside. Returns the head's centre.
    global RIGID
    heads = [o for o in MODULES["Body"] if o.data.materials and o.data.materials[0].name in ("mannequin", "hood") and len(o.data.vertices) > 40]
    hd_ = max(heads, key=lambda o: max((o.matrix_world @ v.co).z for v in o.data.vertices))
    vs = [hd_.matrix_world @ v.co for v in hd_.data.vertices]
    lo = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs))); hi = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    c0 = (lo + hi) / 2; sw, sd, sh = (hi.x - lo.x) / 2 * k, (hi.y - lo.y) / 2 * k, (hi.z - lo.z) / 2 * k
    mi = hd_.matrix_world.inverted()
    for v in hd_.data.vertices: v.co = mi @ (c0 + (hd_.matrix_world @ v.co - c0) * k)
    _whole(hd_); RIGID = True   # head and helm turn as one
    W, F, B = sw + 0.012, sd + 0.012, sd + 0.016
    zs = FACE_BOX["mid"].z
    zb = zs + 0.036                       # the brow line
    top = c0.z + sh + 0.028
    N = 24
    def brim_z(a): return zb - 0.014 * max(0.0, -math.cos(a))          # a little lower at the back
    def ring(a, ws, z, out=0.0):
        s_, c_ = math.sin(a), math.cos(a)
        return Vector((c0.x + (W * ws + out) * s_, c0.y - ((F if c_ > 0 else B) * ws + out) * c_, z))
    def mesh(name, verts, faces, t):
        import bmesh as _bm
        me = bpy.data.meshes.new(name); me.from_pydata([tuple(v) for v in verts], [], faces)
        bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
        for f in me.polygons: f.use_smooth = True
        o = bpy.data.objects.new(name, me); scn.collection.objects.link(o)
        sol = o.modifiers.new("sol", "SOLIDIFY"); sol.thickness = t; sol.offset = 0.0
        add(o, m); return o
    # the dome
    prof = [(1.0, 0.0), (0.985, 0.28), (0.92, 0.54), (0.78, 0.76), (0.56, 0.91), (0.3, 0.98)]
    verts = [ring(2 * math.pi * i / N, ws, brim_z(2 * math.pi * i / N) + (top - brim_z(2 * math.pi * i / N)) * h) for ws, h in prof for i in range(N)]
    apex = len(verts); verts.append(Vector((c0.x, c0.y, top)))
    faces = [(j * N + i, j * N + (i + 1) % N, (j + 1) * N + (i + 1) % N, (j + 1) * N + i) for j in range(len(prof) - 1) for i in range(N)]
    faces += [((len(prof) - 1) * N + i, (len(prof) - 1) * N + (i + 1) % N, apex) for i in range(N)]
    mesh("helmdome", verts, faces, 0.006)
    # the brim: flared and dipping, longer at the brow and the nape than at the sides
    def lip(a): c_ = math.cos(a); return ring(a, 1.0, brim_z(a) - 0.016, 0.02 + 0.014 * c_ * c_ + (0.008 if c_ < 0 else 0.0))
    bv = [ring(2 * math.pi * i / N, 1.0, brim_z(2 * math.pi * i / N) + 0.002) for i in range(N)] + [lip(2 * math.pi * i / N) for i in range(N)]
    mesh("helmbrim", bv, [(i, (i + 1) % N, N + (i + 1) % N, N + i) for i in range(N)], 0.007)
    for i in range(N): bar(lip(2 * math.pi * i / N), lip(2 * math.pi * (i + 1) / N), 0.0065, "iron", sides=4)
    for i in range(N): bar(ring(2 * math.pi * i / N, 1.0, brim_z(2 * math.pi * i / N) + 0.012, 0.003), ring(2 * math.pi * (i + 1) / N, 1.0, brim_z(2 * math.pi * (i + 1) / N) + 0.012, 0.003), 0.0075, "iron", sides=4)   # the band
    for i in range(1, N, 3): sphere(tuple(ring(2 * math.pi * i / N, 1.0, brim_z(2 * math.pi * i / N) + 0.012, 0.01)), 0.0055, "brass", seg=5, rings=3)
    # the comb: a raised ridge over the dome from brow to nape
    def over(t, out):     # t from the brow (0) over the crown to the nape (1)
        a = math.pi * t; c_, s_ = math.cos(a), math.sin(a)
        y = -(F if c_ > 0 else B) * math.copysign(abs(c_) ** 0.72, c_) * (1 + out * 2.2)
        base = zb if c_ > 0 else zb - 0.014
        return Vector((c0.x, c0.y + y, base + (top - base) * s_ ** 0.62 + out * s_))
    M = 16; ts = [0.07 + 0.86 * j / M for j in range(M + 1)]
    cv = [over(t, -0.004) for t in ts] + [over(t, 0.01 + 0.02 * math.sin(math.pi * j / M)) for j, t in enumerate(ts)]
    mesh("helmcomb", cv, [(j, j + 1, M + 2 + j, M + 1 + j) for j in range(M)], 0.014)
    for j in range(M): bar(cv[M + 1 + j], cv[M + 2 + j], 0.0065, "brass", sides=4)
    # the patriarchal cross on the front, matching the shield
    def front(x, z, out=0.012):
        h = min(1.0, max(0.0, (z - zb) / (top - zb)))
        ws = 1.0
        for (w0, h0), (w1, h1) in zip(prof, prof[1:]):
            if h0 <= h <= h1: ws = w0 + (w1 - w0) * (h - h0) / (h1 - h0)
        return Vector((c0.x + x, c0.y - F * ws * math.sqrt(max(0.0, 1 - (x / (W * ws)) ** 2)) - out, z))
    z0 = zb + 0.02
    bar(front(0, z0), front(0, z0 + 0.062), 0.006, "brass", sides=4)
    for hz, hw in ((0.046, 0.015), (0.027, 0.023)): bar(front(-hw, z0 + hz), front(hw, z0 + hz), 0.0055, "brass", sides=4)
    # the neck guard: two overlapping lames from under the brim down over the nape to the mail collar
    M2 = 10; angs = [math.radians(98 + 164 * j / M2) for j in range(M2 + 1)]
    z_hi, z_lo = zb - 0.012, lo.z + 0.022
    for (t0, t1, o0, o1) in ((0.0, 0.58, -0.004, 0.006), (0.48, 1.0, -0.002, 0.016)):
        rows = [[ring(a_, 1.0, z_hi + (z_lo - z_hi) * t, o) for a_ in angs] for t, o in ((t0, o0), (t1, o1))]
        mesh("napeguard", rows[0] + rows[1], [(j, j + 1, M2 + 2 + j, M2 + 1 + j) for j in range(M2)], 0.008)
        for a_, b_ in zip(rows[1], rows[1][1:]): bar(a_, b_, 0.005, "iron", sides=4)
        for q in (1, M2 // 2, M2 - 1): sphere(tuple(rows[1][q] + Vector((0, 0.006, 0.012))), 0.0055, "brass", seg=5, rings=3)
    # cheek plates hinged under the brim, and the chin strap
    chin = Vector((c0.x, FACE_BOX["mid"].y, lo.z + 0.012))
    for x in (-1, 1):
        a0 = x * math.radians(72)
        def cp(da, z, out): return ring(a0 + x * da, 0.99, z, out)
        zc = zs - 0.066
        pts = [cp(-0.22, brim_z(a0), 0.0), cp(0.34, brim_z(a0), 0.0), cp(0.3, zs - 0.02, 0.002), cp(0.1, zc, -0.008), cp(-0.16, zs - 0.035, -0.002)]
        mesh("cheek", pts, [(0, 1, 2, 3, 4)], 0.008)
        for a_, b_ in zip(pts[1:] + pts[:1], pts[2:] + pts[:2]): bar(a_, b_, 0.005, "iron", sides=4)
        sphere(tuple(cp(0.04, brim_z(a0) - 0.02, 0.008)), 0.009, "brass", seg=6, rings=4)
        ch = Vector((c0.x + x * sw * 0.42, c0.y - sd * 0.8, lo.z + 0.022))
        bar(pts[3], ch, 0.0055, "leather", sides=4); bar(ch, chin + Vector((0, -0.002, -0.004)), 0.0055, "leather", sides=4)
    RIGID = False
    return c0

def blind_marksman():
    # Blind Marksman (2026-11-03, fourth Principality figure, class B, 32 mm): an original blind sniper-priest on the
    # owner's reference cues, not a copy of the miniature, the art or any paint job. A deep hood and a long, full open
    # green cloak; under the hood a blank mannequin face bound with a red blindfold;
    # a priest's stole in the seat colour down the front; the WWI service dress with webbing and rows of ammunition
    # pouches up the chest; crouched on one knee at rest, a very long rifle with a brass telescopic sight and a folded bipod held upright,
    # its butt on the ground. Painted PSX look (2026-11-10, as the Combat Engineer): a smooth low-poly body in the WWI
    # dress (ww1_paint: tunic, webbing, breeches, gloves) with the rows of chest pouches, the puttees and boots painted
    # along the kneeling legs (toeless boot hulls), the red blindfold painted on the blank head, folds, a ragged muddy hem
    # and a brass clasp painted on the cloak and hood. Solid only for the silhouette: Back (cloak and hood, their own
    # texture), Helmet (the blindfolded head, its own texture), Hip (canteen), Weapon (rifle), Accent (the stole).
    global BODY_BUDGET, TEX_SIZES, PAINT; BODY_BUDGET = 1100 if BARE else 900; TEX_SIZES = {"Body": 1024, "Back": 512, "Helmet": 512, "Weapon": 512, "Hip": 512}
    from mathutils import noise as _nz
    def at_ease(r):   # bare: on its feet, the arms a little out and bent, half way to all they will be asked to do
        human.aim(r, "spine03", P(0, -0.03, 1.4))
        for s, x in (("L", 1), ("R", -1)):
            for b in ("upperleg01", "upperleg02"): human.aim(r, f"{b}.{s}", P(0.125 * x, -0.045, 0.49))
            for b in ("lowerleg01", "lowerleg02"): human.aim(r, f"{b}.{s}", P(0.135 * x, 0.03, 0.08))
            human.aim(r, f"foot.{s}", P(0.165 * x, -0.13, -0.01))
            human.reach(r, s, P(0.32 * x, 0.0, 1.12), P(0.27 * x, -0.2, 0.98))
    def pose(r):   # crouched at rest on one knee (owner's sniper photos): right knee and shin on the ground, left foot
        # planted with the knee up, the rifle held upright in front, its butt grounded
        human.aim(r, "spine03", P(0, -0.08, 1.4))
        human.aim(r, "upperleg01.R", P(-0.1, -0.06, 0.5)); human.aim(r, "upperleg02.R", P(-0.1, -0.06, 0.5))
        human.aim(r, "lowerleg01.R", P(-0.11, 0.36, 0.52)); human.aim(r, "lowerleg02.R", P(-0.11, 0.36, 0.52))
        human.aim(r, "foot.R", P(-0.11, 0.56, 0.48))
        human.aim(r, "upperleg01.L", P(0.13, -0.42, 0.9)); human.aim(r, "upperleg02.L", P(0.13, -0.42, 0.9))
        human.aim(r, "lowerleg01.L", P(0.14, -0.46, 0.48)); human.aim(r, "lowerleg02.L", P(0.14, -0.46, 0.48))
        human.aim(r, "foot.L", P(0.14, -0.62, 0.46))
        human.reach(r, "R", P(-0.28, -0.1, 1.12), P(-0.1, -0.27, 1.04))                    # right hand on the grip at the cheek
        human.reach(r, "L", P(0.14, -0.24, 1.12), P(-0.14, -0.23, 1.25))                    # left elbow down, hand under the barrel
    hands, hp, top = human_body(at_ease if BARE else pose, dress={"foot": "boots", "shin": "puttee", "thigh": "breeches", "torso": "tunic"}, head="mannequin",
                                mitts="leather", shape="male-young-averagemuscle-averageweight")
    import random; rnd = random.Random(1923)
    surf = ww1_uniform(bands=False)   # kneeling: no puttee bands
    human_ = bpy.data.objects["human"]
    legs = {}   # each leg's knee, ankle and shin direction, for the kneeling feet and the painted puttees
    for s, sx in (("L", 1), ("R", -1)):
        K, A = JOINTS[f"lowerleg01.{s}"], JOINTS[f"foot.{s}"]; legs[sx] = (K, A, (A - K).normalized())
    toeless_feet(foot=lambda co, sx: co.x * sx > 0 and (co - legs[sx][1]).dot(legs[sx][2]) > -0.015 and (co - legs[sx][1]).length < 0.3)
    ground = min(v.co.z for v in human_.data.vertices)
    module("Back")
    # the long cloak from the shoulders to the shins, open wide at the front so the arms come out of it
    skirt = [o for o in MODULES["Body"] if o.data.materials and o.data.materials[0].name == "tunic" and o.name.startswith("cloth")]
    # pinned round the neck so it settles over the shoulders and arms and falls close round the body (owner: drape
    # better, not longer)
    # (bare: longer, as it stands, and open wider, so it hangs behind arms that are to move)
    gap = 66 if BARE else 42
    cloak = cloth_cone(NECK.x, NECK.y + 0.03, NECK.z + 0.02, 0.3 if BARE else 0.56, 0.09, 0.3, "cloak", sy=0.9, keep=FRONT(gap), ragged=0.05, rnd=rnd, tris=140, mono=False,
                       thick=0.012, rows=12, frames=150 if BARE else 70, extra=skirt)   # over the tunic's skirt too
    hem = min(v.co.z for v in cloak.data.vertices)
    import bmesh as _bm
    for o_ in [] if BARE else [human_] + skirt:   # the back under the cloak never shows: removed, so it cannot poke through (bare: it moves, and shows)
        bm = _bm.new(); bm.from_mesh(o_.data)
        _bm.ops.delete(bm, geom=[f for f in bm.faces if f.normal.y > 0.35 and 0.75 < f.calc_center_median().z < 1.3 and f.calc_center_median().y > 0.0], context='FACES')
        bm.to_mesh(o_.data); bm.free()
    # the deep hood (with the cloak, in Back), lofted round the head: rounded over the skull, open round the face
    # and flaring out onto the shoulders over the cloak
    fb = FACE_BOX
    heads = [o for o in MODULES["Body"] if o.data.materials and o.data.materials[0].name == "mannequin" and len(o.data.vertices) > 40]
    hd_ = max(heads, key=lambda o: max((o.matrix_world @ v.co).z for v in o.data.vertices))
    vs = [hd_.matrix_world @ v.co for v in hd_.data.vertices]
    lo = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs))); hi = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    c0 = (lo + hi) / 2; sw, sd, sh = (hi - lo) / 2
    # rings: (height from the head's centre, half width, front depth, back depth, shift back)
    R_ = [(sh + 0.035, sw * 0.62, sd * 0.6, sd * 0.66, 0.012), (sh * 0.7, sw + 0.02, sd + 0.02, sd + 0.03, 0.012),
          (sh * 0.25, sw + 0.026, sd + 0.03, sd + 0.035, 0.0), (-sh * 0.3, sw + 0.03, sd + 0.034, sd + 0.04, 0.0),
          (-sh * 0.8, sw + 0.036, sd + 0.04, sd + 0.05, 0.0), (-sh - 0.05, sw + 0.06, sd + 0.05, sd + 0.07, 0.006),
          (-sh - 0.12, 0.19, sd + 0.07, sd + 0.1, 0.01)]
    SEG = 16; verts = []
    for z, w, f, bk, yb in R_:
        for i in range(SEG):
            a_ = 2 * math.pi * i / SEG; sn, cs = math.sin(a_), math.cos(a_)
            verts.append((c0.x + w * sn, c0.y + yb - (f if cs > 0 else bk) * cs, c0.z + z))
    apex = len(verts); verts.append((c0.x, c0.y + 0.012, c0.z + sh + 0.05))   # rounded over the crown (owner: no point)
    faces = []
    for j in range(len(R_) - 1):
        for i in range(SEG):
            am = abs(math.remainder(2 * math.pi * (i + 0.5) / SEG, 2 * math.pi))
            if 1 <= j <= 4 and am < math.radians(52 if j < 4 else 40): continue        # the opening round the face
            faces.append((j * SEG + i, j * SEG + (i + 1) % SEG, (j + 1) * SEG + (i + 1) % SEG, (j + 1) * SEG + i))
    faces += [(apex, (i + 1) % SEG, i) for i in range(SEG)]
    me = bpy.data.meshes.new("hood"); me.from_pydata(verts, [], faces)
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    for p_ in me.polygons: p_.use_smooth = True
    ho = bpy.data.objects.new("hood", me); scn.collection.objects.link(ho)
    sl = ho.modifiers.new("sol", "SOLIDIFY"); sl.thickness = 0.01; sl.offset = -1.0; add(ho, "hood")   # painted as the cloak
    module("Helmet")   # the blindfolded head alone: its own texture, so the band stays whole
    MODULES["Body"].remove(hd_); MODULES["Helmet"].append(hd_)
    module("Body")
    # the priest's stole in the seat colour, hanging from the neck down each side of the opening
    for x in (-0.085, 0.085):
        y0 = surf(x, 1.36, out=0.03).y
        cloth_panel([(x - 0.04, y0, 1.38), (x + 0.04, y0, 1.38)], 0.4, "accent", extra=[], cols=1, rows=5, tris=None, bend=30.0)
    module("Hip")
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.05, depth=0.03, location=(0.195, 0.02, 0.86), rotation=(0, math.pi / 2, 0))
    add(bpy.context.object, "metal"); bar((0.195, 0.02, 0.91), (0.195, 0.02, 0.94), 0.012, "brass", sides=4)   # water bottle
    CANT = Vector((0.195, 0.02, 0.86))
    if not BARE: module("Weapon")
    # detail pass (2026-11-10): a rosary of wooden beads wound round the left fist under the barrel, an iron cross at its end
    # (bare: it hangs from the belt)
    hl_ = surf(0.1, 0.97, out=0.012) + Vector((0.03, -0.015, 0.03)) if BARE else FISTS["L"][0]
    BEADS = [hl_ + Vector((-0.03, 0.015, -0.03 - 0.035 * k)) for k in range(3)]
    for b0, b1 in zip(BEADS, BEADS[1:]): bar(b0, b1, 0.008, "wood", sides=3)
    RX = BEADS[-1] - Vector((0, 0, 0.03))
    bar(BEADS[-1], RX - Vector((0, 0, 0.022)), 0.005, "iron", sides=4)
    bar(RX - Vector((0.014, 0, 0)), RX + Vector((0.014, 0, 0)), 0.005, "iron", sides=4)
    module("Hip")
    if not BARE: module("Weapon")
    # the long rifle held upright in front (owner's sniper photos): the butt on the ground by the left knee, the long
    # barrel leaning up past the right shoulder through both hands, a brass telescopic sight, a bipod folded by the muzzle
    hr, hl = FISTS["R"][0], FISTS["L"][0]
    B = Vector((0.03, -0.38, 0.0)); B.z = ground + 0.04   # on the ground
    d = ((hr + hl) / 2 - B).normalized(); muz = B + d * 1.58   # owner: taller than him crouching
    fw = Vector((0, -1, 0)); up_ = (fw - d * fw.dot(d)).normalized()          # the rifle's top faces ahead
    sd_ = d.cross(up_).normalized()
    g = B + d * ((hr - B).dot(d))                                              # the grip, at the right fist
    if not BARE: bar(B, g + d * 0.04, 0.036, "wood", sides=6); bar(g + d * 0.04, g + d * 0.48, 0.024, "wood", sides=6)   # stock and fore-end
    if not BARE: bar(g, muz, 0.014, "metal", sides=6); bar(muz - d * 0.1, muz, 0.022, "metal", sides=6)            # barrel and muzzle brake
    s0, s1 = g + d * 0.06 + up_ * 0.05, g + d * 0.42 + up_ * 0.05
    if not BARE: bar(s0, s1, 0.019, "brass", sides=8)                                                                  # the scope
    for e_ in (() if BARE else (s0, s1)): bar(e_ - d * 0.014, e_ + d * 0.014, 0.028, "brass", sides=8)
    for t in (() if BARE else (0.12, 0.36)): bar(g + d * t + up_ * 0.012, g + d * t + up_ * 0.035, 0.007, "metal", sides=4)
    if not BARE: bar(g + d * 0.1, g + d * 0.1 + sd_ * 0.045, 0.007, "metal", sides=4)                                 # bolt handle
    if not BARE: bar(g - d * 0.02, g + d * 0.08 - up_ * 0.04, 0.016, "metal", sides=4)                                # magazine
    bp = B + d * 1.12
    for x in (() if BARE else (-1, 1)):                                                                                     # the folded bipod
        bar(bp, bp - d * 0.3 + sd_ * 0.035 * x - up_ * 0.025, 0.008, "metal", sides=4)
    sl0, sl1 = B + d * 0.2 + sd_ * 0.03, g + d * 0.4 + sd_ * 0.02                                        # the sling down the rifle's left side
    slm = (sl0 + sl1) / 2 + sd_ * 0.03 - up_ * 0.02
    if not BARE: bar(sl0, slm, 0.006, "leather", sides=3); bar(slm, sl1, 0.006, "leather", sides=3)
    module("Body")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **dict(cloak="3e4a32", cloakd="252d1e", cloakl="56644a", mannequin="cfc4b0", mannequind="9a9282",
                    band="8a1a12", bandd="560e0a", bandl="b0342a", glass="1e2a2a", glassl="7a9a90", thread="b8ac88",
                    brassd="4e4020", rust="5a3a24")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    cb = fb["mid"] - fb["fwd"] * 0.06   # about the middle of the head
    def detail(base, p, n, ao):   # detail pass (2026-11-10): the rifle, the kit and the painted details (None: not here)
        x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        def lt(c_, metal=False, grime=0.0): return lit(c_, n, ao, metal, grime, p)
        on_rifle = not BARE and segd(p, B, muz)[0] < 0.075
        if base == "wood" and min(segd(p, b0, b1)[0] for b0, b1 in zip(BEADS, BEADS[1:])) < 0.012:   # the rosary: round beads, ink between
            t = min((p - b_).length for b_ in BEADS)
            return C["ink"] if t < 0.005 else (C["woodl"] if s_ > 0.3 else C["woodd"])
        if base == "leather" and not BARE and (segd(p, sl0, slm)[0] < 0.012 or segd(p, slm, sl1)[0] < 0.012):   # the sling, a brass buckle
            return C["brass"] if abs((p - sl0).dot(d) - 0.12) < 0.008 else lt(C["leatherl"] if s_ > 0.4 else C["leather"])
        if on_rifle and base in ("wood", "metal", "brass"):
            t = (p - B).dot(d)
            if base == "brass":   # the scope: dark glass at each end with a glint, its rings, a focus band
                ts, te = (s0 - B).dot(d), (s1 - B).dot(d)
                if t < ts - 0.012 or t > te + 0.012:
                    if abs(n.dot(d)) > 0.6: return C["glassl"] if (p - (s0 if t < ts else s1)).dot(sd_) < -0.006 else C["glass"]
                    return C["ink"]
                if abs(t - ts) < 0.016 or abs(t - te) < 0.016: return C["ink"] if min(abs(t - ts), abs(t - te)) > 0.013 else lt(C["brassl"] if s_ > 0.3 else C["brass"], metal=True)
                if abs(t - (ts + 0.08)) < 0.006: return C["brassd"]
                return lt(C["brassl"] if s_ > 0.5 else (C["brass"] if s_ > -0.2 else C["brassd"]), metal=True)
            if base == "wood":
                if t < 0.014: return C["metall"] if s_ > 0.3 else C["metal"]                                   # the butt plate
                if abs(t - 0.12) < 0.03 and (p - B).dot(sd_) > 0.0 and abs((p - B).dot(up_)) < 0.02: return C["woodd"]   # a cheek-worn hollow
                for tb in ((g - B).dot(d) + 0.3, (g - B).dot(d) + 0.46):                                      # barrel bands
                    if abs(t - tb) < 0.011: return C["ink"] if abs(t - tb) > 0.008 else lt(C["metall"], metal=True)
                return psx_kit(C, "wood", p, n, ao)
            if t > 1.58 - 0.1:   # the muzzle brake: ports
                return C["ink"] if abs(t - 1.53) < 0.012 and abs((p - B).dot(up_)) < 0.01 else lt(C["metall"] if s_ > 0.4 else C["metal"], metal=True)
            if abs(t - (g - B).dot(d) - 0.1) < 0.03 and (p - (B + d * t)).dot(sd_) > 0.02: return C["ironl"] if s_ > 0.2 else C["metall"]   # the bright bolt
            return lt(C["metall"] if s_ > 0.55 else C["metal"], metal=True)
        if base == "metal" and (p - CANT).length < 0.07:   # the water bottle: a felt cover with a stitched seam, a strap
            q = p - CANT; r_ = math.hypot(q.y, q.z)
            if abs(q.y) < 0.006 and q.z > 0: return C["ink"] if abs(q.y) > 0.0035 else lt(C["leather"])
            if abs(n.x) > 0.6:
                if r_ > 0.046: return C["ink"]
                if r_ > 0.04: return C["clothd"]
                return lt(C["clothl"] if s_ > 0.5 else C["cloth"])
            return C["clothd"] if abs(q.x) < 0.003 else lt(C["cloth"], grime=0.2)
        if base == "brass" and (p - CANT).length < 0.1: return C["brassl"] if s_ > 0.4 else C["brass"]
        if base == "iron" and (p - RX).length < 0.07: return C["ironl"] if s_ > 0.4 else C["iron"]
        if base == "cloak" and y > NECK.y and n.y > 0.55:   # an emblem stitched on the back between the shoulders: a cross in a ring of pale thread
            q = Vector((x - NECK.x, 0, z - (NECK.z - 0.2))); r_ = q.length
            if r_ < 0.062:
                if abs(r_ - 0.052) < 0.006: return C["thread"] if s_ > -0.2 else C["thread"].lerp(C["cloakd"], 0.4)
                if (abs(q.x) < 0.0045 and abs(q.z) < 0.04) or (abs(q.z - 0.012) < 0.0045 and abs(q.x) < 0.026): return C["thread"]
        if base in ("puttee", "boots", "breeches") and z < ground + 0.12 and _nz.noise(p * 24 + Vector((2, 2, 9))) > 0.25 - (ground + 0.12 - z) * 4:
            return lt(C["mud"] if _nz.noise(p * 40) > -0.3 else C["putteed"].lerp(C["mud"], 0.5))   # mud where the knee and shin rest on the ground
        if base == "tunic" and y < 0 and 0.972 < z < 1.028 and any(math.hypot(x - hx_, z - 1.0) < 0.004 for hx_ in (0.04, 0.055)): return C["ink"]   # belt holes
        return None
    def extra(base, p, n, ao):
        x, y, z = p.x, p.y, p.z
        r_ = detail(base, p, n, ao)
        if r_ is not None: return r_
        if base == "mannequin":
            q = p - cb; u, f = q.dot(fb["up"]), q.dot(fb["fwd"])
            if (p - cb).length < 0.16 and abs(u - 0.002) < 0.026:   # the red blindfold bound round the eyes
                if abs(u - 0.002) > 0.021: return C["ink"]
                if f > 0.04 and abs(q.dot(fb["ax"])) < 0.012 and (abs(q.dot(fb["ax"])) < 0.0045 or abs(u - 0.006) < 0.0045): return C["thread"]   # a pale cross worked on its front
                if f < -0.02 and abs(q.dot(fb["ax"])) < 0.02: return C["bandd"]                  # the knot at the back
                c = C["bandl"] if u > 0.01 and n.dot(PSX_LIGHT) > 0.3 else (C["bandd"] if math.sin(u * 400 + f * 60) > 0.8 else C["band"])
                return lit(c, n, ao, p=p)
            if (p - cb).length < 0.16 and f < -0.02 and abs(q.dot(fb["ax"])) < 0.016 and -0.08 < u < -0.02:   # its trailing ends
                return C["ink"] if abs(q.dot(fb["ax"])) > 0.012 else lit(C["band"], n, ao, p=p)
            return lit(C["mannequin"] if n.dot(PSX_LIGHT) > 0.0 else C["mannequind"], n, ao, p=p)
        if base in ("cloak", "hood"):   # the cloak and hood: long folds, the hood's rim round the face, a brass clasp, a ragged muddy hem
            q = p - c0
            if base == "hood":
                fwdh = Vector((fb["fwd"].x, fb["fwd"].y, 0)).normalized(); qh = Vector((q.x, q.y, 0))
                ang = math.degrees(qh.angle(fwdh)) if qh.length > 1e-6 else 90
                if ang < 68 and -sh * 0.85 < q.z < sh * 0.8:   # the rim of the opening, its inside in shadow
                    if ang < 56: return lit(C["cloakd"], n, 0.4, p=p)
                    return C["ink"] if ang < 60 else lit(C["cloakl"], n, ao, p=p)
                if abs(q.x) < 0.006 and q.y > 0 and q.z > -sh * 0.5: return C["ink"]           # the seam over the crown
                c = C["cloakd"] if math.sin(math.atan2(q.x, q.y) * 7 + q.z * 20) > 0.6 else C["cloak"]
                return lit(C["cloakl"] if c is C["cloak"] and n.dot(PSX_LIGHT) > 0.62 else c, n, ao, p=p)
            a = math.degrees(math.atan2(x - NECK.x, -(y - NECK.y))); aa = abs(a)
            if z > NECK.z - 0.08 and aa < 60:                                                   # the brass clasp at the throat
                cl = math.hypot(x - NECK.x, z - (NECK.z - 0.05))
                if cl < 0.022: return C["ink"] if cl > 0.017 else (C["brassl"] if z > NECK.z - 0.05 else C["brass"])
            if z < hem + 0.012 + 0.03 * max(0.0, _nz.noise(Vector((a * 0.2, 0, 0)))): return C["ink"] if z < hem + 0.008 else lit(C["cloakd"].lerp(C["mud"], 0.6), n, ao, p=p)
            if aa < gap + 4: return C["ink"] if aa < gap + 2 else lit(C["cloakl"], n, ao, p=p)            # the open front edges
            f = (a / 30.0 + _nz.noise(Vector((a * 0.03, 0, z * 2))) * 0.3) % 1.0                 # long folds from the shoulders
            c = C["cloakd"] if f < 0.22 else (C["cloakl"] if f < 0.32 else C["cloak"])
            if _nz.noise(p * 7 + Vector((3, 3, 3))) > 0.45: c = c.lerp(C["mud"], 0.3)              # stains
            return lit(c, n, ao, grime=0.4 * max(0.0, (0.75 - z) / 0.2), p=p)
        if base in ("puttee", "boots"):   # the kneeling legs: puttees wound down each shin, then the boots
            sx = 1 if x > 0 else -1; K, A, sd2 = legs[sx]
            t = (p - K).dot(sd2) / (A - K).length; beyond = (p - A).dot(sd2)
            if base == "boots" or beyond > -0.015:
                if z < ground + 0.018: return lit(C["sole"], n, ao, p=p)
                if beyond < -0.005: return C["ink"]                                               # the boot top
                return lit(C["bootl"] if n.dot(PSX_LIGHT) > 0.5 else C["boot"], n, ao, grime=0.3, p=p)
            if t < 0.2:   # the pale tape at the top
                return C["ink"] if t < 0.1 or t > 0.17 else lit(C["pale"], n, ao, p=p)
            ax_ = (p - K) - sd2 * (p - K).dot(sd2); side_ = sd2.cross(Vector((0, 0, 1))).normalized()
            fr = (t * 9 + math.atan2(ax_.dot(side_), ax_.z) * 0.25) % 1.0
            c = C["ink"] if fr < 0.16 else (C["putteed"] if fr < 0.34 else C["puttee"])
            return lit(c, n, ao, grime=0.3 * t, p=p)
        if base == "tunic" and y < 0 and 1.1 < z < 1.34:   # rows of ammunition pouches up the chest, inside the stole
            for rz in (1.3, 1.22, 1.14):
                for px_ in (-0.03, 0.03):
                    if abs(x - px_) < 0.025 and abs(z - rz) < 0.034:
                        if abs(x - px_) > 0.02 or abs(z - rz) > 0.029: return C["ink"]
                        if abs(x - px_) < 0.005 and abs(z - rz - 0.012) < 0.005: return C["brassl"]
                        return lit(C["webbingl"] if z > rz + 0.01 else C["webbing"], n, ao, p=p)
        return None
    PAINT = ww1_paint(C, extra=extra, hips=False)

def trench_cleric():
    # Trench Cleric (2026-11-04, fifth Principality figure, class B, 32 mm): an original armoured field priest on the
    # owner's reference images as cues, not a copy of the miniature, the art or any paint job. A tall flat-topped
    # priest's cap in the seat colour over a blank mannequin face (no beard: faces stay blank); an olive steel cuirass
    # of horizontal lames with squared pauldrons (their top lames in the seat colour), a mail fringe at the waist, a belt
    # of pouches, a rope stole across the chest with a small iron cross and a gilt icon on the right shoulder; a long
    # pale vestment to mid-shin, ragged at the hem, with prayer strips down the front; ankle boots. Standing, reading
    # from an open book held up in the left hand, a heavy pistol hanging in the right, a great riveted wooden cross
    # strapped across the back. Painted PSX look (2026-11-10, as the Combat Engineer): a smooth low-poly body, the
    # vestment draped (in its own node, Robe, for its texels), toeless boot hulls; the cuirass (breast and back plates
    # and their lames, side straps, rivets), the plated upper arms, the rope stole, iron cross and gilt icon, the belt,
    # pouches and holster, the mail fringe, the prayer strips, blood and mud on the vestment, the puttees and boots
    # painted (ww1_paint for the legs, sleeves and gloves); the cross's iron bands and rivets and the book's text painted
    # too. Solid only for the silhouette: Helmet (cap fittings), Chest (pauldrons, shrine, mail collar), Back (cross),
    # Weapon (pistol), Weapon2 (book), Robe (vestment), Accent (cap, pauldron tops).
    # Detail pass (2026-11-10): a solid iron cross hung from the stole on a chain, clear of the book; prayer beads and a
    # solid pouch on the belt, a holster on the right hip; candle stubs on the shrine; clasps, a chain and corner caps on
    # the book; wider unbroken ink lines on the cuirass, arms and straps, rivets along each lame, scuffs and edge
    # highlights; an embroidered border above the vestment's hem, sealed prayer strips with clean script, coarser mail;
    # the great cross with plank seams, nailed iron bands and a plate at the crossing; kit textures raised to 128 px.
    global BODY_BUDGET, TEX_SIZES, PAINT; BODY_BUDGET = 1000; TEX_SIZES = {"Body": 1024, "Robe": 1024, "Weapon2": 512, "Back": 512, "Chest": 512, "Helmet": 512}
    from mathutils import noise as _nz
    def pose(r):
        # (2026-11-12, dynamic) preaching under fire: stepping forward, the book held high, the pistol levelled
        legs(r, L=(0.13, -0.22, 8), R=(-0.13, 0.16, 28), heel={"R": 0.04})
        human.aim(r, "spine03", P(0, -0.05, 1.4))
        human.reach(r, "R", P(-0.28, -0.14, 1.26), P(-0.24, -0.44, 1.4))  # the pistol levelled
        human.reach(r, "L", P(0.3, -0.04, 1.2), P(0.26, -0.3, 1.42))      # the book held high
    global TWIST, LOOK; TWIST, LOOK = -10, 14
    hands, hp, top = human_body(pose, dress={"foot": "boots", "shin": "puttee", "thigh": "breeches", "torso": "tunic"}, head="mannequin",
                                mitts="leather", shape="male-young-averagemuscle-averageweight")
    import random, bmesh as _bm; rnd = random.Random(1917)
    human_ = bpy.data.objects["human"]
    for v in human_.data.vertices:   # the cuirass's bulk over the chest and back
        if 0.97 < v.co.z < 1.44: v.co += v.normal * 0.014
    def surf(x, z, front=True, out=0.012):   # a point on the body's front (or back) at (x, z), a little proud of it
        d_ = 1 if front else -1
        ok, loc, *_ = human_.ray_cast(Vector((x, -1.0 * d_, z)), Vector((0, d_, 0)))
        return (loc if ok else Vector((x, -0.15 * d_, z))) + Vector((0, -out * d_, 0))
    def obox(c, r_, u_, size, m):   # a box with its own axes (across, along; out = across x along)
        o = box(tuple(c), size, m); o.rotation_mode = 'XYZ'
        o.rotation_euler = Matrix((r_, u_, r_.cross(u_).normalized())).transposed().to_euler(); return o
    toeless_feet()
    module("Robe")
    # the long vestment from the waist to mid-shin, closed, ragged at the hem; in its own node, so it does not take the
    # cuirass's texels
    vest = cloth_cone(0, 0.005, 1.0, 0.3, 0.17, 0.25, "vestment", sy=0.84, ragged=0.07, rnd=rnd, tris=230, thick=0.012, rows=10)
    hem = min(v.co.z for v in vest.data.vertices)
    # the legs inside the closed vestment are never seen: removed (owner: hidden parts go up front)
    bm = _bm.new(); bm.from_mesh(human_.data)
    _bm.ops.delete(bm, geom=[f for f in bm.faces if 0.36 < (c := f.calc_center_median()).z < 0.95 and abs(c.x) < 0.17 and abs(c.y) < 0.16], context='FACES')
    bm.to_mesh(human_.data); bm.free()
    module("Helmet")
    # the cap: a tall drum a little wider at the top, flat-crowned, on a short visor and an iron band; the head under
    # it trimmed away; a brass cross on the front
    heads = [o for o in MODULES["Body"] if o.data.materials and o.data.materials[0].name == "mannequin" and len(o.data.vertices) > 40]
    hd_ = max(heads, key=lambda o: max(v.co.z for v in o.data.vertices))
    vs = [v.co for v in hd_.data.vertices]
    lo = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs))); hi = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    c0 = (lo + hi) / 2; rw, rd = (hi.x - lo.x) / 2 + 0.008, (hi.y - lo.y) / 2 + 0.008
    zb = FACE_BOX["mid"].z + 0.045                                                       # the cap's rim, across the brow
    bm = _bm.new(); bm.from_mesh(hd_.data)
    _bm.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z > zb + 0.015], context='FACES')
    bm.to_mesh(hd_.data); bm.free()
    bpy.ops.mesh.primitive_cone_add(vertices=14, radius1=1.0, radius2=1.1, depth=0.17, location=(c0.x, c0.y + 0.006, zb + 0.085))
    o = bpy.context.object; o.scale = (rw, rd, 1); add(o, "accent")
    bpy.ops.mesh.primitive_cylinder_add(vertices=14, radius=1.0, depth=0.024, end_fill_type='NOTHING', location=(c0.x, c0.y + 0.006, zb + 0.008))
    o = bpy.context.object; o.scale = (rw + 0.007, rd + 0.007, 1); add(o, "iron")
    box((c0.x, c0.y - rd - 0.03, zb - 0.002), (rw * 1.5, 0.06, 0.008), "leather", rot=(math.radians(14), 0, 0))   # the visor
    cf = Vector((c0.x, c0.y + 0.006 - rd - 0.006, zb + 0.09))
    box(tuple(cf), (0.014, 0.008, 0.09), "brass"); box(tuple(cf + Vector((0, 0, 0.018))), (0.055, 0.008, 0.014), "brass")
    module("Chest")
    # shoulders (the owner's references): squared, boxy pauldrons: a flat slab over the shoulder in the seat colour, a
    # vertical cap plate on the outside and a second lame stepped down the arm (rivets and edges painted); a mail collar
    # at the neck; a gilt shrine standing on the left pauldron
    shoulders = {}
    for x in (-1, 1):
        ok, sh_, *_ = human_.ray_cast(Vector((0.19 * x, 0.0, 2.0)), Vector((0, 0, -1)))
        if not ok: continue
        shoulders[x] = sh_
        tl = math.radians(10)
        dome_pad(sh_ + Vector((0.04 * x, 0, -0.005)), 0.075, 0.08, 0.045, "olive", x * tl, low=0.045)          # the boxy pauldron
        dome_pad(sh_ + Vector((0.042 * x, 0, 0.032)), 0.084, 0.09, 0.03, "accent", x * tl, low=0.008)           # its slab, in the seat colour
        dome_pad(sh_ + Vector((0.06 * x, 0, -0.062)), 0.057, 0.072, 0.018, "olive", x * math.radians(14), low=0.022)   # the second lame down the arm
        if x > 0:
            sc_ = sh_ + Vector((0.045, 0.04, 0.105)); box(tuple(sc_), (0.05, 0.014, 0.1), "gilt")           # the shrine's body
            box(tuple(sc_ + Vector((-0.032, -0.006, -0.01))), (0.018, 0.01, 0.08), "gilt")                  # its folded wings
            box(tuple(sc_ + Vector((0.032, -0.006, -0.01))), (0.018, 0.01, 0.08), "gilt")
    nz_ = NECK.z if hasattr(NECK, "z") else 1.5
    bpy.ops.mesh.primitive_cone_add(vertices=12, radius1=0.125, radius2=0.075, depth=0.07, end_fill_type='NOTHING', location=(0, c0.y + 0.012, nz_ + 0.02))
    o = bpy.context.object; o.scale = (1, 0.92, 1); o.modifiers.new("sol", "SOLIDIFY").thickness = 0.01; add(o, "mail")   # the mail collar
    # detail pass: the iron cross hung on a short chain from the stole at the right of the chest, clear of the book
    XC = surf(-0.085, 1.075, out=0.018); XC.x = -0.085; XC.z = 1.075
    box(tuple(XC), (0.03, 0.014, 0.13), "iron"); box(tuple(XC + Vector((0, 0, 0.03))), (0.088, 0.014, 0.03), "iron")
    st_ = surf(-0.08, 1.15, out=0.016); bar(st_, XC + Vector((0, 0, 0.063)), 0.004, "iron", sides=3)
    if 1 in shoulders:   # three candle stubs standing on the pauldron in front of the shrine, burnt down unevenly
        CAND = [shoulders[1] + Vector((dx, dy, 0.062 + h_ / 2)) for dx, dy, h_ in ((0.012, -0.012, 0.034), (0.05, -0.02, 0.022), (0.084, -0.008, 0.028))]
        for (dx, dy, h_), c_ in zip(((0.012, -0.012, 0.034), (0.05, -0.02, 0.022), (0.084, -0.008, 0.028)), CAND):
            bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.0075, depth=h_, location=tuple(c_)); add(bpy.context.object, "glow")
    else: CAND = []
    def vsurf(x, z, out=0.006):   # a point on the vestment's front at (x, z)
        ok, loc, *_ = vest.ray_cast(Vector((x, -1.0, z)), Vector((0, 1, 0)))
        return (loc if ok else Vector((x, -0.16, z))) + Vector((0, -out, 0))
    # prayer beads looped from the belt on the left front, beads and thread alternating, a small bone cross at the tail
    BP = [vsurf(0.035 + 0.075 * (1 - math.cos(math.pi * i / 10)) / 2, 0.972 - 0.1 * math.sin(math.pi * i / 10) ** 1.3, 0.009) for i in range(1, 10)]
    tail = BP[4]; BP += [tail + Vector((0.004 * i, -0.002 * i, -0.016 * i)) for i in range(1, 3)]
    for b_ in BP: sphere(tuple(b_), 0.009, "bone", seg=4, rings=2)   # each bead an octahedron: eight triangles
    BX = BP[-1] + Vector((0.004, -0.002, -0.024)); box(tuple(BX), (0.008, 0.006, 0.03), "bone"); box(tuple(BX + Vector((0, 0, 0.006))), (0.022, 0.006, 0.007), "bone")
    # a solid holster on the right hip (the pistol is drawn) and a pouch on the left, for the side silhouette
    HOL = vsurf(-0.19, 0.9); ok, HOL, *_ = vest.ray_cast(Vector((-1.0, -0.005, 0.905)), Vector((1, 0, 0)))
    HOL = (HOL if ok else Vector((-0.18, -0.005, 0.905))) + Vector((-0.016, 0, 0))
    box(tuple(HOL), (0.03, 0.085, 0.125), "leather", rot=(math.radians(-8), math.radians(-6), 0))
    ok, PCH, *_ = vest.ray_cast(Vector((1.0, -0.03, 0.925)), Vector((-1, 0, 0)))
    PCH = (PCH if ok else Vector((0.18, -0.03, 0.925))) + Vector((0.017, 0, 0))
    box(tuple(PCH), (0.032, 0.07, 0.066), "leather", rot=(0, math.radians(6), 0))
    module("Back")
    # the great cross strapped across the back: two planks, leaning with its head over the left shoulder (iron bands and
    # rivets painted), leather straps over the shoulders
    bc_ = surf(0.0, 1.2, front=False, out=0.07); t_ = math.radians(8)
    def CR(lx, lz, out=0.0):   # a point in the cross's own plane (lx across, lz along the upright), out = further back
        return bc_ + Vector((lx * math.cos(t_) + lz * math.sin(t_), out, -lx * math.sin(t_) + lz * math.cos(t_)))
    for (a_, b_), w in ((((0, -0.5), (0, 0.5)), 0.14), (((-0.42, 0.2), (0.42, 0.2)), 0.13)):
        p0, p1 = CR(*a_), CR(*b_); mid = (p0 + p1) / 2; ax = (p1 - p0).normalized()
        obox(mid, Vector((0, 1, 0)).cross(ax).normalized(), ax, (w, (p1 - p0).length, 0.055), "wood")
    for x in (-1, 1):   # straps from the cross over each shoulder
        ok, s_, *_ = human_.ray_cast(Vector((x * 0.15, -0.01, 2.0)), Vector((0, 0, -1)))
        s_ = (s_ if ok else Vector((x * 0.15, -0.01, 1.45))) + Vector((0, 0, 0.02))
        bar(CR(x * 0.06, 0.12, out=-0.025), s_, 0.012, "leather", sides=4)
    module("Weapon")
    # a heavy pistol hanging in the right fist, the barrel along the forearm, the grip back through the fist
    fr, d = FISTS["R"]; f_ = Vector((0, -1, 0)); f_ = (f_ - d * f_.dot(d)).normalized()
    s0 = fr + f_ * 0.035
    bar(s0 - d * 0.04, s0 + d * 0.16, 0.021, "metal", sides=4)                           # the slide and barrel
    bar(s0 + d * 0.16, s0 + d * 0.21, 0.01, "metal", sides=5)                            # the muzzle
    bar(s0 + d * 0.02 - f_ * 0.005, s0 + d * 0.08 - f_ * 0.005, 0.012, "metal", sides=4)  # the magazine ahead of the guard
    bar(fr + f_ * 0.02, fr - f_ * 0.05, 0.017, "wood", sides=4)                          # the grip through the fist
    module("Weapon2")
    # the open book held up on the left hand, its pages tilted up towards the reader (text painted), a red ribbon
    fl, dl = FISTS["L"]
    n_ = Vector((0.15, -0.55, 0.82)).normalized(); r_ = Vector((1, 0, 0)); r_ = (r_ - n_ * r_.dot(n_)).normalized(); u_ = n_.cross(r_).normalized()
    bk = fl + n_ * 0.035 + Vector((0.02, -0.02, 0.0))
    for s in (-1, 1):
        rr = (r_ * math.cos(math.radians(12)) + n_ * math.sin(math.radians(12)) * 1).normalized() if s > 0 else (r_ * math.cos(math.radians(12)) - n_ * math.sin(math.radians(12))).normalized()
        obox(bk + rr * 0.06 * s, rr, u_, (0.12, 0.17, 0.008), "leather")                 # the cover
        obox(bk + rr * 0.056 * s + n_ * 0.012, rr, u_, (0.108, 0.155, 0.016), "parchment")   # the pages
    bar(bk - u_ * 0.07 + n_ * 0.02, bk - u_ * 0.07 + n_ * 0.02 - Vector((0, 0, 0.12)), 0.005, "blood", sides=3)
    for s in (-1, 1):   # detail pass: brass clasps hanging open from each cover's outer edge
        rr = (r_ * math.cos(math.radians(12)) + n_ * math.sin(math.radians(12)) * s).normalized()
        obox(bk + rr * 0.123 * s - n_ * 0.004 - Vector((0, 0, 0.012)), rr, Vector((0, 0, 1)), (0.012, 0.03, 0.005), "brass")
    # the book's chain, sagging from the spine's foot down to the belt
    BK0 = bk - u_ * 0.085 - n_ * 0.004; BK1 = surf(0.1, 0.99, out=0.02); mid_ = (BK0 + BK1) / 2 - Vector((0, 0, 0.07))
    pts_ = [BK0 * (1 - t) ** 2 + mid_ * 2 * t * (1 - t) + BK1 * t * t for t in (0.0, 0.33, 0.66, 1.0)]
    for a_, b_ in zip(pts_, pts_[1:]): bar(a_, b_, 0.004, "iron", sides=4)
    module("Body")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **dict(tunic="4a4a36", tunicd="2e2e22", tunicl="62624a",
                    olive="5e6a3c", olived="363d22", olivel="808c58", vest="b4a67e", vestd="7e7456", vestl="d0c49c",
                    rope="7e6c48", roped="45391f", gilt="9a7a32", giltd="5e4a1a", giltl="d0b060", icon="4a1a12",
                    mail="3e4044", maill="62646a", parchment="d4c49a", parchmentd="a89870", mannequin="cfc4b0", mannequind="9a9282",
                    leather="3e2d1f", leatherl="5e4632", strip="cfc2a0", blood="5e140d", bloodd="3a0c08",
                    bone="b8ac90", bonel="d8ccb0", boned="7e735e", wax="c4b690", waxd="8a7e60", flame="c89040",
                    rust="6a4630", rustd="452a1a", thread="8a6a30", threadl="b89a50")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    S0, S1 = Vector((0.12, 1.47)), Vector((-0.15, 1.03))   # the rope stole, left shoulder to right hip (x, z), front
    def stole(x, z):
        d_ = S1 - S0; t = max(0.0, min(1.0, (Vector((x, z)) - S0).dot(d_) / d_.length_squared)); return (Vector((x, z)) - (S0 + d_ * t)).length, t
    def rope(dd, along):   # a twisted rope band
        if dd > 0.012: return C["ink"]
        return C["roped"] if (along * 40 + dd * 30) % 1.0 < 0.35 else (C["rope"] if dd > 0.004 else C["rope"].lerp(C["parchment"], 0.3))
    def mail(p, n, ao):   # rows of rings two texels high (detail pass: finer rows read as noise): a light top, a dark gap under
        r_ = p.z * 80; fr = r_ % 1.0; ring = ((math.atan2(p.x, -p.y) * 14 + (r_ // 1) * 0.5) % 1.0)
        if fr < 0.28: return C["ink"]
        if fr > 0.7 and 0.15 < ring < 0.85: return lit(C["maill"], n, ao, metal=True, p=p)
        return lit(C["mail"] if ring > 0.12 else C["ink"].lerp(C["mail"], 0.5), n, ao, metal=True, p=p)
    def blood(p, dense=0.0):
        if _nz.noise(p * 13) > 0.66 - dense: return C["bloodd"] if _nz.noise(p * 40) > 0.3 else C["blood"]
        if _nz.noise(p * 70 + Vector((4, 4, 4))) > 0.72 - dense * 0.5: return C["blood"]
        return None
    def belt(x, y, z, n, ao, p):   # the belt, a brass buckle at the front, brass keepers, a pale stitched line along each edge
        if z < 0.976 or z > 1.018: return C["ink"]
        if y < 0 and abs(x) < 0.026:
            if abs(x) > 0.02 or abs(z - 0.997) > 0.02: return C["ink"]
            if abs(x) < 0.008 and abs(z - 0.997) < 0.01: return C["dark"] if abs(x - 0.002) > 0.002 else C["brass"]   # the frame's hole, its tongue
            return C["brassl"] if z > 0.999 and x < 0.012 else C["brass"]
        a_ = math.degrees(math.atan2(x, -y))
        if any(abs(a_ - k) < 2.2 for k in (-62, 62, 150, -150)): return C["brassl"] if z > 1.0 else C["brass"]   # keepers
        if abs(z - 0.981) < 0.0025 or abs(z - 1.013) < 0.0025: return C["leatherl"].lerp(C["parchment"], 0.25)   # stitched edges
        return lit(C["leatherl"] if abs(z - 0.997) < 0.004 else C["leather"], n, ao, grime=0.2, p=p)
    def plate(z, n, ao, p, edges):   # olive plate in lames: an ink line at each step, a bright edge above it, shadow under it, scuffs
        c = C["olive"]
        for L_ in edges:
            if abs(z - L_) < 0.0085: return C["ink"]
            if 0 < L_ - z < 0.018: c = C["olived"]
            elif 0 < z - L_ < 0.014: c = C["olivel"].lerp(C["ironl"], 0.3)   # the worn top edge, bright steel
        if c is C["olive"] and n.dot(PSX_LIGHT) > 0.7: c = C["olivel"]
        if c is C["olive"] and _nz.noise(p * 8 + Vector((2, 9, 4))) > 0.62: c = C["olive"].lerp(C["rust"], 0.45)      # a rust bloom
        return lit(c, n, ao, metal=True, grime=0.1, p=p)
    LAMES = (1.215, 1.163, 1.111, 1.059)
    def extra(base, p, n, ao):
        x, y, z = p.x, p.y, p.z
        if base == "mannequin":   # the blank face, the neck: smooth pale plaster
            return lit(C["mannequin"] if n.dot(PSX_LIGHT) > 0.0 else C["mannequind"], n, ao, p=p)
        if base == "mail": return mail(p, n, ao)
        if base == "olive":   # the pauldrons: a light top edge, dark undersides, rivets along the top and the lower lame, scuffs
            if n.z > 0.7: return lit(C["olivel"], n, ao, metal=True, p=p)
            if n.z < -0.5: return lit(C["olived"], n, ao, metal=True, p=p)
            sx_ = 1 if x > 0 else -1; sh_ = shoulders.get(sx_)
            if sh_ is not None:
                if abs(z - (sh_.z - 0.05)) < 0.0065: return C["ink"]
                if abs(z - (sh_.z + 0.034)) < 0.004 and abs(n.z) < 0.5: return C["olivel"].lerp(C["ironl"], 0.5)   # the bright rolled edge under the slab
                if _nz.noise(p * 22 + Vector((1, 5, 2))) > 0.6: return lit(C["olive"].lerp(C["ironl"], 0.45), n, ao, metal=True, p=p)   # scuffs
            if sh_ is not None and x < 0 and n.y < -0.6 and abs(x + 0.17) < 0.03 and abs(z - (sh_.z - 0.02)) < 0.035:   # the gilt icon hung on the right pauldron
                if abs(x + 0.17) > 0.024 or abs(z - (sh_.z - 0.02)) > 0.03: return C["ink"]
                if abs(x + 0.17) > 0.016 or abs(z - (sh_.z - 0.02)) > 0.022: return C["giltl"] if z > sh_.z - 0.02 else C["gilt"]
                return C["icon"] if math.hypot(x + 0.17, z - (sh_.z - 0.005)) > 0.007 else C["giltl"]   # a halo, no face
            return lit(C["olive"], n, ao, metal=True, p=p)
        if base == "gilt":   # the shrine: gilt with an ink edge, a dark painted icon in the middle
            sh_ = shoulders.get(1); sc_ = sh_ + Vector((0.045, 0.04, 0.105)) if sh_ is not None else p
            q = p - sc_
            if n.y < -0.6 and abs(q.x) < 0.017 and abs(q.z) < 0.04:   # the icon: an arched panel, a haloed figure (no face), a gilt frame
                if abs(q.x) > 0.013 or abs(q.z) > 0.036: return C["ink"]
                if math.hypot(q.x, q.z - 0.016) < 0.008: return C["giltl"]
                return C["icon"] if abs(q.x) > 0.004 or q.z > 0.01 else C["roped"]
            if abs(n.y) > 0.6 and (abs(q.x) > 0.021 or q.z > 0.044): return C["ink"] if abs(q.x) > 0.023 else C["giltl"]   # the bright frame edge
            if abs(q.x) > 0.026 and n.y < -0.5 and abs((q.z * 50) % 1.0 - 0.5) < 0.2: return C["giltd"]   # the wings' panels
            return lit(C["giltl"] if n.dot(PSX_LIGHT) > 0.5 else C["gilt"], n, ao, metal=True, p=p)
        if base == "glow":   # the candle stubs: pale wax with drips down the side, a black wick and a small dull flame on top
            c_ = min(CAND, key=lambda c: (p - c).length) if CAND else p
            if n.z > 0.7: return C["flame"] if (p - c_).xy.length < 0.0035 else (C["dark"] if (p - c_).xy.length < 0.005 else C["wax"])
            if n.z < -0.5: return C["waxd"]
            drip = math.sin(math.atan2(p.y - c_.y, p.x - c_.x) * 3 + c_.x * 40) * 0.008
            return lit(C["wax"] if p.z > c_.z + drip else C["waxd"].lerp(C["wax"], 0.5), n, ao, p=p)
        if base == "iron" and (p - XC).length < 0.1:   # the iron cross on the chest: a bright worn face (its texels are few), dark sides as its outline
            if n.y < -0.6: return C["ironl"].lerp(C["parchment"], 0.25) if (p - XC).z > -0.03 else C["ironl"]
            return C["ink"]
        if base == "leather" and (p - HOL).length < 0.1:   # the holster: a flap with a brass stud, a pale stitched edge, scuffs
            q = p - HOL
            if abs(q.z - 0.03) < 0.005: return C["ink"]
            if q.z > 0.03: return C["brassl"] if abs(q.y) < 0.007 and abs(q.z - 0.042) < 0.007 and n.x < -0.5 else lit(C["leatherl"], n, ao, p=p)
            if n.x < -0.5 and (abs(abs(q.y) - 0.034) < 0.003 or abs(q.z + 0.054) < 0.003): return C["leatherl"].lerp(C["parchment"], 0.3)
            return lit(C["leather"] if _nz.noise(p * 40) < 0.45 else C["leatherl"], n, ao, grime=0.25, p=p)
        if base == "leather" and (p - PCH).length < 0.07:   # the pouch: flap, stud, stitches
            q = p - PCH
            if abs(q.z - 0.008) < 0.005: return C["ink"]
            if q.z > 0.008: return C["brassl"] if abs(q.y) < 0.006 and abs(q.z - 0.016) < 0.006 and n.x > 0.5 else lit(C["leatherl"], n, ao, p=p)
            if n.x > 0.5 and abs(abs(q.y) - 0.028) < 0.003: return C["leatherl"].lerp(C["parchment"], 0.3)
            return lit(C["leather"], n, ao, grime=0.3, p=p)
        if base == "iron" and z > 1.5:   # the cap's iron band: ink rims, studs round it
            if abs(z - zb - 0.008) > 0.008: return C["ink"]
            if (math.degrees(math.atan2(x - c0.x, -(y - c0.y))) / 24.0) % 1.0 < 0.3: return C["ironl"] if z > zb + 0.008 else C["iron"]
            return lit(C["irond"], n, ao, metal=True, p=p)
        if base == "bone":   # the prayer beads: worn bone, a dark gap between beads
            return lit(C["bonel"] if n.dot(PSX_LIGHT) > 0.4 else (C["bone"] if n.dot(PSX_LIGHT) > -0.3 else C["boned"]), n, ao, p=p)
        if base == "iron" and (p - BK1).length < 0.25 and z < 1.2:   # the book chain's links: alternate light and dark
            return C["ironl"] if ((p - BK1).length * 70) % 1.0 < 0.5 else C["irond"]
        if base == "wood" and (p - bc_).length < 0.6 and y > bc_.y - 0.05:   # the great cross: two planks, grain, nailed iron bands, a plate at the crossing
            q = p - bc_; lx = q.x * math.cos(t_) - q.z * math.sin(t_); lz = q.x * math.sin(t_) + q.z * math.cos(t_)
            on_bar = abs(lz - 0.2) < 0.066
            e = min(0.5 - abs(lz), 0.42 - abs(lx) if on_bar else 1.0)
            iron_ = lambda: lit(C["ironl"] if n.dot(PSX_LIGHT) > 0.4 else C["iron"], n, ao, metal=True, p=p)
            if e < 0.07:   # the band: ink rims, two nails across it, rust at its edges
                if e < 0.008 or e > 0.062: return C["ink"]
                acr = lx if 0.5 - abs(lz) <= e + 1e-6 else lz - 0.2   # across the beam, from its middle
                if math.hypot(e - 0.035, abs(acr) - 0.035) < 0.01: return C["ink"] if math.hypot(e - 0.035, abs(acr) - 0.035) > 0.006 else C["ironl"]   # nails
                if e < 0.016 or e > 0.054: return lit(C["rust"], n, ao, p=p)
                return iron_()
            if on_bar and abs(lz - 0.2) < 0.06 and abs(lx) < 0.06 and q.y > 0.02:   # the iron plate at the crossing, a cross cut in it
                if abs(lx) > 0.052 or abs(lz - 0.2) > 0.052: return C["ink"]
                if (abs(lx) < 0.009 and abs(lz - 0.2) < 0.04) or (abs(lz - 0.21) < 0.009 and abs(lx) < 0.03): return C["dark"]
                d_ = psx_dot(Vector((lx, 0, lz)), [Vector((sx * 0.04, 0, 0.2 + sz * 0.04)) for sx in (-1, 1) for sz in (-1, 1)], C, 0.006, "iron")
                return d_ if d_ is not None else iron_()
            if abs(lx) < 0.07 and q.y > 0.02:
                for rz in (-0.38, -0.27, -0.06, 0.4):
                    rr = math.hypot(lx, lz - rz)
                    if rr < 0.013: return C["ink"] if rr > 0.008 else C["ironl"]
            if not on_bar and abs(lx) < 0.006 and q.y > 0.02: return C["woodd"].lerp(C["ink"], 0.4)   # the seam between the upright's two planks
            if _nz.noise(p * 7 + Vector((3, 3, 3))) > 0.55: return lit(C["woodd"].lerp(C["mud"], 0.5), n, ao, p=p)   # dark stains
            g = math.sin((lx if on_bar and abs(lx) > 0.07 else lz) * 45 + _nz.noise(p * 8) * 3)
            return lit(C["woodd"] if g > 0.8 else (C["woodl"] if n.dot(PSX_LIGHT) > 0.6 else C["wood"]), n, ao, grime=0.15, p=p)
        if base == "parchment":   # the open pages: lines of text, a red initial
            q = p - bk; uu, rx = q.dot(u_), q.dot(r_)
            if n.dot(n_) > 0.5:   # detail pass: a red initial, a framed picture on the right page, a red rubric, lines of text
                ax_ = abs(rx)
                if ax_ < 0.009: return C["parchmentd"]                                           # the gutter
                if rx > 0 and 0.03 < rx < 0.09 and 0.0 < uu < 0.06:                             # the picture: a gilt frame, a dark cross on red
                    if rx < 0.036 or rx > 0.084 or uu < 0.006 or uu > 0.054: return C["giltd"]
                    if (abs(rx - 0.06) < 0.005 and 0.01 < uu < 0.05) or (abs(uu - 0.036) < 0.005 and abs(rx - 0.06) < 0.016): return C["ink"]
                    return C["blood"]
                if rx < 0 and 0.014 < ax_ < 0.034 and 0.036 < uu < 0.062: return C["blood"] if 0.018 < ax_ < 0.03 and 0.04 < uu < 0.058 else C["giltd"]   # the initial
                if 0.014 < ax_ < 0.092 and -0.068 < uu < 0.064 and (uu * 48) % 1.0 < 0.42:
                    if rx < 0 and ax_ < 0.034 and uu > 0.03: return C["parchment"]
                    if (ax_ - 0.014) / 0.078 > 0.55 + 0.45 * (((uu * 48 // 1) * 0.37) % 1.0): return C["parchment"]   # ragged line ends
                    return C["blood"] if abs(uu + 0.012) < 0.012 else C["ink"]
                return C["parchment"]
            if abs(n.dot(n_)) < 0.5: return C["giltd"] if (p - bk).dot(n_) % 0.004 < 0.0016 else C["parchmentd"]   # the page block's gilt edges
            return lit(C["parchmentd"], n, ao, p=p)
        if base == "leather" and (p - bk).length < 0.14:   # the book's cover: tooled border, brass corner caps, a gilt cross, wear
            q = p - bk; uu, rx = q.dot(u_), abs(q.dot(r_))
            if rx > 0.098 and abs(uu) > 0.064: return C["brassl"] if n.dot(PSX_LIGHT) > 0.3 else C["brass"]
            if n.dot(n_) < -0.5 and ((abs(rx - 0.06) < 0.0045 and abs(uu) < 0.04) or (abs(uu - 0.012) < 0.0045 and abs(rx - 0.06) < 0.022)): return C["giltl"]
            if abs(rx - 0.112) < 0.003 or abs(abs(uu) - 0.074) < 0.003: return C["leatherl"].lerp(C["giltd"], 0.5)
            if (rx > 0.112 or abs(uu) > 0.078): return C["ink"]
            return lit(C["leatherl"] if n.dot(PSX_LIGHT) > 0.5 or _nz.noise(p * 60) > 0.5 else C["leather"], n, ao, p=p)
        if base == "vestment":   # the vestment: belt and pouches at the top, the mail fringe, prayer strips, the holster, blood, a ragged muddy hem
            a = math.degrees(math.atan2(x, -y)); aa = abs(a)
            if z > 0.974: return belt(x, y, z, n, ao, p)
            if y < 0:
                for px_ in (-0.15, -0.085, 0.085, 0.15):   # the pouches hung on the belt: flap, brass stud, pale stitches at the sides
                    if abs(x - px_) < 0.03 and 0.91 < z < 0.976:
                        if abs(x - px_) > 0.0245 or z < 0.917: return C["ink"]
                        if abs(z - 0.952) < 0.004: return C["ink"]
                        if abs(x - px_) < 0.006 and abs(z - 0.944) < 0.006: return C["brassl"] if z > 0.944 else C["brass"]
                        if abs(x - px_) > 0.019 and z < 0.948: return C["leatherl"].lerp(C["parchment"], 0.3)
                        return lit(C["leatherl"] if z > 0.952 else C["leather"], n, ao, grime=0.25, p=p)
            if aa < 112:   # the mail fringe, scalloped
                fz = 0.885 - (0.016 if int((a + 112) / 9) % 2 else 0.0)
                if z > fz:
                    if z < fz + 0.007: return C["ink"]
                    return mail(p, n, ao)
            if y < 0:
                for sx_, z0, h_ in ((-0.08, 0.62, 0.36), (0.0, 0.58, 0.4), (0.08, 0.62, 0.32)):   # prayer strips: a red wax seal, clean lines of script, a torn foot
                    zt = min(z0 + h_ / 2, 0.875); zb_ = z0 - h_ / 2 + 0.012 * math.sin(x * 400)
                    if abs(x - sx_) < 0.027 and zb_ < z < zt:
                        if abs(x - sx_) > 0.022 or z < zb_ + 0.006: return C["ink"]
                        rs_ = math.hypot(x - sx_, z - (zt - 0.032))
                        if rs_ < 0.019: return C["ink"] if rs_ > 0.016 else (C["blood"].lerp(C["giltl"], 0.3) if rs_ < 0.006 and z > zt - 0.032 else (C["blood"] if rs_ < 0.012 else C["bloodd"]))
                        if abs(x - sx_ - 0.006) < 0.004 and zt - 0.07 < z < zt - 0.045: return C["bloodd"]   # the seal's ribbon tail
                        k_ = (z - zb_ - 0.02) / 0.042; row = k_ // 1   # script: solid lines about three texels high, every other one shorter
                        if k_ > 0 and k_ % 1.0 < 0.45 and z < zt - 0.062 and -0.014 < x - sx_ < (0.014 if row % 2 else 0.003): return C["ink"].lerp(C["strip"], 0.2)
                        return lit(C["strip"], n, ao, p=p)
            h_ = z - hem
            if z < hem + 0.01 + 0.02 * max(0.0, _nz.noise(Vector((a * 0.2, 0, 0)))): return C["ink"] if z < hem + 0.006 else lit(C["vestd"].lerp(C["mud"], 0.6), n, ao, p=p)
            BZ = hem + 0.105   # an embroidered border above the hem: two ochre threads, a row of small crosses
            if abs(z - BZ) < 0.03:
                if abs(abs(z - BZ) - 0.026) < 0.004: return C["thread"]
                cx_ = ((a + 180) / 14) % 1.0 - 0.5; cz_ = z - BZ
                if (abs(cx_) < 0.08 and abs(cz_) < 0.016) or (abs(cx_) < 0.25 and abs(cz_ - 0.004) < 0.005): return C["threadl"] if n.dot(PSX_LIGHT) > 0.2 else C["thread"]
                return lit(C["vestd"].lerp(C["mud"], 0.35), n, ao, p=p)
            if h_ < 0.18 and _nz.noise(Vector((a * 0.12, 0, z * 9))) > 0.25 - h_: return lit(C["vestd"].lerp(C["mud"], 0.55), n, ao, p=p)   # mud splashed up
            for pa, pz, pw, ph in ((-58, 0.5, 9.0, 0.06), (140, 0.66, 8.0, 0.05)):   # patches sewn on with coarse stitches
                du, dv = (a - pa) / pw, (z - pz) / ph
                if abs(du) < 1 and abs(dv) < 1:
                    if abs(du) > 0.86 or abs(dv) > 0.84: return C["ink"]
                    if (abs(du) > 0.66 or abs(dv) > 0.64) and ((du + dv) * 4) % 1.0 < 0.5: return C["roped"]
                    return lit(C["vestl"].lerp(C["mud"], 0.3), n, ao, p=p)
            b_ = blood(p, 0.1 * max(0.0, (0.7 - z) / 0.4))
            if b_ is not None: return b_
            f = (a / 24.0 + _nz.noise(Vector((a * 0.03, 0, z * 2))) * 0.3) % 1.0
            c = C["vestd"] if f < 0.12 else (C["vestl"] if f < 0.2 and n.dot(PSX_LIGHT) > 0.2 else C["vest"])
            return lit(c, n, ao, grime=0.45 * max(0.0, (0.6 - z) / 0.3), p=p)
        if base != "tunic": return None
        side_, along, ad = psx_arm(p)
        on_arm = ad < 0.08 and (abs(x) > 0.16 or y < -0.16 or z > 1.41) and z > 1.0
        if on_arm:   # a plated upper arm (lames, two iron bands), a round couter at the elbow; the forearm's sleeve is ww1_paint's
            if along > 1.12: return None
            if abs(along - 1.0) < 0.12:
                if abs(along - 1.0) > 0.1: return C["ink"]
                return lit(C["olivel"] if n.dot(PSX_LIGHT) > 0.5 else C["olive"], n, ao, metal=True, p=p)
            for b_ in (0.35, 0.8):   # iron bands, a rivet on the outside of each
                if abs(along - b_) < 0.06:
                    if abs(along - b_) > 0.045: return C["ink"]
                    if ad > 0.05 and abs(along - b_) < 0.025 and (p.y < -0.02) : return C["ironl"]
                    return lit(C["ironl"] if n.dot(PSX_LIGHT) > 0.4 else C["iron"], n, ao, metal=True, p=p)
            f_ = (along * 7) % 1.0   # lames: an unbroken ink step, a bright edge under it, shadow above the next
            if f_ < 0.2: return C["ink"]
            if f_ < 0.36: return C["olivel"] if _nz.noise(p * 50) > -0.4 else C["olive"].lerp(C["ironl"], 0.5)
            return lit(C["olived"] if f_ > 0.84 else C["olive"], n, ao, metal=True, p=p)
        front = y < 0
        if z < 0.974: return lit(C["tunicd"], n, ao, p=p)                                   # under the vestment's top
        if z < 1.02: return belt(x, y, z, n, ao, p)
        if z > nz_ - 0.03: return mail(p, n, ao)                                              # under the mail collar
        if front:
            dd, t = stole(x, z)
            if dd < 0.016: return rope(dd, t)
            if abs(x - XC.x - 0.006) < 0.024 and abs(z - XC.z + 0.006) < 0.075 or abs(x - XC.x - 0.006) < 0.052 and abs(z - XC.z - 0.024) < 0.022: return C["olived"].lerp(C["ink"], 0.5)   # the cross's shadow on the plate
            rv = psx_dot(p, [Vector((sx * k, y, rz + 0.026)) for sx in (-1, 1) for k in (0.06, 0.12, 0.17) for rz in LAMES], C, 0.0062)
            if rv is not None: return rv
            for sx in (-1, 1):   # rust run down from the lower rivets
                if abs(x - sx * 0.12) < 0.004 and 1.0 < z < LAMES[-1] + 0.02 and _nz.noise(Vector((sx, 0, z * 30))) > -0.2: return C["rust"]
            top_ = 1.43 - 3.0 * x * x
            if z > top_ - 0.012: return C["ink"] if z < top_ - 0.004 else lit(C["olivel"], n, ao, metal=True, p=p)   # the rolled neckline
            if abs(x) < 0.006 and z > LAMES[0]: return lit(C["olivel"], n, ao, metal=True, p=p)                      # the ridge
            if z > LAMES[0] + 0.01 and abs(z - (top_ - 0.045)) < 0.005: return C["olived"]                            # an engraved line under the neckline
            return plate(z, n, ao, p, LAMES)
        if abs(n.x) > 0.8:   # the side straps joining breast and back plates: a brass buckle frame with its tongue, a pale stitched line
            for sz in (1.15, 1.3):
                if abs(z - sz) < 0.016:
                    if abs(z - sz) > 0.011: return C["ink"]
                    if abs(y) < 0.014:
                        if abs(y) > 0.009 or abs(z - sz) > 0.007: return C["brassl"] if z > sz else C["brass"]
                        return C["dark"] if abs(z - sz) > 0.002 else C["brass"]
                    if abs(z - sz) < 0.0025: return C["leatherl"].lerp(C["parchment"], 0.3)
                    return lit(C["leather"], n, ao, p=p)
            return lit(C["tunicd"], n, ao, p=p)
        if abs(x) < 0.007 and z < LAMES[0]: return C["ink"]   # the back plate's seam, rivets beside it
        rv = psx_dot(p, [Vector((sx * k, y, rz + 0.026)) for sx in (-1, 1) for k in (0.03, 0.14) for rz in LAMES], C, 0.0062)
        if rv is not None: return rv
        return plate(z, n, ao, p, LAMES)
    PAINT = ww1_paint(C, extra=extra, hips=False)

def combat_engineer():
    # Combat Engineer (2026-11-04, sixth Principality figure, class A, 25 mm): an original armoured trench sapper on the
    # owner's reference images as cues, not a copy of any miniature, artwork or photograph. PSX / PS2-era trial
    # (2026-11-10, the owner: clothes painted on the texture, like Silent Hill 3 or Shenmue): a smooth low-poly body,
    # a little bulkier where the greatcoat is, with a draped coat skirt, and everything else painted texel by texel
    # (PAINT) by body region: greatcoat with collar, seams, buttons, pockets and belt, cross strap, breastplate with lames
    # and rivets, trousers with creases, puttees, laced boots, knee plates, scarf, gloves, with hand-drawn dark outlines,
    # hard shading bands and grime. Solid shapes only where the silhouette needs them: the closed sallet in the seat
    # colour (Accent) with a brass cross on the brow (Helmet), two plain pauldrons (Chest), the pack and bedroll (Back),
    # the submachine gun with a drum magazine levelled forward in both hands (Weapon).
    global BODY_BUDGET, TEX_SIZES, PAINT; BODY_BUDGET = 1500; TEX_SIZES = {"Body": 1024, "Back": 512, "Weapon": 512, "Hip": 512, "Chest": 512}
    def pose(r):
        # (2026-11-12, dynamic) assaulting: a long crouched stride, the gun aimed
        legs(r, L=(0.13, -0.32, 5), R=(-0.14, 0.24, 28), drop=0.06, heel={"R": 0.07})
        human.aim(r, "spine03", P(0, -0.13, 1.4))
        human.reach(r, "R", P(-0.25, -0.07, 1.13), P(-0.1, -0.3, 1.22))   # the right fist on the pistol grip, by the chest
        human.reach(r, "L", P(0.22, -0.15, 1.13), P(0.07, -0.55, 1.25))   # the left hand out on the foregrip: aiming
    global TWIST, LOOK; TWIST, LOOK = 12, -8
    hands, hp, top = human_body(pose, dress={"foot": "boots", "shin": "puttee", "thigh": "trousers", "torso": "greatcoat"}, head="mannequin",
                                mitts="leather", shape="male-young-averagemuscle-maxweight")
    import bmesh as _bm
    from mathutils import noise as _nz
    human_ = bpy.data.objects["human"]
    for v in human_.data.vertices:   # the greatcoat's bulk over the chest and back
        if 0.95 < v.co.z < 1.44: v.co += v.normal * 0.012
    for v in human_.data.vertices: # bulkier legs (the owner, 2026-11-10): baggy trousers, fullest at the thigh, tapering to the boot
        if 0.1 < v.co.z < 0.97: v.co += v.normal * (0.016 * math.sin(math.pi * min(1.0, (v.co.z - 0.1) / 0.87)) ** 1.5 - 0.004)   # breeches: fuller at the thigh, slim calf like the Trench Pilgrim
    toeless_feet()
    # landmarks for the painting, from the posed body
    shoulders = {}
    for s, x in (("L", 0.19), ("R", -0.19)):
        ok, sh_, *_ = human_.ray_cast(Vector((x, 0.0, 2.0)), Vector((0, 0, -1)))
        shoulders[s] = (sh_ if ok else Vector((x, 0.0, 1.45))) - Vector((0, 0, 0.05))
    elbows = {"L": Vector((0.22, -0.15, 1.13)), "R": Vector((-0.25, -0.07, 1.13))}
    wrists = {s: FISTS[s][0] - FISTS[s][1] * 0.045 for s in ("L", "R")}
    knees = []
    for x in (0.11, -0.11):
        ok, k_, nrm, _ = human_.ray_cast(Vector((x, -1.0, 0.5)), Vector((0, 1, 0)))
        if ok: knees.append((k_, nrm))
    # the greatcoat's skirt, belt to knee, open at the front for the stride
    skirt = cloth_cone(0, 0.0, 1.02, 0.46, 0.165, 0.175, "coat", sy=0.8, keep=FRONT(16), tris=220, thick=0.012, rows=8)
    hem = min(v.co.z for v in skirt.data.vertices)
    print(f"ENGINEER neck={NECK} shoulders={shoulders} wrists={wrists} knees={[k for k, _ in knees]} hem={hem:.3f}")

    module("Helmet")
    c0 = sallet(closed=True)   # the seat-colour closed sallet, slit across the eyes
    sal = next(o for o in MODULES["Accent"] if o.name.startswith("sallet"))
    for o in MODULES["Body"]:   # the neck thickened into a wound scarf filling the gap under the helmet's tail
        if o.data.materials and o.data.materials[0].name == "mannequin":
            nc = sum((v.co for v in o.data.vertices), Vector()) / len(o.data.vertices)
            for v in o.data.vertices: v.co = Vector((nc.x + (v.co.x - nc.x) * 1.75, nc.y + (v.co.y - nc.y) * 1.6, v.co.z))
    zs = FACE_BOX["mid"].z + 0.004
    def brow(dx, z):   # a point on the sallet's front at (dx across, z), a little proud of it
        ok, at, *_ = sal.ray_cast(Vector((c0.x + dx, c0.y - 1.0, z)), Vector((0, 1, 0)))
        return (at if ok else Vector((c0.x + dx, c0.y - 0.12, z))) + Vector((0, -0.007, 0))
    bar(brow(0, zs + 0.022), brow(0, zs + 0.088), 0.0065, "brass", sides=4)                  # the brass cross on the brow
    bar(brow(-0.024, zs + 0.064), brow(0.024, zs + 0.064), 0.0065, "brass", sides=4)
    module("Chest")
    SHELLS = []   # (start, direction, radius, length) of each pauldron, for its painted rim and rivets
    for s, x in (("L", 1), ("R", -1)):   # the pauldrons: one curved cap over each shoulder, the left one bigger
        sh_ = shoulders[s] + Vector((0, 0, 0.05)); ad = (elbows[s] - sh_).normalized(); k = 1.0 if x > 0 else 0.85
        psx_shell(sh_ + Vector((0.02 * x, 0, -0.05 * k)) - ad * 0.05, ad, 0.08 * k, 0.16 * k, "engplate")
        SHELLS.append((sh_ + Vector((0.02 * x, 0, -0.05 * k)) - ad * 0.05, ad, 0.08 * k, 0.16 * k))
    module("Back")
    box((0.0, 0.11, 1.2), (0.22, 0.12, 0.26), "leather")                                     # the pack
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.05, depth=0.27, location=(0.0, 0.11, 1.375), rotation=(0, math.pi / 2, 0))
    add(bpy.context.object, "cloth")                                                         # the bedroll on top
    # detail pass (2026-11-10): the entrenching spade strapped slantwise across the pack, a coil of wire hung on its side
    SP0, SP1 = Vector((0.085, 0.182, 1.1)), Vector((-0.07, 0.182, 1.31))                      # the spade: blade end, grip end
    spd = (SP1 - SP0).normalized()
    bar(SP0 + spd * 0.05, SP1, 0.011, "wood", sides=5)
    box(tuple(SP0 - spd * 0.005), (0.07, 0.01, 0.1), "iron", rot=(0, math.atan2(spd.x, spd.z), 0))
    bar(SP1 - Vector((0.025, 0, -0.012)), SP1 + Vector((0.025, 0, 0.012)), 0.009, "wood", sides=4)   # the T grip
    COIL = Vector((-0.128, 0.11, 1.19))
    bpy.ops.mesh.primitive_torus_add(major_radius=0.052, minor_radius=0.01, major_segments=12, minor_segments=4, location=tuple(COIL), rotation=(0, math.pi / 2, 0))
    add(bpy.context.object, "iron")
    module("Hip")
    skirt.data.update(); bpy.context.view_layer.update()
    def surf(o_, d_):   # the outermost point of the body or the coat skirt seen from o_ along d_ (+ the skirt's thickness)
        best = None
        for ob in (human_, skirt):
            ok, at, *_ = ob.ray_cast(o_, d_)
            if ok and (best is None or (at - o_).length < (best - o_).length): best = at
        return (best if best is not None else o_ + d_ * 0.9) - d_ * 0.01
    CANT = surf(Vector((1.0, 0.03, 0.86)), Vector((-1, 0, 0))) + Vector((0.017, 0, 0))     # the water bottle on the left hip
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.048, depth=0.034, location=tuple(CANT), rotation=(0, math.pi / 2, 0))
    o = bpy.context.object; o.scale = (1, 0.8, 1); add(o, "cloth")
    bar(CANT + Vector((0, 0, 0.034)), CANT + Vector((0, 0, 0.056)), 0.011, "brass", sides=5)  # its cap
    SATC = surf(Vector((-1.0, 0.05, 0.875)), Vector((1, 0, 0))) + Vector((-0.0275, 0, 0))   # the demolition satchel on the right hip
    box(tuple(SATC), (0.055, 0.12, 0.1), "webbing")
    belt_r = surf(Vector((-1.0, 0.05, 1.0)), Vector((1, 0, 0)))
    bar(SATC + Vector((0.0, 0.0, 0.045)), belt_r, 0.009, "leather", sides=4)                # its strap up to the belt
    GREN = [surf(Vector((gx, -1.0, 0.99)), Vector((0, 1, 0))) for gx in (-0.07, -0.115)]  # two stick grenades tucked in the belt
    for g_ in GREN:
        a_, b_ = g_ + Vector((0.0, -0.01, -0.07)), g_ + Vector((0.0, -0.022, 0.05))
        bar(a_, b_, 0.008, "wood", sides=4)
        bar(b_, b_ + Vector((0, -0.004, 0.05)), 0.021, "metal", sides=6)
    POUCH = surf(Vector((0.1, -1.0, 0.985)), Vector((0, 1, 0))) + Vector((0, -0.016, 0))   # a drum pouch on the belt, left front
    box(tuple(POUCH), (0.075, 0.035, 0.07), "webbing")
    module("Weapon")
    # a submachine gun levelled forward, both hands on it: the right fist on the pistol grip, the left on the foregrip; a
    # wooden butt back against the right shoulder, a receiver, a perforated barrel jacket with cooling bands, a drum
    # magazine under the receiver
    hr, hl = FISTS["R"][0], FISTS["L"][0]
    u = (hl - hr).normalized(); down = Vector((0, 0, -1))
    butt, rec, muz = hr - u * 0.24, hr + u * 0.04, hl + u * 0.34
    bar(butt, rec, 0.022, "wood", sides=6)
    bar(rec, hl + u * 0.1, 0.028, "metal", sides=6)
    bar(hl + u * 0.1, muz, 0.021, "metal", sides=8)
    for t in (0.14, 0.21, 0.28): bar(hl + u * t, hl + u * (t + 0.02), 0.026, "dark", sides=6)   # cooling bands
    bar(muz, muz + u * 0.04, 0.012, "iron", sides=5)
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.05, depth=0.045, location=tuple(rec + u * 0.05 + down * 0.07), rotation=(0, math.pi / 2, 0))
    add(bpy.context.object, "metal")                                                                         # the drum
    bar(hr + u * 0.0, hr + down * 0.07 + u * 0.0, 0.014, "wood", sides=5)                                    # the pistol grip
    bar(hl, hl + down * 0.07, 0.014, "wood", sides=5)                                                        # the foregrip
    module("Body")

    # ---- the paint (PSX style): flat colours, dark outlines, hard light bands, grime ----
    def hx(h): return Vector(tuple(min(1.0, int(h[i:i + 2], 16) / 255 * 1.25) for i in (0, 2, 4)))   # lifted a little: the game's light is dim
    C = {k: hx(v) for k, v in dict(
        coat="4b4f3b", coatd="2d3024", coatl="666a52", plate="4e524d", plated="2a2c28", platel="777a71",
        leather="3e2d1f", leatherl="5e4632", brass="7a6533", brassl="a48d52", trousers="3d3a2f", troused="27251d",
        puttee="4f4a36", putteed="302d20", boot="2a241d", bootl="463c30", sole="151310", lace="6a5e48",
        scarf="69644f", scarfd="433f2f", glove="30261c", glovel="4c3d2e", ink="14120e", mud="3a3125", blood="3b1913",
        wood="4f3a26", metal="3b3c3a", cloth="56503e", dark="191714", iron="4b4c4d", engplate="5d605a",
        woodd="35261a", woodl="6a4e32", metall="5c5e5c", irond="2c2d2e", ironl="6e7072", rust="5a3a24", rustd="3e2818",
        clothd="38342a", clothl="6e6650", webbing="56503a", webbingd="38331f", webbingl="6c6549", bone="b8ac90",
        patch="5a2a1e", oil="1c1a16", gren="44483a", grend="2a2d24").items()}
    LIGHT = Vector((-0.35, -0.55, 0.76)).normalized()
    def segd(p, a, b):   # distance from p to segment ab, and how far along it (0..1)
        ab = b - a; t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared)); return (p - (a + ab * t)).length, t
    def lit(c, n, ao, metal=False, grime=0.0, p=None):   # painted light and shade: three hard bands, a hot metal glint
        s = n.dot(LIGHT)
        k = 1.2 if s > 0.62 else (1.0 if s > 0.0 else 0.74)
        if metal and s > 0.86: k = 1.55
        k *= 0.7 if ao < 0.5 else (0.86 if ao < 0.75 else 1.0)
        if p is not None:
            g = _nz.noise(p * 34.0)
            k *= 1.0 + 0.04 * g                                                          # cloth mottling
            if grime > 0 and _nz.noise(p * 9.0 + Vector((5, 5, 5))) > 0.5 - grime: c = c.lerp(C["mud"], 0.55)
        return Vector([min(1.0, v * k) for v in c])
    def arm_of(p):   # (side, distance along the arm 0 shoulder .. 2 wrist, distance to its axis) of the nearer arm
        best = None
        for s in ("L", "R"):
            d1, t1 = segd(p, shoulders[s], elbows[s]); d2, t2 = segd(p, elbows[s], wrists[s])
            d, t = (d1, t1) if d1 < d2 else (d2, 1 + t2)
            if best is None or d < best[2]: best = (s, t, d)
        return best
    def rivet(p, pts, r=0.0075):   # a brass rivet: ink rim, light top-left
        for q in pts:
            e = (p - q); dd = e.length
            if dd < r: return C["brassl"] if (e.z > 0.002 and e.x < 0) else C["brass"]
            if dd < r + 0.004: return C["ink"]
        return None
    # the cross strap from the left shoulder to the right hip, front and back (x across, z up)
    S0, S1 = Vector((0.13, 1.47)), Vector((-0.17, 0.98))
    def strap(x, z):
        d_ = S1 - S0; t = max(0.0, min(1.0, (Vector((x, z)) - S0).dot(d_) / d_.length_squared)); return (Vector((x, z)) - (S0 + d_ * t)).length
    nz_ = NECK.z
    # detail pass (2026-11-10): the solid kit painted part by part, a stitched sapper's patch on the left sleeve
    ok_, PATCH, *_ = human_.ray_cast(shoulders["L"] + (elbows["L"] - shoulders["L"]) * 0.4 + Vector((0.6, 0, 0)), Vector((-1, 0, 0)))
    if not ok_: PATCH = Vector((9, 9, 9))
    DRUM = rec + u * 0.05 + down * 0.07
    def edge(q, h, m1, m2):   # in a box of half-sizes h, local point q: 2 = on an edge (within m1), 1 = near one (within m2)
        e1 = sum(1 for k in range(3) if h[k] - abs(q[k]) < m1); e2 = sum(1 for k in range(3) if h[k] - abs(q[k]) < m2)
        return 2 if e1 >= 2 else (1 if e2 >= 2 else 0)
    def kit(base, p, n, ao):   # None: not one of these parts
        x, y, z = p.x, p.y, p.z
        s_ = n.dot(LIGHT)
        def lt(c, metal=False, grime=0.0): return lit(c, n, ao, metal, grime, p)
        def wood(along):   # straight grain along the part, a lighter top face
            g = math.sin(along * 160 + _nz.noise(p * 9) * 2.0)
            return lt(C["woodd"] if g > 0.82 else (C["woodl"] if s_ > 0.62 else C["wood"]), grime=0.1)
        if y > 0.15 and (p - (SP0 + SP1) / 2).length < 0.17 and base in ("wood", "iron"):   # the spade on the pack
            q = p - (SP0 - spd * 0.005); al = q.dot(spd); ac = q.dot(Vector((spd.z, 0, -spd.x)))
            if base == "wood":
                if abs((p - SP0).dot(spd) - 0.13) < 0.012: return C["ink"] if abs((p - SP0).dot(spd) - 0.13) > 0.009 else lt(C["leather"])   # its strap
                return wood((p - SP0).dot(spd))
            if n.y < -0.5: return C["dark"]
            if abs(ac) > 0.031 or al < -0.046 or al > 0.047: return C["ink"]
            if abs(ac) > 0.025 or al < -0.039: return C["ironl"]                                # the worn bright edge
            if _nz.noise(p * 24) > 0.38: return lt(C["rust"] if _nz.noise(p * 60) > -0.2 else C["rustd"])
            if abs(ac) < 0.004 and al > 0.0: return C["irond"]                                  # the pressed rib up to the socket
            return lt(C["iron"], metal=True)
        if base == "iron" and (p - COIL).length < 0.08:   # the coiled wire: wound strands slanting round the coil, a rusty sheen
            q = p - COIL; ang = math.atan2(q.z, q.y); rr = math.hypot(q.y, q.z) - 0.052
            fr = (ang * 9 / math.pi + math.atan2(q.x, rr) * 0.5) % 1.0
            return C["irond"] if fr < 0.3 else lt(C["rust"] if fr > 0.8 else (C["ironl"] if s_ > 0.4 else C["iron"]), metal=True)
        if base == "cloth" and (p - CANT).length < 0.07:   # the felt-covered water bottle, a seam round its rim
            q = p - CANT; r = math.hypot(q.y / 0.8, q.z)
            if abs(n.x) > 0.6:
                if r > 0.045: return C["ink"]
                if r > 0.039: return C["clothd"]
                return lt(C["clothl"] if s_ > 0.5 else C["cloth"])
            if abs(q.x) < 0.003: return C["clothd"]
            return lt(C["clothl"] if s_ > 0.62 else C["cloth"], grime=0.15)
        if base == "webbing" and (p - SATC).length < 0.1:   # the demolition satchel: flap, two straps with buckles, a charge mark
            q = p - SATC; e_ = edge(q, (0.0275, 0.06, 0.05), 0.004, 0.009)
            if e_ == 2: return C["ink"]
            if abs(q.z - 0.012) < 0.0035 and q.x < 0.02: return C["ink"]                        # the flap's edge
            for sy_ in (-0.03, 0.03):
                if abs(q.y - sy_) < 0.009:
                    if abs(q.y - sy_) > 0.0065: return C["ink"]
                    if abs(q.z - 0.0) < 0.008: return C["brassl"] if abs(q.z) > 0.004 and s_ > 0.0 else C["brass"]
                    return lt(C["webbingd"])
            if n.x < -0.6 and abs(q.y) < 0.016 and -0.042 < q.z < -0.01 and abs(q.y) + abs(q.z + 0.026) < 0.016: return C["patch"]   # a stencilled charge diamond
            if e_ == 1: return C["webbingl"]                                                    # stitched edge
            return lt(C["webbingl"] if q.z > 0.012 and s_ > 0.3 else C["webbing"], grime=0.2)
        if base == "webbing" and (p - POUCH).length < 0.07:   # the drum pouch: flap, a brass stud
            q = p - POUCH; e_ = edge(q, (0.0375, 0.0175, 0.035), 0.004, 0.009)
            if e_ == 2: return C["ink"]
            if abs(q.z - 0.012) < 0.0035: return C["ink"]
            if math.hypot(q.x, q.z - 0.004) < 0.006 and q.y < 0: return C["brassl"] if q.z > 0.004 else C["brass"]
            if e_ == 1: return C["webbingl"]
            return lt(C["webbingl"] if q.z > 0.012 else C["webbing"])
        for g_ in GREN:   # the stick grenades: grey-green heads with a pale band, wooden handles, a brass cap
            hd = g_ + Vector((0.0, -0.022, 0.05))
            if base == "metal" and (p - hd).length < 0.07:
                t_ = p.z - hd.z
                if t_ < 0.004 or t_ > 0.046: return C["ink"] if abs(n.z) < 0.6 else lt(C["grend"])
                if abs(t_ - 0.016) < 0.005: return C["bone"] if s_ > -0.2 else C["webbingd"]
                return lt(C["gren"] if s_ > 0.0 else C["grend"], metal=True)
            if base == "wood" and (p - g_).length < 0.1 and p.z < hd.z:
                if p.z < g_.z - 0.064: return C["brass"]
                return wood(p.z)
        if base in ("wood", "metal", "dark", "iron") and min((p - hr).length, (p - hl).length, (p - muz).length) < 0.45 and y < 0.0:   # the submachine gun
            al = (p - hr).dot(u)
            if base == "wood": return wood(al)
            if base == "dark": return C["ink"] if s_ < 0.3 else C["metall"]
            if base == "metal" and (p - DRUM).length < 0.06:   # the drum: a rim, a winding key in the middle
                q = p - DRUM; r = (q - u * q.dot(u)).length
                if abs(q.dot(u)) > 0.018:
                    if r > 0.044: return C["ink"]
                    if r < 0.012: return C["brassl"] if r < 0.006 else C["ink"]
                    return lt(C["metall"] if s_ > 0.4 else C["metal"], metal=True)
                return C["ink"] if abs(q.dot(u)) < 0.003 else lt(C["metal"], metal=True)
            if base == "metal" and al > (hl - hr).dot(u) + 0.1:   # the perforated barrel jacket: rows of cooling holes
                side_g = u.cross(Vector((0, 0, 1))).normalized(); ang = math.atan2((p - hr).dot(side_g), p.z - (hr.z + u.z * al))
                if (al * 55) % 1.0 < 0.38 and (ang * 3 / math.pi) % 1.0 < 0.4: return C["ink"]
                return lt(C["metall"] if s_ > 0.5 else C["metal"], metal=True)
            if base == "metal" and abs(al - 0.07) < 0.03 and p.z > hr.z + 0.012: return C["ink"] if abs(al - 0.07) < 0.022 else C["metall"]   # the ejection slot
            return lt(C["metall"] if s_ > 0.6 else C[base], metal=True)
        if base == "engplate":   # the pauldrons: a rolled rim, a lame line, rivets
            for c_, d_, r_, L_ in SHELLS:
                q = p - c_; t = q.dot(d_)
                if not -0.02 < t < L_ + 0.02: continue
                sd = d_.cross(Vector((0, 0, 1))).normalized(); up_ = sd.cross(d_).normalized()
                a = math.degrees(math.atan2(q.dot(sd), q.dot(up_)))
                arc = r_ * math.radians(105 - abs(a)); ends = min(t, L_ - t)
                if (q - d_ * t).length > r_ * 1.4: continue
                if min(arc, ends) < 0.005: return C["ink"]
                for a0, t0 in ((a0, t0) for a0 in (-80, 80) for t0 in (0.3, 0.7)):
                    if math.hypot(r_ * math.radians(a - a0), (t / L_ - t0) * L_) < 0.0065: return C["brassl"] if a * a0 > 0 and abs(a) < abs(a0) else C["brass"]
                    if math.hypot(r_ * math.radians(a - a0), (t / L_ - t0) * L_) < 0.0095: return C["ink"]
                if min(arc, ends) < 0.012: return lt(C["platel"], metal=True)
                if abs(t - L_ * 0.5) < 0.003: return C["ink"]
                if 0 < t - L_ * 0.5 < 0.012: return lt(C["plated"], metal=True)
                c = C["platel"] if n.z > 0.85 else (C["plated"] if n.z < -0.2 else C["engplate"])
                if _nz.noise(p * 30) > 0.55: c = C["rust"]
                return lt(c, metal=True)
        if base == "leather" and abs(y - 0.11) < 0.07 and z > 1.06:   # the pack: flap, buckled straps, stitched edges, a chevron
            q = p - Vector((0.0, 0.11, 1.2)); e_ = edge(q, (0.11, 0.06, 0.13), 0.005, 0.011)
            if e_ == 2: return C["ink"]
            if abs(z - 1.25) < 0.0045: return C["ink"]
            if abs(abs(x) - 0.06) < 0.012 and 1.1 < z < 1.25:
                if abs(abs(x) - 0.06) > 0.008: return C["ink"]
                if abs(z - 1.16) < 0.011: return C["ink"] if abs(z - 1.16) > 0.007 or abs(abs(x) - 0.06) < 0.003 else C["brassl"]
                return lt(C["leatherl"])
            if e_ == 1: return lt(C["leatherl"])
            return lt(C["leatherl"] if z > 1.25 else C["leather"], grime=0.15)
        if base == "cloth" and abs(y - 0.11) < 0.07 and z > 1.3:   # the bedroll: rolled ends, two straps
            if abs(n.x) > 0.6:
                r = math.hypot(y - 0.11, z - 1.375); return C["clothd"] if (r * 55) % 1.0 < 0.35 else lt(C["cloth"])
            if abs(abs(x) - 0.08) < 0.012:
                if abs(abs(x) - 0.08) > 0.008: return C["ink"]
                return C["brass"] if abs(z - 1.4) < 0.008 and n.z > 0 else lt(C["leather"])
            return lt(C["clothd"] if math.sin(x * 120) > 0.85 else C["cloth"])
        return None
    def paint(m, p, n, ao, tx, ty):
        x, y, z = p.x, p.y, p.z
        base = m.split(".")[0]
        k_ = kit(base, p, n, ao)
        if k_ is not None: return k_
        if base not in ("greatcoat", "coat", "trousers", "puttee", "boots", "leather", "mannequin"):   # the solid kit: plain bands
            metal = base in ("engplate", "metal", "iron", "brass", "dark")
            c = C.get(base, C["coat"])
            if base == "leather" and abs(p.y - 0.11) < 0.07:                               # the pack's flap and its buckle straps
                if abs(z - 1.25) < 0.005 or (abs(abs(x) - 0.06) < 0.012 and 1.12 < z < 1.25): c = C["ink"] if abs(z - 1.25) < 0.005 or abs(abs(x) - 0.06) > 0.008 else C["leatherl"]
                elif z > 1.25: c = C["leatherl"]
            if base == "cloth" and abs(abs(x) - 0.08) < 0.012: c = C["ink"] if abs(abs(x) - 0.08) > 0.008 else C["leather"]   # bedroll straps
            if base == "engplate":   # pauldron: a rolled light edge where it faces up, ink under it
                c = C["platel"] if n.z > 0.85 else (C["plated"] if n.z < -0.2 else c)
            return lit(c, n, ao, metal, 0.0, p)
        if base == "mannequin":   # the scarf wound round the neck
            a = math.atan2(x - NECK.x, -(y - NECK.y))
            w = math.sin(z * 150 + a * 2.0)
            c = C["scarfd"] if w > 0.7 else (C["ink"] if w > 0.55 else C["scarf"])
            return lit(c, n, ao, p=p)
        if base == "leather":   # gloves: dark leather, a seam over the knuckles, a light glint
            s = "L" if x > 0 else "R"; fc, fd = FISTS[s]
            along = (p - fc).dot(fd)
            c = C["ink"] if abs(along - 0.012) < 0.004 else (C["glovel"] if n.dot(LIGHT) > 0.7 else C["glove"])
            if along < -0.03: c = C["leather"]   # the gauntlet cuff
            return lit(c, n, ao, p=p)
        # boots, from the ankle down whatever the region
        if z < 0.16 and base in ("boots", "puttee", "trousers"):
            if z < 0.022: return lit(C["sole"], n, ao, p=p)
            if z < 0.03: return C["ink"]
            if 0.142 < z: return C["ink"]                                                # the boot top
            xc = 0.12 if x > 0 else -0.11
            c = C["boot"]
            if z < 0.06 + 0.012 * math.sin(x * 90 + y * 60): c = C["mud"]                    # caked mud round the welt
            elif n.y < -0.35 and n.z > 0.15 and abs(x - xc) < 0.018 and z > 0.05:              # laces up the instep: tidy rungs
                c = C["lace"] if (z * 70) % 1.0 < 0.34 else C["dark"]
            elif n.z > 0.6: c = C["bootl"]
            return lit(c, n, ao, p=p)
        # knee plates, painted over trousers and puttees
        for k_, kn in knees:
            e = p - k_
            if abs(e.x) < 0.05 and abs(e.z) < 0.06 and n.y < -0.2 and e.y < 0.05:
                ed = min(0.05 - abs(e.x), 0.06 - abs(e.z))
                if ed < 0.007: return C["ink"]
                rv = rivet(p, [k_ + Vector((dx, -0.01, dz)) for dx in (-0.032, 0.032) for dz in (-0.04, 0.04)], 0.006)
                if rv is not None: return rv
                c = C["platel"] if ed < 0.011 and e.z > 0 else (C["plated"] if abs(e.z) < 0.004 else C["plate"])
                return lit(c, n, ao, metal=True, p=p)
        if base == "puttee" and z < 0.43:   # puttees wound up the shin, a tape at the top
            if z > 0.405: return C["ink"] if z > 0.425 else lit(C["putteed"], n, ao, p=p)
            fr = (z * 20 + (x - (0.115 if x > 0 else -0.105)) * 9 * (1 if y < (-0.15 if x > 0 else 0.05) else -1)) % 1.0                                # a spiral: the wraps slant round the leg
            c = C["ink"] if fr < 0.2 else (C["putteed"] if fr < 0.36 else C["puttee"])
            return lit(c, n, ao, grime=0.3 * (1 - z / 0.43), p=p)
        side_, along, ad = arm_of(p)
        on_arm = ad < 0.075 and (abs(x) > 0.16 or y < -0.16 or z > 1.41) and z > 1.0
        if base in ("trousers", "puttee", "boots") or (base == "greatcoat" and z < 0.9 and not on_arm):   # trousers, creased
            w = math.sin(z * 55 + x * 20 + _nz.noise(p * 12) * 1.5)
            c = C["troused"] if w > 0.9 else C["trousers"]
            if 0.45 < z < 0.58 and math.sin(z * 210) > 0.6 and n.y > -0.3: c = C["troused"]   # behind the knee
            return lit(c, n, ao, grime=0.25 * max(0.0, (0.5 - z) / 0.1), p=p)
        if base == "coat":   # the coat skirt (simulated cloth): folds, front edges with buttons, pockets, hem
            a = math.degrees(math.atan2(x, -y))                                              # 0 at the front, + to his left
            aa = abs(a)
            if z < hem + 0.006: return C["ink"]
            if aa < 21: return C["ink"] if aa < 18.5 else lit(C["coatl"], n, ao, p=p)         # the front edges
            for bz in (0.94, 0.86, 0.78):
                if (Vector((aa - 25.5, (z - bz) * 300))).length < 2.6: return C["brassl"] if z > bz else C["brass"]
            if 128 < aa < 132 and 0.8 < z < 0.95: return C["ink"]                           # side seams
            if aa > 176 and z < hem + 0.16: return C["ink"]                                  # the back vent
            if aa > 165 and abs(z - (hem + 0.17)) < 0.009: return C["brass"] if abs(z - (hem + 0.17)) < 0.006 else C["ink"]   # its button
            if 45 < aa < 85 and 0.87 < z < 0.93:                                              # pocket flaps, a button each
                if z < 0.876 or aa < 47 or aa > 83: return C["ink"]
                if abs(aa - 65) < 3.2 and abs(z - 0.887) < 0.007: return C["brassl"] if z > 0.887 else C["brass"]
                return lit(C["coatd"], n, ao, p=p)
            if 45 < aa < 85 and 0.79 < z < 0.87 and (aa < 47.5 or aa > 82.5): return C["coatd"]   # the pocket's stitched sides
            if 0.995 < z: return C["ink"] if z < 1.0 else lit(C["leather"], n, ao, p=p)      # the belt over its top
            if z < hem + 0.035:                                                                # a muddy hem, a stitched line above it
                return lit(C["mud"] if z < hem + 0.02 + 0.008 * math.sin(a * 0.4) else C["coatd"], n, ao, p=p)
            if z < hem + 0.041: return C["coatd"]
            f = (a / 30.0 + _nz.noise(Vector((a * 0.05, 0, z * 0.8))) * 0.4) % 1.0           # long folds, unbroken and wide enough not to break into dashes
            c = C["coatd"] if f < 0.16 and z < 0.95 else (C["coatl"] if 0.16 <= f < 0.24 and z < 0.92 else C["coat"])
            return lit(c, n, ao, grime=0.35 * max(0.0, (0.8 - z) / 0.25), p=p)
        # the body's greatcoat: belt, cross strap, breastplate, collar, sleeves
        if not on_arm and 0.965 < z < 1.04:                                                    # the belt, its buckle
            if z < 0.972 or z > 1.033: return C["ink"]
            if y < 0 and abs(x) < 0.028:
                return C["ink"] if abs(x) > 0.022 or abs(z - 1.0) > 0.026 else (C["dark"] if abs(x) < 0.012 and abs(z - 1.0) < 0.014 else C["brassl"] if n.dot(LIGHT) > 0.5 else C["brass"])
            if y < 0 and any(math.hypot(x - hx_, z - 1.002) < 0.004 for hx_ in (0.042, 0.058)): return C["ink"]   # belt holes
            if y < 0 and abs(x - 0.074) < 0.006: return C["ink"] if abs(x - 0.074) > 0.0035 else C["leatherl"]   # the keeper
            return lit(C["leather"], n, ao, p=p)
        if not on_arm and strap(x, z) < 0.022:                                                 # the cross strap: stitched edges, a brass ring
            dd = strap(x, z)
            if dd > 0.017: return C["ink"]
            ring = S0 + (S1 - S0) * 0.36
            if y < 0 and (Vector((x, z)) - ring).length < 0.016: return C["ink"] if abs((Vector((x, z)) - ring).length - 0.011) > 0.004 else C["brassl"]
            return lit(C["leatherl"] if dd < 0.005 else C["leather"], n, ao, p=p)
        top_ = 1.405 - 3.0 * x * x                                                              # the breastplate's neckline
        if not on_arm and y < 0.0 and 1.045 < z < top_ and abs(x) < 0.155:
            ed = min(z - 1.045, top_ - z, 0.155 - abs(x))
            if ed < 0.008: return C["ink"]
            rv = rivet(p, [Vector((sx * 0.12, p.y, rz)) for sx in (-1, 1) for rz in (1.33, 1.24, 1.19, 1.14, 1.09)] + [Vector((0, p.y, 1.375))])
            if rv is not None: return rv
            c = C["plate"]
            if ed < 0.014 and z > 1.3: c = C["platel"]                                       # rolled top edge
            for L_ in (1.215, 1.165, 1.115):                                                   # the lames, each over the next
                if abs(z - L_) < 0.0055: c = C["ink"]
                elif 0 < L_ - z < 0.014: c = C["plated"]
                elif 0 < z - L_ < 0.007: c = C["platel"]
            cx_, cz_ = abs(x + 0.004), z - 0.004                                              # an embossed cross on the top plate, lit top-left
            if (abs(x) < 0.006 and 1.265 < z < 1.345) or (abs(z - 1.322) < 0.006 and abs(x) < 0.026): c = C["platel"]
            elif (cx_ < 0.006 and 1.265 < cz_ < 1.345) or (abs(cz_ - 1.322) < 0.006 and cx_ < 0.026): c = C["plated"]
            elif c is C["plate"] and abs(x) < 0.006 and 1.22 < z < 1.255: c = C["platel"]       # the ridge down the middle
            return lit(c, n, ao, metal=True, p=p)
        if not on_arm and z > nz_ - 0.035:                                                     # the turned-up collar, a red tab each side
            if z < nz_ - 0.028: return C["ink"]
            if y < 0 and 0.03 < abs(x) < 0.065 and z < nz_ - 0.006:
                if abs(x) < 0.034 or abs(x) > 0.061 or z > nz_ - 0.01: return C["ink"]
                if abs(abs(x) - 0.052) < 0.005 and abs(z - (nz_ - 0.02)) < 0.005: return C["brassl"]
                return lit(C["patch"], n, ao, p=p)
            return lit(C["coatd"] if n.dot(LIGHT) < 0.4 else C["coat"], n, ao, p=p)
        c = C["coat"]
        if on_arm:
            if along > 1.86: return C["ink"] if along < 1.89 else lit(C["coatd"], n, ao, p=p)    # turned-back cuff
            if abs(along - 0.18) < 0.03 and ad > 0.04: return C["ink"]                          # the shoulder seam
            if 0.82 < along < 1.25 and math.sin(along * 60 + ad * 80) > 0.8: c = C["coatd"]       # creases at the elbow
            q = p - PATCH
            if side_ == "L" and n.x > 0.2 and abs(q.x) < 0.04:   # the sapper's patch: a stitched shield, a pale pick and spade crossed
                w_ = 0.024 - max(0.0, -q.z - 0.004) * 0.75
                if abs(q.y) < w_ and -0.034 < q.z < 0.024:
                    if abs(q.y) > w_ - 0.004 or q.z > 0.02 or q.z < -0.03: return C["ink"]
                    if abs(q.y) > w_ - 0.0065 or q.z > 0.0165: return C["brass"]
                    if min(abs(q.y - q.z * 0.8), abs(q.y + q.z * 0.8)) < 0.0035 and -0.02 < q.z < 0.012: return C["bone"]
                    return lit(C["patch"], n, ao, p=p)
            if side_ == "L" and 1.25 < along < 1.8:                                           # a plated vambrace on the gun arm
                if along < 1.28 or along > 1.77: return C["ink"]
                return lit(C["platel"] if n.dot(LIGHT) > 0.55 else C["plate"], n, ao, metal=True, p=p)
            return lit(c, n, ao, p=p)
        if y > 0 and abs(x) < 0.004 and z < 1.38: return C["ink"]                               # the back seam
        if y > 0 and 1.04 < z < 1.075 and abs(x) < 0.1:                                        # the half belt at the back
            if z < 1.045 or z > 1.07 or abs(x) > 0.095: return C["ink"]
            return lit(C["coatl"], n, ao, p=p)
        if abs(n.x) > 0.94 and z < 1.38: return C["ink"]                                       # side seams
        return lit(c, n, ao, p=p)
    PAINT = paint

def stigmatic_nun():
    # Stigmatic Nun (2026-11-03, second figure of docs/art-pipeline.md, class A): an original figure on the owner's
    # reference cues (a white, blood-spattered habit and veil, a porcelain votive mask with a cross slit, plate over the
    # waist and skirt, bloody gauntlets, red shoulder tabs, a long blade), not a copy of either reference. No bare skin.
    # Painted PSX look (2026-11-10, as the Combat Engineer): a smooth low-poly body, the long habit and the hood draped,
    # and everything else painted (PAINT): blood spatter and a muddy hem on the white habit, the plate corset with its
    # lames and rivets, the strap to the throat, the tassets over the skirt, the medical case on the right hip, the
    # gauntlets, the boots; the votive mask with its dark cross slit and blood tears is painted on the blank head, and the
    # blood cross on the hood's crown. Solid only for the silhouette: the veil and hood (Body), Helmet (the masked head), Weapon
    # (pistol), Weapon2 (the serrated blade), Accent (shoulder tabs, seat colour).
    global BODY_BUDGET, TEX_SIZES, PAINT, HEAD_SEGS, HEAD_RINGS
    BODY_BUDGET = 820; TEX_SIZES = {"Body": 1024, "Helmet": 512, "Hip": 512, "Weapon": 512, "Weapon2": 512}; HEAD_SEGS, HEAD_RINGS = 12, 9
    from mathutils import noise as _nz
    def pose(r):
        # (2026-11-12, dynamic) striding under the habit, the pistol levelled, the blade swept out to the side
        legs(r, L=(0.13, 0.18, 25), R=(-0.12, -0.24, 5), heel={"L": 0.05})
        human.aim(r, "spine03", P(0, -0.08, 1.4))
        human.reach(r, "R", P(-0.24, -0.2, 1.3), P(-0.2, -0.5, 1.42))
        human.reach(r, "L", P(0.3, 0.0, 1.08), P(0.4, -0.12, 0.92))
    global TWIST, LOOK; TWIST, LOOK = 14, -14
    hands, hp, top = human_body(pose, dress={"foot": "boots", "shin": "habit", "thigh": "habit", "torso": "habit"}, head="mannequin",
                                mitts="gauntlet", shape="female-young-averagemuscle-minweight")
    import random; rnd = random.Random(1917)
    toeless_feet()
    for o_ in MODULES["Body"]:   # blunt toes: the hull of a bare foot ends in a spike
        if not o_.name.startswith("boot"): continue
        vs_ = o_.data.vertices; J_ = JOINTS["foot.L" if sum(v.co.x for v in vs_) > 0 else "foot.R"]
        tip = max((v.co for v in vs_), key=lambda q: (q - J_).length).copy(); u_ = tip - J_; L_ = u_.length; u_.normalize()
        for v in vs_:
            t = (v.co - J_).dot(u_)
            if t > 0.72 * L_: v.co -= u_ * (t - 0.72 * L_) * 0.75
        o_.data.update()
    # the habit: long, falling to the feet, its hem dragged in the mud
    skirt = cloth_cone(0, 0, 0.98, 0.08, 0.15, 0.21, "habit", sy=0.85, ragged=0.03, rnd=rnd, tris=130, thick=0.01)
    hem = min(v.co.z for v in skirt.data.vertices)
    bpy.context.view_layer.update()
    for v in skirt.data.vertices:   # gathered in at the waist after it has hung: its top stood off the body like a tub's rim
        if v.co.z > 0.86:
            ax = Vector((0, 0, v.co.z)); q = v.co - ax; u_ = q.normalized(); t = min(1.0, (v.co.z - 0.86) / 0.1)
            ok, at, *_ = bpy.data.objects["human"].ray_cast(ax + u_ * 0.24, -u_, distance=0.24)
            if ok: v.co = ax + u_ * (q.length + (min(q.length, (at - ax).length + 0.008) - q.length) * t * t * (3 - 2 * t))
    skirt.data.update()
    for v in bpy.data.objects["human"].data.vertices:   # the legs under it are drawn in to the bone: thighs came through its flat facets
        if not 0.2 < v.co.z < 0.92: continue
        sd = "L" if v.co.x > 0 else "R"; H_, K_, F_ = (JOINTS[f"{b_}.{sd}"] for b_ in ("upperleg01", "lowerleg01", "foot"))
        A_, B_ = (H_, K_) if v.co.z > K_.z else (K_, F_); at = A_.lerp(B_, min(1.0, max(0.0, (A_.z - v.co.z) / max(1e-4, A_.z - B_.z)))); at.z = v.co.z
        v.co = v.co.lerp(at, 0.45 * min(1.0, (0.92 - v.co.z) / 0.1) * min(1.0, (v.co.z - 0.2) / 0.15))
    bpy.data.objects["human"].data.update()
    module("Helmet")
    head_ = next(o for o in MODULES["Body"] if o.name.startswith("Sphere") and o.data.materials[0].name == "mannequin")
    MODULES["Body"].remove(head_); MODULES["Helmet"].append(head_)   # the masked head alone: its own texture, room for the mask
    module("Body")   # the veil and hood are habit: a white hood over the crown, and a drape from the crown to the
    # shoulders, open at the front for the mask
    c = Vector((hp.x, hp.y, top.z))
    veil = sphere(tuple(c + Vector((0, 0.01, -0.05))), 0.112, "habit", (1, 1.1, 0.9), seg=10, rings=6)
    bpy.context.view_layer.update()
    veil_ = cloth_cone(c.x, c.y + 0.01, c.z - 0.05, c.z - 0.35, 0.115, 0.2, "pale", sy=1.05, keep=FRONT(32), tris=48, thick=0.01, extra=[veil])   # "pale": painted as the habit, with its own border
    import bmesh as _bm   # the veil's free edges (not the top ring under the hood), sampled densely, for its painted border
    from mathutils.kdtree import KDTree
    bm = _bm.new(); bm.from_mesh(veil_.data); vtop = max(v.co.z for v in bm.verts); edge_pts = []
    for e in bm.edges:
        if e.is_boundary and min(v.co.z for v in e.verts) < vtop - 0.03:
            a_, b_ = e.verts[0].co, e.verts[1].co; k_ = max(1, int((b_ - a_).length / 0.004))
            edge_pts += [a_.lerp(b_, i / k_) for i in range(k_ + 1)]
    bm.free(); vkd = KDTree(len(edge_pts))
    for i, q_ in enumerate(edge_pts): vkd.insert(q_, i)
    vkd.balance()
    fb = FACE_BOX; centre = fb["mid"] - fb["fwd"] * 0.06 - fb["up"] * 0.02   # about the middle of the head
    # (2026-12-25, quality check) what is worn is laid on what it lies on: rays from outside find the surface, and each piece is a
    # closed sheet or ring over it. The shoulder tabs lie over the veil (under it they came through as dark splinters), a belt
    # covers the skirt's open top, and the book, the rosary and the scabbard hang from the belt against the habit.
    bpy.context.view_layer.update(); human_ = bpy.data.objects["human"]
    def skin(ax, a_, on, far=0.32):   # how far from the upright axis the outermost of `on` is, in the direction a_ (0 the front, +90 her left)
        u_ = Vector((math.sin(math.radians(a_)), -math.cos(math.radians(a_)), 0)); best = 0.0
        for ob in on:
            ok, at, nn, *_ = ob.ray_cast(ax + u_ * far, -u_, distance=far)
            if ok: best = max(best, (at - ax).length)
        return best, u_
    def solid(rows, m, thick, ring=False):   # rows of points over a surface, given thickness inward; ring: each row closes on itself, no inside
        k_ = len(rows[0]); vs = [p for r_ in rows for p in r_]; n_ = len(rows); fs = []
        for j in range(n_ - 1):
            for i in range(k_ if ring else k_ - 1): i2 = (i + 1) % k_; fs.append((j * k_ + i, (j + 1) * k_ + i, (j + 1) * k_ + i2, j * k_ + i2))
        me = bpy.data.meshes.new("worn"); me.from_pydata([tuple(p) for p in vs], [], fs); me.update()
        o_ = bpy.data.objects.new("worn", me); scn.collection.objects.link(o_)
        if thick: sol = o_.modifiers.new("sol", "SOLIDIFY"); sol.thickness = thick; sol.offset = -1.0
        for p_ in me.polygons: p_.use_smooth = True
        return add(o_, m)
    for s_ in (1, -1):
        rows = []
        for q in range(5):
            z_ = c.z - 0.19 - q * 0.042; ax = Vector((c.x, c.y + 0.01, z_)); row = []
            for da in (-24, -8, 8, 24):
                r_, u_ = skin(ax, s_ * 88 + da, (veil_, human_), 0.27)
                row.append((max(r_, skin(ax, s_ * 88 + da - 8, (veil_, human_), 0.27)[0], skin(ax, s_ * 88 + da + 8, (veil_, human_), 0.27)[0]), u_, ax))
            top_ = max(t_[0] for t_ in row)
            rows.append([ax_ + u_ * (max(r_, top_ - 0.02) + 0.018) for r_, u_, ax_ in row])
        solid(rows, "accentcloth", 0.012)
    module("Weapon")
    # pistol in the right fist: the grip through the fist, the barrel above it pointing along the raised forearm
    fr, d = FISTS["R"]; up_g = (Vector((0, 0, 1)) - d * d.z).normalized()
    bar(fr - up_g * 0.04, fr + up_g * 0.03, 0.016, "wood", sides=4)
    bar(fr + up_g * 0.04 - d * 0.045, fr + up_g * 0.04 + d * 0.09, 0.02, "metal", sides=4)
    bar(fr + up_g * 0.044 + d * 0.09, fr + up_g * 0.044 + d * 0.15, 0.011, "metal", sides=5)
    module("Weapon2")
    # a long blade held low, its point forward and up: a flat blade broad at the guard and tapering to a point, its back
    # edge sawn into teeth, blood dried on the steel; a crossguard, a wrapped grip and a round pommel
    fl, d = FISTS["L"]; want = Vector((0.03, -0.55, 0.45))
    e = (want - d * want.dot(d)).normalized(); hl = fl
    side = (Vector((1, 0, 0)) - e * e.x).normalized()      # the blade's width lies side to side: its flat faces up and forward
    base, L, w = hl + e * 0.055, 0.44, 0.042
    outline = [(0, w / 2), (L * 0.78, w * 0.4), (L, 0)]   # the cutting edge, then the point
    teeth = 5
    for i in range(teeth, -1, -1):                          # the sawn back edge, from the point back to the guard
        t = L * 0.74 * i / teeth
        outline.append((t, -w / 2 * (0.95 if i % 2 else 0.62) * (1 - 0.35 * t / L)))
    me = bpy.data.meshes.new("blade")
    me.from_pydata([tuple(base + e * a_ + side * c_) for a_, c_ in outline], [], [list(range(len(outline)))])
    bl = bpy.data.objects.new("blade", me); scn.collection.objects.link(bl); bl.modifiers.new("sol", "SOLIDIFY").thickness = 0.008
    add(bl, "blade")
    bar(base - side * 0.055, base + side * 0.055, 0.009, "brass", sides=4)             # crossguard
    bar(hl - e * 0.06, hl + e * 0.05, 0.011, "leather", sides=4)                       # grip
    sphere(tuple(hl - e * 0.07), 0.017, "brass", seg=5, rings=3)                      # pommel
    module("Helmet")
    # detail pass (2026-11-10): a band of thorned iron wire round the hood's crown, seen from above
    THORN = c + Vector((0, 0.01, -0.02))
    bpy.ops.mesh.primitive_torus_add(major_radius=0.109, minor_radius=0.007, major_segments=12, minor_segments=3, location=tuple(THORN))
    bpy.context.object.scale = (1, 1.1, 1); add(bpy.context.object, "iron")
    for k_ in range(9):   # its thorns, leaning by turns up and down
        a_ = 2 * math.pi * (k_ + 0.5) / 9; u_ = Vector((math.sin(a_), -math.cos(a_) * 1.1, 0)); t_ = Vector((math.cos(a_), math.sin(a_), 0))
        p0 = THORN + u_ * 0.108; v_ = u_.normalized() * 0.8 + Vector((0, 0, 0.7 if k_ % 2 else -0.35)) + t_ * 0.35
        bpy.ops.mesh.primitive_cone_add(vertices=3, radius1=0.008, radius2=0.0, depth=0.036, location=tuple(p0 + v_.normalized() * 0.014))
        o_ = bpy.context.object; o_.rotation_mode = 'QUATERNION'; o_.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(v_); add(o_, "iron")
    module("Hip")
    skirt.data.update(); bpy.context.view_layer.update()
    N_ = 16; prof = []   # the belt: from the corset down over the skirt's open top, buckled in front
    for z_, on, out in ((1.02, (human_,), 0.0), (1.016, (human_,), 0.011), (0.978, (skirt, human_), 0.012), (0.95, (skirt, human_), 0.015), (0.944, (skirt, human_), 0.0)):
        ax = Vector((0, 0, z_)); rs = [(max(skin(ax + Vector((0, 0, h_)), 360 * (i + e_) / N_, on, 0.24)[0] for e_ in (-0.5, -0.25, 0, 0.25, 0.5) for h_ in ((0,) if z_ > 1 else (-0.012, 0, 0.012))), skin(ax, 360 * i / N_, on)[1]) for i in range(N_)]
        rs = [(t_[0] or max(rs[i - 1][0], rs[(i + 1) % N_][0]), t_[1]) for i, t_ in enumerate(rs)]
        prof.append([ax + u_ * (max(r_, (rs[i - 1][0] + rs[(i + 1) % N_][0]) / 2) + out) for i, (r_, u_) in enumerate(rs)])
    M["nunbelt"] = mat("nunbelt", "2c2018", 0.3, 18); solid(prof, "nunbelt", 0.0, ring=True)
    def surf(o_, d_, out=0.012):   # the outermost point of the body or the habit seen from o_ along d_
        best = None
        for ob in (human_, skirt):
            ok, at, *_ = ob.ray_cast(o_, d_)
            if ok and (best is None or (at - o_).length < (best - o_).length): best = at
        return (best if best is not None else o_ + d_ * 0.9) - d_ * out
    RZ = [0.94 - 0.0235 * k for k in range(8)]   # a rosary of bone beads down the front between the tassets, a cross at its end
    BEADS = [surf(Vector((0.0, -1.0, z_)), Vector((0, 1, 0)), 0.008) for z_ in RZ]; R0, RX = BEADS[0], BEADS[-1]
    for b0, b1 in zip(BEADS, BEADS[1:]): bar(b0, b1, 0.0095, "bone", sides=4)
    bar(RX + Vector((0, 0, 0.006)), RX - Vector((0, 0.002, 0.05)), 0.0095, "bone", sides=4)
    bar(RX - Vector((0.028, 0.003, 0.012)), RX + Vector((0.028, -0.003, -0.012)), 0.0095, "bone", sides=4)
    def lie(a0, a1, z0, long_, tries, tips=range(-24, 25, 4)):   # where a straight thing `long_` long lies closest along the skirt, hung at z0: (gap, top, end, outward)
        best = None
        for q in range(tries + 1):
            a_ = a0 + (a1 - a0) * q / tries
            for tip in tips:
                P_ = []
                for t in range(7):
                    ax = Vector((0, 0, z0 - long_ * t / 6)); r_, u_ = skin(ax, a_ + tip * t / 6, (skirt,), 0.4); P_.append(ax + u_ * r_)
                n_ = (P_[0] + P_[-1]) / 2; n_ = Vector((n_.x, n_.y, 0)).normalized(); d_ = [p.dot(n_) for p in P_]
                m_, b_ = (d_[-1] - d_[0]) / 6, d_[0]
                for lean in range(-6, 7):   # any lean: the line outside every point, its worst gap least
                    g_ = m_ + lean * 0.002; up_ = max(d - (b_ + g_ * t) for t, d in enumerate(d_)); gap = max(b_ + g_ * t + up_ - d for t, d in enumerate(d_))
                    if best is None or gap < best[0]:
                        A_, B_ = P_[0] + n_ * up_, P_[-1] + n_ * (b_ + g_ * 6 + up_ - d_[-1]); best = (gap, A_, B_, n_)
        return best
    gap, SC0, SC1, sn = lie(112, 150, 0.90, 0.36, 8)   # the blade's scabbard, behind the left hip
    SC0 = SC0 + sn * 0.010; SC1 = SC1 + sn * 0.010; print("NUN scabbard gap", round(gap, 4))
    bar(SC0, SC1, 0.018, "leather", sides=4)
    def strap(z_, p_):   # a hanger from the belt to what hangs on it
        ax = Vector((0, 0, z_)); a_ = math.degrees(math.atan2(p_.x, -p_.y)); r_, u_ = skin(ax, a_, (skirt,), 0.4); return ax + u_ * (r_ + 0.008)
    bar(strap(0.95, SC0), SC0 + (SC1 - SC0) * 0.06, 0.009, "nunbelt", sides=4)
    gap, B0, B1, bn = lie(76, 94, 0.893, 0.085, 4, (0,)); BOOK = (B0 + B1) / 2 + bn * 0.013; bu = (B0 - B1).normalized(); bs = bu.cross(bn).normalized()   # a prayer book on the left hip, flat on the habit
    from mathutils import Matrix
    o_ = box((0, 0, 0), (0.032, 0.066, 0.088), "leather"); o_.rotation_mode = 'QUATERNION'
    bn = bs.cross(bu).normalized() * (1 if bs.cross(bu).dot(bn) > 0 else -1); o_.rotation_quaternion = Matrix((bn, bu.cross(bn), bu)).transposed().to_quaternion(); o_.location = BOOK
    print("NUN book gap", round(gap, 4)); bar(strap(0.95, BOOK), BOOK + bu * 0.042, 0.008, "nunbelt", sides=4)
    module("Body")

    # ---- the paint ----
    C = psx_palette(habit="bdb59f", habitd="7e7764", habitl="d8d2be", blood="5e140d", bloodd="3a0c08", mud="4a4034",
                    plate="5e6064", plated="34363a", platel="8e9094", gaunt="6e1812", gauntd="400e0a", gauntl="923026",
                    bone="d8d0c0", boned="9a9282", leather="3e2d1f", leatherl="5e4632", brass="7a6533", brassl="a48d52",
                    boot="2a241d", bootl="463c30", sole="151310", ink="14120e", wood="4f3a26", metal="3b3c3a", metall="5c5e5c",
                    steel="7e8084", steell="b0b2b4", dark="191714", iron="4b4c4d", irond="2c2d2e", ironl="6e7072",
                    linen="aea48a", lineni="8a816a")
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def blood(p, dense=0.0):   # coherent blots and runs dripping down from them (detail pass 2026-11-10: no single-texel spray)
        if _nz.noise(p * 12) > 0.6 - dense: return C["bloodd"] if _nz.noise(p * 30) > 0.35 else C["blood"]
        if _nz.noise(Vector((p.x * 22, p.y * 22, 0))) > 0.52 and _nz.noise(Vector((p.x * 12, p.y * 12, p.z * 3.5))) > 0.42 - dense: return C["blood"]
        return None
    def dot(p, pts, r=0.0065): return psx_dot(p, pts, C, r)
    def detail(base, p, n, ao):   # detail pass (2026-11-10): the new kit (None: not one of these)
        s_ = n.dot(PSX_LIGHT)
        if base == "iron" and (p - THORN).length < 0.14:   # the thorned wire: twisted strands, barbs catching the light
            a = math.atan2(p.x - THORN.x, -(p.y - THORN.y))
            if (a * 24 / math.pi) % 1.0 < 0.18: return C["ironl"]
            return C["irond"] if (a * 48 / math.pi + p.z * 300) % 1.0 < 0.4 else lit(C["iron"], n, ao, metal=True, p=p)
        if base == "iron": return lit(C["ironl"] if s_ > 0.4 else C["iron"], n, ao, metal=True, p=p)   # the book's chain
        if base == "pale":   # the veil: a red border worked along its edge, a seam down the back, blood
            h = vkd.find(p)[2] - 0.006   # from its free edge (the cloth grew 0.01 thick outward from it)
            if h < 0.008: return C["ink"]
            if h < 0.026: return lit(C["gauntd"], n, ao, p=p)
            if h < 0.032: return C["habitd"]
            if p.y > c.y + 0.02 and abs(p.x - c.x) < 0.006: return C["habitd"]
            b_ = blood(p * 0.9)
            if b_ is not None: return b_
            f = (math.degrees(math.atan2(p.x - c.x, p.y - c.y)) / 27.0 + 0.3 * _nz.noise(p * 5)) % 1.0
            if f < 0.2 and p.z < c.z - 0.1: return lit(C["habitd"].lerp(C["habit"], 0.4), n, ao, p=p)
            return lit(C["habitl"] if s_ > 0.62 or 0.2 < f < 0.34 else C["habit"], n, ao, p=p)
        if base == "bone":   # the rosary: beads with ink between, the cross
            t = (R0.z - p.z) / (R0.z - RX.z)
            if t < 0.99 and (t * 7) % 1.0 < 0.34: return C["ink"]
            return C["bone"] if s_ > 0.3 else C["boned"]
        if base == "leather" and (p - BOOK).length < 0.08:   # the prayer book: a gilt-edged leather cover, a clasp, a cross on it
            q = p - BOOK; q = Vector((q.dot(bn), q.dot(bu.cross(bn)), q.dot(bu)))
            if n.dot(bn) > 0.6:
                if abs(q.y) > 0.026 or abs(q.z) > 0.036: return C["ink"]
                if abs(q.y) > 0.02 or abs(q.z) > 0.03: return C["brass"]
                if (abs(q.y) < 0.005 and abs(q.z) < 0.023) or (abs(q.z - 0.008) < 0.005 and abs(q.y) < 0.014): return C["brassl"]
                return lit(C["leather"], n, ao, p=p)
            if abs(q.x) < 0.011 and n.y < 0.5: return C["habitl"] if (q.x * 400) % 1.0 < 0.5 else C["habitd"]   # the page edges
            return lit(C["leatherl"] if s_ > 0.5 else C["leather"], n, ao, p=p)
        if base == "nunbelt":   # the belt: a dark edge above and below, a brass buckle in front; the hangers from it
            if p.z > 0.936 and p.to_2d().length > 0.05 and p.y < 0 and abs(p.x) < 0.036:
                if abs(p.x) > 0.027 or not 0.957 < p.z < 1.01: return C["ink"]
                return C["dark"] if abs(p.x) < 0.013 and 0.970 < p.z < 0.997 else C["brassl"] if s_ > 0.2 else C["brass"]
            if p.z > 1.013 or 0.94 < p.z < 0.955: return C["ink"]
            return lit(C["leather"].lerp(C["ink"], 0.3), n, max(ao, 0.8), p=p)
        if base == "leather" and segd(p, SC0, SC1)[0] < 0.03:   # the scabbard: a brass throat and chape
            t = segd(p, SC0, SC1)[1]
            if t < 0.08 or t > 0.93: return C["brassl"] if s_ > 0.4 else C["brass"]
            if abs(t - 0.1) < 0.02 or abs(t - 0.91) < 0.02: return C["ink"]
            return lit(C["leatherl"] if s_ > 0.55 else C["leather"], n, ao, p=p)
        return None
    def paint(m, p, n, ao, tx, ty):
        x, y, z = p.x, p.y, p.z
        base = m.split(".")[0]
        d_ = detail(base, p, n, ao)
        if d_ is not None: return d_
        if base == "mannequin":   # the votive mask: glazed porcelain, a dark cross slit, blood weeping from it
            q = p - centre; a, u, f = q.dot(fb["ax"]), q.dot(fb["up"]) + 0.012, q.dot(fb["fwd"])
            wd = 0.072 if u > 0 else 0.072 - 0.25 * (-u)
            e_ = (a / max(wd, 0.03)) ** 2 + (u / (0.105 if u > 0 else 0.118)) ** 2
            if f < 0.02 or e_ > 1.0 or u < -0.11: return lit(C["habitd"], n, ao, p=p)        # under the hood, in its shadow (the neck too)
            if e_ > 0.84: return C["ink"]
            uu = u - 0.012
            if (abs(a) < 0.0055 and -0.066 < uu < 0.066) or (abs(uu - 0.03) < 0.0055 and abs(a) < 0.041): return C["dark"]   # the slit
            if (abs(a) < 0.0085 and -0.069 < uu < 0.069) or (abs(uu - 0.03) < 0.0085 and abs(a) < 0.044): return C["boned"]
            for tx_ in (-0.03, 0.03):   # blood tears from the cross's arms
                if abs(a - tx_ - math.sin(uu * 90) * 0.002) < 0.005 and -0.012 + abs(tx_) * 0.3 < uu < 0.024: return C["blood"]
            return lit(C["bone"] if n.dot(PSX_LIGHT) < 0.75 else C["habitl"], n, ao, p=p)
        if base == "gauntlet":   # plate gauntlets, red with blood: knuckle lames, a flared cuff
            s = "L" if (p - FISTS["L"][0]).length < (p - FISTS["R"][0]).length else "R"; fc, fd = FISTS[s]
            along = (p - fc).dot(fd)
            if any(abs(along - k) < 0.0035 for k in (-0.025, 0.0, 0.02)): return C["ink"]
            return lit(C["gauntl"] if n.dot(PSX_LIGHT) > 0.6 else (C["gauntd"] if _nz.noise(p * 50) > 0.4 else C["gaunt"]), n, ao, metal=True, p=p)
        if base in ("wood", "metal", "brass", "leather", "blade"):   # the weapons
            if base == "blade":
                b_ = blood(p * 1.4, 0.15)
                if b_ is not None: return b_
                return lit(C["steell"] if n.dot(PSX_LIGHT) > 0.5 else C["steel"], n, ao, metal=True, p=p)
            return lit(C.get(base, C["metal"]), n, ao, base in ("metal", "brass"), p=p)
        if z < 0.16 and base == "boots":   # boots under the hem
            if z < 0.022: return lit(C["sole"], n, ao, p=p)
            return lit(C["bootl"] if n.z > 0.6 else C["boot"], n, ao, grime=0.3, p=p)
        # the white habit: shade folds, blood, a muddy hem; plate, straps and the case painted over it
        side_, along, ad = psx_arm(p)
        on_arm = ad < 0.07 and (abs(x) > 0.15 or y < -0.15 or z > 1.41) and 1.0 < z < 1.6
        hq = p - c
        if y < 0 and abs(x) < 0.02 and 1.153 < z < NECK.z + 0.005 and hq.z < -0.2:   # the strap up to the throat, its brass buckle
            if abs(x) > 0.0125: return C["ink"]
            if abs(z - 1.27) < 0.02: return C["brassl"] if abs(z - 1.27) < 0.012 else C["ink"]
            return lit(C["leatherl"] if abs(x) < 0.004 else C["leather"], n, ao, p=p)
        if z > NECK.z + 0.02 or hq.to_2d().length < 0.13 and z > NECK.z - 0.1:   # the hood and veil: the blood cross on the crown
            if hq.y < -0.012 and ((abs(hq.x) < 0.009 and -0.008 < hq.z < 0.048) or (abs(hq.x) < 0.03 and abs(hq.z - 0.026) < 0.0075)): return C["blood"]
            return lit(C["habitl"] if n.dot(PSX_LIGHT) > 0.62 else C["habit"], n, ao, p=p)
        if on_arm:   # sleeves: wide cuffs, blood thickest at the forearm
            if along > 1.68:
                if along < 1.71: return C["ink"]
                return lit(C["gauntl"] if n.dot(PSX_LIGHT) > 0.6 else C["gaunt"], n, ao, metal=True, p=p)   # the vambrace
            if 1.42 < along < 1.68:   # the stigmata: linen bandage wound round the forearm, blood seeping through
                if _nz.noise(p * 9 + Vector((1, 1, 1))) > 0.3: return C["blood"]
                return C["lineni"] if (along * 16) % 1.0 < 0.25 else lit(C["linen"], n, ao, p=p)
            if abs(along - 0.15) < 0.03 and ad > 0.04: return C["habitd"]                    # the shoulder seam
            b_ = blood(p, 0.1 * along)
            if b_ is not None: return b_
            return lit(C["habitd"] if 0.85 < along < 1.2 and math.sin(along * 50 + ad * 90) > 0.75 else C["habit"], n, ao, p=p)
        front = y < 0
        if 1.0 < z < 1.16 and not on_arm:   # the plate corset: lames, rivets at the sides
            if z < 1.007 or z > 1.153: return C["ink"]
            r_ = dot(p, [Vector((sx * 0.1, y, rz)) for sx in (-1, 1) for rz in (1.045, 1.085, 1.135)] if front else [], 0.009)
            if r_ is not None: return r_
            if not front and abs(x) < 0.03:   # laced up the back: eyelet edges, leather rungs between
                if abs(x) > 0.022: return C["ink"] if abs(x) > 0.026 else lit(C["platel"], n, ao, metal=True, p=p)
                return lit(C["leather"], n, ao, p=p) if (z * 40) % 1.0 < 0.4 else C["dark"]
            for L_ in (1.06, 1.11):
                if abs(z - L_) < 0.0045: return C["ink"]
                if 0 < L_ - z < 0.012: return lit(C["plated"], n, ao, metal=True, p=p)
            return lit(C["platel"] if n.dot(PSX_LIGHT) > 0.55 else C["plate"], n, ao, metal=True, p=p)
        if z < 1.0:   # the skirt: tassets over the front, the medical case on the right hip
            ao = max(ao, 0.6)   # its deep folds bake as black splinters
            if front:
                for tx_ in (-0.09, 0.09):
                    for z0, z1 in ((0.815, 0.945), (0.695, 0.82)):
                        if abs(x - tx_) < 0.052 and z0 < z < z1:
                            if abs(x - tx_) > 0.046 or z < z0 + 0.006 or z > z1 - 0.004: return C["ink"]
                            r_ = dot(p, [Vector((tx_ + sx * 0.032, y, z1 - 0.018)) for sx in (-1, 1)], 0.009)
                            if r_ is not None: return r_
                            c_ = C["platel"] if z > z1 - 0.022 else (C["plated"] if z < z0 + 0.02 else C["plate"])
                            return lit(c_, n, max(ao, 0.8), metal=True, p=p)
            if x < -0.12 and n.x < -0.3 and -0.08 < y < 0.08 and 0.79 < z < 0.925:
                if abs(y) > 0.074 or z < 0.798 or z > 0.917: return C["ink"]
                if abs(z - 0.882) < 0.005: return C["ink"]
                if abs(y) < 0.016 and abs(z - 0.862) < 0.014: return C["metall"]
                return lit(C["leatherl"] if z > 0.882 else C["leatherl"].lerp(C["leather"], 0.5), n, max(ao, 0.8), p=p)
            if z < hem + 0.01: return C["ink"]
            a = math.degrees(math.atan2(x, -y))
            if z < hem + 0.05 + 0.025 * _nz.noise(Vector((a * 0.08, 0, 0))): return lit(C["habitd"].lerp(C["mud"], 0.6), n, ao, p=p)   # the hem dragged in the mud
            if front and z < 0.69 and ((abs(x) < 0.013 and z > 0.4) or (abs(z - 0.6) < 0.013 and abs(x) < 0.055)):   # a great red cross stitched on the front
                return C["ink"] if (abs(x) > 0.009 and abs(z - 0.6) > 0.009) or z < 0.405 or z > 0.685 or abs(x) > 0.051 else lit(C["gauntd"], n, ao, p=p)
            b_ = blood(p, 0.12 * max(0.0, (0.7 - z) / 0.6))
            if b_ is not None: return b_
            f = (a / 34.0 + _nz.noise(Vector((a * 0.04, 0, z * 0.7))) * 0.35) % 1.0   # long unbroken folds down the habit, soft on the white
            c_ = C["habitd"].lerp(C["habit"], 0.45) if f < 0.16 else (C["habitl"] if f < 0.25 and n.dot(PSX_LIGHT) > 0.2 else C["habit"])
            if not front and abs(x) < 0.006: c_ = C["habitd"]                                   # the back seam
            return lit(c_, n, ao, grime=0.3 * max(0.0, (0.45 - z) / 0.3), p=p)
        b_ = blood(p)
        if b_ is not None: return b_
        if not front and abs(x) < 0.004: return lit(C["habitd"], n, ao, p=p)                   # the back seam
        return lit(C["habitl"] if n.dot(PSX_LIGHT) > 0.62 else C["habit"], n, ao, p=p)
    PAINT = paint

def ecclesiastic_prisoner():
    # Ecclesiastic Prisoner (2026-11-03, third figure of docs/art-pipeline.md, class A): an original figure on the owner's
    # reference cues, not a copy of the miniature or the art. A gaunt, stooped penitent, bare and grimed with blood, in a
    # rag loincloth with ropes bound round his body, his head locked in a rusted iron helm (no face and no head modelled
    # under it), his hands shackled in a wooden stocks board, iron cuffs at wrists and ankles, and the Martyrdom Device,
    # a finned aerial bomb, strapped across his back. Painted PSX look (2026-11-10, as the Combat Engineer): the smooth
    # low-poly body with ribs, grime, lash wounds and blood painted on the skin, and the ropes (girdle, chest cross), the
    # wrist and ankle cuffs painted; the helm's rivets and breathing holes, the board's iron bands, the bomb's stencil
    # band, rivets, rope and scrawled prayers painted. Solid only for the silhouette: Helmet (iron helm with spikes),
    # Weapon (the stocks board), Back (bomb), Hip (loincloth), Accent (the cloth band round the helm and the loincloth's
    # front flap).
    global BODY_BUDGET, TEX_SIZES, PAINT; BODY_BUDGET = 820; TEX_SIZES = {"Body": 1024, "Back": 512, "Weapon": 512, "Hip": 512, "Helmet": 512}
    from mathutils import noise as _nz
    def pose(r):
        # (2026-11-12, dynamic) staggering forward under the bomb, knees buckling, the head hung to one side
        legs(r, L=(0.15, -0.22, 12), R=(-0.1, 0.16, 20), drop=0.06, heel={"R": 0.05})
        human.aim(r, "spine03", P(0, -0.28, 1.32)); human.aim(r, "neck01", P(0, -0.38, 1.44))
        human.reach(r, "R", P(-0.2, -0.16, 1.12), P(-0.07, -0.3, 0.98))
        human.reach(r, "L", P(0.2, -0.16, 1.12), P(0.07, -0.3, 0.98))
    global TWIST, LOOK; TWIST, LOOK = 10, -20
    hands, hp, top = human_body(pose, coat=False, dress={"foot": "flesh", "shin": "flesh", "thigh": "flesh", "torso": "flesh"}, head=None,
                                mitts="flesh", shape="male-young-minmuscle-minweight")
    import random; rnd = random.Random(1915)
    # the bowed back's surface, ray-cast from behind, so the bomb sits on it
    human_ = bpy.data.objects["human"]
    def back_y(x, z):
        hit, loc, *_ = human_.ray_cast(Vector((x, 1.0, z)), Vector((0, -1, 0)))
        return loc.y if hit else None
    module("Hip")
    # the rag loincloth, its hem torn, and a front flap in the seat colour
    lc = cloth_cone(0, 0, 0.97, 0.75, 0.155, 0.17, "rags", sy=0.8, ragged=0.06, rnd=rnd, tris=50, thick=0.01, rows=5)
    cloth_panel([(-0.07, -0.135, 0.96), (0.07, -0.135, 0.96)], 0.34, "accent", extra=[lc], cols=2, rows=5, ragged=0.05, rnd=rnd, tris=None, bend=8.0)
    module("Helmet")
    # the iron helm, locked over the whole head: a rusted sphere bowed forward with the stoop and short spikes
    fb = FACE_BOX; centre = fb["mid"] - fb["fwd"] * 0.05 + fb["up"] * 0.01
    sphere(tuple(centre), 0.128, "rust", (1, 1.05, 1.02), seg=10, rings=6)
    # a cloth band in the seat colour bound round the helm's rim: the top of the figure, so the camera above sees it
    bpy.ops.mesh.primitive_torus_add(major_radius=0.122, minor_radius=0.018, major_segments=10, minor_segments=3, location=tuple(centre - fb["up"] * 0.075))
    o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(fb["up"]); add(o, "accentcloth")
    for d_ in (fb["up"], (fb["up"] + fb["fwd"]).normalized(), (fb["up"] + fb["ax"]).normalized(), (fb["up"] - fb["ax"]).normalized(),
               (fb["fwd"] + fb["ax"] * 0.9).normalized(), (fb["fwd"] - fb["ax"] * 0.9).normalized()):
        bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.016, radius2=0.0, depth=0.06, location=tuple(centre + d_ * 0.15))
        o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d_); add(o, "iron")
    module("Weapon")
    # the stocks board: a heavy wooden plank at the waist with both fists locked through it
    fr, _ = FISTS["R"]; fl, _ = FISTS["L"]; mid = (fr + fl) / 2
    across = (fl - fr).normalized()
    bar(mid - across * 0.17, mid + across * 0.17, 0.03, "wood", sides=4)
    module("Back")
    # the Martyrdom Device: a finned aerial bomb strapped along the bowed back, its tail over the right shoulder, resting
    # on the most prominent point of the back (never sinking into it)
    r_ = 0.075
    base_, tip_ = Vector((0.06, 0.0, 1.02)), Vector((-0.08, 0.0, 1.3))
    base_.y, tip_.y = back_y(base_.x, base_.z) + r_, back_y(tip_.x, tip_.z) + r_
    tip_ = base_ + (tip_ - base_).normalized() * 0.5   # the bomb's full length along that line
    lift_ = max((y + r_) - (base_.y + (tip_.y - base_.y) * t)
                for t in [i / 8 for i in range(9)]
                if (y := back_y(base_.x + (tip_.x - base_.x) * t, base_.z + (tip_.z - base_.z) * t)) is not None)
    base_.y += lift_; tip_.y += lift_
    ax = (tip_ - base_).normalized()
    bar(base_, tip_ - ax * 0.08, 0.075, "bomb", sides=8)
    sphere(tuple(base_), 0.075, "bomb", seg=8, rings=4)
    bar(tip_ - ax * 0.08, tip_, 0.04, "bomb", sides=6)
    side_ = ax.cross(Vector((0, 1, 0))).normalized(); out_ = ax.cross(side_).normalized()
    for v_ in (side_, out_):   # two crossed fin plates
        bar(tip_ - ax * 0.06 - v_ * 0.075, tip_ - ax * 0.06 + v_ * 0.075, 0.012, "iron", sides=4)
    # detail pass (2026-11-10): a brass fuse on the nose, two prayer strips sealed along the casing, and the detonator
    # wire looping from the fuse round his left side to the stocks board, where his hands can pull it
    bar(base_ - ax * 0.06, base_ - ax * 0.1, 0.02, "brass", sides=6)
    BSTRIPS = []
    for t0, rot in ((0.17, 0.35), (0.3, -0.5)):
        nrm = (out_ * math.cos(rot) + side_ * math.sin(rot)).normalized(); acr = ax.cross(nrm).normalized()
        s0, s1 = base_ + ax * t0 + nrm * 0.079, base_ + ax * (t0 + 0.13) + nrm * 0.079
        me = bpy.data.meshes.new("strip"); me.from_pydata([tuple(s0 - acr * 0.013), tuple(s0 + acr * 0.013), tuple(s1 + acr * 0.012), tuple(s1 - acr * 0.012)], [], [(0, 1, 2, 3)])
        o = bpy.data.objects.new("strip", me); scn.collection.objects.link(o); o.modifiers.new("sol", "SOLIDIFY").thickness = 0.003; add(o, "parchment")
        bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.016, depth=0.008, location=tuple(s0 + nrm * 0.004))
        o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(nrm); add(o, "charge")
        BSTRIPS.append((s0, s1, acr))
    WIRE = [base_ - ax * 0.1, Vector((0.2, 0.03, 0.93)), Vector((0.21, -0.12, 0.95)), fl + across * 0.06]
    hose(WIRE, 0.0055, "rubber", sides=3)
    module("Weapon")
    CH = [mid - Vector((0, 0, 0.03)) + Vector((0.006 * math.sin(k * 1.3), -0.01 * k, -0.045 * k)) for k in range(6)]   # a broken chain hanging from the board
    for a_, b_ in zip(CH, CH[1:]): bar(a_, b_, 0.006, "iron", sides=4)
    module("Hip")
    # the ankle chain between the cuffs, sagging to the ground
    ank = {s: human_.ray_cast(Vector((0.0, JOINTS[("foot.L" if s > 0 else "foot.R")].y, JOINTS[("foot.L" if s > 0 else "foot.R")].z + 0.02)), Vector((s, 0, 0)))[1] for s in (1, -1)}   # the cuffs' inner sides
    AC = [ank[1].lerp(ank[-1], k / 4) - Vector((0, 0.01, 0.055 * math.sin(math.pi * k / 4))) for k in range(5)]
    for a_, b_ in zip(AC, AC[1:]): bar(a_, b_, 0.006, "iron", sides=4)
    module("Helmet")
    # a padlock hanging from the helm's rim at the front, where the band is fastened
    rim_ = centre + fb["fwd"] * 0.11 - fb["up"] * 0.07
    LOCK = rim_ + Vector((0, -0.01, -0.06))
    bar(rim_, LOCK + Vector((0, 0, 0.015)), 0.005, "iron", sides=4)
    box(tuple(LOCK), (0.04, 0.018, 0.034), "iron")
    module("Body")

    # ---- the paint ----
    C = psx_palette(skin="8e7262", skind="5e4a40", skinl="a88a76", sore="6a3a30", blood="5e140d", bloodd="3a0c08",
                    mud="4a4034", rags="6a5c46", ragsd="463c2e", ragsl="827258", rope="9a8458", roped="3e2e1c",
                    rust="5e3e2a", rustd="3a2618", rustl="8a5c3a", iron="4b4c4d", irond="2c2d2e", ironl="6e7072",
                    wood="56402a", woodd="38281a", woodl="725636", bomb="4a5430", bombd="2e3420", bombl="66704a",
                    stencil="9a8a4a", chalk="b8b0a0", brass="7a6533", brassl="a48d52", ink="14120e", dark="191714")
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def rope(d_, along):   # a twisted rope band, d_ from its centre line
        if d_ > 0.011: return C["roped"]
        return C["roped"] if (along * 36) % 1.0 < 0.25 else C["rope"]   # twists wide enough to stay whole at this texel size
    def blood(p, dense=0.0):   # coherent blots and runs (detail pass 2026-11-10: no single-texel spray)
        if _nz.noise(p * 11) > 0.6 - dense: return C["bloodd"] if _nz.noise(p * 28) > 0.35 else C["blood"]
        if _nz.noise(Vector((p.x * 28, p.y * 28, 0))) > 0.62 and _nz.noise(Vector((p.x * 11, p.y * 11, p.z * 3.5))) > 0.45 - dense: return C["blood"]
        return None
    S = [(Vector((sx * 0.11, 1.42)), Vector((-sx * 0.12, 0.99))) for sx in (-1, 1)]   # the chest ropes, crossed front and back (x, z)
    def links(p, n, pts, lit_):   # a chain: dark iron links, each with a light top, ink where they meet
        k = min(range(len(pts) - 1), key=lambda i: segd(p, pts[i], pts[i + 1])[0]); t = segd(p, pts[k], pts[k + 1])[1]
        if t < 0.12 or t > 0.88: return C["ink"]
        return lit_(C["ironl"] if (k % 2 == 0) == (n.dot(PSX_LIGHT) > 0.3) else C["irond"])
    def detail(base, p, n, ao):   # the new kit (None: not one of these)
        def lt(c_, metal=True): return lit(c_, n, ao, metal, 0.0, p)
        s_ = n.dot(PSX_LIGHT)
        if base == "iron" and (p - LOCK).length < 0.07:   # the padlock: a keyhole, rivets, rust
            q = p - LOCK
            if abs(q.y) > 0.006 and math.hypot(q.x, q.z + 0.002) < 0.005: return C["dark"]
            if 0.017 - abs(q.z) < 0.004 or 0.02 - abs(q.x) < 0.004: return C["ink"]
            return lt(C["rust"] if _nz.noise(p * 40) > 0.3 else (C["ironl"] if s_ > 0.4 else C["iron"]))
        if base == "iron" and min(segd(p, a_, b_)[0] for a_, b_ in zip(CH, CH[1:])) < 0.02: return links(p, n, CH, lt)
        if base == "iron" and min(segd(p, a_, b_)[0] for a_, b_ in zip(AC, AC[1:])) < 0.02: return links(p, n, AC, lt)
        if base == "rubber": return C["ink"] if s_ < 0.4 else C["irond"]   # the detonator wire
        if base == "brass": return lt(C["brassl"] if s_ > 0.4 else C["brass"])
        if base == "charge": return C["bloodd"] if s_ < 0.5 else C["blood"]   # wax seals
        if base == "parchment":   # the prayer strips: lines of script, a darker torn end
            s0, s1, acr = min(BSTRIPS, key=lambda s: segd(p, s[0], s[1])[0]); t = (p - s0).dot((s1 - s0).normalized()); ac = (p - s0).dot(acr)
            if abs(ac) > 0.0105 or t > 0.115: return C["chalk"].lerp(C["ink"], 0.4)
            if t > 0.03 and (t * 30) % 1.0 < 0.34 and abs(ac) < 0.0075: return C["ink"].lerp(C["chalk"], 0.3)
            return lit(C["chalk"], n, ao, p=p)
        return None
    def paint(m, p, n, ao, tx, ty):
        x, y, z = p.x, p.y, p.z
        base = m.split(".")[0]
        d_ = detail(base, p, n, ao)
        if d_ is not None: return d_
        if base in ("rust", "iron") and (p - centre).length < 0.25:   # the helm: a riveted rim, a seam, breathing holes, rust
            q = p - centre; a, u, f = q.dot(fb["ax"]), q.dot(fb["up"]), q.dot(fb["fwd"])
            if base == "iron": return lit(C["rustl"] if n.dot(PSX_LIGHT) > 0.5 else C["rust"], n, ao, metal=True, p=p)   # spikes
            for a_, u_ in [(k * 0.028, r_ * 0.03 - 0.01) for k in range(-2, 3) for r_ in (0, -1)]:   # a breathing grille, rows of holes (nothing that reads as a face)
                if f > 0:
                    dd = math.hypot(a - a_, u - u_)
                    if dd < 0.007: return C["dark"]
                    if dd < 0.0105: return C["rustl"] if u > u_ else C["ink"]
            if -0.07 < u < -0.05: return C["ink"] if abs(u + 0.06) > 0.007 else lit(C["rustd"], n, ao, metal=True, p=p)   # the rim
            if abs(a) < 0.004 and u > -0.05: return C["ink"]                                     # the seam over the crown
            if abs(a) < 0.014 and u > -0.05 and (u * 40) % 1.0 < 0.25: return C["ironl"]        # its rivets
            c_ = C["rustd"] if _nz.noise(p * 22) > 0.35 else (C["rustl"] if n.dot(PSX_LIGHT) > 0.62 else C["rust"])
            if abs(math.sin(a * 140)) < 0.12 and u < 0.0 and _nz.noise(Vector((a * 30, 0, u * 4))) > 0.2: c_ = C["rustd"]   # rust runs
            return lit(c_, n, ao, metal=True, p=p)
        if base == "wood":   # the stocks board: grain, two iron bands, the holes the wrists are locked in
            t = (p - mid).dot(across)
            if abs(abs(t) - 0.13) < 0.016: return C["ink"] if abs(abs(t) - 0.13) > 0.012 else lit(C["ironl"] if n.dot(PSX_LIGHT) > 0.4 else C["iron"], n, ao, metal=True, p=p)
            if min((p - fr).length, (p - fl).length) < 0.045: return C["ink"]
            if abs(abs(t) - 0.155) < 0.008 and n.dot(PSX_LIGHT) > 0.0 and abs(p.z - mid.z) < 0.012: return C["ironl"]   # nail heads at the ends
            if abs(t) < 0.035 and n.z > 0.5 and (abs(t) < 0.007 or abs((p - mid).dot(across.cross(Vector((0, 0, 1))).normalized())) < 0.007): return C["woodd"]   # a cross cut into the top
            g = math.sin(t * 90 + _nz.noise(p * 12) * 3)
            return lit(C["woodd"] if g > 0.8 else (C["woodl"] if n.dot(PSX_LIGHT) > 0.6 else C["wood"]), n, ao, grime=0.2, p=p)
        if base in ("bomb", "iron"):   # the bomb: olive drab, a stencilled band at the nose, rivet rows, the rope round it, scrawled prayers
            t = (p - base_).dot(ax)
            if base == "iron": return lit(C["bombd"], n, ao, metal=True, p=p)
            if abs(t - 0.3) < 0.016: return rope(abs(t - 0.3), (p - base_).dot(side_))
            if 0.05 < t < 0.09: return C["ink"] if abs(t - 0.07) > 0.015 else lit(C["stencil"], n, ao, p=p)
            if abs(t - 0.41) < 0.003 or abs(t - 0.13) < 0.003: return C["ink"]
            if abs(t - 0.405) < 0.012 and (math.atan2((p - base_).dot(side_), (p - base_).dot(out_)) * 6) % 1.0 < 0.2: return C["ironl"]
            r2 = (p - base_).dot(side_)
            if 0.15 < t < 0.27 and abs(r2) < 0.05 and n.dot(p - (base_ + ax * t)) > 0 and (t * 150) % 1.0 < 0.3 and _nz.noise(p * 90) > -0.1 and (p - base_).dot(out_) > 0.03: return C["chalk"]
            c_ = C["bombl"] if n.dot(PSX_LIGHT) > 0.62 else C["bomb"]
            if _nz.noise(p * 20) > 0.45: c_ = C["rust"]
            return lit(c_, n, ao, metal=True, p=p)
        if base == "rags":   # the loincloth: filthy, a rope girdle, a torn dark hem, blood
            if z > 0.94: return rope(abs(z - 0.955) * 0.6, math.atan2(x, y))
            b_ = blood(p, 0.05)
            if b_ is not None: return b_
            if z < 0.83: return lit(C["ragsd"], n, ao, grime=0.4, p=p)
            return lit(C["ragsd"] if math.sin(x * 120 + _nz.noise(p * 8) * 3) > 0.8 else C["rags"], n, ao, grime=0.25, p=p)
        # the bare skin: gaunt, grimed, lashed and bloodied; ropes, cuffs, ribs
        side, along, ad = psx_arm(p)
        if 0.08 < z < 0.15:   # the iron cuffs at the ankles, a rivet at the front, chafed raw above
            if abs(z - 0.115) > 0.024: return C["ink"]
            if n.y < -0.6 and abs(z - 0.115) < 0.008 and abs(n.x) < 0.25: return C["ironl"] if z > 0.115 else C["ink"]
            return lit(C["ironl"] if n.dot(PSX_LIGHT) > 0.5 else C["irond"], n, ao, metal=True, p=p)
        if 0.15 < z < 0.175: return C["sore"]
        if ad < 0.06 and abs(along - 1.82) < 0.06:   # and at the wrists
            if abs(along - 1.82) > 0.045: return C["ink"]
            return lit(C["ironl"] if n.dot(PSX_LIGHT) > 0.5 else C["irond"], n, ao, metal=True, p=p)
        on_arm = ad < 0.055 and z > 1.0
        in_fist = min((p - FISTS[s][0]).length for s in FISTS) < 0.07   # the bare fists, never painted with the ropes
        if not on_arm and not in_fist and 0.95 < z < 1.45:
            for a_, b_ in S:   # the ropes crossed over the chest and back
                d_ = Vector((x, z)) - a_; ab = b_ - a_; t = max(0.0, min(1.0, d_.dot(ab) / ab.length_squared))
                dd = (Vector((x, z)) - (a_ + ab * t)).length
                if dd < 0.018: return C["roped"] if dd > 0.0135 else lit(C["rope"], n, ao, p=p)   # plain: the (x, z) frame squashes twists on the stooped chest into specks
            if 0.955 < z < 0.985: return rope(abs(z - 0.97) * 0.8, x + y)                      # the girdle
        c_ = C["skin"]
        if not on_arm and y < 0.0 and 1.08 < z < 1.3 and 0.03 < abs(x) < 0.13:   # ribs showing through
            if math.sin(z * 150 - abs(x) * 60) > 0.75: c_ = C["skind"]
        if not on_arm and y > 0.0 and 1.0 < z < 1.42:   # lash wounds across the back
            if abs(math.sin((z + x * 0.6) * 95)) < 0.09 and _nz.noise(p * 15) > -0.1: return C["blood"] if _nz.noise(p * 50) > 0 else C["bloodd"]
        if not on_arm and y < 0.0 and 1.22 < z < 1.32 and 0.04 < x < 0.12:   # a penitent's brand on the left breast, a cross burned in
            q = Vector((x - 0.08, z - 1.27))
            if (abs(q.x) < 0.008 and abs(q.y) < 0.04) or (abs(q.y - 0.012) < 0.008 and abs(q.x) < 0.026): return C["sore"]
            if (abs(q.x) < 0.013 and abs(q.y) < 0.045) or (abs(q.y - 0.012) < 0.013 and abs(q.x) < 0.031): return C["skind"]
        b_ = blood(p, 0.06 if z < 0.5 else 0.0)
        if b_ is not None: return b_
        if _nz.noise(p * 13 + Vector((9, 0, 0))) > 0.64: c_ = C["sore"]                           # bruises and sores, in patches
        if n.dot(PSX_LIGHT) > 0.62 and c_ is C["skin"]: c_ = C["skinl"]
        return lit(c_, n, ao, grime=0.35 if z < 0.4 else 0.12, p=p)
    PAINT = paint

def war_prophet():
    # War Prophet (2026-11-03, fourth figure of docs/art-pipeline.md, class B, 32 mm): an original figure on the owner's
    # reference cues, not a copy of the miniature, the art or any paint job. A plate-armoured preacher in a long robe, a
    # closed pointed iron helm with a dark eye slit (no face, no head under it), the wooden cross frame on his back with
    # loudspeaker horns and bells, a scroll of scripture on his chest, and the anti-tank hammer: a long pole with a pick
    # head and a red explosive charge. Painted PSX look (2026-11-10, as the Combat Engineer): a smooth low-poly body, the
    # robe draped (in its own node, Robe, for its texels), toeless boot hulls; the cuirass (breastplate, faulds, ridge,
    # rivets, rust), the plated arms and gauntlets, the gorget, the scroll and its seal, the belt, the frame's straps, the
    # boots, the robe's folds, blood and mud painted; the helm's slit, breathing holes, brass cross and rivet band, the
    # horns' mouths, the lashings and the charge's white cross painted on their solid shapes. Solid only for the
    # silhouette: Helmet (the pointed helm), Chest (pauldrons), Back (cross frame, horns, bells), Hip (the tabard
    # crosses), Weapon (anti-tank hammer), Robe, Accent (tabard panels, pauldron tops, prayer pennants). Detail pass
    # (2026-11-10): a chained prayer book and two belt pouches (Hip), bell clappers, corner braces and a reliquary box on
    # the frame, the charge's fuse cap and clamp made solid; a woven border, patches and a rope cincture on the robe,
    # helm rivets, scratches and rust, gilt edging, dents and gouges on the cuirass, boot buckles and mud painted.
    global BODY_BUDGET, TEX_SIZES, PAINT; BODY_BUDGET = 1000
    TEX_SIZES = {"Body": 1024, "Robe": 1024, "Helmet": 512, "Chest": 512, "Back": 512, "Weapon": 512, "Hip": 512}
    from mathutils import noise as _nz
    import bmesh as _bm
    for k_ in ("helm", "pauldron"): M.setdefault(k_, mat(k_, "7a7c80", 0.3, 18))   # plate, told apart from the body's when painted
    def pose(r):
        # (2026-11-12, dynamic) preaching on the march: striding under the robe, the left hand thrown up
        legs(r, L=(0.12, -0.22, 8), R=(-0.13, 0.16, 25), heel={"R": 0.04})
        human.reach(r, "R", P(-0.28, 0.02, 1.12), P(-0.3, -0.12, 1.22))
        human.reach(r, "L", P(0.3, -0.08, 1.3), P(0.36, -0.24, 1.6))
    global TWIST, LOOK; TWIST, LOOK = 10, 12
    hands, hp, top = human_body(pose, dress={"foot": "boots", "shin": "boots", "thigh": "boots", "torso": "plate"}, head=None,
                                mitts="plate", shape="male-young-averagemuscle-averageweight")
    import random; rnd = random.Random(1918)
    human_ = bpy.data.objects["human"]
    for v in human_.data.vertices:   # the cuirass's bulk over the chest and back
        if 1.0 < v.co.z < 1.46: v.co += v.normal * 0.012
    toeless_feet()
    module("Robe")
    # the long robe under the armour, its hem ragged; in its own node, so it does not take the cuirass's texels
    robe = cloth_cone(0, 0, 0.98, 0.12, 0.18, 0.25, "robe", sy=0.84, ragged=0.06, rnd=rnd, tris=220, thick=0.012, rows=10)
    hem = hem_line(robe)
    # the legs inside the closed robe are never seen: removed (owner: hidden parts go up front)
    bm = _bm.new(); bm.from_mesh(human_.data)
    _bm.ops.delete(bm, geom=[f for f in bm.faces if 0.22 < (c := f.calc_center_median()).z < 0.95 and abs(c.x) < 0.2 and abs(c.y) < 0.18], context='FACES')
    bm.to_mesh(human_.data); bm.free()
    # tabard panels in the seat colour, front and back, hanging from the belt
    fronts = []
    for y_top, out in ((-0.17, Vector((0, -1, 0))), (0.15, Vector((0, 1, 0)))):
        for x in (-0.075, 0.075):
            pn = cloth_panel([(x - 0.06, y_top, 1.0), (x + 0.06, y_top, 1.0)], 0.5, "accent", out=out, extra=[robe], cols=1, rows=4, tris=None, bend=30.0)
            if out.y < 0: fronts.append((x, pn))
    module("Chest")
    # pauldrons of two lames on each shoulder (the cuirass and the scroll are painted on the body): the top lame in the seat
    # colour, a heraldic shoulder the camera above looks straight down on; plates down the posed arms (arm_plates)
    PLW = []
    for s_ in ("L", "R"): PLW += arm_plates(s_, ["accent", "pauldron"], plates=((0.012, 0.0, 0.11), (0.0, 0.06, 0.12)), room=0.02)[1:]
    module("Hip")
    for x, pn in fronts:   # a bone cross on each front panel, lying on it
        ok_, at_, *_ = pn.ray_cast(Vector((x, -0.8, 0.8)), Vector((0, 1, 0)))
        at_ = (at_ if ok_ else Vector((x, -0.205, 0.8))) - Vector((0, 0.006, 0))
        box(tuple(at_), (0.016, 0.006, 0.12), "bone"); box(tuple(at_ + Vector((0, 0, 0.02))), (0.06, 0.006, 0.016), "bone")
    # detail pass (2026-11-10): a chained prayer book on the left hip, two pouches on the belt at the right front
    def on_robe(x_, z_, d_):   # a point on the robe at height z_, seen from outside along d_
        o_ = Vector((x_, 0, z_)) - d_ * 0.9; ok_, at_, *_ = robe.ray_cast(o_, d_)
        return at_ if ok_ else o_ + d_ * 0.7
    BOOK = on_robe(0, 0.86, Vector((-1, 0.35, 0)).normalized()) + Vector((0.032, -0.012, 0))
    box(tuple(BOOK), (0.034, 0.062, 0.08), "leather", rot=(0, 0, math.radians(-19)))   # (its page edges painted)
    bar(BOOK + Vector((-0.012, 0.004, 0.04)), Vector((0.165, 0.03, 0.97)), 0.005, "iron", sides=3)                  # its chain to the belt
    POUCH = []
    for x_ in (-0.1, -0.155):
        at_ = on_robe(x_, 0.94, Vector((0, 1, 0))) + Vector((0, -0.016, 0)); POUCH.append(at_)
        box(tuple(at_), (0.044, 0.026, 0.05), "leather", rot=(0, 0, math.atan2(at_.x, -at_.y) * 0.8))
    module("Helmet")
    # the closed helm: a tall iron shell over the whole head rising to a point (eye slit and brass cross painted)
    fb = FACE_BOX; centre = fb["mid"] - fb["fwd"] * 0.04
    # one shell, so the face part and the point meet with no ledge: a ring at the chin, a ring at the point's base (the
    # widest), then the apex; the face part narrows a little to the chin
    rings = [(centre - fb["up"] * 0.15, 0.07), (centre + fb["up"] * 0.09, 0.08)]
    apex = centre + fb["up"] * 0.47
    n_ = 12; verts = []
    for at, r in rings:
        verts += [tuple(at + fb["ax"] * (r * math.cos(2 * math.pi * k / n_)) + fb["fwd"] * (r * 1.12 * math.sin(2 * math.pi * k / n_))) for k in range(n_)]
    verts.append(tuple(apex))
    faces = [(k, (k + 1) % n_, n_ + (k + 1) % n_, n_ + k) for k in range(n_)]
    faces += [(n_ + k, n_ + (k + 1) % n_, 2 * n_) for k in range(n_)]
    faces.append(tuple(reversed(range(n_))))   # closed under the chin
    me = bpy.data.meshes.new("helm"); me.from_pydata(verts, [], faces); me.validate()
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); me.update()   # facing out
    hm = bpy.data.objects.new("helm", me); scn.collection.objects.link(hm); add(hm, "helm")
    module("Back")
    # the cross frame: a post behind the head, a crossbar above the shoulders with a loudspeaker horn at each end, a short
    # bar at the top, bells hung under the crossbar, and prayer pennants in the seat colour
    post_y = 0.17
    bar((0, post_y, 1.05), (0, post_y, 2.0), 0.024, "wood", sides=4)
    bar((-0.33, post_y, 1.74), (0.33, post_y, 1.74), 0.022, "wood", sides=4)
    bar((-0.09, post_y, 1.92), (0.09, post_y, 1.92), 0.018, "wood", sides=4)
    horns = []
    for x in (-1, 1):
        mouth = Vector((0.36 * x, post_y - 0.05, 1.8)); hx = Vector((-0.6 * x, 0.6, -0.5)).normalized()
        bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=0.07, radius2=0.022, depth=0.15, end_fill_type='NOTHING', location=tuple(mouth))
        o = bpy.context.object; o.rotation_mode = 'QUATERNION'
        o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(hx)
        o.modifiers.new("sol", "SOLIDIFY").thickness = 0.008; add(o, "brass"); horns.append((mouth, hx))
        bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.04, radius2=0.018, depth=0.06, location=(0.2 * x, post_y, 1.66)); add(bpy.context.object, "iron")
        sphere((0.2 * x, post_y, 1.624), 0.012, "brass", seg=5, rings=3)                                   # the bell's clapper (detail pass)
        bar((0.2 * x, post_y, 1.69), (0.2 * x, post_y, 1.74), 0.004, "iron", sides=3)                        # and its hanger
        box((0.27 * x, post_y + 0.01, 1.6), (0.035, 0.008, 0.2), "accentcloth")
    # detail pass (2026-11-10): the frame's iron corner braces and a reliquary box at the cross's heart
    for x in (-1, 1):
        bar((0.012 * x, post_y + 0.02, 1.64), (0.11 * x, post_y + 0.02, 1.725), 0.008, "iron", sides=3)
    RELIQ = Vector((0, post_y + 0.03, 1.74))
    box(tuple(RELIQ), (0.07, 0.04, 0.08), "gilt")
    module("Weapon")
    # the anti-tank hammer, held upright in the right fist: a long pole, a pick head and a red explosive charge (its
    # white cross painted)
    fr, _ = FISTS["R"]
    low, high = Vector((fr.x, fr.y, 0.05)), Vector((fr.x, fr.y, 1.9))
    bar(low, high, 0.016, "wood", sides=5)
    bar(high - Vector((0, 0, 0.03)), high + Vector((0, -0.2, -0.06)), 0.014, "iron", sides=3)
    bar(high - Vector((0, 0, 0.03)), high + Vector((0, 0.08, 0.0)), 0.012, "iron", sides=3)
    bar(high, high + Vector((0, 0, 0.07)), 0.01, "iron", sides=3)
    ch = high + Vector((0, -0.07, -0.16))
    bar(ch + Vector((0, 0, 0.07)), ch - Vector((0, 0, 0.07)), 0.034, "charge", sides=8)
    bar(ch + Vector((0, 0, 0.07)), ch + Vector((0, 0, 0.095)), 0.012, "brass", sides=5)                 # the fuse cap (detail pass)
    bar(ch + Vector((0, 0.03, 0.03)), Vector((fr.x, fr.y, ch.z + 0.03)), 0.007, "iron", sides=3)        # the clamp holding the charge to the pole
    module("Body")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(plate="4c4e52", plated="2c2e32", platel="72747a", robe="3e3428", robed="221c15",
                    robel="574a3a", boot="2a241d", bootl="463c30")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    nz_ = NECK.z
    def steel(c, n, ao, p, rust=0.45):   # plate: hard bands, a glint, rust streaks running down
        if _nz.noise(Vector((p.x * 40, p.y * 40, p.z * 5))) > rust: c = c.lerp(C["rustd"], 0.6)
        return lit(C["platel"] if c is C["plate"] and n.dot(PSX_LIGHT) > 0.72 else c, n, ao, metal=True, p=p)
    def mail(p, n, ao):
        return C["ink"] if (p.z * 240) % 1.0 < 0.3 and ((p.x + p.y) * 120 + (p.z * 240 // 1) * 0.5) % 1.0 < 0.4 else lit(C["metall"] if n.dot(PSX_LIGHT) > 0.4 else C["metal"], n, ao, metal=True, p=p)
    def lames(z, n, ao, p, edges):   # plate in lames: an ink line at each step, light above it, shadow under it
        c = C["plate"]
        for L_ in edges:
            if abs(z - L_) < 0.0075: return C["ink"]
            if 0 < L_ - z < 0.016: c = C["plated"]
            elif 0 < z - L_ < 0.008: c = C["platel"]
        return steel(c, n, ao, p)
    def belt(x, y, z, n, ao, p):   # the leather belt over the robe's top, a brass buckle at the front
        if z < 0.96 or z > 1.026: return C["ink"]
        if y < 0 and abs(x) < 0.026:
            if abs(x) > 0.021 or abs(z - 0.993) > 0.026: return C["ink"]
            return C["dark"] if abs(x) < 0.009 and abs(z - 0.993) < 0.012 else (C["brassl"] if n.dot(PSX_LIGHT) > 0.4 else C["brass"])
        return lit(C["leatherl"] if abs(z - 0.993) < 0.004 else C["leather"], n, ao, p=p)
    SC = (0.08, 1.21, 1.39)   # the scroll on the chest: x, bottom, top
    LAMES = (1.165, 1.12, 1.075, 1.03)
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z
        if base == "robe":
            if z > 0.955: return belt(x, y, z, n, ao, p)
            h_ = z - hem(p); a_ = math.degrees(math.atan2(x, -y))
            # detail pass (2026-11-10): a woven border above the hem with a row of small crosses, two stitched patches, a
            # knotted rope cincture down the left front, mud caked up from the hem
            BZ = 0.25   # the border sits at a fixed height (the ragged hem's lowest points would hide one that followed it)
            if h_ > 0.03 and abs(z - BZ) < 0.03:
                if abs(z - BZ) > 0.024: return C["ink"]
                cx_ = ((a_ + 180) / 15) % 1.0 - 0.5; cz_ = z - BZ
                if (abs(cx_) < 0.07 and abs(cz_) < 0.016) or (abs(cx_) < 0.22 and abs(cz_ - 0.004) < 0.005): return lit(C["bonel"].lerp(C["robe"], 0.45), n, ao, p=p)
                if abs(abs(cz_) - 0.018) < 0.003: return lit(C["robel"], n, ao, p=p)
                return lit(C["robed"], n, ao, p=p)
            for pa, pz, pw, ph in ((-56, 0.42, 7.0, 0.07), (128, 0.6, 8.0, 0.06)):   # patches sewn on: a lighter cloth, an ink rim, stitches
                du, dv = (a_ - pa) / pw, (z - pz) / ph
                if abs(du) < 1 and abs(dv) < 1:
                    if abs(du) > 0.86 or abs(dv) > 0.84: return C["ink"]
                    if (abs(du) > 0.7 or abs(dv) > 0.68) and ((du + dv) * 6) % 1.0 < 0.5: return C["roped"]
                    return lit(C["robel"].lerp(C["mud"], 0.25), n, ao, p=p)
            if y < 0 and 0.62 < z:   # the rope cincture hanging from the belt, two knots and a frayed end
                cxr = 0.158 + (0.955 - z) * 0.05
                if abs(x - cxr) < 0.012:
                    if abs(x - cxr) > 0.008: return C["ink"]
                    if any(abs(z - kz) < 0.013 for kz in (0.86, 0.75)): return lit(C["rope"], n, ao, p=p) if abs(x - cxr) < 0.006 else C["roped"]
                    if z < 0.66: return C["roped"] if (x * 300) % 1.0 < 0.4 else lit(C["rope"], n, ao, p=p)
                    return C["roped"] if ((z - x) * 90) % 1.0 < 0.3 else lit(C["rope"], n, ao, p=p)
            return psx_robe(C, "robe", p, n, ao, hem, blood=0.3)
        if base == "boots":   # tall boots under the robe: strapped shafts, a light top on the foot, a dark sole
            if z < 0.02: return lit(C["sole"], n, ao, p=p)
            for sz in (0.07, 0.15):
                if abs(z - sz) < 0.012:
                    if abs(z - sz) > 0.008: return C["ink"]
                    if n.x * (1 if x > 0 else -1) > 0.5 and abs(y - (-0.01 if sz < 0.1 else 0.0)) < 0.014: return C["brassl"] if z > sz else C["brass"]   # the buckles, outside (detail pass)
                    return lit(C["leather"], n, ao, p=p)
            if z < 0.06 and _nz.noise(p * 45) > 0.0: return lit(C["mud"], n, ao, p=p)                 # caked mud (detail pass)
            if n.y < -0.5 and n.z > 0.3 and z < 0.06: return C["bootl"]                                # the scuffed toe
            return lit(C["bootl"] if n.z > 0.6 else C["boot"], n, ao, grime=0.3, p=p)
        if base == "helm":   # the pointed helm: eye slit, breathing holes, a brass cross, a rivet band, rust
            q = p - centre; a, u, f = q.dot(fb["ax"]), q.dot(fb["up"]), q.dot(fb["fwd"])
            if u < -0.135: return C["ink"]                                                     # the rolled rim at the chin
            if f > 0.02:
                if abs(a) < 0.034 and abs(u - 0.02) < 0.011: return C["ink"] if abs(u - 0.02) < 0.008 else lit(C["platel"] if u > 0.02 else C["plated"], n, ao, metal=True, p=p)
                if a > 0.008 and -0.075 < u < -0.02 and (a * 110) % 1.0 < 0.4 and (u * 110) % 1.0 < 0.4: return C["ink"]   # breathing holes, right cheek
                if (abs(a) < 0.0075 and abs(u - 0.165) < 0.04) or (abs(a) < 0.024 and abs(u - 0.18) < 0.0075):   # the brass cross
                    return C["brassl"] if (abs(a) < 0.004 and abs(u - 0.165) < 0.036) or (abs(a) < 0.02 and abs(u - 0.18) < 0.004) else C["ink"]
                if abs(a) < 0.004 and (u > 0.21 or u < -0.03): return lit(C["platel"], n, ao, metal=True, p=p)   # the ridge
            if abs(u - 0.09) < 0.014:                                                           # the band at the point's base
                if abs(u - 0.09) > 0.01: return C["ink"]
                ang = math.atan2(a, f)
                if (ang * 12 / (2 * math.pi)) % 1.0 < 0.3: return C["brassl"] if n.dot(PSX_LIGHT) > 0.2 else C["brass"]
                return lit(C["plated"], n, ao, metal=True, p=p)
            if -0.135 < u < -0.12: return lit(C["platel"], n, ao, metal=True, p=p)
            # detail pass (2026-11-10): rivets framing the face plate, a riveted seam up the back, rust weeping from the
            # slit, bright scratches and a dent catching the light
            def stud(pts):   # a small domed rivet: a bright top, a dark underside, no ring (rings read as eyes)
                for sa, su in pts:
                    if math.hypot(a - sa, u - su) < 0.0055: return C["platel"] if u > su else C["plated"]
                return None
            if f > 0.0:
                rv = stud([(sx * 0.052, rz) for sx in (-1, 1) for rz in (-0.1, -0.05, 0.0, 0.05)])
                if rv is not None: return rv
                if abs(a) < 0.03 and -0.0 < 0.009 - u < 0.05 and abs(a + 0.012 - (u * 0.2)) < 0.004 and _nz.noise(Vector((a * 80, 0, 0))) > -0.3: return lit(C["rust"], n, ao, p=p)
                if -0.024 < a < -0.006 and 0.12 < u < 0.2 and abs((a + 0.015) - (u - 0.16) * 0.35) < 0.0022: return C["platel"]
                if math.hypot(a + 0.03, u - 0.055) < 0.012: return C["platel"] if a + 0.03 < 0 and u > 0.055 else C["plated"]
            elif f < -0.03:
                if abs(a) < 0.004: return C["ink"]
                rv = stud([(sx * 0.014, rz) for sx in (-1, 1) for rz in (-0.09, -0.03, 0.03, 0.15, 0.24)])
                if rv is not None: return rv
            return steel(C["plate"], n, ao, p, rust=0.35)
        if base == "pauldron":   # the lower lame: an ink rim, a light edge above it, a row of brass rivets
            r_ = plate_rim(p, PLW)
            if r_ is not None: return C["ink"] if r_ == "ink" else (lit(C["platel"], n, ao, metal=True, p=p) if r_ == "edge" else C["brassl"])
            return steel(C["platel"] if n.z > 0.6 else C["plate"], n, ao, p)
        if base == "brass":   # the horns: an ink rim at the mouth, a dark throat, a band
            for mo, hx in horns:
                q = p - mo; t = q.dot(hx); rr = (q - hx * t).length
                if abs(t) < 0.09 and rr < 0.09:
                    if t < -0.068: return C["ink"]
                    if n.dot((q - hx * t).normalized()) < -0.1: return C["dark"] if t > -0.04 else C["brass"].lerp(C["dark"], 0.6)
                    if abs(t - 0.02) < 0.006: return C["ink"]
                    if t < -0.055: return C["brassl"]
            return psx_kit(C, base, p, n, ao)
        if base == "wood" and abs(y - post_y) < 0.04 and z > 1.0:   # the frame: rope lashings at the joints, iron caps at the bar ends
            for jz in (1.74, 1.92):
                if abs(x) < 0.034 and abs(z - jz) < 0.034: return C["roped"] if ((x + z) * 120) % 1.0 < 0.35 else lit(C["rope"], n, ao, p=p)
            if abs(x) > 0.3 or z > 1.97: return C["ink"] if abs(abs(x) - 0.3) < 0.004 else lit(C["ironl"] if n.dot(PSX_LIGHT) > 0.5 else C["iron"], n, ao, metal=True, p=p)
            return psx_kit(C, base, p, n, ao)
        if base == "wood" and abs(z - fr.z) < 0.08:   # the hammer's leather grip
            return C["ink"] if (z * 90) % 1.0 < 0.2 else lit(C["leather"], n, ao, p=p)
        if base == "charge":   # the charge: iron end bands, a white cross on its face, a stencilled band
            dz = z - ch.z
            if abs(dz) > 0.054: return C["ink"] if abs(dz) < 0.059 else lit(C["metall"] if n.dot(PSX_LIGHT) > 0.4 else C["metal"], n, ao, metal=True, p=p)
            if n.y < -0.5:
                cx_ = x - ch.x
                if (abs(cx_) < 0.007 and abs(dz) < 0.042) or (abs(cx_) < 0.024 and abs(dz - 0.014) < 0.007): return C["bonel"]
                if (abs(cx_) < 0.011 and abs(dz) < 0.046) or (abs(cx_) < 0.028 and abs(dz - 0.014) < 0.011): return C["ink"]
            if abs(dz - 0.03) < 0.006 or abs(dz + 0.03) < 0.006: return C["ink"] if abs(abs(dz) - 0.03) > 0.004 else lit(C["leather"], n, ao, p=p)   # lashings (detail pass)
            if n.y > 0.3 and abs(dz) < 0.02: return C["parchmentd"] if (dz * 160) % 1.0 < 0.35 else lit(C["parchment"], n, ao, p=p)   # a stencilled warning label at the back
            return lit(C["chargel"] if n.dot(PSX_LIGHT) > 0.6 else C["charge"], n, ao, p=p)
        s_ = n.dot(PSX_LIGHT)
        if base == "leather" and (p - BOOK).length < 0.12:   # the prayer book: tooled cover, brass corners, a gilt cross, a clasp
            q = p - BOOK; u_ = q.dot(Vector((math.cos(math.radians(-19)), math.sin(math.radians(-19)), 0))); w_ = q.dot(Vector((-math.sin(math.radians(-19)), math.cos(math.radians(-19)), 0)))
            if abs(u_) > 0.0145:   # a cover (box half sizes 0.017 thick, 0.031 wide, 0.04 tall)
                if abs(w_) > 0.023 and abs(q.z) > 0.031: return C["brassl"] if s_ > 0.3 else C["brass"]   # the corners
                if abs(w_) > 0.028 or abs(q.z) > 0.037: return C["ink"]
                if (abs(w_) < 0.004 and abs(q.z) < 0.024) or (abs(w_) < 0.014 and abs(q.z - 0.008) < 0.004): return C["giltl"] if s_ > 0.2 else C["gilt"]
                if abs(abs(w_) - 0.021) < 0.002 or abs(abs(q.z) - 0.03) < 0.002: return C["ink"]           # the tooled border
            elif w_ > 0.027: return C["ink"] if (q.z * 70) % 1.0 < 0.2 else lit(C["leather"], n, ao, p=p)   # raised bands on the spine
            elif abs(q.z) < 0.006 and w_ < -0.027: return C["brassl"] if q.z > 0 else C["brass"]       # the clasp over the fore-edge
            elif abs(q.z) < 0.037 and abs(w_) < 0.027 or w_ < -0.027: return C["parchmentd"] if (abs(u_) * 600) % 1.0 < 0.3 else lit(C["parchment"], n, ao, p=p)   # the page edges
            return lit(C["leatherl"] if s_ > 0.55 else C["leather"], n, ao, grime=0.2, p=p)
        if base == "leather" and POUCH and min((p - q_).length for q_ in POUCH) < 0.07:   # the belt pouches (half 0.022 x 0.013 x 0.025): a flap, a stud
            q = p - min(POUCH, key=lambda q_: (p - q_).length)
            if q.z > 0.022: return C["ink"]
            if abs(q.z - 0.002) < 0.0025: return C["ink"]
            if q.z > 0.002:
                if abs(q.z - 0.009) < 0.004 and abs(q.x) < 0.004: return C["brassl"] if q.z > 0.009 else C["brass"]
                return lit(C["leatherl"] if s_ > 0.3 else C["leather"], n, ao, p=p)
            if q.z < -0.012 and _nz.noise(p * 50) > 0.2: return lit(C["mud"], n, ao, p=p)
            return lit(C["leather"], n, ao, grime=0.3, p=p)
        if base == "gilt" and (p - RELIQ).length < 0.13:   # the reliquary (half 0.035 x 0.02 x 0.04): a gilt frame, a dark window with a relic bone
            q = p - RELIQ
            if abs(q.y) > 0.017:
                if abs(q.x) > 0.032 or abs(q.z) > 0.037: return C["ink"]
                if abs(q.x) < 0.02 and abs(q.z) < 0.026:
                    if abs(q.x) > 0.016 or abs(q.z) > 0.022: return C["ink"]
                    if abs(q.x - q.z * 0.3) < 0.005 and abs(q.z) < 0.018: return C["bonel"] if q.x < q.z * 0.3 else C["bone"]
                    return C["bloodd"] if _nz.noise(p * 90) > 0.3 else C["dark"]
                if psx_dot(p, [RELIQ + Vector((sx * 0.026, q.y, sz * 0.031)) for sx in (-1, 1) for sz in (-1, 1)], C, 0.0035) is not None: return C["ink"] if s_ < 0 else C["giltl"]
            return lit(C["giltl"] if s_ > 0.5 else (C["gilt"] if s_ > -0.2 else C["giltd"]), n, ao, metal=True, p=p)
        if base != "plate": return psx_kit(C, base, p, n, ao) or lit(C["metal"], n, ao, p=p)
        # ---- the body's plate ----
        for s_, (fc, fd) in FISTS.items():   # the gauntlets: a flared cuff, knuckle plates
            along = (p - fc).dot(fd)
            if (p - fc).length < 0.075:
                if along < -0.034: return C["ink"] if along > -0.04 else steel(C["plated"], n, ao, p)
                if abs(along + 0.005) < 0.004 or abs(along - 0.018) < 0.004: return C["ink"]
                return steel(C["plate"], n, ao, p, rust=0.6)
        side_, along, ad = psx_arm(p); s_ = n.dot(PSX_LIGHT)   # (the gauntlet loop above reuses s_)
        on_arm = ad < 0.08 and (abs(x) > 0.16 or y < -0.16 or z > 1.41) and z > 1.0
        if on_arm:   # rerebrace lames, a round couter at the elbow, the vambrace with two bands, mail at the wrist
            if along < 0.12: return mail(p, n, ao)
            if along > 1.88: return mail(p, n, ao)
            if abs(along - 1.0) < 0.14:
                if abs(along - 1.0) > 0.12: return C["ink"]
                if abs(along - 1.0) < 0.03 and ad > 0.04: return C["brassl"]
                return steel(C["platel"] if along < 1.0 else C["plate"], n, ao, p)
            if along < 1.0:
                fr_ = (along * 6) % 1.0
                if fr_ < 0.14: return C["ink"]
                return steel(C["platel"] if fr_ < 0.25 else (C["plated"] if fr_ > 0.85 else C["plate"]), n, ao, p)
            for b_ in (1.3, 1.74):
                if abs(along - b_) < 0.05: return C["ink"] if abs(along - b_) > 0.035 else lit(C["leather"], n, ao, p=p)
            return steel(C["plate"], n, ao, p)
        if z > nz_ - 0.045:   # the gorget: overlapping rings
            fr_ = (z * 70) % 1.0
            return C["ink"] if fr_ < 0.15 else steel(C["platel"] if fr_ > 0.75 else C["plate"], n, ao, p)
        if z < 1.026: return belt(x, y, z, n, ao, p)
        front = y < 0
        if front:
            if abs(x - SC[0]) < 0.052 and SC[1] < z < SC[2]:   # the scroll: rolled ends, lines of scripture, a red wax seal
                q = x - SC[0]
                if abs(q) > 0.046 or z < SC[1] + 0.005 or z > SC[2] - 0.005: return C["ink"]
                if z > SC[2] - 0.026 or z < SC[1] + 0.022: return lit(C["parchmentd"] if (z * 200) % 1.0 < 0.3 else C["parchment"], n, ao, p=p)
                if math.hypot(q + 0.01, z - (SC[2] - 0.045)) < 0.016: return C["blood"] if math.hypot(q + 0.01, z - (SC[2] - 0.045)) < 0.011 else C["bloodd"]
                if abs(q) < 0.034 and (z * 75) % 1.0 < 0.3 and _nz.noise(p * 150) > -0.2: return C["ink"]
                return lit(C["parchment"], n, ao, p=p)
            for sz in (SC[1] + 0.04, SC[2] - 0.075):   # the straps holding it, round the chest
                if abs(z - sz) < 0.009 and abs(x - SC[0]) < 0.075: return C["ink"] if abs(z - sz) > 0.006 else lit(C["leather"], n, ao, p=p)
            rv = psx_dot(p, [Vector((sx * 0.12, y, rz + 0.02)) for sx in (-1, 1) for rz in LAMES] + [Vector((sx * 0.07, y, nz_ - 0.09)) for sx in (-1, 1)], C, 0.0065)
            if rv is not None: return rv
            top_ = nz_ - 0.06 - 3.0 * x * x
            if z > top_ - 0.012: return C["ink"] if z < top_ - 0.004 else steel(C["platel"], n, ao, p)   # the rolled neckline
            # detail pass (2026-11-10): an etched gilt border under the neckline, rust weeping from the rivets, a dent
            # and two sword gouges on the breast, gilt edges on the faulds
            if top_ - 0.026 < z < top_ - 0.018 and abs(x) < 0.15: return C["gilt"] if s_ > 0.3 else C["giltd"]
            for sx in (-1, 1):
                for rz in LAMES:
                    if abs(x - sx * 0.12) < 0.004 and rz - 0.012 < z < rz + 0.012 and _nz.noise(Vector((sx * 9, 0, rz * 40))) > -0.2: return lit(C["rust"], n, ao, p=p)
            if math.hypot(x + 0.06, z - 1.3) < 0.02: return C["platel"] if (x + 0.06) < -0.004 and z > 1.304 else (C["plated"] if math.hypot(x + 0.06, z - 1.3) > 0.012 else steel(C["plate"], n, ao, p))
            for gx, gz, gk in ((-0.03, 1.24, 0.6), (0.0, 1.21, -0.4)):
                if abs(x - gx) < 0.04 and abs((z - gz) - (x - gx) * gk) < 0.0022: return C["platel"]
            if z < LAMES[0] and any(abs(z - (L_ + 0.009)) < 0.0028 for L_ in LAMES) and abs(x) < 0.11: return C["gilt"] if s_ > 0 else C["giltd"]
            if abs(x) < 0.006 and z > LAMES[0]: return steel(C["platel"], n, ao, p)                     # the ridge
            return lames(z, n, ao, p, LAMES)
        if abs(n.x) > 0.8:   # the side straps joining breast and back plates
            for sz in (1.15, 1.3):
                if abs(z - sz) < 0.014: return C["ink"] if abs(z - sz) > 0.01 else (C["brass"] if abs(y) < 0.008 else lit(C["leather"], n, ao, p=p))
            return lit(C["plated"], n, ao, metal=True, p=p)
        for sx in (-1, 1):   # the frame's harness straps down the back, buckled
            if abs(x - sx * 0.075) < 0.014 and z > 1.05:
                if abs(x - sx * 0.075) > 0.01: return C["ink"]
                if abs(z - 1.25) < 0.012: return C["brassl"] if abs(z - 1.25) < 0.008 else C["ink"]
                return lit(C["leather"], n, ao, p=p)
        if abs(x) < 0.005 and z < LAMES[0]: return C["ink"]
        # detail pass (2026-11-10): rivets along each lame and up the backplate's edges, a scuffed patch where the frame rubs
        rv = psx_dot(p, [Vector((sx * 0.13, y, rz + 0.02)) for sx in (-1, 1) for rz in LAMES] + [Vector((sx * 0.13, y, rz)) for sx in (-1, 1) for rz in (1.25, 1.33)], C, 0.0065, "metal")
        if rv is not None: return rv
        if abs(x) < 0.04 and 1.08 < z < 1.42 and _nz.noise(p * Vector((60, 60, 12))) > 0.25: return C["platel"] if s_ > 0 else C["plate"]
        return lames(z, n, ao, p, LAMES)
    PAINT = paint

def gas_mask(fb, centre, fit=()):
    # The gas mask (the Castigator's, approved by the owner 2026-11-03; shared with the Principality). Built in the
    # head's frame fb (FACE_BOX or one like it) round centre, about the middle of the head. Returns the snout, where a
    # hose leaves it. fit: the head (and neck) objects to lay the harness straps on, where there is a head under it.
    import bmesh as _bm
    rot = (0, 0, math.atan2(fb["fwd"].x, -fb["fwd"].y))
    # The gas mask (the owner raised this figure's budget for it, 2026-11-03). A rubber face piece cut to a face-shaped
    # oval, its lower half drawn forward into the snout; two round eyepieces sealed with plain iron caps (no glass, no
    # rivets: nothing that reads as an eye); a sealing rim; a large filter canister with screw rings, a crossed grille and air holes; an
    # exhalation valve; a buckled head harness; and a ribbed hose with metal couplings.
    bpy.ops.mesh.primitive_uv_sphere_add(segments=14, ring_count=10, radius=1, location=tuple(centre))
    mk = bpy.context.object; mk.scale = (0.086, 0.092, 0.122); mk.rotation_euler = rot
    bpy.context.view_layer.update(); mw = mk.matrix_world
    bm = _bm.new(); bm.from_mesh(mk.data)
    def outside(f):
        q = (mw @ f.calc_center_median()) - centre
        return q.dot(fb["fwd"]) < 0.02 or (q.dot(fb["ax"]) / 0.072) ** 2 + ((q.dot(fb["up"]) + 0.01) / 0.112) ** 2 > 1
    _bm.ops.delete(bm, geom=[f for f in bm.faces if outside(f)], context='FACES')
    bm.to_mesh(mk.data); bm.free()
    mk.data.transform(mk.matrix_world); mk.matrix_world = Matrix.Identity(4)   # work in world space
    for v in mk.data.vertices:   # the snout: the lower face drawn forward, most at the middle
        q = v.co - centre
        u_, a_ = q.dot(fb["up"]), q.dot(fb["ax"])
        pull = max(0.0, (-0.01 - u_) / 0.09) * max(0.0, 1 - abs(a_) / 0.06)
        v.co += fb["fwd"] * 0.03 * min(pull, 1.0) ** 0.7
    mk.modifiers.new("sol", "SOLIDIFY").thickness = 0.008; bpy.ops.object.select_all(action='DESELECT'); mk.select_set(True)
    bpy.context.view_layer.objects.active = mk; bpy.ops.object.shade_smooth(); add(mk, "rubber")
    def on_mask(a_, u_, out=0.0):   # a point on the face piece (before the snout pull), a little proud of it
        k = 1 - (a_ / 0.086) ** 2 - (u_ / 0.122) ** 2
        return centre + fb["ax"] * a_ + fb["up"] * u_ + fb["fwd"] * (0.092 * max(k, 0.0) ** 0.5 + out)
    def disc(at, r, depth, m, n=10, axis=None):
        bpy.ops.mesh.primitive_cylinder_add(vertices=n, radius=r, depth=depth, location=tuple(at))
        o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(axis or fb["fwd"]); return add(o, m)
    def ring_(at, r, m, n=10, axis=None):
        bpy.ops.mesh.primitive_torus_add(major_radius=r, minor_radius=0.005, major_segments=n, minor_segments=4, location=tuple(at))
        o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(axis or fb["fwd"]); return add(o, m)
    for x in (-0.034, 0.034):   # the eyepieces, riveted shut
        at = on_mask(x, 0.035, 0.004)
        ring_(at, 0.021, "metal", n=8); disc(at + fb["fwd"] * 0.002, 0.018, 0.006, "iron", n=8)
    rim = [on_mask(0.072 * math.cos(2 * math.pi * i / 14), -0.01 + 0.112 * math.sin(2 * math.pi * i / 14), 0.005) for i in range(14)]
    for a_, b_ in zip(rim, rim[1:] + rim[:1]): bar(a_, b_, 0.007, "leather", sides=4)
    snout = on_mask(0.0, -0.06, 0.025)
    down = (fb["fwd"] * 0.7 - fb["up"] * 0.71).normalized()                                     # the mouthpiece points down
    side = fb["ax"]; across = down.cross(side).normalized()
    bar(snout - down * 0.01, snout + down * 0.02, 0.03, "rubber", sides=10)                    # the snout's collar
    can0, can1 = snout + down * 0.02, snout + down * 0.08
    bar(can0, can1, 0.04, "iron", sides=12)                                                     # the filter canister
    for t in (0.25, 0.55):
        ring_(can0 + (can1 - can0) * t, 0.041, "metal", n=10, axis=down)                       # screw rings
    face_ = can1 + down * 0.002
    disc(face_, 0.036, 0.004, "metal", n=12, axis=down)
    grille = face_ + down * 0.004                                                               # the crossed grille
    bar(grille - side * 0.03, grille + side * 0.03, 0.005, "dark", sides=4); bar(grille - across * 0.03, grille + across * 0.03, 0.005, "dark", sides=4)
    valve = on_mask(0.0, -0.1, 0.012)                                                           # the exhalation valve
    bar(valve, valve + fb["fwd"] * 0.018 - fb["up"] * 0.008, 0.014, "iron", sides=8)
    disc(valve + fb["fwd"] * 0.02 - fb["up"] * 0.009, 0.016, 0.005, "metal", n=8)
    # the head harness: a strap round the head at the eyepieces, one at the jaw, with buckles at the temples
    if fit:   # the straps laid round the back of the head they hold on, from one side of the mask to the other
        for u_ in (0.035, -0.06):
            pts = []
            for k in range(6):
                t = math.pi * k / 5; o_ = fb["ax"] * math.cos(t) - fb["fwd"] * math.sin(t); far = centre + fb["up"] * u_ + o_ * 0.3
                hits = [loc for ob in fit for ok, loc, *_ in [ob.ray_cast(far, -o_)] if ok]
                if hits: pts.append(min(hits, key=lambda h_: (h_ - far).length) + o_ * 0.007)
            for a_, b_ in zip(pts, pts[1:]): bar(a_, b_, 0.006, "leather", sides=4)
            if u_ > 0 and len(pts) > 1:
                for e_ in (pts[0], pts[-1]): box(tuple(e_), (0.008, 0.02, 0.016), "brass", rot=rot)   # buckles at the temples
        return snout
    for u_ in (0.035, -0.06):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.094, minor_radius=0.006, major_segments=10, minor_segments=3, location=tuple(centre + fb["up"] * u_))
        o = bpy.context.object; o.scale = (1, 1.12, 1)
        bpy.context.view_layer.update(); ow = o.matrix_world
        bm = _bm.new(); bm.from_mesh(o.data)
        _bm.ops.delete(bm, geom=[f for f in bm.faces if ((ow @ f.calc_center_median()) - centre).dot(fb["fwd"]) > 0.02], context='FACES')
        bm.to_mesh(o.data); bm.free(); add(o, "leather")
    for x in (-1, 1):
        box(tuple(centre + fb["ax"] * 0.093 * x + fb["up"] * 0.035), (0.008, 0.02, 0.016), "brass", rot=rot)
    return snout
def ww1_gas_mask(fb, centre, fit=()):
    # A WWI face mask on the owner's references (2026-11-03: the Castigator's on the Yeoman "looks goofy"): a broad
    # proofed-cloth face piece from brow to under the chin, drawn forward at the mouth; two big round eyepieces in thick
    # metal rims with fogged, blank lenses (no pupils, nothing behind them); a squat filter drum screwed straight onto
    # the chin, angled down, with a screw ring; elastic straps round the back of the head (fit: the head objects).
    # Returns the drum's mouth.
    import bmesh as _bm
    rot = (0, 0, math.atan2(fb["fwd"].x, -fb["fwd"].y))
    A, F, U = 0.09, 0.095, 0.13
    bpy.ops.mesh.primitive_uv_sphere_add(segments=14, ring_count=10, radius=1, location=tuple(centre))
    mk = bpy.context.object; mk.scale = (A, F, U); mk.rotation_euler = rot
    bpy.context.view_layer.update(); mw = mk.matrix_world
    bm = _bm.new(); bm.from_mesh(mk.data)
    def outside(f):
        q = (mw @ f.calc_center_median()) - centre
        return q.dot(fb["fwd"]) < -0.005 or (q.dot(fb["ax"]) / 0.086) ** 2 + ((q.dot(fb["up"]) + 0.015) / 0.122) ** 2 > 1
    _bm.ops.delete(bm, geom=[f for f in bm.faces if outside(f)], context='FACES')
    bm.to_mesh(mk.data); bm.free()
    mk.data.transform(mk.matrix_world); mk.matrix_world = Matrix.Identity(4)
    for v in mk.data.vertices:   # the cloth drawn forward to the drum at the mouth
        q = v.co - centre; u_, a_ = q.dot(fb["up"]), q.dot(fb["ax"])
        pull = max(0.0, (-0.02 - u_) / 0.08) * max(0.0, 1 - abs(a_) / 0.07)
        v.co += fb["fwd"] * 0.035 * min(pull, 1.0) ** 0.6
    mk.modifiers.new("sol", "SOLIDIFY").thickness = 0.006; bpy.ops.object.select_all(action='DESELECT'); mk.select_set(True)
    bpy.context.view_layer.objects.active = mk; bpy.ops.object.shade_smooth(); add(mk, "maskcloth")
    def on_mask(a_, u_, out=0.0):
        k = 1 - (a_ / A) ** 2 - (u_ / U) ** 2
        return centre + fb["ax"] * a_ + fb["up"] * u_ + fb["fwd"] * (F * max(k, 0.0) ** 0.5 + out)
    def aim(o, axis): o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(axis)
    for x in (-0.041, 0.041):   # the eyepieces: a thick rim standing proud, a fogged lens set back in it
        ax_ = (fb["fwd"] + fb["ax"] * (0.3 if x > 0 else -0.3)).normalized(); e = on_mask(x, 0.032, 0.004)
        bpy.ops.mesh.primitive_torus_add(major_radius=0.031, minor_radius=0.008, major_segments=10, minor_segments=4, location=tuple(e + ax_ * 0.008))
        aim(bpy.context.object, ax_); add(bpy.context.object, "metal")
        bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.028, depth=0.004, location=tuple(e + ax_ * 0.004))
        aim(bpy.context.object, ax_); add(bpy.context.object, "lens")
    snout = on_mask(0.0, -0.075, 0.03); dn = (fb["fwd"] * 0.85 - fb["up"] * 0.5).normalized()
    bar(snout - dn * 0.012, snout + dn * 0.016, 0.03, "metal", sides=10)                     # the threaded mount
    bar(snout + dn * 0.016, snout + dn * 0.075, 0.041, "iron", sides=12)                      # the filter drum
    bar(snout + dn * 0.022, snout + dn * 0.03, 0.045, "metal", sides=12)                     # its screw ring
    bar(snout + dn * 0.075, snout + dn * 0.079, 0.037, "dark", sides=12)                      # the perforated face
    if fit:   # elastic straps round the back of the head, from one side of the face piece to the other
        for u_ in (0.04, -0.05):
            pts = []
            for k in range(6):
                t = math.pi * k / 5; o_ = fb["ax"] * math.cos(t) - fb["fwd"] * math.sin(t); far = centre + fb["up"] * u_ + o_ * 0.3
                hits = [loc for ob in fit for ok, loc, *_ in [ob.ray_cast(far, -o_)] if ok]
                if hits: pts.append(min(hits, key=lambda h_: (h_ - far).length) + o_ * 0.007)
            for a_, b_ in zip(pts, pts[1:]): bar(a_, b_, 0.007, "webbing", sides=4)
    return snout + dn * 0.079
def castigator():
    # Castigator (2026-11-03, fifth figure of docs/art-pipeline.md, class B, 32 mm): an original figure on the owner's
    # reference cues, not a copy of the miniature, the art or any paint job. A tall flat-topped hat with an Orthodox cross
    # over a dark hood, a gas mask of smooth dark rubber with a filter snout and a hose to the chest (no eye lenses:
    # the face stays blank; no head under it), mail sleeves, a long dark robe and cape, gilded icon plaques on the chest, a tall wooden reliquary
    # shield with a crucifix, severed hands and candles in the left hand, and a spiked flail raised in the right.
    # Painted PSX look (2026-11-10, as the Combat Engineer): a smooth low-poly body, the robe draped in its own node
    # (Robe), toeless boot hulls; the mail, the icon plaques, the belt, pouch and belt icon, the gloves, boots, the robe's
    # and cape's folds, blood and mud painted; the mask's sealed iron eyepieces, leather rim, valve and harness, the
    # canister's screw rings and grille, the hat's gilt Orthodox cross, the shield's crucifix, nailed severed hands and
    # iron corners painted on their solid shapes (gas_mask() is no longer used: the mask is the face piece and canister
    # alone). Modules: Helmet (hat, hood, mask, canister), Chest (hose), Robe, Back (cape), Weapon (flail), Weapon2
    # (shield and candles), Accent (the faction's shoulder mantle and the hat's top). Detail pass (2026-11-10): a third
    # candle, iron bands, a nailed prayer scroll and a chained padlock on the shield, a scourge and a key ring on the belt
    # (Hip) made solid; a studded baldric, forearm straps and rust on the mail, a great cross, seam and mended tear on the
    # cape, patches and a rope cincture on the robe, plank seams and soot on the shield, gilt bands on the hat painted.
    global BODY_BUDGET, TEX_SIZES, PAINT; BODY_BUDGET = 1000
    TEX_SIZES = {"Body": 1024, "Robe": 1024, "Back": 512, "Helmet": 512, "Weapon2": 512, "Hip": 512}
    from mathutils import noise as _nz
    import bmesh as _bm
    M.setdefault("hat", mat("hat", "141210", 0.05)); M.setdefault("cape", mat("cape", "3e3a34"))
    def pose(r):
        # (2026-11-12, dynamic) stepping in behind the reliquary, the flail swung up and back
        legs(r, L=(0.13, -0.26, 5), R=(-0.16, 0.18, 35), drop=0.02)
        human.aim(r, "spine03", P(0, -0.07, 1.4))
        human.reach(r, "R", P(-0.34, 0.0, 1.4), P(-0.44, -0.08, 1.62))
        human.reach(r, "L", P(0.25, -0.12, 1.06), P(0.17, -0.34, 1.12))
    global TWIST, LOOK; TWIST, LOOK = -14, 8
    hands, hp, top = human_body(pose, dress={"foot": "boots", "shin": "boots", "thigh": "boots", "torso": "mail"}, head=None,
                                mitts="leather", shape="male-young-averagemuscle-averageweight")
    import random; rnd = random.Random(1919)
    human_ = bpy.data.objects["human"]
    toeless_feet()
    module("Robe")
    # the long robe, its hem ragged
    robe = cloth_cone(0, 0, 0.98, 0.1, 0.17, 0.24, "robe", sy=0.84, ragged=0.07, rnd=rnd, tris=200, thick=0.012, rows=10)
    hem = hem_line(robe)
    # the pilgrims' shoulder mantle in the seat colour
    cloth_cone(hp.x, hp.y - 0.01, 1.47, 1.35, 0.12, 0.255, "accent", sy=0.84, tris=40, thick=0.01)
    module("Back")
    # the cape: falling from the shoulders to the ground behind, open at the front
    cape = cloth_cone(0, 0.03, 1.42, 0.095, 0.12, 0.28, "cape", sy=0.82, keep=FRONT(80), ragged=0.08, rnd=rnd, tris=110, mono=False, thick=0.012,
                      extra=[robe], rows=10)
    chem = hem_line(cape, 0.0, 0.03)
    # the legs inside the closed robe are never seen: removed (owner: hidden parts go up front)
    bm = _bm.new(); bm.from_mesh(human_.data)
    _bm.ops.delete(bm, geom=[f for f in bm.faces if 0.22 < (c := f.calc_center_median()).z < 0.95 and abs(c.x) < 0.2 and abs(c.y) < 0.18], context='FACES')
    bm.to_mesh(human_.data); bm.free()
    module("Helmet")
    # the hood round the head, open at the front; the gas mask's face piece and canister; the tall hat (its cross painted)
    fb = FACE_BOX; crown = fb["mid"] + fb["up"] * 0.1 - fb["fwd"] * 0.05   # the top of the skull
    c = crown
    cloth_cone(c.x, c.y + 0.01, c.z - 0.005, c.z - 0.2, 0.1, 0.13, "cloth", sy=1.05, keep=FRONT(28), tris=40, thick=0.01,
               stand=(fb["mid"] - fb["fwd"] * 0.09, 0.08))   # centred on the (absent) head
    centre = fb["mid"] - fb["fwd"] * 0.06 - fb["up"] * 0.02
    # the face piece: a rubber shell cut to a face-shaped oval, its lower half drawn forward into the snout
    bpy.ops.mesh.primitive_uv_sphere_add(segments=14, ring_count=10, radius=1, location=tuple(centre))
    mk = bpy.context.object; mk.scale = (0.086, 0.092, 0.122); mk.rotation_euler = (0, 0, math.atan2(fb["fwd"].x, -fb["fwd"].y))
    bpy.context.view_layer.update(); mw = mk.matrix_world
    bm = _bm.new(); bm.from_mesh(mk.data)
    def outside(f):
        q = (mw @ f.calc_center_median()) - centre
        return q.dot(fb["fwd"]) < 0.02 or (q.dot(fb["ax"]) / 0.072) ** 2 + ((q.dot(fb["up"]) + 0.01) / 0.112) ** 2 > 1
    _bm.ops.delete(bm, geom=[f for f in bm.faces if outside(f)], context='FACES')
    bm.to_mesh(mk.data); bm.free()
    mk.data.transform(mk.matrix_world); mk.matrix_world = Matrix.Identity(4)
    for v in mk.data.vertices:   # the snout: the lower face drawn forward, most at the middle
        q = v.co - centre; u_, a_ = q.dot(fb["up"]), q.dot(fb["ax"])
        v.co += fb["fwd"] * 0.03 * min(max(0.0, (-0.01 - u_) / 0.09) * max(0.0, 1 - abs(a_) / 0.06), 1.0) ** 0.7
    mk.modifiers.new("sol", "SOLIDIFY").thickness = 0.008; bpy.ops.object.select_all(action='DESELECT'); mk.select_set(True)
    bpy.context.view_layer.objects.active = mk; bpy.ops.object.shade_smooth(); add(mk, "rubber"); _whole(mk)
    global RIGID; RIGID = True
    def on_mask(a_, u_, out=0.0):
        k = 1 - (a_ / 0.086) ** 2 - (u_ / 0.122) ** 2
        return centre + fb["ax"] * a_ + fb["up"] * u_ + fb["fwd"] * (0.092 * max(k, 0.0) ** 0.5 + out)
    for x in (-0.034, 0.034):   # the sealed eyepieces in relief: a heavy riveted-shut rim, a plate, a welded cross on it
        ed = (fb["fwd"] + fb["ax"] * (0.3 if x > 0 else -0.3)).normalized(); e = on_mask(x, 0.035, 0.002)
        q_ = Vector((0, 0, 1)).rotation_difference(ed)
        bpy.ops.mesh.primitive_torus_add(major_radius=0.022, minor_radius=0.0065, major_segments=12, minor_segments=5, location=tuple(e + ed * 0.006))
        bpy.context.object.rotation_mode = 'QUATERNION'; bpy.context.object.rotation_quaternion = q_; add(bpy.context.object, "metal")
        bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.019, depth=0.008, location=tuple(e + ed * 0.004))
        bpy.context.object.rotation_mode = 'QUATERNION'; bpy.context.object.rotation_quaternion = q_; add(bpy.context.object, "iron")
        for sg_ in (-1, 1):   # crossed: one bar alone read as a shut eye
            d_ = (fb["ax"] + fb["up"] * sg_).normalized() * 0.019
            bar(e + ed * 0.01 - d_, e + ed * 0.01 + d_, 0.0042, "dark", sides=4)
    snout = on_mask(0.0, -0.06, 0.025); down = (fb["fwd"] * 0.7 - fb["up"] * 0.71).normalized()   # the mouthpiece points down
    bar(snout - down * 0.01, snout + down * 0.02, 0.03, "rubber", sides=10)                  # the snout's collar
    can0, can1 = snout + down * 0.02, snout + down * 0.084
    bar(can0, can1, 0.04, "iron", sides=12)                                                  # the filter canister
    for t_ in (0.016, 0.036, 0.056):   # its pressed ribs in relief
        bpy.ops.mesh.primitive_torus_add(major_radius=0.041, minor_radius=0.0042, major_segments=14, minor_segments=5, location=tuple(can0 + down * t_))
        bpy.context.object.rotation_mode = 'QUATERNION'; bpy.context.object.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(down); add(bpy.context.object, "iron")
    RIGID = False
    ht = crown - Vector((0, 0, 0.03))   # the hat sits down over the crown
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.09, depth=0.25, location=tuple(ht + Vector((0, 0, 0.125))))
    bpy.context.object.scale = (1, 1.08, 1); add(bpy.context.object, "hat")
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.091, depth=0.012, location=tuple(ht + Vector((0, 0, 0.25))))
    bpy.context.object.scale = (1, 1.08, 1); add(bpy.context.object, "accent")
    module("Chest")
    # the respirator hose from the snout down to a canister on the chest (its ribs painted)
    hose = [snout - fb["up"] * 0.02, Vector((0.05, -0.2, 1.36)), Vector((0.07, -0.21, 1.12))]
    for a_, b_ in zip(hose, hose[1:]): bar(a_, b_, 0.014, "rubber", sides=5)
    bar(Vector((0.07, -0.21, 1.13)), Vector((0.07, -0.21, 1.04)), 0.03, "iron", sides=6)
    module("Weapon")
    # the flail: a short handle in the right fist, a chain of links falling from it, a spiked iron head
    fr, d = FISTS["R"]
    hand_end = fr + d * 0.1
    bar(fr - d * 0.05, hand_end, 0.014, "wood", sides=5)
    links = [hand_end + Vector((-0.025 * i, -0.019 * i, -0.05 * i)) for i in range(5)]
    for a_, b_ in zip(links, links[1:]): bar(a_, b_, 0.008, "iron", sides=4)
    head_ = links[-1] + Vector((-0.01, -0.01, -0.04))
    sphere(tuple(head_), 0.04, "iron", seg=6, rings=4)
    for v_ in (Vector((1, 0, 0)), Vector((-1, 0, 0)), Vector((0, 1, 0)), Vector((0, -1, 0)), Vector((0, 0, -1))):
        bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.012, radius2=0.0, depth=0.035, location=tuple(head_ + v_ * 0.05))
        o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(v_); add(o, "iron")
    module("Weapon2")
    # the reliquary shield: a tall wooden board held before the left side (crucifix and nailed severed hands painted on
    # its face), candles along its top edge
    fl, _ = FISTS["L"]
    sc = fl + Vector((0.02, -0.06, 0.0))
    box(tuple(sc), (0.27, 0.03, 0.56), "wood")
    for cx_ in (-0.07, 0.07):
        bar(Vector((sc.x + cx_, sc.y, sc.z + 0.28)), Vector((sc.x + cx_, sc.y, sc.z + 0.33)), 0.01, "bone", sides=4)
        sphere((sc.x + cx_, sc.y, sc.z + 0.345), 0.009, "glow", seg=4, rings=3)
    # detail pass (2026-11-10): a stub candle between them, two iron bands across the face, a chain hanging from the
    # foot with an iron padlock, a prayer scroll nailed over the top
    bar(Vector((sc.x, sc.y, sc.z + 0.28)), Vector((sc.x, sc.y, sc.z + 0.305)), 0.011, "bone", sides=4)
    sphere((sc.x, sc.y, sc.z + 0.317), 0.008, "glow", seg=4, rings=3)
    BANDS = (0.19, -0.2)
    for bz in BANDS: box((sc.x, sc.y - 0.017, sc.z + bz), (0.275, 0.006, 0.026), "iron")
    CH = [Vector((sc.x + 0.1, sc.y - 0.01, sc.z - 0.28)) + Vector((0.01 * math.sin(i), -0.004 * i, -0.028 * i)) for i in range(5)]
    for a_, b_ in zip(CH, CH[1:]): bar(a_, b_, 0.005, "iron", sides=3)
    LOCK = CH[-1] + Vector((0, 0, -0.022))
    box(tuple(LOCK), (0.03, 0.014, 0.03), "iron")
    SCROLL = Vector((sc.x - 0.05, sc.y - 0.02, sc.z + 0.24))
    box(tuple(SCROLL), (0.09, 0.004, 0.06), "parchment", rot=(0, math.radians(8), 0))
    module("Hip")
    # detail pass: a scourge hanging from the belt on the right hip, three knotted cords; a ring of keys on the left
    def on_robe(x_, z_, d_):
        o_ = Vector((x_, 0, z_)) - d_ * 0.9; ok_, at_, *_ = robe.ray_cast(o_, d_)
        return at_ if ok_ else o_ + d_ * 0.7
    SG = on_robe(0, 0.95, Vector((1, 0.2, 0)).normalized()) + Vector((-0.016, -0.005, 0))
    bar(SG, SG + Vector((-0.012, -0.008, -0.1)), 0.009, "wood", sides=4)
    SGE = SG + Vector((-0.012, -0.008, -0.1))
    for k in (-1, 0, 1):
        tip = SGE + Vector((-0.02 + 0.012 * k, -0.022 * k - 0.01, -0.17))
        bar(SGE, tip, 0.0035, "leather", sides=3); sphere(tuple(tip), 0.007, "iron", seg=4, rings=3)
    KEYS = on_robe(0, 0.93, Vector((-1, 0.25, 0)).normalized()) + Vector((0.014, -0.004, -0.02))
    bar(KEYS + Vector((0, 0.012, 0.02)), KEYS + Vector((0, -0.012, 0.02)), 0.004, "iron", sides=3)
    for k in (-1, 0, 1):
        bar(KEYS + Vector((0, 0.008 * k, 0.018)), KEYS + Vector((0.004, 0.014 * k, -0.045)), 0.0035, "iron", sides=3)
    module("Body")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(robe="3a3026", robed="201a13", robel="52463a", cape="34322c", caped="1c1b18", capel="4a473e",
                    cloth="38352f", clothd="221f1b", clothl="4e4a42", rubber="1c1b19", rubberl="312f2b", mail="36383c", maill="565860",
                    icon="4a1a12", hat="1a1815", hatl="2e2b26", flesh="9c7a6a", fleshd="6a4e44")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def mail(p, n, ao):
        return C["ink"] if (p.z * 240) % 1.0 < 0.3 and ((p.x + p.y) * 120 + (p.z * 240 // 1) * 0.5) % 1.0 < 0.4 else lit(C["maill"] if n.dot(PSX_LIGHT) > 0.4 else C["mail"], n, ao, metal=True, p=p)
    def icon(u, v, w, h, n, ao, p):   # a gilt icon plaque, u, v from its centre: a frame, a dark field, a haloed figure with no face
        if abs(u) > w / 2 or abs(v) > h / 2: return None
        if abs(u) > w / 2 - 0.004 or abs(v) > h / 2 - 0.004: return C["ink"]
        if abs(u) > w / 2 - 0.012 or abs(v) > h / 2 - 0.012: return lit(C["giltl"] if v > 0 else C["gilt"], n, ao, metal=True, p=p)
        hr = math.hypot(u, v - h * 0.18)
        if hr < w * 0.16: return C["mannequind"]
        if hr < w * 0.24: return C["giltl"]
        if abs(u) < w * 0.14 * (1 + (h * 0.1 - v) / h) and v < h * 0.1: return C["ink"] if abs(u) > w * 0.14 * (1 + (h * 0.1 - v) / h) - 0.003 else C["robed"]   # the robed figure
        return C["icon"]
    def belt(x, y, z, n, ao, p):
        if z < 0.965 or z > 1.02: return C["ink"]
        if y < 0 and abs(x) < 0.022: return C["ink"] if abs(x) > 0.017 or abs(z - 0.992) > 0.022 else (C["brassl"] if n.dot(PSX_LIGHT) > 0.4 else C["brass"])
        return lit(C["leatherl"] if abs(z - 0.992) < 0.004 else C["leather"], n, ao, p=p)
    ICONS = ((-0.08, 1.24, 0.07, 0.09), (0.08, 1.22, 0.07, 0.1), (-0.02, 1.12, 0.06, 0.08))
    mc = centre
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z
        if base == "robe":   # the belt, a pouch and an icon plaque on it, the robe's folds, blood and ragged hem
            if z > 0.958: return belt(x, y, z, n, ao, p)
            if y < 0:
                r_ = icon(x, z - 0.88, 0.1, 0.16, n, ao, p)
                if r_ is not None: return r_
                if abs(x + 0.12) < 0.033 and 0.9 < z < 0.965:
                    if abs(x + 0.12) > 0.028 or z < 0.905: return C["ink"]
                    if abs(z - 0.94) < 0.003: return C["ink"]
                    return lit(C["leatherl"] if z > 0.94 else C["leather"], n, ao, p=p)
            # detail pass (2026-11-10): a knotted rope cincture down the right front, two patches sewn on, a scorched
            # and tattered band low on the robe
            a_ = math.degrees(math.atan2(x, -y))
            if y < 0 and 0.6 < z:
                cxr = -0.16 - (0.958 - z) * 0.04
                if abs(x - cxr) < 0.012:
                    if abs(x - cxr) > 0.008: return C["ink"]
                    if any(abs(z - kz) < 0.012 for kz in (0.87, 0.77)): return lit(C["rope"], n, ao, p=p) if abs(x - cxr) < 0.006 else C["roped"]
                    if z < 0.64: return C["roped"] if (x * 300) % 1.0 < 0.4 else lit(C["rope"], n, ao, p=p)
                    return C["roped"] if ((z - x) * 90) % 1.0 < 0.3 else lit(C["rope"], n, ao, p=p)
            for pa, pz, pw, ph in ((-62, 0.5, 8.0, 0.065), (70, 0.36, 7.0, 0.06)):
                du, dv = (a_ - pa) / pw, (z - pz) / ph
                if abs(du) < 1 and abs(dv) < 1:
                    if abs(du) > 0.86 or abs(dv) > 0.84: return C["ink"]
                    if (abs(du) > 0.7 or abs(dv) > 0.68) and ((du + dv) * 6) % 1.0 < 0.5: return C["roped"]
                    return lit(C["robel"].lerp(C["mud"], 0.3), n, ao, p=p)
            return psx_robe(C, "robe", p, n, ao, hem, blood=0.3)
        if base == "cape":   # detail pass: a great faded cross embroidered on the back, a seam down it, a sewn tear
            if y > 0.05:
                if abs(x) < 0.004 and z < 1.38 and not (0.92 < z < 1.1): return C["capel"] if (z * 90) % 1.0 < 0.5 else C["caped"]
                on_ = lambda g: (abs(x) < 0.022 + g and 0.72 < z < 1.3 + g) or (abs(x) < 0.12 + g and abs(z - 1.12) < 0.02 + g) or (abs(x) < 0.07 + g and abs(z - 1.24) < 0.016 + g)
                if on_(0.0): return lit(C["bone"].lerp(C["cape"], 0.55), n, ao, p=p)
                if on_(0.006): return C["ink"]
                tz = 0.55 + (x - 0.1) * 0.6
                if 0.06 < x < 0.17 and abs(z - tz) < 0.006: return C["ink"] if abs(z - tz) < 0.0025 else (C["roped"] if (x * 180) % 1.0 < 0.5 else C["caped"])
            return psx_robe(C, "cape", p, n, ao, chem, blood=0.15, step=20.0, cy=0.03)
        if base == "boots":
            if z < 0.02: return lit(C["sole"], n, ao, p=p)
            for sz in (0.07, 0.15):
                if abs(z - sz) < 0.012:
                    if abs(z - sz) > 0.008: return C["ink"]
                    if n.x * (1 if x > 0 else -1) > 0.5 and abs(y - (-0.01 if sz < 0.1 else 0.0)) < 0.014: return C["brassl"] if z > sz else C["brass"]   # the buckles (detail pass)
                    return lit(C["leather"], n, ao, p=p)
            if z < 0.06 and _nz.noise(p * 45) > 0.0: return lit(C["mud"], n, ao, p=p)
            return lit(C["bootl"] if n.z > 0.6 else C["boot"], n, ao, grime=0.3, p=p)
        if base == "leather" and FISTS and min((p - FISTS[s][0]).length for s in FISTS) < 0.08:   # gloves, a knuckle seam
            s = "L" if (p - FISTS["L"][0]).length < (p - FISTS["R"][0]).length else "R"; fc, fd = FISTS[s]
            along = (p - fc).dot(fd)
            if along < -0.03: return lit(C["leather"], n, ao, p=p)
            if abs(along - 0.02) < 0.005 and ((p - fc).length * 200) % 1.0 < 0.4: return C["metall"]   # iron studs over the knuckles (detail pass)
            return C["ink"] if abs(along - 0.012) < 0.004 else lit(C["glovel"] if n.dot(PSX_LIGHT) > 0.7 else C["glove"], n, ao, p=p)
        if base == "rubber":
            q = p - mc; a, u, f = q.dot(fb["ax"]), q.dot(fb["up"]), q.dot(fb["fwd"])
            if (p - snout).length < 0.045 or min(segd(p, hose[0], hose[1])[0], segd(p, hose[1], hose[2])[0]) > 0.02:   # the face piece and the snout, not the hose
                for ex in (-0.034, 0.034):   # eyepieces sealed with plain iron caps: a rim, a flat cap, no glass, no rivets
                    dd = math.hypot(a - ex, u - 0.035)
                    if dd < 0.025:
                        if dd > 0.021: return C["ink"]
                        if dd > 0.016: return lit(C["metall"] if u > 0.035 else C["metal"], n, ao, metal=True, p=p)
                        return lit(C["iron"] if n.dot(PSX_LIGHT) < 0.5 else C["ironl"], n, ao, metal=True, p=p)
                e = (a / 0.072) ** 2 + ((u + 0.01) / 0.112) ** 2
                if e > 0.8: return C["ink"] if e > 0.92 else lit(C["leather"], n, ao, p=p)   # the leather sealing rim
                if math.hypot(a, u + 0.1) < 0.018: return C["ink"] if math.hypot(a, u + 0.1) > 0.014 else lit(C["metall"], n, ao, metal=True, p=p)   # the valve
                return lit(C["rubberl"] if n.dot(PSX_LIGHT) > 0.6 else C["rubber"], n, ao, p=p)
            return C["ink"] if (z * 140) % 1.0 < 0.3 else lit(C["rubberl"] if n.dot(PSX_LIGHT) > 0.5 else C["rubber"], n, ao, p=p)   # the ribbed hose
        if base == "iron" and (p - can1).length < 0.07:   # the canister: screw rings, a crossed grille on its face
            t = (p - can0).dot(down); e = p - (can0 + down * t)
            if t > 0.06:
                if abs(e.dot(fb["ax"])) < 0.005 or abs(e.dot(down.cross(fb["ax"]))) < 0.005: return C["ink"]
                return C["ink"] if (e.length * 220) % 1.0 < 0.3 else lit(C["metal"], n, ao, metal=True, p=p)
            for t_ in (0.016, 0.036):
                if abs(t - t_) < 0.006: return C["ink"] if abs(t - t_) > 0.004 else lit(C["metall"], n, ao, metal=True, p=p)
            return lit(C["ironl"] if n.dot(PSX_LIGHT) > 0.5 else C["iron"], n, ao, metal=True, p=p)
        if base == "cloth":   # the hood: folds, the mask's harness round the back of the head, buckles at the temples
            q = p - mc; a, u, f = q.dot(fb["ax"]), q.dot(fb["up"]), q.dot(fb["fwd"])
            for su in (0.035, -0.06):
                if abs(u - su) < 0.011 and f < 0.03:
                    if abs(abs(a) - 0.09) < 0.012 and f > -0.03 and su > 0: return C["brassl"] if abs(u - su) < 0.007 else C["ink"]
                    return C["ink"] if abs(u - su) > 0.007 else lit(C["leather"], n, ao, p=p)
            g = math.sin(math.atan2(a, -f) * 9 + _nz.noise(p * 12) * 2)
            return lit(C["clothd"] if g > 0.75 else C["cloth"], n, ao, p=p)
        if base == "hat":   # the tall hat: an Orthodox cross in gilt on its front, a light rim
            q = p - ht
            if q.z < 0.012: return C["ink"]
            if n.y < -0.2:
                def on(gw):   # upright, top bar, long bar, the slanted foot (gw: grown by the outline)
                    sl = abs((q.z - 0.075) * math.cos(0.4) - q.x * math.sin(0.4))
                    return ((abs(q.x) < 0.009 + gw and abs(q.z - 0.13) < 0.1 + gw) or (abs(q.x) < 0.025 + gw and abs(q.z - 0.198) < 0.007 + gw)
                            or (abs(q.x) < 0.045 + gw and abs(q.z - 0.155) < 0.0085 + gw) or (abs(q.x) < 0.032 + gw and sl < 0.007 + gw))
                if on(0.0): return C["giltl"] if q.x < 0.0 or q.z > 0.15 else C["gilt"]
                if on(0.004): return C["ink"]
            if 0.02 < q.z < 0.036 or 0.232 < q.z < 0.242: return C["gilt"] if n.dot(PSX_LIGHT) > 0.2 else C["giltd"]   # gilt bands at foot and top (detail pass)
            if abs(math.atan2(q.x, q.y) - 0.5) < 0.012 and q.z > 0.04: return C["hatl"]               # the felt's seam
            return lit(C["hatl"] if n.dot(PSX_LIGHT) > 0.5 else C["hat"], n, ao, p=p)
        if base == "wood" and (p - sc).length < 0.4 and abs(y - sc.y) < 0.03:   # the shield: crucifix, nailed hands, iron corners, grain
            u, v = x - sc.x, z - sc.z
            if abs(u) > 0.115 and abs(v) > 0.23: return C["ink"] if abs(u) > 0.13 or abs(v) > 0.274 else lit(C["iron"], n, ao, metal=True, p=p)
            if n.y < -0.5:
                for hx, hz in ((-0.09, 0.14), (0.09, 0.1), (-0.08, -0.1), (0.08, -0.16)):   # severed hands nailed on, bleeding
                    e = ((u - hx) / 0.034) ** 2 + ((v - hz) / 0.05) ** 2
                    if e < 1.0:
                        if math.hypot(u - hx, v - hz - 0.02) < 0.006: return C["ironl"]
                        if e > 0.75: return C["ink"]
                        return C["blood"] if v < hz - 0.025 else lit(C["flesh"] if n.dot(PSX_LIGHT) > 0.3 else C["fleshd"], n, ao, p=p)
                    if abs(u - hx) < 0.006 and hz - 0.09 < v < hz - 0.04 and _nz.noise(p * 60) > -0.3: return C["blood"]   # a drip
                if (abs(u) < 0.011 and abs(v - 0.02) < 0.18) or (abs(u) < 0.085 and abs(v - 0.1) < 0.011):   # the bone crucifix
                    return C["bonel"] if u < 0 else C["bone"]
                if (abs(u) < 0.015 and abs(v - 0.02) < 0.184) or (abs(u) < 0.089 and abs(v - 0.1) < 0.015): return C["ink"]
                # detail pass (2026-11-10): plank seams, soot over the candles, wax run down the top edge, gouges
                if v > 0.22 and any(abs(u - cx_) < 0.016 - (0.27 - v) * 0.2 for cx_ in (-0.07, 0.0, 0.07)): return C["woodd"].lerp(C["ink"], 0.5)
                if v > 0.23 and any(abs(u - cx_ - 0.012) < 0.004 for cx_ in (-0.07, 0.07)): return C["bonel"]
                if any(abs(u - k_) < 0.0025 for k_ in (-0.068, 0.0, 0.068)) and not (abs(u) < 0.016 and abs(v - 0.02) < 0.19): return C["ink"]
                if abs(v + 0.02 - u * 0.4) < 0.002 and 0.02 < u < 0.11: return C["woodl"]
            return psx_kit(C, "wood", p, n, ao)
        if base == "glow": return C["glow"]
        s_ = n.dot(PSX_LIGHT)
        # detail pass (2026-11-10): the shield's new iron bands, scroll, chain and padlock; the scourge and keys at the belt
        if base == "iron" and abs(y - (sc.y - 0.017)) < 0.006 and abs(x - sc.x) < 0.15 and any(abs(z - sc.z - bz) < 0.016 for bz in BANDS):
            bz = min(BANDS, key=lambda b_: abs(z - sc.z - b_)); v_ = z - sc.z - bz
            if abs(v_) > 0.01: return C["ink"]
            if any(abs(x - sc.x - nx) < 0.005 and abs(v_) < 0.005 for nx in (-0.11, -0.04, 0.04, 0.11)): return C["ironl"] if v_ > 0 else C["ink"]   # nail heads
            if _nz.noise(p * 40) > 0.4: return lit(C["rust"], n, ao, p=p)
            return lit(C["ironl"] if v_ > 0.005 else C["iron"], n, ao, metal=True, p=p)
        if base == "iron" and (p - LOCK).length < 0.03:   # the padlock: a keyhole, a bright worn edge
            q = p - LOCK
            if n.y < -0.5 and math.hypot(q.x, q.z + 0.002) < 0.004: return C["ink"]
            if q.z > 0.012: return C["ironl"]
            return lit(C["iron"], n, ao, metal=True, p=p)
        if base == "parchment":   # the scroll nailed on the shield: lines of prayer, a torn corner, a nail
            q = p - SCROLL
            if math.hypot(q.x, q.z - 0.02) < 0.004: return C["ironl"]
            if abs(q.x) > 0.042 or abs(q.z) > 0.027: return C["ink"]
            if q.x > 0.03 and q.z < -0.015: return C["parchmentd"]
            if abs(q.x) < 0.034 and q.z < 0.01 and (q.z * 160) % 1.0 < 0.35 and _nz.noise(p * 140) > -0.25: return C["ink"]
            return lit(C["parchment"], n, ao, p=p)
        if base == "wood" and (p - SGE).length < 0.12: return C["ink"] if ((p - SG).length * 120) % 1.0 < 0.25 else lit(C["leather"], n, ao, p=p)   # the scourge's bound grip
        if base == "leather" and (p - SGE).length < 0.2 and z < SGE.z: return C["roped"] if (z * 120) % 1.0 < 0.3 else lit(C["leatherl"], n, ao, p=p)
        if base == "iron" and ((p - SGE).length < 0.22 or (p - KEYS).length < 0.07): return lit(C["ironl"] if s_ > 0.2 else C["irond"], n, ao, metal=True, p=p)
        if base != "mail": return psx_kit(C, base, p, n, ao) or lit(C["metal"], n, ao, p=p)
        # ---- the body: mail, gilt icon plaques on the chest, the belt
        if z < 1.02: return belt(x, y, z, n, ao, p)
        if y < 0:
            for ix, iz, w, h in ICONS:
                r_ = icon(x - ix, z - iz, w, h, n, ao, p)
                if r_ is not None: return r_
        side_, along, ad = psx_arm(p)
        if ad < 0.08 and along > 1.85: return lit(C["leather"], n, ao, p=p)   # the cuff above the glove
        on_arm = ad < 0.075 and (abs(x) > 0.16 or y < -0.16 or z > 1.41)
        # detail pass (2026-11-10): a studded leather baldric from the left shoulder to the right hip, front and back; a
        # leather trim at the mail's edges (shoulder seam, sleeve hem); rust in the links low on the back
        bd = abs((x - 0.13) - (z - 1.42) * 0.62) * 0.85
        if bd < 0.02 and z < 1.47 and not on_arm:
            if bd > 0.016: return C["ink"]
            if abs(((z - 1.0) * 30) % 1.0 - 0.5) < 0.12 and bd < 0.007: return C["brassl"] if s_ > 0.2 else C["brass"]
            return lit(C["leatherl"] if bd < 0.005 and s_ > 0.4 else C["leather"], n, ao, grime=0.2, p=p)
        if on_arm and abs(along - 1.6) < 0.06: return C["ink"] if abs(along - 1.6) > 0.04 else lit(C["leather"], n, ao, p=p)   # a strap round the forearm
        if y > 0 and z < 1.2 and _nz.noise(p * 24) > 0.35: return lit(C["rust"], n, ao, p=p) if (p.z * 240) % 1.0 > 0.3 else C["ink"]
        return mail(p, n, ao)
    PAINT = paint

def reliquary_walker():
    # Reliquary Walker (2026-11-03, sixth figure of docs/art-pipeline.md, class E, 60 mm): an original figure on the
    # owner's reference cues, not a copy of the miniature, the art or any paint job. A squat armoured shrine on stumpy
    # legs with no head: a gothic tabernacle and a tall spiked spire rise from between the shoulders. Huge rounded
    # pauldrons, two exhaust stacks, a winged emblem on the chest above a dark slit, a mail skirt with a hanging bell and a
    # plucked dove, two arched grave-slab plaques over the thighs; a boiler and chain curtains on the back. Right hand: a
    # long bonebreaker mace, its flanged head at the ground. Left forearm: a spiked Catherine wheel with a martyr bound to
    # it (a blank mannequin head, no face). Modules: Helmet (tabernacle and spire), Chest (breastplate and faceplate),
    # Hip (skirt, plaques, bell, dove),
    # Back (boiler, stacks, chains), Weapon (mace), Weapon2 (wheel and martyr), Accent (pauldron tops, spire band).
    # The owner raised its budget (2026-11-03) to 6,000 triangles, then 8,000: rounder armour, gables, a chain fringe, a finer
    # wheel, and a MakeHuman martyr on it.
    # Painted PSX look (2026-11-10, as the Combat Engineer): the hull's big plates stay solid; their panel seams, rivet
    # rows, worn edges, rust streaks, grime and blood are painted on them, and so are the greaves' and vambraces' iron
    # bands, the pauldrons' iron rims, the winged emblem and the dark slit, the tabernacle's masonry, arched windows and
    # rose slits, the spire's bands and ribs, the plaques' crosses, the chain strands on the mail skirt, the parchment
    # tags, the boiler's hatch, the stacks' soot, the mace's grip and bands, and the martyr's wounds and blood.
    # Detail pass (2026-11-10): bolted iron crosses on the pauldrons, votive candles on the breastplate, hanging lanterns,
    # knee cops, a pressure gauge and valve wheel over the boiler made solid; dents, gouges, a band of crosses on each
    # pauldron front, soot, oil runs, mud, a scratched tally and the chain curtains as strands of links painted.
    global BODY_BUDGET, TEX_SIZES, PAINT; BODY_BUDGET = 2800
    TEX_SIZES = {"Body": 1024, "Helmet": 512, "Chest": 512, "Hip": 512, "Back": 512, "Weapon": 512, "Weapon2": 512}   # the martyr needs the wheel's 256
    # (detail pass 2026-11-10: the body 512, as it is drawn twice a man's height, so its texels match the men's on screen)
    from mathutils import noise as _nz
    BOXES = []   # the hull's and the stone's boxes, for painting each face in its own frame: (centre, inverse rotation, half size)
    def rbox(loc, size, m, bev=0.03, rot=(0, 0, 0)):
        o = box(loc, size, m, rot=rot)
        if bev:
            b_ = o.modifiers.new("bev", "BEVEL"); b_.width = bev; b_.segments = 3 if bev >= 0.1 else (2 if bev >= 0.04 else 1); b_.limit_method = 'NONE'
        if m in ("hull", "stone"): BOXES.append((Vector(loc), Euler(rot).to_matrix().inverted(), Vector(size) / 2))
        return o
    def cone(at, r1, r2, depth, m, n=8, axis=Vector((0, 0, 1))):
        bpy.ops.mesh.primitive_cone_add(vertices=n, radius1=r1, radius2=r2, depth=depth, location=tuple(at))
        o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(axis); return add(o, m)
    def cyl(at, r, depth, m, n=8, axis=Vector((0, 0, 1))):
        bpy.ops.mesh.primitive_cylinder_add(vertices=n, radius=r, depth=depth, location=tuple(at))
        o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(axis); return add(o, m)
    def sheet(x0, x1, y, z0, z1, m, sag=0.0, cols=6, rows=3, thick=0.02):
        # a hanging sheet (mail, chains) from z1 down to z0, between x0 and x1 at depth y; its bottom edge ragged
        verts, faces = [], []
        for j in range(rows + 1):
            for i in range(cols + 1):
                t = i / cols; z = z1 - (z1 - z0) * j / rows
                if j == rows: z += (0.04 if i % 2 else 0.0)
                verts.append((x0 + (x1 - x0) * t, y + sag * math.sin(math.pi * t) * j / rows, z))
        for j in range(rows):
            for i in range(cols):
                a_ = j * (cols + 1) + i; faces.append((a_, a_ + 1, a_ + cols + 2, a_ + cols + 1))
        me = bpy.data.meshes.new("sh"); me.from_pydata(verts, [], faces)
        o = bpy.data.objects.new("sh", me); scn.collection.objects.link(o)
        o.modifiers.new("sol", "SOLIDIFY").thickness = thick; return add(o, m)
    # --- Body: legs, hips, the armoured hull, pauldrons and arms (bands, ribs, rims and the slit painted)
    for s in (-1, 1):
        x = 0.24 * s
        rbox((x, -0.05, 0.07), (0.26, 0.4, 0.14), "hull", 0.03)                          # the foot, a broad iron sabaton
        rbox((x, -0.2, 0.05), (0.22, 0.12, 0.1), "hull", 0.02)                            # its toe cap
        rbox((x, -0.04, 0.27), (0.26, 0.26, 0.28), "hull", 0.04)                          # the greave
        rbox((x, 0.0, 0.52), (0.26, 0.3, 0.26), "hull", 0.04)                             # the thigh
        rbox((x, -0.18, 0.41), (0.2, 0.06, 0.13), "hull", 0.025)                           # its knee cop (detail pass 2026-11-10)
    rbox((0, 0.0, 0.72), (0.6, 0.44, 0.2), "hull", 0.05)                                   # the hips
    rbox((0, 0.0, 0.92), (0.66, 0.52, 0.24), "hull", 0.06)                                 # the belly
    rbox((0, 0.0, 1.16), (0.78, 0.62, 0.36), "hull", 0.12)                                 # the hull, its edges rounded
    rbox((0, 0.03, 1.35), (0.5, 0.48, 0.1), "hull", 0.04)                                  # the collar under the tabernacle
    module("Chest")   # the breastplate in its own node, so its emblem has the texels
    rbox((0, -0.29, 1.2), (0.56, 0.12, 0.28), "hull", 0.05, rot=(math.radians(-8), 0, 0))  # the breastplate, sloped back
    rbox((0, -0.29, 0.95), (0.46, 0.1, 0.16), "hull", 0.04)                               # the lower faceplate
    module("Body")
    for s in (-1, 1):
        x = 0.5 * s
        rbox((x, 0.0, 1.22), (0.42, 0.6, 0.44), "hull", 0.14)                             # the pauldron
        for k, z in enumerate((0.96, 0.85)):
            rbox((x * (1.02 + 0.03 * k), 0.0, z), (0.38 - 0.03 * k, 0.56 - 0.04 * k, 0.12), "hull", 0.035)   # its lames
        rbox((x, 0.0, 1.445), (0.3, 0.5, 0.025), "accent", 0.0)                           # the seat colour on its top
    # the right arm hangs with the mace; the left holds the wheel out before it
    cyl((-0.58, -0.02, 0.78), 0.1, 0.2, "metal", n=8)                                     # elbow piston
    rbox((-0.58, -0.06, 0.6), (0.22, 0.24, 0.24), "hull", 0.05)                           # right vambrace
    rbox((-0.58, -0.1, 0.43), (0.2, 0.22, 0.14), "hull", 0.04)                            # right fist
    cyl((0.58, -0.02, 0.78), 0.1, 0.2, "metal", n=8)
    rbox((0.62, -0.2, 0.68), (0.22, 0.32, 0.22), "hull", 0.05)                            # left vambrace, forward
    # detail pass (2026-11-10): an iron cross bolted on each pauldron's outer face, votive candles on the hull's
    # shoulders either side of the tabernacle, a lantern hung on a chain from each pauldron's front
    for s in (-1, 1):
        box((0.718 * s, 0.0, 1.21), (0.03, 0.06, 0.26), "iron"); box((0.718 * s, 0.0, 1.25), (0.03, 0.22, 0.055), "iron")
    CANDLES = []
    for s in (-1, 1):
        for dx, dy, hgt in ((0.0, 0.0, 0.09), (0.035, 0.03, 0.06), (-0.03, 0.035, 0.045)):
            c_ = Vector((0.185 * s + dx * s, -0.275 + dy * 0.4, 1.335))   # on the breastplate's top edge, before the collar
            cyl(c_ + Vector((0, 0, hgt / 2)), 0.014, hgt, "bone", n=5); sphere(tuple(c_ + Vector((0, 0, hgt + 0.01))), 0.009, "glow", seg=4, rings=3)
            CANDLES.append((c_, hgt))
    LANTERNS = []
    for s in (-1, 1):
        hk = Vector((0.36 * s, -0.31, 1.12)); lt_ = Vector((0.36 * s, -0.36, 0.99))
        bar(hk, hk + Vector((0, -0.05, 0)), 0.008, "iron", sides=4)                          # the hook
        bar(hk + Vector((0, -0.05, 0)), lt_ + Vector((0, 0, 0.055)), 0.004, "iron", sides=3)   # its chain
        box(tuple(lt_), (0.06, 0.06, 0.08), "iron"); cone(lt_ + Vector((0, 0, 0.055)), 0.045, 0.0, 0.035, "iron", n=4)
        LANTERNS.append(lt_)
    # --- Helmet: the tabernacle and its spire, where a head would be (windows, rose slits and bands painted)
    module("Helmet")
    rbox((0, 0.02, 1.49), (0.34, 0.34, 0.26), "stone", 0.02)
    for s in (-1, 1):
        for t in (-1, 1):
            cyl((0.17 * s, 0.02 + 0.17 * t, 1.52), 0.03, 0.34, "stone", n=4)               # corner piers
            cone((0.17 * s, 0.02 + 0.17 * t, 1.75), 0.035, 0.0, 0.14, "stone", n=4)      # pinnacles
    rbox((0, 0.02, 1.635), (0.38, 0.38, 0.05), "stone", 0.015)                               # the cornice
    gables = []
    for k in range(4):                                                                    # a gable on each side
        a_ = k * math.pi / 2; n_ = Vector((math.sin(a_), -math.cos(a_), 0)); t_ = Vector((math.cos(a_), math.sin(a_), 0))
        c_ = Vector((0, 0.02, 1.66)) + n_ * 0.185
        verts = [c_ - t_ * 0.17, c_ + t_ * 0.17, c_ + Vector((0, 0, 0.17))]
        verts += [v - n_ * 0.03 for v in verts]
        me = bpy.data.meshes.new("gable"); me.from_pydata([tuple(v) for v in verts], [], [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)])
        me.validate(); me.update(); g = bpy.data.objects.new("gable", me); scn.collection.objects.link(g); add(g, "stone")
        cone(c_ + Vector((0, 0, 0.2)), 0.02, 0.0, 0.08, "stone", n=4)                       # its finial
        gables.append((c_, n_, t_))
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.18, depth=0.03, location=(0, 0.02, 1.67))
    o = bpy.context.object; o.rotation_euler = (0, 0, math.pi / 8); add(o, "accent")       # the seat colour round the spire's foot
    spire = cone((0, 0.02, 2.04), 0.145, 0.0, 0.72, "rust", n=12)
    spire.rotation_quaternion = spire.rotation_quaternion @ Euler((0, 0, math.pi / 8)).to_quaternion()
    for i in range(8):                                                                    # spikes up its ribs
        ang = i * math.pi / 4
        out = Vector((math.cos(ang), math.sin(ang), 0.35)).normalized()
        for k, z in enumerate((1.78, 1.94, 2.1, 2.24)):
            if (i + k) % 2: continue
            r = 0.145 * (1 - (z - 1.68) / 0.72)
            cone(Vector((r * math.cos(ang), 0.02 + r * math.sin(ang), z)) + out * 0.02, 0.012, 0.0, 0.06, "iron", n=4, axis=out)
    # --- Hip: the mail skirt, plaques, bell and the plucked dove (the chain strands painted)
    module("Hip")
    em = Vector((0, -0.375, 1.2))
    bpy.ops.mesh.primitive_cone_add(vertices=12, radius1=0.38, radius2=0.33, depth=0.56, end_fill_type='NOTHING', location=(0, 0.0, 0.5))
    sk = bpy.context.object; sk.scale = (1, 0.75, 1)
    for v in sk.data.vertices:
        if v.co.z < 0 and (v.index // 1) % 2: v.co.z += 0.05
    sk.modifiers.new("sol", "SOLIDIFY").thickness = 0.015; add(sk, "mail")
    for s in (-1, 1):                                                                     # arched grave-slab plaques
        x = 0.21 * s
        rbox((x, -0.33, 0.47), (0.24, 0.045, 0.36), "stone", 0.012)
        cyl((x, -0.33, 0.65), 0.12, 0.045, "stone", n=10, axis=Vector((0, 1, 0)))
        bar(Vector((x, -0.33, 0.86)), Vector((x, -0.33, 0.76)), 0.008, "iron", sides=4)                # hung from the hull
    # the plucked dove, hung by its feet from two chains under the slit; a bell below it
    bar(Vector((-0.05, -0.36, 0.95)), Vector((-0.02, -0.4, 0.8)), 0.007, "iron", sides=4)
    bar(Vector((0.05, -0.36, 0.95)), Vector((0.02, -0.4, 0.8)), 0.007, "iron", sides=4)
    sphere((0, -0.41, 0.72), 1, "pale", (0.06, 0.05, 0.1), seg=8, rings=6)
    for s in (-1, 1):
        o = box((0.07 * s, -0.41, 0.7), (0.1, 0.012, 0.06), "pale", rot=(0, 0.6 * s, 0))  # limp wings
    bar(Vector((0, -0.38, 0.78)), Vector((0, -0.4, 0.58)), 0.006, "iron", sides=4)
    cone((0, -0.4, 0.53), 0.05, 0.02, 0.08, "brass", n=8)
    # --- Back: the boiler (its hatch painted), two exhaust stacks, chain curtains (parchment tags painted)
    module("Back")
    cyl((0, 0.36, 1.05), 0.22, 0.14, "iron", n=12, axis=Vector((0, 1, 0)))
    for s in (-1, 1):
        x = 0.3 * s
        cyl((x, 0.2, 1.5), 0.06, 0.36, "iron", n=8)
        cyl((x, 0.2, 1.69), 0.078, 0.04, "metal", n=8)                                    # the stack's lip
        bar(Vector((x, 0.32, 1.2)), Vector((0.08 * s, 0.4, 0.92)), 0.03, "metal", sides=6)   # pipes into the boiler
        sheet(0.3 * s, 0.68 * s, 0.31, 0.3, 1.02, "mail", sag=0.05, cols=5, rows=3)       # chain curtains under the pauldrons
    # detail pass (2026-11-10): a pressure gauge on a pipe over the boiler, a valve wheel on its other side
    GAUGE = Vector((0.15, 0.40, 1.33))
    bar(Vector((0.1, 0.37, 1.24)), GAUGE - Vector((0, 0.01, 0.03)), 0.014, "metal", sides=5)
    cyl(GAUGE, 0.045, 0.03, "brass", n=10, axis=Vector((0, 1, 0)))
    VALVE = Vector((-0.15, 0.42, 1.3))
    bar(Vector((-0.1, 0.37, 1.24)), VALVE, 0.012, "metal", sides=5)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.04, minor_radius=0.007, major_segments=8, minor_segments=3, location=tuple(VALVE + Vector((0, 0.01, 0))))
    o = bpy.context.object; o.rotation_euler = (math.pi / 2, 0, 0); add(o, "iron")
    # --- Weapon: the bonebreaker mace, its haft through the right fist, its flanged head at the ground
    module("Weapon")
    fist = Vector((-0.58, -0.12, 0.43)); tip = Vector((-0.8, -0.6, 0.07)); d = (tip - fist).normalized()
    # (2026-11-12, dynamic) a lumbering stride, as a warp of the finished walker (its hull and painting are laid out
    # square): the left leg sheared forward and the right back from the hips down, feet flat; the hull above leaning
    # into the step and turned to its left; the mace and the wheel turn whole with the hull
    global WARP
    def walk(name, q):
        q = q.copy(); w = 1.0
        if not name.startswith("Weapon"):
            w = sstep((q.z - 0.6) / 0.25)
            q.y += (-0.17 if q.x > 0 else 0.13) * sstep((abs(q.x) - 0.02) / 0.14) * sstep((0.66 - q.z) / 0.5)
        c = Vector((0, 0, 0.7))
        if name == "Weapon": q.z += 0.14   # the mace's flanged head rests on the ground, not under it (it held the feet off the ground)
        return Matrix.Rotation(math.radians(12) * w, 3, 'Z') @ (Matrix.Rotation(math.radians(6) * w, 3, 'X') @ (q - c)) + c
    WARP = walk
    bar(fist - d * 0.22, tip, 0.026, "wood", sides=6)
    sphere(tuple(fist - d * 0.24), 0.04, "iron", seg=6, rings=4)                          # the pommel
    head_ = tip + d * 0.07
    sphere(tuple(head_), 0.075, "gore", seg=8, rings=6)
    side = d.cross(Vector((0, 0, 1))).normalized(); up_ = side.cross(d).normalized()
    for k in range(6):                                                                    # the flanges
        ang = k * math.pi / 3; v_ = side * math.cos(ang) + up_ * math.sin(ang)
        o = cone(head_ + v_ * 0.085, 0.055, 0.0, 0.12, "gore", n=4, axis=v_)
        cone(head_ + v_ * 0.06 + d * 0.06, 0.03, 0.0, 0.07, "gore", n=4, axis=(v_ + d).normalized())   # a second row
    cone(head_ + d * 0.1, 0.03, 0.0, 0.09, "gore", n=4, axis=d)
    # --- Weapon2: the Catherine wheel on the left forearm, a martyr bound across its outer face
    module("Weapon2")
    wc = Vector((0.8, -0.36, 0.62)); R = 0.43
    ax_ = Vector((math.cos(math.radians(-45)), math.sin(math.radians(-45)), 0)); hz = ax_.cross(Vector((0, 0, 1)))
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=0.05, major_segments=16, minor_segments=6, location=tuple(wc))
    o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(ax_)
    o.scale = (1, 1, 1.6); add(o, "wood")
    def onwheel(a_, r_, out=0.0):   # a point on the wheel at angle a_ (0 = towards the front), radius r_, out along its axle
        return wc + ax_ * out + hz * math.cos(a_) * r_ + Vector((0, 0, math.sin(a_) * r_))
    bar(Vector((0.62, -0.28, 0.68)), wc - ax_ * 0.05, 0.05, "metal", sides=6)            # the mount from the vambrace
    cyl(wc + ax_ * 0.0, 0.07, 0.16, "iron", n=8, axis=ax_)                                # the hub
    for k in range(6):
        a_ = k * math.pi / 3 + math.pi / 6
        bar(onwheel(a_, 0.06), onwheel(a_, R - 0.03), 0.022, "wood", sides=4)             # spokes
    for k in range(8):
        a_ = k * math.pi / 4
        bar(onwheel(a_, R, -0.065), onwheel(a_, R, 0.065), 0.055, "iron", sides=4)        # iron band clamps
        v_ = (onwheel(a_, 1) - wc).normalized()
        if k % 2: cone(onwheel(a_, R + 0.1), 0.035, 0.0, 0.14, "iron", n=4, axis=v_)       # spikes outward
    # The martyr (owner, 2026-11-03: "make the body on the wheel look better"): a gaunt MakeHuman body posed spread-eagled,
    # with the plain mannequin head (no face) and bound fists, built standing in its own space, then scaled onto the
    # wheel's outer face. A loincloth; ropes at the wrists, ankles and chest, and from each wrist and ankle to the rim.
    n0 = len(MODULES["Weapon2"])
    hand_ = {"L": P(0.6, 0.0, 1.72), "R": P(-0.6, 0.0, 1.72)}; elbow_ = {"L": P(0.42, 0.0, 1.6), "R": P(-0.42, 0.0, 1.6)}
    ankle_ = {"L": P(0.46, 0.0, 0.16), "R": P(-0.46, 0.0, 0.16)}
    def spread(r):
        for s_, x in (("L", 1), ("R", -1)):
            human.reach(r, s_, elbow_[s_], hand_[s_])
            for b in ("upperleg01", "upperleg02"): human.aim(r, f"{b}.{s_}", P(0.3 * x, 0.0, 0.55))
            for b in ("lowerleg01", "lowerleg02"): human.aim(r, f"{b}.{s_}", ankle_[s_])
            human.aim(r, f"foot.{s_}", ankle_[s_] + Vector((0.05 * x, -0.12, -0.06)))
    hands_, _, _ = human_body(spread, coat=False, head="mannequin", mitts="flesh", shape="male-young-averagemuscle-minweight",
                              dress={"foot": "flesh", "shin": "flesh", "thigh": "flesh", "torso": "flesh", "hand": "flesh"})
    MODULES["Weapon2"].append(MODULES["Body"].pop())                                  # the martyr's body belongs to the wheel
    cloth_cone(0, 0, 1.03, 0.77, 0.16, 0.2, "rags", sy=0.72, ragged=0.05, rnd=__import__("random").Random(1925), tris=90, thick=0.02, rows=5)   # loincloth
    for z, r in ((1.32, 0.17), (1.12, 0.15)):                                            # ropes round chest and belly
        bpy.ops.mesh.primitive_torus_add(major_radius=r, minor_radius=0.022, major_segments=10, minor_segments=3, location=(0, 0.0, z))
        o = bpy.context.object; o.scale = (1, 0.85, 1); add(o, "rope")
    knots = []
    def bind(at, d_, r):   # a rope wrapped round a limb at `at`, the limb running along d_
        bpy.ops.mesh.primitive_torus_add(major_radius=r, minor_radius=0.02, major_segments=8, minor_segments=4, location=tuple(at))
        o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d_); add(o, "rope")
    for s_, x in (("L", 1), ("R", -1)):
        el, an = elbow_[s_] + Vector((0, 0, FLOOR)), ankle_[s_] + Vector((0, 0, FLOOR))
        sh, kn = Vector((0.19 * x, 0, 1.45)), Vector((0.26 * x, 0, 0.56))
        bind(hands_[s_], hands_[s_] - el, 0.036); knots.append(hands_[s_])                  # wrists, tied off to the rim
        bind(an, an - kn, 0.04); knots.append(an)                                       # ankles, tied off to the rim
        bind((sh + el) / 2, el - sh, 0.046)                                              # upper arms
        bind(Vector((0.13 * x, 0, 0.74)), kn - Vector((0.1 * x, 0, 0.92)), 0.068)        # thighs
        bind((kn + an) / 2, an - kn, 0.046)                                               # shins
    # onto the wheel: centred, front turned out along the axle, 0.44 of its size
    k_ = 0.44; cen = Vector((0, 0, 0.98))
    Mw = Matrix.Translation(wc + ax_ * 0.09) @ Matrix.Rotation(math.radians(45), 4, 'Z') @ Matrix.Scale(k_, 4) @ Matrix.Translation(-cen)
    for o in MODULES["Weapon2"][n0:]:
        o.matrix_world = Mw @ o.matrix_world
    for at in knots:                                                                      # each binding tied off to the rim
        w_ = Mw @ at; rim = wc + ((w_ - wc) - ax_ * (w_ - wc).dot(ax_)).normalized() * (R - 0.02) + ax_ * 0.03
        bar(w_, rim, 0.011, "rope", sides=4)
    Mwi = Mw.inverted()
    module("Body")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(hull="524739", hulld="332c23", hulll="766856", mail="3a3c40", maill="5c5e64",
                    flesh="9c7a6a", fleshd="6a4e44", fleshl="b8968a", pale="c8bcaa", paled="8a7e6e", gore="4a3a32",
                    rags="6a5c46", ragsd="463c2e", ragsl="84745a")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def mail(p, n, ao):
        return C["ink"] if (p.z * 160) % 1.0 < 0.3 and ((p.x + p.y) * 80 + (p.z * 160 // 1) * 0.5) % 1.0 < 0.4 else lit(C["maill"] if n.dot(PSX_LIGHT) > 0.4 else C["mail"], n, ao, metal=True, p=p)
    def in_box(p):   # the hull or stone box p lies on: (local point, half size), or None
        best = None
        for c_, Ri, h in BOXES:
            q = Ri @ (p - c_); f = max(abs(q.x) - h.x, abs(q.y) - h.y, abs(q.z) - h.z)
            if f < 0.012 and (best is None or f < best[0]): best = (f, q, h)
        return best and (best[1], best[2])
    def face_frame(q, h):   # on the box's face: its two in-face coordinates (a along, b across) and the distance to its nearest edge
        k = max(range(3), key=lambda i: abs(q[i]) / h[i])
        i, j = [a for a in range(3) if a != k]
        return k, q[i], q[j], min(h[i] - abs(q[i]), h[j] - abs(q[j])), i, j
    def hull(p, n, ao):   # the hull's plates: worn light edges, an ink seam inside them, rivet rows, rust streaks, grime, blood
        x, y, z = p
        bq = in_box(p)
        c = C["hulll"] if n.dot(PSX_LIGHT) > 0.7 else C["hull"]
        if bq is not None:
            q, h = bq; k, a, b, e, i, j = face_frame(q, h)
            if max(abs(n.x), abs(n.y), abs(n.z)) < 0.86: return lit(C["hulll"], n, ao, metal=True, p=p)        # a worn, bevelled edge
            if e < 0.008: return C["ink"]
            if min(h[i], h[j]) > 0.06:
                ea, eb = h[i] - abs(a), h[j] - abs(b)
                for ed, al in ((ea, b), (eb, a)):   # a rivet row 0.028 in from each edge
                    if abs(ed - 0.028) < 0.012:
                        rc = round(al / 0.055) * 0.055; dd = math.hypot(ed - 0.028, al - rc)
                        if dd < 0.008: return C["hulll"] if al - rc < 0.002 else C["hull"]   # light on one side
                        if dd < 0.012: return C["ink"]
                if max(h[i], h[j]) > 0.14:   # a panel seam across the larger plates
                    big, other = (a, h[i]) if h[i] > h[j] else (b, h[j])
                    if abs(big) < 0.005: return C["ink"]
                    if 0.005 <= big < 0.011: c = C["hulld"]
        if _nz.noise(Vector((x * 30, y * 30, z * 4))) > 0.5: c = c.lerp(C["rust"], 0.6)                    # rust streaks running down
        b_ = psx_blood(C, p, 0.15 * max(0.0, 1 - z / 0.6))
        if b_ is not None and n.z < 0.6: return b_
        return lit(c, n, ao, metal=True, grime=0.5 * max(0.0, 1 - z / 0.5), p=p)
    def emblem(x, z, g=0.0):   # the winged emblem on the breastplate: a disc with a dark cross, a fanned gilt wing each side
        u, v = x - em.x, z - em.z
        r = math.hypot(u, v)
        if r < 0.05 + g: return "cross" if g == 0 and ((abs(u) < 0.009 and abs(v) < 0.042) or (abs(u) < 0.03 and abs(v - 0.01) < 0.008)) else "gilt"
        du = abs(u); th = math.atan2(v, du)
        if du > 0.03 - g and -0.15 - g * 6 < th < 1.05 + g * 6 and r < 0.19 + g - 0.06 * max(0.0, 0.3 - th):   # raised wings
            return "feather" if g == 0 and (math.degrees(th) / 14.0) % 1.0 < 0.14 else "gilt"   # ink between the feathers
        return None
    CHAINS = [-0.3 + i * 0.1 for i in range(7) if abs(-0.3 + i * 0.1) >= 0.06]
    # detail pass (2026-11-10): hard-surface wear on the hull. Dents (a point on a face, its radius), gouges (segments),
    # a litany painted in bone on a band across each pauldron's front, soot round the stacks, oil run from the elbow
    # pistons, mud up the legs, a tally scratched on the left greave
    DENTS = [(Vector((0.17, -0.36, 1.27)), 0.026), (Vector((-0.19, -0.35, 1.12)), 0.02), (Vector((0.55, -0.3, 1.31)), 0.024),
             (Vector((-0.46, -0.3, 1.14)), 0.022), (Vector((-0.72, 0.12, 1.12)), 0.026), (Vector((0.72, -0.13, 1.33)), 0.02),
             (Vector((-0.27, -0.22, 0.88)), 0.02), (Vector((0.26, -0.17, 0.33)), 0.018)]
    GOUGES = [(Vector((-0.12, -0.36, 1.31)), Vector((0.04, -0.37, 1.22))), (Vector((0.42, -0.3, 1.18)), Vector((0.6, -0.3, 1.1))),
              (Vector((-0.72, -0.16, 1.35)), Vector((-0.72, 0.02, 1.3))), (Vector((0.31, -0.22, 0.9)), Vector((0.2, -0.22, 0.83))),
              (Vector((-0.35, -0.3, 1.36)), Vector((-0.6, -0.3, 1.3)))]
    def wear(p, n, ao):
        x, y, z = p; s_ = n.dot(PSX_LIGHT)
        for c_, r in DENTS:
            q = p - c_
            if q.length < r:
                t_ = q - n * q.dot(n); up_ = Vector((0, 0, 1)) - n * n.z; lu = t_.dot(up_.normalized()) if up_.length > 0.1 else t_.y
                if q.length > r * 0.62: return C["hulll"] if lu > 0 else C["ink"]   # the lit rim above, the shadowed one under
                if q.length < r * 0.2: return C["hulll"]                           # a bright pit
                return lit(C["hulld"], n, ao, metal=True, p=p)
        for a_, b_ in GOUGES:
            dd, t_ = segd(p, a_, b_)
            if dd < 0.009 and abs((p - a_).dot(n)) < 0.03:
                if dd < 0.0035: return C["hulll"] if 0.05 < t_ < 0.95 else C["hull"]
                if (p - (a_ + (b_ - a_) * t_)).z < 0: return C["ink"]
        if y < -0.29 and 0.37 < abs(x) < 0.63 and abs(z - 1.31) < 0.036 and n.y < -0.8:   # the litany band on each pauldron front
            u_ = abs(x) - 0.5
            if abs(z - 1.31) > 0.03 or abs(u_) > 0.124: return C["ink"]
            cu = ((u_ + 0.11) / 0.044) % 1.0 - 0.5; cz = z - 1.31   # a row of small crosses (glyphs read as blots at this size)
            if abs(u_) < 0.11 and ((abs(cu) < 0.1 and abs(cz) < 0.02) or (abs(cu) < 0.3 and abs(cz - 0.006) < 0.0045)): return C["ink"]
            return lit(C["bone"] if s_ > 0.3 else C["boned"], n, ao, grime=0.3, p=p)
        for sx in (-1, 1):   # soot round each stack's foot and a streak down the hull's back below it
            dq = math.hypot(x - 0.3 * sx, y - 0.2)
            if z > 1.28 and dq < 0.13 and _nz.noise(p * 18) > -0.4 + dq * 4: return lit(C["irond"].lerp(C["hulld"], 0.4), n, ao, p=p)
            if y > 0.29 and abs(x - 0.3 * sx) < 0.05 - (1.34 - z) * 0.12 and z > 1.0: return lit(C["hulld"].lerp(C["ink"], 0.4), n, ao, p=p)
        for sx, yc_ in ((-1, -0.18), (1, -0.36)):   # oil run down from each elbow piston
            if abs(x - 0.6 * sx) < 0.012 and y < yc_ + 0.02 and 0.5 < z < 0.74 and z > 0.72 - 0.22 * (0.5 + 0.5 * _nz.noise(Vector((sx * 3, 0, 0)))):
                return C["dark"] if abs(x - 0.6 * sx) < 0.006 else lit(C["hulld"], n, ao, p=p)
        if x > 0.3 and n.x > 0.8 and 0.22 < z < 0.31 and -0.12 < y < 0.0:   # the tally scratched on the left greave
            for k in range(4):
                if abs(y - (-0.1 + 0.022 * k)) < 0.004: return C["hulll"]
            if abs((z - 0.265) - (y + 0.065) * 0.9) < 0.004 and -0.11 < y < -0.02: return C["hulll"]
        if z < 0.46 and abs(abs(x) - 0.24) < 0.15 and _nz.noise(p * 10 + Vector((1, 2, 3))) > 0.42 - (0.46 - z) * 1.6:   # mud up the legs
            return lit(C["mud"] if _nz.noise(p * 30) > -0.35 else C["hulld"].lerp(C["mud"], 0.5), n, ao, p=p)
        return None
    def parts(base, p, n, ao):   # the new solid parts painted (None: not one of these)
        x, y, z = p; s_ = n.dot(PSX_LIGHT)
        if base == "iron" and abs(x) > 0.69 and 1.05 < z < 1.37 and abs(y) < 0.13:   # the bolted pauldron crosses
            q = Vector((0, y, z - 1.21))
            if any(math.hypot(y - by, z - bz) < 0.01 for by, bz in ((0, 1.31), (0, 1.11), (0.085, 1.25), (-0.085, 1.25))): return C["ironl"] if z > 1.0 and s_ > 0 else C["metal"]
            if abs(n.x) < 0.8: return C["ironl"]                                                       # worn bright edges
            if _nz.noise(p * 40) > 0.4: return lit(C["rust"], n, ao, p=p)
            return lit(C["iron"], n, ao, metal=True, p=p)
        if base == "bone" and CANDLES and min((p - c_).length for c_, _ in CANDLES) < 0.12:   # the candles: pale wax, drips, a dark wick end
            c_, h_ = min(CANDLES, key=lambda c: (p - c[0]).length)
            if z > c_.z + h_ - 0.006: return C["bonel"]
            if (math.atan2(p.y - c_.y, p.x - c_.x) * 5 / math.pi) % 2.0 < 0.5 and z > c_.z + h_ * 0.5: return C["bonel"]   # wax runs
            return lit(C["bone"] if s_ > 0 else C["boned"], n, ao, p=p)
        if base == "iron" and LANTERNS and min((p - l_).length for l_ in LANTERNS) < 0.075:   # the lanterns: glowing horn windows in an iron frame
            l_ = min(LANTERNS, key=lambda l: (p - l).length); q = p - l_
            if q.z > 0.038: return lit(C["ironl"] if s_ > 0.3 else C["iron"], n, ao, metal=True, p=p)
            if abs(n.z) < 0.5:
                a_ = q.x if abs(n.y) > abs(n.x) else q.y
                if abs(a_) < 0.02 and abs(q.z) < 0.028: return C["glow"] if abs(a_) < 0.012 and abs(q.z) < 0.02 and abs(a_) > 0.003 else C["glow"].lerp(C["dark"], 0.55)
            return C["ink"] if abs(q.z) > 0.036 else lit(C["iron"], n, ao, metal=True, p=p)
        if base == "brass" and (p - GAUGE).length < 0.06:   # the gauge: a pale dial, ticks, a needle in the red
            q = p - GAUGE
            if n.y > 0.6:
                r = math.hypot(q.x, q.z)
                if r > 0.036: return C["brassl"] if q.z > 0 else C["brass"]
                if r < 0.005: return C["ink"]
                ang = math.atan2(q.z, q.x)
                if abs(ang - 0.5) < 0.12 and r < 0.03: return C["ink"]
                if r > 0.028 and (ang * 12 / (2 * math.pi)) % 1.0 < 0.25: return C["ink"]
                if r > 0.024 and -0.6 < ang < 0.2: return C["charge"]
                return C["parchment"]
            return lit(C["brassl"] if s_ > 0.4 else C["brass"], n, ao, metal=True, p=p)
        return None
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z
        r_ = parts(base, p, n, ao)
        if r_ is not None: return r_
        if base == "hull":
            if y < -0.3 and 1.0 < z < 1.36:   # the winged emblem
                e_ = emblem(x, z)
                if e_ in ("cross", "feather"): return C["ink"]
                if e_ == "gilt": return lit(C["giltl"] if n.dot(PSX_LIGHT) > 0.3 else C["gilt"], n, ao, metal=True, p=p)
                if emblem(x, z, 0.005): return C["ink"]
            if y < -0.3 and abs(x) < 0.185 and abs(z - 1.0) < 0.02:   # the anchorite's dark slit, across the faceplate's top
                return C["ink"] if abs(z - 1.0) > 0.014 or abs(x) > 0.178 else (C["glow"].lerp(C["dark"], 0.7) if abs(x) < 0.03 else C["dark"])
            if z < 0.42 and abs(abs(x) - 0.24) < 0.15:   # the greaves' iron bands
                for bz in (0.2, 0.32):
                    if abs(z - bz) < 0.02: return C["ink"] if abs(z - bz) > 0.014 else lit(C["ironl"] if n.dot(PSX_LIGHT) > 0.4 else C["iron"], n, ao, metal=True, p=p)
            if abs(x + 0.58) < 0.13 and 0.48 < z < 0.73:   # the right vambrace's ribs
                for bz in (0.53, 0.67):
                    if abs(z - bz) < 0.017: return C["ink"] if abs(z - bz) > 0.012 else lit(C["iron"], n, ao, metal=True, p=p)
            if abs(x - 0.62) < 0.13 and 0.56 < z < 0.8 and y < -0.04:   # the left vambrace's ribs
                for by in (-0.28, -0.14):
                    if abs(y - by) < 0.017: return C["ink"] if abs(y - by) > 0.012 else lit(C["iron"], n, ao, metal=True, p=p)
            if abs(x) > 0.66 and 1.0 < z < 1.44 and abs(z - 1.22) < 0.032:   # the pauldrons' iron rims, riveted
                if abs(z - 1.22) > 0.026: return C["ink"]
                if (y * 18) % 1.0 < 0.22 and abs(z - 1.22) < 0.01: return C["brassl"]
                return lit(C["ironl"] if n.dot(PSX_LIGHT) > 0.4 else C["iron"], n, ao, metal=True, p=p)
            w_ = wear(p, n, ao)
            if w_ is not None: return w_
            return hull(p, n, ao)
        if base == "stone":
            for c_, n_, t_ in gables:   # the gables' rose slits
                q = p - c_
                if abs(q.dot(n_)) < 0.035 and q.z > -0.01:
                    a, v = q.dot(t_), q.z - 0.065; r = math.hypot(a, v)
                    if r < 0.04 and q.dot(n_) > -0.005:
                        if r > 0.034: return C["ink"]
                        if r < 0.03 and (abs(a) < 0.005 or abs(v) < 0.005 or r < 0.008): return lit(C["stone"], n, ao, p=p)
                        return C["dark"] if r > 0.012 else C["glow"]
                    break
            if abs(x) < 0.175 and abs(y - 0.02) < 0.175 and 1.36 < z < 1.62:   # the block: three pointed arched windows each side
                q = Vector((x, y - 0.02, 0)); k = 0 if abs(q.x) > abs(q.y) else 1
                a = q.y if k == 0 else q.x
                for off in (-0.09, 0.0, 0.09):
                    da = abs(a - off); top = 1.55 + max(0.0, 0.025 - da) * 1.6
                    if da < 0.026 and 1.4 < z < top + 0.006:
                        if da > 0.02 or z < 1.406 or z > top: return C["ink"]
                        return C["glow"].lerp(C["dark"], 0.5) if z < 1.43 and da < 0.01 else C["dark"]
            if y < -0.3 and z < 0.86:   # the grave-slab plaques: an iron cross, worn lettering
                for sx in (-1, 1):
                    u = x - 0.21 * sx
                    if abs(u) < 0.13:
                        if (abs(u) < 0.02 and abs(z - 0.5) < 0.13) or (abs(u) < 0.07 and abs(z - 0.56) < 0.02): return lit(C["ironl"] if n.dot(PSX_LIGHT) > 0.3 else C["iron"], n, ao, metal=True, p=p)
                        if (abs(u) < 0.028 and abs(z - 0.5) < 0.138) or (abs(u) < 0.078 and abs(z - 0.56) < 0.028): return C["ink"]
                        if abs(u) < 0.08 and 0.33 < z < 0.37 and (u * 90) % 1.0 < 0.5: return C["stoned"]
                        return lit(C["stonel"] if n.dot(PSX_LIGHT) > 0.6 else C["stone"], n, ao, grime=0.25, p=p)   # a plain slab, no courses
            mz = (z * 20) % 1.0; row = int(z * 20)   # masonry courses, staggered joints
            if mz < 0.12 and abs(n.z) < 0.7: return lit(C["stoned"], n, ao, p=p)
            if abs(n.z) < 0.7 and ((x + y) * 12 + row * 0.5) % 1.0 < 0.06: return lit(C["stoned"], n, ao, p=p)
            return lit(C["stonel"] if n.dot(PSX_LIGHT) > 0.6 else C["stone"], n, ao, grime=0.25, p=p)
        if base == "rust":   # the spire: iron bands, ink ribs between its faces, rust streaks
            for bz, r in ((1.8, 0.12), (1.98, 0.084)):
                if abs(z - bz) < 0.016: return C["ink"] if abs(z - bz) > 0.011 else lit(C["ironl"] if n.dot(PSX_LIGHT) > 0.3 else C["iron"], n, ao, metal=True, p=p)
            ang = math.atan2(y - 0.02, x) - math.pi / 8
            if (ang * 12 / (2 * math.pi)) % 1.0 < 0.08: return C["ink"]
            c = C["rustl"] if n.dot(PSX_LIGHT) > 0.5 else (C["rust"] if _nz.noise(Vector((x * 40, y * 40, z * 4))) < 0.3 else C["rustd"])
            return lit(c, n, ao, metal=True, p=p)
        if base == "mail":
            if y < -0.2 and 0.5 < z < 0.9:   # chain strands hung under the faceplate
                for i, cx_ in enumerate(CHAINS):
                    zz = z + (0.035 if i % 2 else 0.0)
                    if abs(x - cx_) < 0.016 and zz > 0.5:
                        lk = (zz * 14) % 1.0
                        if abs(x - cx_) > 0.011 or lk < 0.15: return C["ink"]
                        return lit(C["ironl"] if lk > 0.6 else C["iron"], n, ao, metal=True, p=p)
            if y > 0.25 and z > 0.4:   # parchment tags on the chain curtains
                for zt in (0.7, 0.55):
                    u = abs(x) - 0.5
                    if abs(u) < 0.034 and abs(z - zt) < 0.044:
                        if abs(u) > 0.028 or abs(z - zt) > 0.038: return C["ink"]
                        if math.hypot(u, z - zt - 0.02) < 0.01: return C["blood"]
                        if (z * 120) % 1.0 < 0.3 and abs(u) < 0.02: return C["ink"]
                        return lit(C["parchment"], n, ao, p=p)
            if y > 0.25 and 0.29 < abs(x) < 0.69:   # detail pass (2026-11-10): the curtains as hanging strands of links, dark between
                k_ = round((abs(x) - 0.3) / 0.054); cx_ = 0.3 + k_ * 0.054; du = abs(abs(x) - cx_)
                if du < 0.016:
                    lk = ((z + (0.03 if k_ % 2 else 0.0)) * 16) % 1.0
                    if du > 0.012 or lk < 0.14: return C["ink"]
                    if lk < 0.55: return C["ink"] if du < 0.004 else lit(C["maill"] if n.dot(PSX_LIGHT) > 0.2 else C["mail"], n, ao, metal=True, p=p)   # a ring, face on
                    return lit(C["maill"] if du < 0.005 else C["mail"], n, ao, metal=True, p=p)                # a ring, edge on
                return C["dark"] if du > 0.022 else lit(C["mail"].lerp(C["dark"], 0.6), n, ao, p=p)
            return mail(p, n, ao)
        if base == "iron" and abs(y - 0.43) < 0.012 and math.hypot(x, z - 1.05) < 0.23:   # the boiler's back: a riveted hatch, its wheel
            r = math.hypot(x, z - 1.05)
            if abs(r - 0.12) < 0.008: return C["ink"]
            if abs(r - 0.2) < 0.01 and (math.atan2(z - 1.05, x) * 16 / (2 * math.pi)) % 1.0 < 0.35: return C["brassl"]
            if r < 0.12:
                if abs(z - 1.05) < 0.01 and abs(x) < 0.1: return C["brassl"] if abs(z - 1.05) < 0.006 else C["ink"]
                return lit(C["metall"] if n.dot(PSX_LIGHT) > 0.3 else C["metal"], n, ao, metal=True, p=p)
        if base == "metal" and n.z > 0.8 and abs(abs(x) - 0.3) < 0.08 and z > 1.68:   # the stacks' sooty mouths
            return C["ink"] if math.hypot(abs(x) - 0.3, y - 0.2) < 0.05 else lit(C["irond"], n, ao, p=p)
        if base == "wood" and segd(p, fist - d * 0.22, tip)[0] < 0.04:   # the mace's haft: a leather grip, iron bands
            t = (p - fist).dot(d)
            if -0.14 < t < 0.12: return C["ink"] if (t * 80) % 1.0 < 0.2 else lit(C["leather"], n, ao, p=p)
            L = (tip - fist).length
            for tb in (0.25, 0.55):
                if abs(t - L * tb) < 0.022: return C["ink"] if abs(t - L * tb) > 0.017 else lit(C["iron"], n, ao, metal=True, p=p)
            g = _nz.noise((p - d * t) * 60 + d * (t * 3))
            return lit(C["woodd"] if g > 0.35 else (C["woodl"] if n.dot(PSX_LIGHT) > 0.5 else C["wood"]), n, ao, p=p)
        if base == "gore":   # the mace's head: dark iron caked in blood
            b_ = psx_blood(C, p, 0.35)
            if b_ is not None: return b_
            return lit(C["ironl"] if n.dot(PSX_LIGHT) > 0.7 else C["gore"], n, ao, metal=True, p=p)
        if base == "pale":   # the plucked dove: goose-pimpled pale skin, blood at the neck
            if z < 0.66 or psx_blood(C, p, 0.1) is not None: return C["blood"]
            return lit(C["pale"] if n.dot(PSX_LIGHT) > 0.0 else C["paled"], n, ao, p=p) if (p.x * 300 + p.z * 300) % 1.0 > 0.15 else C["paled"]
        if base == "brass" and abs(x) < 0.06 and abs(y + 0.4) < 0.06 and z < 0.58:   # the bell: an ink lip, a dark mouth
            if n.z < -0.5: return C["dark"]
            if z < 0.5: return C["ink"]
        if base == "mannequin":   # the martyr's blank head: smooth pale plaster
            return lit(C["mannequin"] if n.dot(PSX_LIGHT) > 0.0 else C["mannequind"], n, ao, p=p)
        if base == "flesh":   # the martyr: gaunt skin in hard bands, ribs, lash wounds and blood
            q = Mwi @ p   # in the martyr's own standing frame
            c = C["fleshl"] if n.dot(PSX_LIGHT) > 0.62 else (C["flesh"] if n.dot(PSX_LIGHT) > -0.1 else C["fleshd"])
            if 1.12 < q.z < 1.36 and q.y < 0 and abs(q.x) > 0.03 and (q.z * 28) % 1.0 < 0.18: c = C["fleshd"]   # the ribs
            if (math.sin((q.x * 0.7 + q.z) * 60 + _nz.noise(q * 6) * 2) > 0.94 and _nz.noise(q * 4) > -0.2): return C["blood"]
            b_ = psx_blood(C, q, 0.15)
            if b_ is not None: return b_
            return lit(c, n, ao, p=p)
        if base == "rags":
            q = Mwi @ p; f = (math.atan2(q.x, -q.y) * 6 + _nz.noise(q * 10)) % 1.0
            b_ = psx_blood(C, q, 0.2)
            if b_ is not None: return b_
            return lit(C["ragsd"] if f < 0.2 else C["rags"], n, ao, p=p)
        return psx_kit(C, base, p, n, ao) or lit(C["metal"], n, ao, p=p)
    PAINT = paint
    # Ragdoll (2026-11-25, the owner: "give everything a skeleton"): the walker's own joints on its hull, not the martyr's
    # (human_body set RIG_PTS from the martyr on its wheel): sabatons, knees, thighs, hips, the collar under the
    # tabernacle, the pauldrons, the elbow pistons and the fists; the head runs up the spire (rig_figure finds its top).
    RIG_PTS.clear()
    for s_, x in (("L", 1), ("R", -1)):
        RIG_PTS[f"upperleg01.{s_}"] = Vector((0.24 * x, 0.0, 0.62))
        RIG_PTS[f"lowerleg01.{s_}"] = Vector((0.24 * x, -0.03, 0.40))
        RIG_PTS[f"foot.{s_}"] = Vector((0.24 * x, -0.05, 0.07))
        RIG_PTS[f"upperarm01.{s_}"] = Vector((0.5 * x, 0.0, 1.15))
        RIG_PTS[f"lowerarm01.{s_}"] = Vector((0.58 * x, -0.02, 0.78))
    RIG_PTS["wrist.R"] = Vector((-0.58, -0.1, 0.45))      # the right fist, round the mace
    RIG_PTS["wrist.L"] = Vector((0.62, -0.34, 0.68))      # the left forearm held out with the wheel
    RIG_PTS.update(hips=Vector((0.0, 0.0, 0.72)), neck=Vector((0.0, 0.03, 1.35)), headtop=Vector((0.0, 0.03, 1.36)))

def sanctified_giant():
    # Sanctified Giant (2026-11-03, seventh figure of docs/art-pipeline.md, class C, 40 mm): an original figure on the
    # owner's reference cues, not a copy of the miniature, the art or any paint job. A hulking, stooped brute, bare to the
    # waist, pale and bloodied, iron crosses nailed into both shoulders; his head under a cloth hood with a long iron
    # cross nailed down its front (no face, no head under it: the hood and cross are his capirote and mask); an iron
    # vambrace on the left forearm; a ragged skirt with a rope belt and skulls; an arched reliquary plaque on his back; a
    # long polearm held across the body, a cluster of chains, a bell, spiked balls and skulls hanging from its head.
    # The pose follows the references (owner, 2026-11-03): striding, the left leg forward and the right back on its toes,
    # hunched far forward with the head thrust low between the shoulders, the polearm held high across the body by the
    # right fist at the shoulder and the armoured left fist low at the hip, its chains hanging out at the right.
    # Painted PSX look (2026-11-10, as the Combat Engineer): the smooth bare body painted texel by texel (hard skin
    # bands, lash scars, a stitched wound, blood running from the iron crosses nailed into the shoulders, the riveted
    # vambrace, rag-wrapped fists and ankles), the skirt draped in its own node (Robe: folds, blood, mud, the rope belt
    # and a little grave plaque painted); the hood cross's nails, the skulls' sockets, the plaque's icon, crossed bones and
    # skull, the bells' rims and the blade's edge painted on their solid shapes. Modules: Helmet (hood cross), Robe
    # (skirt), Hip (skulls), Back (plaque), Weapon (polearm and its chains), Accent (the hood). Detail pass (2026-11-10):
    # a penitent's chain wound across the torso, prayer strips with wax seals on the belt, an ankle manacle with a broken
    # chain (Hip) and iron strips on the plaque made solid; chafed skin, a branded cross, a rope on the arm, coherent blood,
    # mud on the shins, the belt's knotted end, sacking patches and a twine seam on the skirt painted.
    global BODY_BUDGET, TEX_SIZES, PAINT; BODY_BUDGET = 1750
    TEX_SIZES = {"Body": 1024, "Robe": 1024, "Back": 512, "Weapon": 512, "Helmet": 512, "Hip": 512}   # class C: a 256 px body
    from mathutils import noise as _nz
    def pose(r):
        human.aim(r, "spine03", P(0, -0.2, 1.34)); human.aim(r, "neck01", P(0, -0.22, 1.62))
        human.aim(r, "upperleg01.L", P(0.13, -0.24, 0.52)); human.aim(r, "upperleg02.L", P(0.13, -0.24, 0.52))
        human.aim(r, "lowerleg01.L", P(0.14, -0.2, 0.08)); human.aim(r, "lowerleg02.L", P(0.14, -0.2, 0.08))
        human.aim(r, "foot.L", P(0.15, -0.36, -0.01))
        human.aim(r, "upperleg01.R", P(-0.12, 0.1, 0.5)); human.aim(r, "upperleg02.R", P(-0.12, 0.1, 0.5))
        human.aim(r, "lowerleg01.R", P(-0.13, 0.32, 0.13)); human.aim(r, "lowerleg02.R", P(-0.13, 0.32, 0.13))
        human.aim(r, "foot.R", P(-0.13, 0.2, -0.02))                                             # up on its toes
        human.reach(r, "R", P(-0.36, -0.14, 1.14), P(-0.22, -0.4, 1.3))
        human.reach(r, "L", P(0.31, -0.1, 0.98), P(0.19, -0.32, 0.88))
    global TWIST, LOOK; TWIST, LOOK = 14, -16
    hands, hp, top = human_body(pose, coat=False, head=None, mitts="brute", shape="male-young-maxmuscle-maxweight", tris=1500,
                                dress={"foot": "brute", "shin": "brute", "thigh": "brute", "torso": "brute", "hand": "brute"})   # bare legs under the skirt
    import random; rnd = random.Random(1923)
    human_ = bpy.data.objects["human"]
    # a giant: the chest, shoulders and arms broadened (across only, so the head and the fists' grip stay put)
    def broad(v):
        return Vector((v.x * (1 + 0.24 * min(1.0, max(0.0, (v.z - 0.95) / 0.4))), v.y, v.z))
    for v in human_.data.vertices: v.co = broad(v.co)
    for o in MODULES["Body"]:
        if o is not human_: o.location = broad(o.location)
    for s_ in ("L", "R"): FISTS[s_] = (broad(FISTS[s_][0]), FISTS[s_][1])
    for k_ in JOINTS: JOINTS[k_] = broad(JOINTS[k_])   # the painted arms follow the broadened ones
    human_.data.update(); bpy.context.view_layer.update()   # moved by hand: refresh before ray casting (the shoulder crosses missed before)
    def hit(origin, d_):
        ok, loc, nrm, _ = human_.ray_cast(Vector(origin), Vector(d_))
        return (loc, nrm) if ok else (None, None)
    skulls = []
    def skull(at, r=0.045, rot=0.0):
        sphere(tuple(at), 1, "bone", (r, r * 1.1, r * 1.05), seg=6, rings=4)
        box(tuple(at + Vector((0, -r * 0.55, -r * 0.85))), (r * 1.1, r * 0.8, r * 0.5), "bone", rot=(0, 0, rot))   # the jaw
        skulls.append((at, r))
    module("Helmet")
    # the hood: a cloth bag over the whole head, falling to the shoulders, in the seat colour; the iron cross nailed down
    # its front where a face would be
    # the bowed neck pitches the head itself to the ground; the hood faces forward, leaning a little, as on the miniature
    # set on the skeleton's own head joint (the top of the neck), not the pitched face
    hup = Vector((0, -0.3, 1)).normalized(); fb = {"ax": Vector((1, 0, 0)), "up": hup, "fwd": Vector((1, 0, 0)).cross(hup)}
    centre = hp + hup * 0.05 + fb["fwd"] * 0.015                                          # low, close on the neck
    # A cloth bag simulated over the head: a cap shaped round a stand-in head (pinned, so it keeps the skull's shape)
    # and a loose skirt below it that falls onto the neck and shoulders. The stand-in head and its collider go after.
    R = 0.112; segs = 20; cap = 9; tail = 5
    side_ = lambda t: fb["ax"] * math.cos(t) + fb["fwd"] * math.sin(t)
    verts, faces, pins = [tuple(centre + hup * R * 1.15)], [], [0]
    for k in range(1, cap + tail + 1):
        if k <= cap:
            ph = math.radians(105) * k / cap; ring_c, ring_r = centre + hup * R * 1.15 * math.cos(ph), R * math.sin(ph)
        else:
            d = 0.045 * (k - cap); ring_c, ring_r = centre + hup * (R * 1.15 * math.cos(math.radians(105)) - d), R * math.sin(math.radians(105)) + 0.5 * d
        for i in range(segs):
            verts.append(tuple(ring_c + side_(2 * math.pi * i / segs) * ring_r))
            if k <= cap - 2: pins.append(len(verts) - 1)
    for i in range(segs): faces.append((0, 1 + i, 1 + (i + 1) % segs))
    for k in range(1, cap + tail):
        for i in range(segs):
            a_, b_ = 1 + (k - 1) * segs + i, 1 + (k - 1) * segs + (i + 1) % segs
            faces.append((a_, b_, b_ + segs, a_ + segs))
    me = bpy.data.meshes.new("hood"); me.from_pydata(verts, [], faces); me.validate()
    hood = bpy.data.objects.new("hood", me); scn.collection.objects.link(hood)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=R * 0.9, location=tuple(centre)); stand = bpy.context.object
    drape(hood, pins, [stand, human_], frames=50, tris=320, thick=0.008); add(hood, "accentcloth")
    bpy.data.objects.remove(stand)
    face = centre + fb["fwd"] * 0.112
    bar(face - fb["up"] * 0.14, face + fb["up"] * 0.22, 0.022, "iron", sides=4)               # the long upright, above the crown
    bar(face + fb["up"] * 0.1 - fb["ax"] * 0.075, face + fb["up"] * 0.1 + fb["ax"] * 0.075, 0.022, "iron", sides=4)   # the crossbar
    nails = [face + fb["up"] * 0.2, face + fb["up"] * 0.1 + fb["ax"] * 0.065, face + fb["up"] * 0.1 - fb["ax"] * 0.065, face - fb["up"] * 0.06]   # nail heads (painted)
    # iron crosses nailed into both shoulders and the left forearm's vambrace are painted on the body
    crosses = []
    for s in (-1, 1):
        ok_, loc, nrm, _ = human_.closest_point_on_mesh(JOINTS["upperarm01." + ("L" if s > 0 else "R")] + Vector((0.12 * s, -0.02, 0.0)))   # the shoulder's outside, clear of the hood
        if not ok_: continue
        up_ = (Vector((0, 0, 1)) - nrm * nrm.z).normalized(); crosses.append((loc, up_, nrm.cross(up_), nrm))
    fl, dl = FISTS["L"]
    module("Robe")
    # the ragged skirt from the waist to the shins (a rope belt and a little grave plaque painted on it); split at the
    # front left, where the striding leg comes out: no cloth in that wedge below the upper thigh
    # Fitted to the body: each ring of the skirt is ray-cast onto the waist and hips from outside, a little proud of
    # them, and never narrower than the ring above (so it hangs over the legs rather than wrapping each one).
    n_, rows = 32, 10
    def slit(a_, z): return math.radians(2) < a_ < math.radians(58) and z < 0.84
    def mid_y(z):
        f_, _ = hit((0, -1.0, z), (0, 1, 0)); k_, _ = hit((0, 1.0, z), (0, -1, 0))
        return (f_.y + k_.y) / 2 if f_ is not None and k_ is not None else 0.0
    yc = mid_y(1.0)
    verts, faces, prev = [], [], [0.0] * n_
    for j in range(rows + 1):
        z = 1.04 - 0.58 * j / rows
        for i in range(n_):
            a_ = 2 * math.pi * i / n_; d_ = Vector((math.sin(a_), -math.cos(a_), 0)); c_ = Vector((0, yc, z))
            loc, _ = hit(c_ + d_ * 1.0, -d_)
            r = ((loc - c_).to_2d().length if loc is not None else 0.18) + (0.014 if j == 0 else 0.04)
            r = max(r, prev[i]); prev[i] = r
            zz = z + (rnd.uniform(0.0, 0.07) if j == rows else 0.0)
            verts.append(tuple(c_ + d_ * r + Vector((0, 0, zz - z))))
    for j in range(rows):
        for i in range(n_):
            a_ = 2 * math.pi * (i + 0.5) / n_; z = 1.04 - 0.58 * (j + 0.5) / rows
            if slit(a_, z): continue
            i2 = (i + 1) % n_; faces.append((j * n_ + i, j * n_ + i2, (j + 1) * n_ + i2, (j + 1) * n_ + i))
    used = sorted({v for f in faces for v in f}); at = {v: k for k, v in enumerate(used)}   # no loose vertices in the split
    me = bpy.data.meshes.new("skirt"); me.from_pydata([verts[v] for v in used], [], [tuple(at[v] for v in f) for f in faces])
    o = bpy.data.objects.new("skirt", me); scn.collection.objects.link(o)
    drape(o, [at[i] for i in range(n_)], [human_], frames=60, tris=420, thick=0.01); add(o, "skirt")
    hem = hem_line(o, 0.0, yc)
    module("Hip")
    skull(Vector((0.12, -0.2, 0.88)), rot=0.2); skull(Vector((-0.17, -0.12, 0.86)), 0.04, rot=-0.4)
    bar(Vector((0.12, -0.18, 0.99)), Vector((0.12, -0.2, 0.93)), 0.006, "rope", sides=3); bar(Vector((-0.17, -0.11, 0.99)), Vector((-0.17, -0.12, 0.9)), 0.006, "rope", sides=3)
    # detail pass (2026-11-10): prayer strips hanging from the rope belt behind the left hip, each with a wax seal; an
    # iron manacle on the right ankle trailing a broken chain
    sk_ = MODULES["Robe"][-1]; STRIPS = []
    for k, a_deg in enumerate((118, 132, 146)):
        a_ = math.radians(a_deg); d_ = Vector((math.sin(a_), -math.cos(a_), 0))
        ok_, at_, *_ = sk_.ray_cast(Vector((0, yc, 0.97)) + d_ * 1.0, -d_)
        at_ = (at_ if ok_ else Vector((0, yc, 0.97)) + d_ * 0.25) + d_ * 0.008
        L_ = 0.14 + 0.03 * (k % 2)
        box(tuple(at_ - Vector((0, 0, L_ / 2))), (0.035, 0.004, L_), "parchment", rot=(0, 0, a_))
        sphere(tuple(at_ + d_ * 0.004 - Vector((0, 0, 0.02))), 0.011, "blood", (1, 0.5, 1), seg=6, rings=3)   # (a wax seal)
        STRIPS.append((at_, d_, L_))
    an_, kn_ = JOINTS["foot.R"], JOINTS["lowerleg01.R"]; shin_ = (kn_ - an_).normalized()
    MAN = an_ + shin_ * 0.06
    bar(MAN - shin_ * 0.018, MAN + shin_ * 0.018, 0.058, "iron", sides=8)
    lk = [MAN + Vector((0.0, 0.04, -0.03)), MAN + Vector((0.01, 0.09, -0.06)), MAN + Vector((-0.01, 0.13, -0.08)), MAN + Vector((0.01, 0.17, -0.09))]
    lk = [Vector((v.x, v.y, max(v.z, 0.012))) for v in lk]
    for a_, b_ in zip(lk, lk[1:]): bar(a_, b_, 0.009, "iron", sides=4)
    # a penitent's chain wound from the right shoulder to the left hip, front and back, lying on the body (ray-cast);
    # links alternately thick and thin, as the polearm's chains
    WOUND = []
    for side_y in (-1, 1):
        pts_ = []
        for k in range(9):
            z_ = 1.5 - 0.5 * k / 8; x_ = -0.2 + (1.5 - z_) * 0.75
            loc, _ = hit((x_, 1.0 * side_y, z_), (0, -side_y, 0))
            if loc is not None: pts_.append(loc + Vector((0, 0.014 * side_y, 0)))
        for j, (a_, b_) in enumerate(zip(pts_, pts_[1:])):
            bar(a_, b_, 0.011 if j % 2 else 0.016, "iron", sides=4); WOUND.append((a_, b_))
    module("Back")
    # the reliquary plaque on the back: an arched slab rising behind the hood (its icon, crossed bones and skull
    # painted); built upright at the origin, then leant with the bowed back (two points of it, ray-cast from behind)
    n0 = len(MODULES["Back"])
    box((0, 0.04, 0.13), (0.3, 0.05, 0.42), "wood")
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.15, depth=0.05, location=(0, 0.04, 0.34))
    o = bpy.context.object; o.rotation_euler = (math.pi / 2, 0, 0); add(o, "wood")
    for sx in (-1, 1): box((0.152 * sx, 0.04, 0.13), (0.016, 0.058, 0.43), "iron")   # iron strips down its sides (detail pass)
    p1, _ = hit((0.0, 1.0, 1.05), (0, -1, 0)); p2, _ = hit((0.0, 1.0, 1.4), (0, -1, 0))
    p1 = p1 or Vector((0, 0.15, 1.05)); p2 = p2 or Vector((0, 0.1, 1.4))
    up_ = (p2 - p1).normalized(); th = math.atan2(-up_.y, up_.z)
    Mp = Matrix.Translation(p1 + (p2 - p1) * 0.45 + Vector((0, 0.05, 0))) @ Matrix.Rotation(th, 4, 'X')   # clear of the hood's collar
    for o in MODULES["Back"][n0:]:
        bpy.context.view_layer.update(); o.matrix_world = Mp @ o.matrix_world
    Mpi = Mp.inverted()
    module("Weapon")
    # the polearm through both fists, its head up and out on the right; a long blade at the top
    fr, _ = FISTS["R"]; u = (fr - fl).normalized(); pole_u = u
    low, top_ = fl - u * 0.3, fr + u * 0.42
    bar(low, top_, 0.022, "wood", sides=6)
    bar(top_ - u * 0.02, top_ + u * 0.06, 0.032, "iron", sides=6)                              # the socket
    side_ = u.cross(Vector((0, -1, 0))).normalized()
    blade = [top_ + u * 0.06 - side_ * 0.03, top_ + u * 0.06 + side_ * 0.03, top_ + u * 0.28]
    me = bpy.data.meshes.new("blade"); me.from_pydata([tuple(v) for v in blade], [], [(0, 1, 2)])
    o = bpy.data.objects.new("blade", me); scn.collection.objects.link(o); o.modifiers.new("sol", "SOLIDIFY").thickness = 0.014; add(o, "blade")
    # the cluster: chains from the polearm's head down to a bell, spiked balls and skulls
    hang = top_ - u * 0.06
    across = u.cross(Vector((0, 0, 1))).normalized()
    bar(hang - across * 0.07, hang + across * 0.07, 0.014, "iron", sides=6)                   # the bar the chains hang from
    ends = [hang + Vector(v) for v in ((-0.01, 0.0, -0.52), (0.05, -0.03, -0.42), (-0.06, -0.02, -0.38), (0.02, 0.05, -0.32),
                                       (-0.04, 0.04, -0.47), (0.03, 0.02, -0.26), (0.06, 0.04, -0.36), (-0.05, -0.05, -0.3))]
    for i, e in enumerate(ends):
        st_ = hang + across * (-0.06 + 0.12 * i / (len(ends) - 1))
        n = 6
        for j in range(n):
            a_, b_ = st_ + (e - st_) * (j / n), st_ + (e - st_) * ((j + 1) / n)
            bar(a_, b_, 0.011 if j % 2 else 0.017, "iron", sides=4)
    bells = []
    for e in ends[6:]:
        bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=0.04, radius2=0.02, depth=0.06, location=tuple(e - Vector((0, 0, 0.03))))
        add(bpy.context.object, "brass"); bells.append((e - Vector((0, 0, 0.06)), 0.04))   # small bells
    b0 = ends[0]
    bpy.ops.mesh.primitive_cone_add(vertices=10, radius1=0.085, radius2=0.04, depth=0.13, location=tuple(b0 - Vector((0, 0, 0.07))))
    add(bpy.context.object, "brass"); bells.append((b0 - Vector((0, 0, 0.135)), 0.085))         # the bell
    sphere(tuple(b0 - Vector((0, 0, 0.005))), 0.042, "brass", seg=8, rings=4)
    for e, r in ((ends[1], 0.04), (ends[2], 0.038), (ends[4], 0.032)):                         # spiked balls
        sphere(tuple(e - Vector((0, 0, r))), r, "iron", seg=6, rings=4)
        for v_ in (Vector((1, 0, 0)), Vector((-1, 0, 0)), Vector((0, 1, 0)), Vector((0, -1, 0)), Vector((0, 0, -1))):
            bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.01, radius2=0.0, depth=0.03, location=tuple(e - Vector((0, 0, r)) + v_ * (r + 0.012)))
            o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(v_); add(o, "iron")
    skull(ends[3] - Vector((0, 0, 0.04)), 0.035); skull(ends[5] - Vector((0, 0, 0.04)), 0.03)
    sphere(tuple(hang - Vector((0, 0, 0.05))), 0.03, "bone", seg=6, rings=4)                  # a bone charm at the top
    module("Body")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(skin="9a7a6c", skind="664a42", skinl="b49484", scar="7a3a30", skirt="434a38", skirtd="272c20",
                    skirtl="5a6248", rag="8a7c60", ragd="5a5040", icon="4a1a12", blade="6e7074", bladel="a0a2a6")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def skin(p, n, ao, grime=0.0):   # pale skin in three hard bands, bruised and dirty
        c = C["skinl"] if n.dot(PSX_LIGHT) > 0.62 else (C["skin"] if n.dot(PSX_LIGHT) > -0.1 else C["skind"])
        if _nz.noise(p * 6 + Vector((3, 1, 2))) > 0.45: c = c.lerp(C["scar"], 0.3)   # bruises
        return lit(c, n, ao, grime=grime, p=p)
    def rag(t, p, n, ao):   # rag wrappings: diagonal turns with ink between
        fr_ = t % 1.0
        return C["ink"] if fr_ < 0.15 else lit(C["ragd"] if fr_ < 0.35 else C["rag"], n, ao, grime=0.3, p=p)
    def skull_paint(p, n, ao):   # a skull's sockets and nose hole (props, not a figure's face)
        for at, r in skulls:
            q = p - at
            if q.length < r * 1.6:
                if q.y < -r * 0.45:
                    for sx in (-1, 1):
                        if math.hypot(q.x - sx * r * 0.38, q.z - r * 0.1) < r * 0.26: return C["ink"]
                    if abs(q.x) < r * 0.1 and -r * 0.45 < q.z < -r * 0.15: return C["ink"]
                    if abs(q.z + r * 0.75) < r * 0.08: return C["ink"]   # the teeth line
                return psx_kit(C, "bone", p, n, ao)
        return None
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z
        if base == "skirt":   # the rope belt, a grave plaque on the right, the skirt's folds, blood and ragged hem
            if z > 0.995:
                return C["roped"] if ((x + y) * 50 + z * 140) % 1.0 < 0.3 else (C["ink"] if z < 1.0 else lit(C["rope"], n, ao, p=p))
            if x > 0.15 and y > 0.0 and abs(y - 0.08) < 0.045 and 0.77 < z < 0.91:
                if abs(y - 0.08) > 0.039 or z < 0.776 or z > 0.904: return C["ink"]
                if (abs(y - 0.08) < 0.005 and 0.8 < z < 0.88) or (abs(y - 0.08) < 0.02 and abs(z - 0.86) < 0.005): return C["ink"]
                return lit(C["stonel"] if n.dot(PSX_LIGHT) > 0.4 else C["stone"], n, ao, p=p)
            # detail pass (2026-11-10): the knotted rope belt's hanging end, two patches of sacking sewn on, a coarse seam
            # down the back stitched with twine, a dark wet band of mud along the hem
            a_ = math.degrees(math.atan2(x, -(y - yc)))
            if -40 < a_ < -22 and z > 0.78:   # the belt's knotted end hanging down the right front
                ca = -31 + (0.995 - z) * 12
                if abs(a_ - ca) < 2.6:
                    if abs(a_ - ca) > 1.8: return C["ink"]
                    if abs(z - 0.93) < 0.018 or z < 0.8: return C["roped"] if (z * 200) % 1.0 < 0.35 else lit(C["rope"], n, ao, p=p)
                    return C["roped"] if ((z * 3 + a_ * 0.05) * 30) % 1.0 < 0.3 else lit(C["rope"], n, ao, p=p)
            for pa, pz, pw, ph in ((-75, 0.72, 9.0, 0.06), (100, 0.62, 10.0, 0.07)):
                du, dv = (a_ - pa) / pw, (z - pz) / ph
                if abs(du) < 1 and abs(dv) < 1:
                    if abs(du) > 0.86 or abs(dv) > 0.84: return C["ink"]
                    if (abs(du) > 0.7 or abs(dv) > 0.68) and ((du + dv) * 6) % 1.0 < 0.5: return C["roped"]
                    return lit(C["rag"].lerp(C["skirt"], 0.4) if ((du * 5 + dv * 5) % 1.0) > 0.2 else C["ragd"], n, ao, p=p)   # sacking weave
            if abs(abs(a_) - 180) < 1.2 and z < 0.98: return C["ink"]
            if abs(abs(a_) - 180) < 3.2 and z < 0.98 and (z * 70) % 1.0 < 0.3: return C["rope"]
            return psx_robe(C, "skirt", p, n, ao, hem, blood=0.45, step=20.0, cy=yc)
        if base == "bone":
            r_ = skull_paint(p, n, ao)
            return r_ if r_ is not None else psx_kit(C, base, p, n, ao)
        if base == "iron" and min((p - q).length for q in nails) < 0.016:   # the hood cross's nail heads
            dd = min((p - q).length for q in nails)
            return C["ink"] if dd > 0.012 else (C["ironl"] if n.dot(PSX_LIGHT) > 0.2 else C["iron"])
        if base == "brass":   # the bells: an ink rim at the mouth, a dark inside
            for b_, r in bells:
                q = p - b_
                if q.length < r * 1.8 and q.z < r * 0.25:
                    if n.z < -0.3: return C["dark"]
                    return C["ink"] if q.z < r * 0.12 else C["brassl"]
            return psx_kit(C, base, p, n, ao)
        if base == "blade":   # a notched steel blade, a bright edge, blood on it
            b = psx_blood(C, p, 0.2)
            if b is not None: return b
            return lit(C["bladel"] if n.dot(PSX_LIGHT) > 0.5 else C["blade"], n, ao, metal=True, p=p)
        if base == "wood" and (Mpi @ p).length < 0.55 and (Mpi @ p).y > -0.02:   # the plaque: an inset icon, crossed bones, a skull, a strap
            q = Mpi @ p; lx, lz = q.x, q.z
            if q.y > 0.06:
                if lz < -0.03: return C["ink"] if abs(lz + 0.03) < 0.005 else lit(C["leather"], n, ao, p=p)
                inner = abs(lx) < 0.12 and (lz < 0.34 or math.hypot(lx, lz - 0.34) < 0.12)
                edge = abs(lx) < 0.128 and (lz < 0.34 or math.hypot(lx, lz - 0.34) < 0.128)
                if inner and lz > -0.0:
                    sk = math.hypot(lx, lz - 0.32)
                    if sk < 0.045:
                        if sk > 0.039 or (q.z < 0.33 and any(math.hypot(lx - sx * 0.016, lz - 0.325) < 0.011 for sx in (-1, 1))): return C["ink"]
                        return C["bonel"] if lx < 0 else C["bone"]
                    for s_ in (-1, 1):
                        dd, t = segd(Vector((lx, lz, 0)), Vector((-0.08 * s_, 0.08, 0)), Vector((0.08 * s_, 0.26, 0)))
                        if dd < 0.016: return C["ink"] if dd > 0.011 or t < 0.02 or t > 0.98 else C["bone"]
                    return C["icon"] if _nz.noise(p * 40) < 0.4 else C["bloodd"]
                if edge and lz > -0.008: return C["ink"]
                if abs(lx) < 0.135 and abs(lz - 0.02) < 0.03 and abs(abs(lx) - 0.1) < 0.012: return C["brassl"]   # nail heads at the foot
            return psx_kit(C, "wood", p, n, ao)
        s_ = n.dot(PSX_LIGHT)
        # detail pass (2026-11-10): the plaque's iron strips, the prayer strips and their seals, the ankle manacle
        if base == "iron" and abs((Mpi @ p).x) > 0.14 and (Mpi @ p).length < 0.5 and abs((Mpi @ p).y - 0.04) < 0.04:
            q = Mpi @ p
            if abs(((q.z + 0.08) / 0.07) % 1.0 - 0.5) < 0.12 and abs(abs(q.x) - 0.152) < 0.004: return C["ironl"] if s_ > 0 else C["ink"]   # rivets
            if abs(abs(q.x) - 0.152) > 0.0065: return C["ink"]
            return lit(C["rust"] if _nz.noise(p * 35) > 0.4 else (C["ironl"] if s_ > 0.5 else C["iron"]), n, ao, metal=True, p=p)
        if base == "parchment":
            at_, d_, L_ = min(STRIPS, key=lambda s: (p - s[0]).length)
            dz = at_.z - p.z
            if dz > L_ - 0.012 and (p.x * 400) % 1.0 < 0.5: return C["parchmentd"]                     # the torn foot
            if 0.035 < dz < L_ - 0.02 and (dz * 120) % 1.0 < 0.3 and _nz.noise(p * 160) > -0.3: return C["ink"]   # lines of prayer
            return lit(C["parchment"] if s_ > -0.2 else C["parchmentd"], n, ao, grime=0.25, p=p)
        if base == "blood" and any((p - s[0]).length < 0.04 for s in STRIPS):   # the wax seals: a stamped cross
            at_ = min(STRIPS, key=lambda s: (p - s[0]).length)[0]; q = p - (at_ - Vector((0, 0, 0.02)))
            if abs(q.z) < 0.002 or abs(q.x + q.y) < 0.002: return C["bloodd"]
            return C["chargel"] if s_ > 0.4 else C["charge"]
        if base == "iron" and (p - MAN).length < 0.09:   # the manacle: a hinge, a bright worn rim, rust
            t_ = (p - MAN).dot(shin_)
            if abs(t_) > 0.014: return C["ironl"] if t_ > 0 else C["ink"]
            if _nz.noise(p * 50) > 0.3: return lit(C["rust"], n, ao, p=p)
            return lit(C["iron"], n, ao, metal=True, p=p)
        if base == "iron" and WOUND and min(segd(p, a_, b_)[0] for a_, b_ in WOUND) < 0.02:   # the wound chain: each link inked at its ends, a bright top
            d_, t_ = min((segd(p, a_, b_) for a_, b_ in WOUND), key=lambda r: r[0])
            if t_ < 0.08 or t_ > 0.92: return C["ink"]
            return lit(C["ironl"] if s_ > 0.45 else (C["iron"] if s_ > -0.2 else C["irond"]), n, ao, metal=True, p=p) if _nz.noise(p * 40) < 0.45 else lit(C["rust"], n, ao, p=p)
        if base == "iron" and min(segd(p, a_, b_)[0] for a_, b_ in zip(lk, lk[1:])) < 0.015:   # its broken chain
            return C["ink"] if ((p - MAN).length * 110) % 1.0 < 0.25 else lit(C["ironl"] if s_ > 0.3 else C["irond"], n, ao, metal=True, p=p)
        if base == "wood" and segd(p, low, top_)[0] < 0.04:   # the polearm: grain along the haft, leather grips at the fists
            if min((p - FISTS[s_][0]).length for s_ in FISTS) < 0.09: return C["ink"] if ((p - low).dot(pole_u) * 90) % 1.0 < 0.2 else lit(C["leather"], n, ao, p=p)
            g = _nz.noise((p - pole_u * (p - low).dot(pole_u)) * 60 + pole_u * ((p - low).dot(pole_u) * 3))
            return lit(C["woodd"] if g > 0.35 else (C["woodl"] if n.dot(PSX_LIGHT) > 0.5 else C["wood"]), n, ao, p=p)
        if base != "brute": return psx_kit(C, base, p, n, ao) or lit(C["metal"], n, ao, p=p)
        # ---- the bare body ----
        for s_, (fc, fd) in FISTS.items():   # rag-wrapped fists
            if (p - fc).length < 0.075:
                along = (p - fc).dot(fd)
                return rag(along * 45 + (p - fc).dot(Vector((0, 0, 1))) * 20, p, n, ao)
        if z < 0.14:   # bare feet, rags round the ankles
            if z > 0.07:   # (detail pass: broad turns, light and dark, an ink line only between whole turns; thin ones broke into spots)
                fr_ = (z * 26 + x * 8) % 1.0
                return C["ink"] if fr_ < 0.22 else lit(C["ragd"] if fr_ < 0.5 else C["rag"], n, ao, grime=0.4, p=p)
            return skin(p, n, ao, grime=0.6)
        for c_, uu, ss, nn in crosses:   # iron crosses nailed into the shoulders, blood running from the nails
            q = p - c_; u, s, w = q.dot(uu), q.dot(ss), q.dot(nn)
            if abs(w) < 0.05:
                def on(g): return (abs(s) < 0.018 + g and -0.1 - g < u < 0.1 + g) or (abs(u - 0.04) < 0.018 + g and abs(s) < 0.065 + g)
                if math.hypot(s, u - 0.04) < 0.013: return C["ink"] if math.hypot(s, u - 0.04) > 0.009 else C["ironl"]
                if on(0.0): return lit(C["ironl"] if n.dot(PSX_LIGHT) > 0.4 else C["iron"], n, ao, metal=True, p=p)
                if on(0.007): return C["ink"]
                if on(0.016): return C["bloodd"]
                for dx in (-0.03, 0.008, 0.035):   # runs of blood down from it
                    if abs(s - dx - 0.004 * math.sin(u * 90)) < 0.007 and -0.25 < u < -0.05 - abs(dx) * 2: return C["blood"]
        side_, along, ad = psx_arm(p); s_ = n.dot(PSX_LIGHT)   # (the fist loop above reuses s_)
        if side_ == "L" and ad < 0.1 and 1.25 < along < 1.85 and z > 0.85:   # the riveted iron vambrace on the left forearm
            for b_ in (1.32, 1.76):
                if abs(along - b_) < 0.05: return C["ink"] if abs(along - b_) > 0.035 else lit(C["metall"] if n.dot(PSX_LIGHT) > 0.4 else C["metal"], n, ao, metal=True, p=p)
            if abs(along - 1.54) < 0.02 and (math.atan2(p.y - JOINTS["wrist.L"].y, p.z - JOINTS["wrist.L"].z) * 3) % 1.0 < 0.35: return C["brassl"]
            return psx_kit(C, "iron", p, n, ao)
        if z > 0.96 and y > 0.0 and not (ad < 0.1 and along > 0.3):   # lash scars across the back
            if (math.sin((x * 0.8 + z) * 70 + _nz.noise(p * 8) * 2) > 0.93 and _nz.noise(p * 5) > -0.1): return C["scar"] if _nz.noise(p * 50) > 0 else C["blood"]
        if y < 0.0 and 1.0 < z < 1.15 and abs(x - 0.03 - (z - 1.0) * 0.4) < 0.006:   # a stitched wound across the belly
            return C["ink"] if (z * 220) % 1.0 < 0.4 else C["scar"]
        if y < 0.0 and 1.0 < z < 1.15 and abs(x - 0.03 - (z - 1.0) * 0.4) < 0.016 and (z * 110) % 1.0 < 0.18: return C["ink"]   # its stitches
        # detail pass (2026-11-10): a penitent's chain wound from the right shoulder to the left hip, front and back,
        # chafing the skin raw; a cross branded on the left breast; a rope bound round the right upper arm; the blood
        # in coherent blots and runs (no single-texel spray); mud caked up the shins
        on_arm = ad < 0.1 and along > 0.25
        if not on_arm and z > 1.0:
            cd = (x + 0.2) - (1.5 - z) * 0.75   # the chain's line, across the torso
            if abs(cd) < 0.04:   # the skin chafed raw under the (solid) chain, a scab line either side
                if abs(cd) > 0.032: return C["scar"]
                return lit(C["skind"].lerp(C["scar"], 0.55), n, ao, p=p) if abs(cd) > 0.018 else lit(C["scar"].lerp(C["bloodd"], 0.4), n, ao, p=p)
        if y < 0 and not on_arm:   # the brand: a cross of scar tissue, a dark burnt rim
            bx, bz = x - 0.13, z - 1.33
            if (abs(bx) < 0.008 and abs(bz) < 0.04) or (abs(bx) < 0.026 and abs(bz - 0.012) < 0.008): return C["scar"].lerp(C["skinl"], 0.35)
            if (abs(bx) < 0.013 and abs(bz) < 0.045) or (abs(bx) < 0.031 and abs(bz - 0.012) < 0.013): return C["bloodd"]
        if side_ == "R" and ad < 0.1 and abs(along - 0.55) < 0.06: return rag(along * 60 + z * 10, p, n, ao)
        if z < 0.3 and _nz.noise(p * Vector((14, 14, 8)) + Vector((2, 7, 1))) > 0.55 - (0.3 - z) * 3.5: return lit(C["mud"], n, ao, p=p)
        dense = 0.05 + 0.25 * max(0.0, 1.2 - z)
        if y < 0.05:
            if _nz.noise(p * 12) > 0.62 - dense: return C["bloodd"] if _nz.noise(p * 30) > 0.35 else C["blood"]
            if _nz.noise(Vector((p.x * 30, p.y * 30, 0))) > 0.62 and _nz.noise(Vector((p.x * 12, p.y * 12, p.z * 3.5))) > 0.45 - dense: return C["blood"]
        return skin(p, n, ao, grime=0.5 * max(0.0, (0.5 - z) / 0.4))
    PAINT = paint

def trim(o, m, lift=0.0, bead=0.0065, studs=True):
    # A pad's rolled rim and rivets in the round (2026-12-22, the owner: "make all shoulder pads look better"): a bead
    # along the plate's open edges and a dome-headed rivet inside every other stretch of it. lift: how far the plate's
    # outer face stands off the mesh (a solidify growing outward).
    from mathutils.bvhtree import BVHTree
    me = o.data; bpy.context.view_layer.update(); mw = o.matrix_world
    vs = [mw @ v.co for v in me.vertices]; uses = {}
    for p_ in me.polygons:
        for k in p_.edge_keys: uses[k] = uses.get(k, 0) + 1
    rim = [k for k, n_ in uses.items() if n_ == 1]
    if not rim: return
    tree = BVHTree.FromPolygons(vs, [list(p_.vertices) for p_ in me.polygons])
    nm = [(mw.to_3x3() @ v.normal).normalized() for v in me.vertices]
    for a_, b_ in rim:
        a, b = vs[a_] + nm[a_] * lift, vs[b_] + nm[b_] * lift; d_ = (b - a).normalized() * (bead * 0.6)
        bar(a - d_, b + d_, bead, m, sides=4)
    if not studs: return
    ring = sorted({i for k in rim for i in k}); mid = sum((vs[i] for i in ring), Vector()) / len(ring); last = []
    for i in ring:
        q = vs[i] + (mid - vs[i]).normalized() * 0.02
        hit = tree.find_nearest(q)[0]
        if hit is None or any((hit - e).length < 0.036 for e in last): continue
        last.append(hit)
        sphere(tuple(hit + nm[i] * (lift + 0.0015)), 0.0065, m, seg=5, rings=3)
def dome_pad(c, rx, ry, top, m, tilt=0.0, low=0.035, sq=0.6):
    # A squarish domed shoulder pad round c (half widths rx, ry, its crown `top` above c, its rim `low` below), rolled
    # rim and rivets (trim). tilt: radians about the y axis.
    n, J = 20, 5; rot = Matrix.Rotation(tilt, 3, 'Y')
    def sp(v, e): return math.copysign(abs(v) ** e, v)
    vs = [tuple(c + rot @ Vector((0, 0, top)))]
    for j in range(1, J + 1):
        t = j / J * math.pi / 2; w = math.sin(t) ** sq; z = -low + (top + low) * max(math.cos(t), 0.0) ** sq
        vs += [tuple(c + rot @ Vector((rx * w * sp(math.cos(2 * math.pi * k / n), sq), ry * w * sp(math.sin(2 * math.pi * k / n), sq), z))) for k in range(n)]
    fs = [(0, 1 + k, 1 + (k + 1) % n) for k in range(n)]
    fs += [(1 + j * n + k, 1 + (j + 1) * n + k, 1 + (j + 1) * n + (k + 1) % n, 1 + j * n + (k + 1) % n) for j in range(J - 1) for k in range(n)]
    me = bpy.data.meshes.new("pad"); me.from_pydata(vs, [], fs); me.update()
    for p_ in me.polygons: p_.use_smooth = True
    o = bpy.data.objects.new("pad", me); scn.collection.objects.link(o); add(o, m); trim(o, m, bead=0.007)
    return o
def psx_shell(c, d, r, L, m, ang=105, rows=3, taper=0.88, n=7, thick=0.012, rim=True):
    # a plain curved plate over the top of an arm along d (radius r, length L), as the Combat Engineer's pauldrons; returns
    # (object, frame): frame(p) -> (t 0..1 along it, angle in degrees from its top) for painting its edges and rivets
    import bmesh as _bm
    d = d.normalized(); side = d.cross(Vector((0, 0, 1))).normalized(); up = side.cross(d).normalized()
    rows, n = max(rows, 4), max(n, 11)
    vs = [tuple(c + d * (L * j / rows) + (side * math.sin(math.radians(-ang + 2 * ang * i / (n - 1))) + up * math.cos(math.radians(-ang + 2 * ang * i / (n - 1)))) * (r * (1 - (1 - taper) * j / rows) * (1 + 0.1 * math.sin(math.pi * j / rows)))) for j in range(rows + 1) for i in range(n)]
    fs = [(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i) for j in range(rows) for i in range(n - 1)]
    me = bpy.data.meshes.new("shell"); me.from_pydata(vs, [], fs)
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces)
    f0 = bm.faces[0]
    if f0.normal.dot(f0.calc_center_median() - c) < 0: _bm.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    for p_ in me.polygons: p_.use_smooth = True
    o = bpy.data.objects.new("shell", me); scn.collection.objects.link(o); o.modifiers.new("sol", "SOLIDIFY").thickness = thick
    add(o, m)
    if rim: trim(o, m)
    def frame(p):
        q = p - c; t = q.dot(d) / L; return t, math.degrees(math.atan2(q.dot(side), q.dot(up)))
    return o, frame
def arm_plates(s_, mats, plates=((0.012, 0.0, 0.11), (0.006, 0.05, 0.12), (0.0, 0.1, 0.12)), room=0.015, cloth=(), scale=1.0):
    # Pauldrons as curved plates down a posed upper arm (2026-11-17, the owner: "the pauldrons look like whoopy cushions",
    # "make the pauldrons sit more naturally on the shoulder"; squashed spheres at fixed points floated off raised arms):
    # along between the shoulder line and the upper arm, from over the shoulder's top; the arc fitted to the body under it
    # with `room` to spare, its centre dropped for the least mean gap (kept a curve, not a flat sheet). Each plate (extra
    # radius, start, length; times `scale` along the arm) lies lower down the arm, the first outermost, in mats[k] (the
    # last repeats). Cloth in `cloth` that rises through them is pressed in under them (its solidify, 0.01, grows outward).
    # Returns each plate as (start, along, side, up, radius, length, half arc in degrees), for plate_at() and plate_point().
    human_ = bpy.data.objects["human"]; sx = 1 if s_ == "L" else -1; j0 = JOINTS[f"upperarm01.{s_}"]
    ad = ((JOINTS[f"lowerarm01.{s_}"] - j0).normalized() + Vector((sx, 0, -0.15))).normalized()
    sd = ad.cross(Vector((0, 0, 1))).normalized(); up = sd.cross(ad).normalized()   # psx_shell's own frame
    o0 = j0 + up * 0.025 - ad * 0.07; pts = []   # the body under the plates, in that frame: (across, up)
    for t_ in (0.0, 0.05, 0.1, 0.15, 0.2):
        for a_ in (-70, -45, -20, 0, 20, 45, 70):
            u_ = sd * math.sin(math.radians(a_)) + up * math.cos(math.radians(a_)); o_ = o0 + ad * (t_ * scale)
            ok_, at_, *_ = human_.ray_cast(o_ + u_ * 0.5, -u_)
            if ok_ and 0 < (at_ - o_).dot(u_) < 0.15: pts.append(((at_ - o0).dot(sd), (at_ - o0).dot(up)))   # not the head or neck beyond
    def arc(h): return max(math.hypot(x_, y_ + h) for x_, y_ in pts) + room
    h = min((k_ * 0.01 for k_ in range(5)), key=lambda h_: arc(h_) - sum(math.hypot(x_, y_ + h_) for x_, y_ in pts) / len(pts))
    r0 = arc(h); a0 = min(100.0, max(math.degrees(math.atan2(abs(x_), y_ + h)) for x_, y_ in pts) + 6); oc = o0 - up * h; out = []
    for k, (dr, t0, L_) in enumerate(plates):
        c_ = oc + ad * (t0 * scale)
        psx_shell(c_, ad, r0 + dr, L_ * scale, mats[min(k, len(mats) - 1)], ang=a0 + 2 * k, rows=2 if k == 0 else 1, taper=1.0, n=7)
        out.append((c_, ad, sd, up, r0 + dr, L_ * scale, a0 + 2 * k))
    for cl in cloth:
        mw_ = cl.matrix_world; mi_ = mw_.inverted()
        for v in cl.data.vertices:
            w = mw_ @ v.co
            for c_, d_, sd_, up_, r_, L_, an_ in out:
                t_ = (w - c_).dot(d_); rd = w - c_ - d_ * t_
                if -0.05 < t_ < L_ + 0.02 and abs(math.degrees(math.atan2(rd.dot(sd_), rd.dot(up_)))) < an_ + 15 and rd.length > r_ - 0.024:
                    w = c_ + d_ * t_ + rd.normalized() * (r_ - 0.024)
            v.co = mi_ @ w
        cl.data.update()
    return out
def plate_at(p, PL):   # the plate p lies on: (plate, t 0..1 along it, degrees from its top, on its inside, how far off it)
    def off(s_):
        q_ = p - s_[0]; t_ = q_.dot(s_[1]); return abs((q_ - s_[1] * t_).length - s_[4]) + max(0.0, -t_, t_ - s_[5])
    pl = min(PL, key=off); q = p - pl[0]; t = q.dot(pl[1]); rd = q - pl[1] * t
    return pl, t / pl[5], math.degrees(math.atan2(rd.dot(pl[2]), rd.dot(pl[3]))), rd.length < pl[4] - 0.006, off(pl)
def plate_point(pl, t, a, out=0.0):   # a point on a plate (t along it, a degrees from its top), `out` off it, and that outward way
    u = pl[2] * math.sin(math.radians(a)) + pl[3] * math.cos(math.radians(a))
    return pl[0] + pl[1] * (pl[5] * t) + u * (pl[4] + out), u
def plate_rim(p, PL):   # what every plate shares: "ink" (its inside, its rim's dark lip), "edge" (the rolled rim), "rivet" or None
    pl, t, a, ins, _ = plate_at(p, PL)
    if ins: return "ink"
    if t > 0.84 or abs(a) > pl[6] - 10: return "ink" if t > 0.94 or abs(a) > pl[6] - 3 else "edge"
    if abs(t - 0.62) < 0.07 and (a / 24) % 1.0 < 0.3: return "rivet"
    return None
def hose(pts, r, m="rubber", sides=6):   # a flexible pipe through pts, smoothed (Catmull-Rom), as short bars
    pts = [Vector(p) for p in pts]; out = []
    for i in range(len(pts) - 1):
        p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
        for k in range(3):
            t = k / 3
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(pts[-1])
    for a_, b_ in zip(out, out[1:]): bar(a_, b_, r, m, sides=sides)
    return out

RIG_SKIN = None   # a figure whose skin is a field of muscles binds each point by it: (points as built -> bone names, shares), the nodes that is for
RIG_OFF_ARMS = set()   # the nodes of a figure that hang so near its hands that they would be bound to its arms, and must not be
RIG_BONES = []   # the bone (or "a+b", half each) a rigid plate rides, by the number in its points' "bone" attribute less one (0: bound by distance)
def ride(o, bone):   # an armour plate rides one bone whole, so it never bends (rig_figure reads it)
    if bone not in RIG_BONES: RIG_BONES.append(bone)
    at = o.data.attributes.new("bone", 'FLOAT', 'POINT')
    for d in at.data: d.value = RIG_BONES.index(bone) + 1
    return o
def mechanized_heavy_infantry():
    # Mechanized Heavy Infantry (class C, 40 mm). Rebuilt 2026-12-23 (the owner: "make the heavy infantry significantly
    # bulkier", then "notice how the head sinks into the neckline slightly, emulate this"): an original walking tank, not a
    # copy of any miniature or artwork. No man's body is inside it: every part is a hull laid over joints set here, about
    # twice as broad and deep as a trooper. A barrel of riveted breast and back plate over three belly lames, its top
    # drawn up into a raised, rolled collar (lower at the front); the small bucket helm sits down in that collar, its lower
    # edge out of sight and its eye slit clear above the rim; great round pauldrons in four layers (the crown in the seat
    # colour); thick plated arms and gauntlets, a mail skirt with hip plates, columns of legs with broad round knee plates
    # and wide sabatons; an engine pack with a boiler and two stacks on the back; a water-cooled machine gun held low
    # across the body in both fists, its belt fed from a box. Rims are rolled and rivets stand proud; the paint adds wear.
    global TEX_SIZES, PAINT, BODY_BUDGET, JOINTS, NECK, HIPS, HEAD_AXIS
    BODY_BUDGET = 9000; TEX_SIZES = {n_: 1024 for n_ in ("Body", "Chest", "Pauldrons", "Back", "Helmet", "Weapon", "Coat")}
    from mathutils import noise as _nz
    Z = Vector((0, 0, 1)); FN = {}
    def mat_of(fn, look="engplate"):   # a material of its own for a part, painted by fn(p, n, ao)
        k = f"hv{len(FN)}"; M[k] = mat(k, "49523c"); FN[k] = fn; return k
    # ---- shapes ----
    def solid(vs, fs, m, bone, sharp=38):
        me = bpy.data.meshes.new("hull"); me.from_pydata([tuple(v) for v in vs], [], fs)
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
        for f in me.polygons: f.use_smooth = True
        me.set_sharp_from_angle(angle=math.radians(sharp))
        o = bpy.data.objects.new("hull", me); scn.collection.objects.link(o); add(o, m)
        return ride(o, bone) if bone else o
    def loft(rings, m, bone, caps=(True, True), sharp=38):   # closed rings of points, joined in order
        n = len(rings[0]); vs = [p for r in rings for p in r]
        fs = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(len(rings) - 1) for i in range(n)]
        for on, k in zip(caps, (0, len(rings) - 1)):
            if on: vs.append(sum((Vector(p) for p in rings[k]), Vector()) / n); fs += [(k * n + i, k * n + (i + 1) % n, len(vs) - 1) for i in range(n)]
        return solid(vs, fs, m, bone, sharp)
    def frame(a, b, front=Vector((0, -1, 0))):   # along a limb: (axis, across, the way its front faces)
        d = (b - a).normalized(); f = (front - d * front.dot(d)).normalized(); return d, f.cross(d).normalized(), f
    def turned(a, b, prof, m, bone, seg=18, front=Vector((0, -1, 0)), caps=(True, True), wide=1.0, sharp=38):
        # a plate turned round a limb: prof = [(metres along from a, radius)]; wide: broader across than deep
        d, s, f = frame(a, b, front)
        return loft([[a + d * t + (s * math.sin(q) * wide + f * math.cos(q)) * r for q in (2 * math.pi * i / seg for i in range(seg))] for t, r in prof], m, bone, caps, sharp)
    def bead(pts, r, m, bone, closed=True, sides=4):   # a rolled rim along points
        n = len(pts); rings = []
        for i in range(n):
            q0, q1 = (pts[i - 1], pts[(i + 1) % n]) if closed else (pts[max(i - 1, 0)], pts[min(i + 1, n - 1)])
            d = (q1 - q0).normalized(); u_ = d.orthogonal() if abs(d.z) > 0.95 else d.cross(Z); u_.normalize(); w_ = d.cross(u_)
            rings.append([pts[i] + (u_ * math.cos(2 * math.pi * k / sides) + w_ * math.sin(2 * math.pi * k / sides)) * r for k in range(sides)])
        if closed: rings.append(rings[0])
        return loft(rings, m, bone, caps=(not closed, not closed), sharp=80)
    def studs(at, m, bone, r=0.0105):   # dome-headed rivets: at = [(point, outward)]
        vs, fs = [], []
        for p, n in at:
            n = n.normalized(); u_ = n.orthogonal().normalized(); w_ = n.cross(u_); k = len(vs)
            for h, q in ((-0.004, 1.0), (0.45, 0.8)): vs += [p + n * r * h + (u_ * math.cos(2 * math.pi * i / 5) + w_ * math.sin(2 * math.pi * i / 5)) * r * q for i in range(5)]
            vs.append(p + n * r * 0.8)
            fs += [(k + i, k + (i + 1) % 5, k + 5 + (i + 1) % 5, k + 5 + i) for i in range(5)] + [(k + 5 + i, k + 5 + (i + 1) % 5, k + 10) for i in range(5)]
        return solid(vs, fs, m, bone, 80)
    def block(c, size, m, bone, ax=None, bevel=0.012):   # a box with chamfered edges, along the axes ax
        bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.object
        R = Matrix((ax[0], ax[1], ax[2])).transposed() if ax else Matrix.Identity(3)
        for v in o.data.vertices: v.co = R @ Vector([v.co[i] * size[i] for i in range(3)]) + c
        o.data.update(); bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect='EDGES'); bm.to_mesh(o.data); bm.free()
        add(o, m); return ride(o, bone) if bone else o
    def pipe(a, b, r, m, bone, sides=12, r2=None): return turned(a, b, [(0, r), ((b - a).length, r2 or r)], m, bone, sides)
    def bent(pts, r, m, bone, sides=8):   # a smooth hose
        out = []
        for i in range(len(pts) - 1):
            p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
            out += [0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3) for t in (0, 0.2, 0.4, 0.6, 0.8)]
        out.append(pts[-1]); bead(out, r, m, bone, closed=False, sides=sides); return out
    def knee(a, c, l1, l2, pole):   # where a limb bends between a and c
        v = c - a; D = min(v.length, 0.999 * (l1 + l2)); u_ = v.normalized(); k = (l1 * l1 - l2 * l2 + D * D) / (2 * D)
        b = (pole - u_ * pole.dot(u_)).normalized(); return a + u_ * k + b * math.sqrt(max(0.0, l1 * l1 - k * k))

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(plate="3f4534", plated="272b21", platel="545b45", bare="74766f", bared="45473f", rust="42291c", rustd="33231a",
                    engine="3a3b36", engined="22231f", enginel="52544c", rubber="25231f", rubberl="3e3a34", mail="3a3c3d", maill="62666a", maild="222324",
                    stencil="a39a80", soot="1c1a17")})
    L = PSX_LIGHT
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def steel(p, n, ao, edge=1.0, tone="plate"):
        # painted steel: a lit, a plain and a shaded band, bare metal worn along an edge (edge: metres to the nearest), rust
        # that runs down from under it, oil in the corners, scratches, mud low down
        fine = _nz.noise(p * 95); s = n.dot(L) + 0.1 * _nz.noise(p * 24) + 0.06 * fine; w = _nz.noise(p * 26)
        if edge < 0.0035 + 0.006 * w: return lit(C["bare"] if s > 0.1 else C["bared"], n, ao, metal=True, p=p)
        if edge < 0.03 and _nz.noise(p * 60 + Vector((3, 1, 7))) > 0.42 + edge * 8: return lit(C["bared"], n, ao, metal=True, p=p)      # chips
        if _nz.noise(p * 48 + Vector((8, 8, 1))) + 0.35 * fine > 0.66 and _nz.noise(p * 7 + Vector((1, 6, 2))) > 0.08: return lit(C["bared"], n, ao, metal=True, p=p)   # scuffs in patches
        run = _nz.noise(Vector((p.x * 34, p.y * 34, p.z * 2.6))) + 0.3 * fine
        if run > 0.56 and _nz.noise(p * 4.3) > 0.04: return lit(C["rust"] if run > 0.68 else C["rustd"].lerp(C[tone], 0.35), n, ao, p=p)
        if abs(_nz.noise(Vector((p.x * 9 + p.z * 30, p.y * 9, p.z * 7)))) < 0.008 and _nz.noise(p * 6) > 0.15: return lit(C[tone + "l"], n, ao, metal=True, p=p)   # a scratch
        c = C[tone + "l"] if s > 0.8 else (C[tone] if s > -0.25 else C[tone + "d"])
        soil = _nz.noise(p * 5.5 + Vector((9, 2, 4))) + 0.4 * _nz.noise(p * 21) + 0.2 * fine + 0.5 * _nz.noise(Vector((p.x * 44, p.y * 44, p.z * 3.2)))   # soot and oil, run down the plate
        c = c.lerp(C[tone + "d"], 0.75 * max(0.0, min(1.0, soil * 1.5 + 0.12)))
        if 0.004 < edge < 0.016: c = c.lerp(C["soot"], 0.25)
        if ao < 0.42: c = c.lerp(C["soot"], 0.45)
        low = max(0.0, (0.5 - p.z) / 0.45)
        if low > 0 and _nz.noise(p * 11) + 0.4 * _nz.noise(p * 40) > 0.62 - low * 0.75: c = c.lerp(C["mud"], 0.7)                                # mud up the legs
        return lit(c, n, 1.0 if ao > 0.5 else 0.7, metal=True, p=p)
    def mail(p, n, ao):   # rows of rings, scalloped, each lit on its top
        a = math.atan2(p.x, -p.y) * 0.32; k = p.z / 0.021; row = math.floor(k); q = ((a / 0.026) + 0.5 * (row % 2)) % 1.0 - 0.5; h = k - row - 0.5
        d = math.hypot(q, h)
        if d > 0.52 or d < 0.2: return C["maild"]
        if _nz.noise(p * 12) + 0.5 * _nz.noise(p * 50) > 0.62: return lit(C["rust"], n, ao, p=p)
        return lit(C["maill"] if h > 0.12 and n.dot(L) > -0.3 else C["mail"], n, ao, metal=True, p=p)
    def rim(p, n, ao):   # rolled rims: paint rubbed to the steel in places
        s = n.dot(L)
        if _nz.noise(p * 34) + 0.3 * _nz.noise(p * 90) > 0.12: return lit(C["bare"] if s > 0.45 else C["bared"], n, ao, metal=True, p=p)
        return lit(C["platel"] if s > 0.3 else (C["plate"] if s > -0.3 else C["plated"]), n, ao, metal=True, p=p)
    def rivet(p, n, ao): return lit(C["bare"] if n.dot(L) > 0.6 else (C["bared"] if n.dot(L) > -0.2 else C["plated"]), n, ao, metal=True, p=p)
    def iron(p, n, ao): return lit(C["rust"] if _nz.noise(p * 24) + 0.35 * _nz.noise(p * 80) > 0.55 else (C["metall"] if n.dot(L) > 0.55 else (C["metal"] if n.dot(L) > -0.2 else C["irond"])), n, ao, metal=True, p=p)
    def brass(p, n, ao): return lit(C["brassl"] if n.dot(L) > 0.3 else C["brass"], n, ao, metal=True, p=p)
    def dark(p, n, ao): return C["soot"]
    def strap(p, n, ao): return lit(C["leatherl"] if n.dot(L) > 0.5 else C["leather"], n, ao, grime=0.1, p=p)
    RIM, RIVET, IRON, BRASS, DARK, MAIL, STRAP, STEEL = (mat_of(f_) for f_ in (rim, rivet, iron, brass, dark, mail, strap, steel))
    def lames(a, b, edges, front=Vector((0, -1, 0)), tone="plate"):   # steel worn along the lower edges of its lames (metres along from a)
        d = (b - a).normalized()
        def f_(p, n, ao):
            t = (p - a).dot(d); e = min(abs(t - x) for x in edges)
            if min((t - x for x in edges if t >= x), default=1.0) < 0.012: return C["ink"] if ao < 0.75 else lit(C[tone + "d"], n, ao, p=p)   # in the shadow under a lame
            return steel(p, n, ao, e, tone)
        return mat_of(f_)

    # ---- the joints ----
    J = {"upperarm01.L": Vector((0.46, -0.04, 1.5)), "upperarm01.R": Vector((-0.46, 0.04, 1.5)),
         "upperleg01.L": Vector((0.175, 0, 0.93)), "upperleg01.R": Vector((-0.175, 0.02, 0.93)),
         "lowerleg01.L": Vector((0.30, -0.16, 0.55)), "lowerleg01.R": Vector((-0.31, -0.02, 0.55)),
         "foot.L": Vector((0.335, -0.11, 0.15)), "foot.R": Vector((-0.36, 0.13, 0.15))}
    g0 = Vector((-0.47, -0.2, 1.07)); u = Vector((0.66, -0.75, -0.03)).normalized(); side = u.cross(Z).normalized(); up = side.cross(u).normalized()   # the gun: its rear grip and axis
    fist = {"R": g0.copy(), "L": g0 + u * 0.6 - up * 0.125 + side * -0.08}
    for s, l2, pole in (("L", 0.47, Vector((0.7, 0.1, -0.7))), ("R", 0.42, Vector((-0.75, 0.75, -0.1)))):
        J[f"lowerarm01.{s}"] = e_ = knee(J[f"upperarm01.{s}"], fist[s], 0.42, l2, pole)
        d_ = (fist[s] - e_).normalized(); FISTS[s] = (fist[s], d_); J[f"wrist.{s}"] = fist[s] - d_ * 0.075
    JOINTS = J; NECK = Vector((0, -0.02, 1.66)); HIPS = (J["upperleg01.L"] + J["upperleg01.R"]) / 2; HEAD_AXIS = Z.copy()
    RIG_PTS.update({k: v.copy() for k, v in J.items()}); RIG_PTS.update(neck=NECK.copy(), headtop=Vector((0, -0.02, 1.99)), hips=HIPS.copy())

    # ---- legs and arms ----
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        hip, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; toe = Vector((0.3 * x, -1, 0)).normalized()
        T, S = (kn - hip).length, (an - kn).length
        turned(hip - (kn - hip).normalized() * 0.03, kn, [(0, 0.1), (0.05, 0.145), (0.15, 0.165), (0.24, 0.166), (0.255, 0.173), (0.262, 0.16), (0.33, 0.162), (0.345, 0.17), (0.352, 0.145), (T + 0.03, 0.12)],
               lames(hip - (kn - hip).normalized() * 0.03, kn, (0.258, 0.348)), f"upperleg.{s}", 20, toe)
        sphere(tuple(kn), 0.132, MAIL, (1, 1, 1), 10, 7); ride(bpy.context.object, f"upperleg.{s}+lowerleg.{s}")
        # the greave: a swelling calf, a raised rib down its shin, a flared foot
        d, sd, f = frame(kn, an, toe)
        turned(kn, an, [(0.02, 0.12), (0.06, 0.15), (0.16, 0.168), (0.26, 0.156), (0.33, 0.142), (0.355, 0.15), (0.39, 0.172), (0.40, 0.165)], lames(kn, an, (0.02, 0.395)), f"lowerleg.{s}", 20, toe)
        bead([kn + d * t + f * r for t, r in ((0.12, 0.164), (0.17, 0.168), (0.26, 0.156), (0.335, 0.143))], 0.012, RIM, f"lowerleg.{s}", closed=False)
        ring = lambda t, r, n=20, a=kn: [a + d * t + (sd * math.sin(2 * math.pi * i / n) + f * math.cos(2 * math.pi * i / n)) * r for i in range(n)]
        bead(ring(0.393, 0.17), 0.011, RIM, f"lowerleg.{s}")
        studs([(kn + d * t + (sd * math.sin(q) + f * math.cos(q)) * r, sd * math.sin(q) + f * math.cos(q)) for t, r in ((0.09, 0.157), (0.3, 0.1475)) for q in (-2.2, -1.5, -0.8, 0.8, 1.5, 2.2)], RIVET, f"lowerleg.{s}")
        # the knee plate: a broad round dish with a rolled rim and a boss, standing off the joint
        kf = (toe + Vector((0, 0, 0.18))).normalized(); c = kn + kf * 0.075
        turned(c, c + kf, [(-0.03, 0.150), (0.01, 0.152), (0.045, 0.132), (0.075, 0.095), (0.082, 0.06), (0.098, 0.052), (0.106, 0.03)], lames(c + kf * 2, c, (1.0, 1.918)), f"upperleg.{s}+lowerleg.{s}", 18, Z)
        _, k1, k2 = frame(c, c + kf, Z)
        bead([c + kf * 0.0 + (k1 * math.sin(q) + k2 * math.cos(q)) * 0.153 for q in (2 * math.pi * i / 18 for i in range(18))], 0.0125, RIM, f"upperleg.{s}+lowerleg.{s}")
        studs([(c + kf * 0.052 + (k1 * math.sin(q) + k2 * math.cos(q)) * 0.123, kf + (k1 * math.sin(q) + k2 * math.cos(q)) * 0.8) for q in (2 * math.pi * (i + 0.5) / 8 for i in range(8))], RIVET, f"upperleg.{s}+lowerleg.{s}")
        # the sabaton: a wide boot of overlapping lames, blunt at the toe, on a thick sole
        o_ = Vector((an.x, an.y, 0)); tr = toe.cross(Z).normalized()
        def sole(y, w, h, z0=0.0, n=14):   # an arch across the foot, y ahead of the ankle
            return [o_ + toe * y + tr * (w * math.copysign(abs(math.cos(q)) ** 0.6, math.cos(q))) + Z * (z0 + (h - z0) * max(0.0, math.sin(q)) ** 0.7) for q in (math.pi * i / (n - 2) for i in range(n - 1))] + [o_ + toe * y + Z * z0]
        rows = [(-0.17, 0.09, 0.09), (-0.155, 0.125, 0.15), (-0.06, 0.14, 0.2), (0.07, 0.143, 0.2), (0.075, 0.137, 0.187), (0.14, 0.142, 0.165), (0.145, 0.135, 0.152), (0.21, 0.138, 0.13), (0.215, 0.13, 0.118), (0.265, 0.12, 0.1), (0.29, 0.085, 0.07)]
        def boot(p, n, ao, o_=o_, toe=toe):
            t = (p - o_).dot(toe); e = min(abs(t - x_) for x_ in (0.0725, 0.1425, 0.2125))
            return C["ink"] if e < 0.003 else steel(p, n, ao, e)
        loft([sole(y, w, h, 0.028) for y, w, h in rows], mat_of(boot), f"lowerleg.{s}")
        loft([[o_ + toe * y + tr * w * q + Z * z for q, z in ((1, 0), (1, 0.034), (-1, 0.034), (-1, 0))] for y, w in ((-0.185, 0.085), (-0.165, 0.135), (0.0, 0.152), (0.2, 0.15), (0.275, 0.125), (0.305, 0.085))], STRAP, f"lowerleg.{s}")

        # the arm: a plated upper arm, a round elbow cop, a heavy forearm and its flared cuff, the gauntlet
        sh, el, (fc, fd), wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], FISTS[s], J[f"wrist.{s}"]
        turned(sh, el, [(0.0, 0.11), (0.1, 0.135), (0.22, 0.14), (0.3, 0.135), (0.31, 0.142), (0.317, 0.12), (0.42, 0.105)], lames(sh, el, (0.313,)), f"upperarm.{s}", 16)
        sphere(tuple(el), 0.122, MAIL, (1, 1, 1), 10, 7); ride(bpy.context.object, f"upperarm.{s}+lowerarm.{s}")
        F = (wr - el).length; out = ((el - sh).normalized() - fd).normalized()   # the elbow's point
        turned(el, wr, [(0.03, 0.11), (0.05, 0.135), (0.13, 0.152), (0.22, 0.146), (F - 0.1, 0.128), (F - 0.09, 0.138), (F - 0.03, 0.15), (F - 0.015, 0.143), (F - 0.005, 0.1)], lames(el, wr, (0.04, F - 0.095, F - 0.02)), f"lowerarm.{s}", 18)
        d2, s2, f2 = frame(el, wr)
        bead([el + d2 * (F - 0.025) + (s2 * math.sin(q) + f2 * math.cos(q)) * 0.15 for q in (2 * math.pi * i / 18 for i in range(18))], 0.0105, RIM, f"lowerarm.{s}")
        studs([(el + d2 * 0.075 + (s2 * math.sin(q) + f2 * math.cos(q)) * 0.142, s2 * math.sin(q) + f2 * math.cos(q)) for q in (2 * math.pi * i / 10 for i in range(10))], RIVET, f"lowerarm.{s}")
        c = el + out * 0.05
        turned(c, c + out, [(-0.01, 0.118), (0.02, 0.118), (0.055, 0.095), (0.078, 0.05), (0.095, 0.035)], lames(c + out * 2, c, (0.98,)), f"upperarm.{s}+lowerarm.{s}", 16, Z)
        _, k1, k2 = frame(c, c + out, Z)
        bead([c + (k1 * math.sin(q) + k2 * math.cos(q)) * 0.12 for q in (2 * math.pi * i / 16 for i in range(16))], 0.0105, RIM, f"upperarm.{s}+lowerarm.{s}")
        grip = up if s == "R" else u   # what the fist closes round: the upright spade grip, or the handle under the jacket
        d3 = fd; pal = (grip - d3 * grip.dot(d3)).normalized(); back = d3.cross(pal).normalized()
        turned(wr, fc + fd * 0.02, [(-0.03, 0.09), (0.02, 0.092), (0.07, 0.088), (0.09, 0.06)], STEEL, f"lowerarm.{s}", 12)
        for k in range(4):   # four plated fingers over the knuckles, a thumb across
            q = fc + fd * 0.045 + pal * (0.051 * (k - 1.5))
            block(q, (0.047, 0.105, 0.085), STEEL, f"lowerarm.{s}", (tuple(pal), tuple(back), tuple(d3)), 0.014)
        studs([(fc + fd * 0.089 + pal * (0.051 * (k - 1.5)), fd) for k in range(4)], RIVET, f"lowerarm.{s}", 0.012)

    # ---- the trunk ----
    def hoop(z, rx, yf, yb, n=32, sq=0.84, dip=0.0):   # a squarish oval round the trunk; dip: how much lower the front runs than the back
        pts = []
        for i in range(n):
            q = 2 * math.pi * i / n; sn, cs = math.sin(q), math.cos(q)
            pts.append(Vector((rx * math.copysign(abs(sn) ** sq, sn), -(yf if cs > 0 else yb) * math.copysign(abs(cs) ** sq, cs), z - dip * cs)))
        return pts
    module("Coat")   # the mail skirt, hung from under the belt
    folds = lambda pts, k, z=0.0: [p + Vector((p.x, p.y, 0)).normalized() * (k * math.cos(9 * math.atan2(p.x, -p.y))) + Z * (z * math.cos(16 * math.atan2(p.x, -p.y))) for p in pts]
    loft([hoop(0.97, 0.27, 0.235, 0.22), hoop(0.9, 0.31, 0.27, 0.25), folds(hoop(0.8, 0.335, 0.29, 0.27), 0.006), folds(hoop(0.69, 0.35, 0.3, 0.285), 0.012, 0.012),
          folds(hoop(0.69, 0.335, 0.285, 0.27), 0.012, 0.012), folds(hoop(0.8, 0.315, 0.27, 0.25), 0.006), hoop(0.92, 0.27, 0.22, 0.2)], MAIL, None, caps=(False, True))
    module("Chest")
    loft([hoop(0.86, 0.2, 0.15, 0.15), hoop(0.92, 0.262, 0.22, 0.2), hoop(1.0, 0.28, 0.24, 0.22)], MAIL, "pelvis")
    belly = [(0.95, 0.29, 0.255, 0.235), (0.955, 0.30, 0.265, 0.245), (1.01, 0.305, 0.27, 0.25), (1.02, 0.296, 0.262, 0.242), (1.03, 0.318, 0.284, 0.262), (1.095, 0.33, 0.297, 0.272), (1.105, 0.32, 0.287, 0.262), (1.115, 0.345, 0.312, 0.284), (1.185, 0.358, 0.326, 0.296), (1.2, 0.33, 0.3, 0.27)]
    def bellypaint(p, n, ao):
        e = min(abs(p.z - x) for x in (0.953, 1.028, 1.113))
        return C["ink"] if e < 0.003 else steel(p, n, ao, e - 0.002)
    loft([hoop(*r) for r in belly], mat_of(bellypaint), "pelvis+chest")
    COL = 0.03   # how much lower the collar's front runs
    shell = [(1.165, 0.385, 0.35, 0.31), (1.175, 0.402, 0.368, 0.325), (1.21, 0.408, 0.374, 0.33), (1.30, 0.432, 0.398, 0.345), (1.41, 0.442, 0.404, 0.35), (1.50, 0.436, 0.392, 0.345), (1.58, 0.402, 0.358, 0.328), (1.64, 0.345, 0.308, 0.296), (1.68, 0.287, 0.267, 0.27)]
    collar = [(1.70, 0.246, 0.242, 0.244), (1.73, 0.23, 0.236, 0.228), (1.785, 0.226, 0.232, 0.222), (1.797, 0.22, 0.226, 0.214), (1.79, 0.206, 0.214, 0.198), (1.64, 0.19, 0.2, 0.18)]
    def chest(p, n, ao):
        x, y, z = p.x, p.y, p.z; q = math.degrees(math.atan2(x, -y))
        r = math.hypot(x, y)
        if z > 1.66 and n.x * x + n.y * y < -0.02 * r: return C["soot"]                                      # down inside the collar
        if abs(z - 1.692) < 0.004: return C["ink"]                                                             # the collar's weld to the shell
        if n.z < -0.75 and z < 1.2: return C["soot"]
        if y < 0:
            sx = abs(x)
            if abs(sx - 0.235) < 0.0045 and 1.2 < z < 1.6: return C["ink"]                                       # the breastplate's side seams
            if 0.0045 <= abs(sx - 0.235) < 0.010 and 1.2 < z < 1.6: return lit(C["platel"], n, ao, metal=True, p=p)
            if abs(z - 1.565) < 0.004 and sx < 0.235: return C["ink"]
            cx, cz = x - 0.12, z - 1.44                                                                          # a stencilled number and a pair of bars, worn
            worn = _nz.noise(p * 26) > -0.35
            if worn and abs(cz) < 0.038 and (abs(cx + 0.045) < 0.008 or abs(abs(cx - 0.014) - (cz + 0.038) * 0.38) < 0.008): return lit(C["stencil"], n, ao, p=p)
            if worn and abs(cx) < 0.062 and (abs(cz - 0.056) < 0.006 or abs(cz + 0.056) < 0.006): return lit(C["stencil"], n, ao, p=p)
        elif abs(x) < 0.0045 or abs(z - 1.42) < 0.004: return C["ink"]
        return steel(p, n, ao, min(abs(z - 1.172), abs(z + COL * math.cos(math.radians(q)) - 1.797) if z > 1.7 else 1.0, 9 if y > 0 or z < 1.2 or z > 1.6 else abs(abs(x) - 0.235) + 0.004))
    hull = loft([hoop(*r) for r in shell] + [hoop(*r, dip=COL * k) for r, k in zip(collar, (0.3, 0.7, 1, 1, 1, 0))], mat_of(chest), "chest", sharp=50)
    bead(hoop(1.794, 0.222, 0.229, 0.217, dip=COL), 0.017, RIM, "chest")
    bead(hoop(1.18, 0.403, 0.369, 0.326), 0.0135, RIM, "chest")
    bpy.context.view_layer.update()
    def on(o, d, ob=hull):   # where a ray meets the hull, and its outward way
        ok, q, nn, _ = ob.ray_cast(Vector(o), Vector(d).normalized())
        return (q, nn if nn.dot(Vector(d)) < 0 else -nn) if ok else None
    riv = [on((x, -1, z), (0, 1, 0)) for sx in (-1, 1) for x, z in [(sx * 0.262, 1.23 + 0.066 * i) for i in range(6)]] + [on((0.0 + 0.075 * i, -1, 1.592), (0, 1, 0)) for i in range(-3, 4)] + [on((0.09 * i, -1, 1.212), (0, 1, 0)) for i in range(-2, 3)]
    riv += [on((math.sin(q), -math.cos(q), 1.735), (-math.sin(q), math.cos(q), 0)) for q in (2 * math.pi * (i + 0.5) / 16 for i in range(16))]
    riv += [on((x, 1, z), (0, -1, 0)) for x in (-0.34, 0.34) for z in (1.24, 1.32, 1.4, 1.48, 1.56)]
    studs([r for r in riv if r], RIVET, "chest", 0.0115)
    # a hatch dog and an air intake low on the breast, a towing ring on each shoulder of the hull
    q, nn = on((-0.12, -1, 1.45), (0, 1, 0))
    turned(q, q + nn, [(-0.01, 0.062), (0.014, 0.062), (0.022, 0.054), (0.022, 0.044), (0.008, 0.04)], IRON, "chest", 16, Z)
    for k in range(-1, 2): block(q + nn * 0.014 + Z * 0.024 * k, (0.076, 0.012, 0.008), RIM, "chest", (tuple(nn.cross(Z).normalized()), tuple(nn), tuple(Z)), 0.002)
    # the belt, its buckle and two pouches
    bead(hoop(0.955, 0.302, 0.267, 0.247), 0.021, STRAP, "pelvis", sides=6)
    block(Vector((0, -0.283, 0.955)), (0.085, 0.024, 0.062), BRASS, "pelvis", bevel=0.007)
    # hip plates over the mail: two lames a side, hung from the belt
    for s, x in (("L", 1), ("R", -1)):
        for z1, z0, r, a0, a1 in ((0.89, 0.715, 0.096, 36, 114), (0.968, 0.80, 0.113, 30, 120)):
            grid = []
            for j in range(4):
                z = z1 + (z0 - z1) * j / 3; k = r * (0.1 + 0.9 * math.sin(math.pi / 2 * j / 3))
                grid.append([Vector((x * (0.325 + k) * math.sin(q), -(0.285 + k) * math.cos(q), z)) for q in (math.radians(a0 + (a1 - a0) * i / 8) for i in range(9))])
            vs = [p for r_ in grid for p in r_] + [p - Vector((p.x, p.y, 0)).normalized() * 0.014 for r_ in grid for p in r_]; n_ = 36
            fs = [(j * 9 + i, j * 9 + i + 1, (j + 1) * 9 + i + 1, (j + 1) * 9 + i) for j in range(3) for i in range(8)]
            edge = [*range(9), *(9 * j + 8 for j in range(1, 4)), *(27 + i for i in range(7, -1, -1)), 18, 9]
            fs += [tuple(v + n_ for v in f_) for f_ in fs] + [(a_, b_, b_ + n_, a_ + n_) for a_, b_ in zip(edge, edge[1:] + edge[:1])]
            bone = f"pelvis+upperleg.{s}"
            def tas(p, n, ao, z0=z0): return steel(p, n, ao, abs(p.z - z0))
            solid(vs, fs, mat_of(tas), bone); bead([vs[i] for i in edge[8:21]], 0.0095, RIM, bone, closed=False)
            studs([(vs[27 + i] + Z * 0.03, Vector((vs[27 + i].x, vs[27 + i].y, 0))) for i in (1, 3, 5, 7)], RIVET, bone)

    # ---- the helm, sunk in the collar ----
    module("Helmet")
    hc = Vector((0, -0.016, 0)); HS = 1.836   # its middle, the slit's height
    hr = [(1.655, 0.15), (1.70, 0.168), (1.78, 0.172), (HS - 0.021, 0.170), (HS - 0.019, 0.152), (HS + 0.019, 0.152), (HS + 0.021, 0.17), (1.879, 0.168), (1.919, 0.155), (1.954, 0.122), (1.974, 0.075), (1.98, 0.03)]
    def helm(p, n, ao):
        q = p - hc; a = math.degrees(math.atan2(q.x, -q.y))
        if abs(p.z - HS) < 0.0205:
            return C["soot"] if abs(a) < 62 else steel(p, n, ao, abs(abs(a) - 62) * 0.003)
        if p.z < HS - 0.03 and abs(a) < 34 and 0.012 < abs(q.x) and p.z > 1.76:                                 # breathing slots beside the ridge
            k = (abs(q.x) - 0.02) / 0.02 % 1.0
            return C["ink"] if k < 0.45 else lit(C["bared"], n, ao, metal=True, p=p)
        if p.z > 1.905 and min(abs(a), 180 - abs(a)) * 0.0024 < 0.005: return C["ink"]
        return steel(p, n, ao, abs(abs(p.z - HS) - 0.021))
    loft([[hc + Vector((r * math.sin(q), -r * 1.08 * math.cos(q), z)) for q in (2 * math.pi * i / 24 for i in range(24))] for z, r in hr], mat_of(helm), None)
    hoopz = lambda z, r: [hc + Vector((r * math.sin(q), -r * 1.08 * math.cos(q), z)) for q in (2 * math.pi * i / 24 for i in range(24))]
    bead(hoopz(HS + 0.036, 0.172), 0.0145, RIM, None)                                                         # the brow band over the slit
    studs([(hc + Vector((0.187 * math.sin(q), -0.187 * 1.08 * math.cos(q), HS + 0.038)), Vector((math.sin(q), -math.cos(q), 0.2))) for q in (2 * math.pi * (i + 0.5) / 14 for i in range(14))], RIVET, None, 0.009)
    bead([hc + Vector((0, -1.08 * r, z)) for z, r in ((1.72, 0.176), (1.77, 0.178), (HS - 0.026, 0.176))], 0.014, RIM, None, closed=False)   # the ridge down the face
    bead([hc + Vector((0, -1.08 * r * s_, z)) for z, r, s_ in ((1.889, 0.168, 1), (1.924, 0.156, 1), (1.959, 0.122, 1), (1.982, 0.07, 1), (1.986, 0, 1), (1.982, 0.07, -1), (1.959, 0.122, -1), (1.924, 0.156, -1), (1.889, 0.168, -1))], 0.012, RIM, None, closed=False)   # a comb over the crown

    # ---- the pauldrons ----
    module("Pauldrons")
    for s, x in (("L", 1), ("R", -1)):
        c = J[f"upperarm01.{s}"] + Vector((0.005 * x, 0, 0.0)); d = Vector((0.36 * x, 0, -0.93)).normalized(); bone = f"chest+upperarm.{s}"
        def ringp(t, r, n=22): _, s_, f_ = frame(c, c + d); return [c + d * t + (s_ * math.sin(2 * math.pi * i / n) + f_ * math.cos(2 * math.pi * i / n)) * r for i in range(n)]
        lay = [([(-0.262, 0.03), (-0.252, 0.09), (-0.225, 0.15), (-0.18, 0.204), (-0.125, 0.244), (-0.10, 0.256), (-0.098, 0.236), (-0.18, 0.18)], "accent", -0.103, 0.256),
               ([(-0.16, 0.2), (-0.115, 0.24), (-0.05, 0.27), (0.0, 0.282), (0.012, 0.284), (0.012, 0.265), (-0.05, 0.25)], None, 0.008, 0.283),
               ([(-0.03, 0.25), (0.03, 0.262), (0.09, 0.268), (0.10, 0.268), (0.10, 0.25), (0.03, 0.24)], None, 0.096, 0.268),
               ([(0.07, 0.235), (0.12, 0.243), (0.175, 0.243), (0.185, 0.242), (0.185, 0.222), (0.12, 0.2)], None, 0.181, 0.243)]
        for prof, m, te, re in lay:
            turned(c, c + d, prof, m or lames(c, c + d, (te + 0.004,)), bone, 22, caps=(m == "accent", False))
            bead(ringp(te, re), 0.0135 if m else 0.012, RIM, bone)
            if te < 0.15:
                _, s_, f_ = frame(c, c + d); t_, r_ = te - 0.036, prof[-4][1] if m else prof[-3][1]
                # a rivet every so often above the rim, set on the plate's own profile
                pr = sorted(prof[:-2]); r_ = next(a_[1] + (b_[1] - a_[1]) * (t_ - a_[0]) / (b_[0] - a_[0]) for a_, b_ in zip(pr, pr[1:]) if a_[0] <= t_ <= b_[0])
                studs([(c + d * t_ + (s_ * math.sin(q) + f_ * math.cos(q)) * r_, s_ * math.sin(q) + f_ * math.cos(q)) for q in (2 * math.pi * i / 16 for i in range(16))], RIVET, bone, 0.0115)

    # ---- the engine pack ----
    module("Back")
    ex = (Vector((1, 0, 0)), Vector((0, 1, 0)), Z); eb = Vector((0, 0.44, 1.36)); EW, ED, EH = 0.56, 0.24, 0.42
    def engine(p, n, ao):
        q = p - eb; e = min(EW / 2 - abs(q.x) if abs(n.x) < 0.7 else 1, EH / 2 - abs(q.z) if abs(n.z) < 0.7 else 1, ED / 2 - abs(q.y) if abs(n.y) < 0.7 else 1)
        if n.y > 0.7:
            if abs(q.x) < 0.135 and abs(q.z + 0.04) < 0.115:
                if abs(q.x) > 0.128 or abs(q.z + 0.04) > 0.108: return C["ink"]
        if abs(n.x) > 0.7 and abs(q.y) < 0.075 and -0.13 < q.z < 0.1: return C["ink"] if (q.z * 38) % 1.0 < 0.5 else lit(C["enginel"], n, ao, metal=True, p=p)
        if q.z < -EH / 2 + 0.04 and abs(n.z) < 0.7: return C["soot"] if ((p.x + p.y + p.z) * 16) % 1.0 < 0.5 else lit(C["brass"], n, ao, p=p)   # worn warning stripes along its foot
        return steel(p, n, ao, max(0.0, e - 0.01), "engine")
    ENG = mat_of(engine); GREY = mat_of(lambda p, n, ao: steel(p, n, ao, 1.0, "engine"))
    block(eb, (EW, ED, EH), ENG, None, bevel=0.028)
    block(eb + Vector((0, -0.12, 0)), (0.46, 0.1, 0.34), GREY, None, bevel=0.01)                              # its mounting, against the back plate
    for k in range(7): block(eb + Vector((0, ED / 2 + 0.008, -0.13 + 0.03 * k)), (0.25, 0.03, 0.012), GREY, None, bevel=0.003)   # louvres
    studs([(eb + Vector((sx * 0.235, ED / 2, z)), Vector((0, 1, 0))) for sx in (-1, 1) for z in (-0.13, -0.045, 0.04, 0.125)], RIVET, None, 0.013)
    bz = eb + Vector((0, 0.0, EH / 2 + 0.085)); X = Vector((1, 0, 0))                                         # the boiler across its top
    turned(bz - X * 0.31, bz + X * 0.31, [(0, 0.03), (0.012, 0.075), (0.045, 0.108), (0.07, 0.115), (0.55, 0.115), (0.575, 0.108), (0.608, 0.075), (0.62, 0.03)], GREY, None, 18, Z)
    for k in (-0.225, -0.075, 0.075, 0.225): bead([bz + X * k + (Vector((0, math.sin(q), math.cos(q)))) * 0.117 for q in (2 * math.pi * i / 18 for i in range(18))], 0.011, RIM, None)
    for sx in (-1, 1):   # two short fat stacks
        a, b = eb + Vector((sx * 0.215, 0.115, 0.02)), Vector((sx * 0.235, eb.y + 0.15, 1.84))
        def stack(p, n, ao, b=b): return C["soot"] if n.z > 0.6 or p.z > b.z + 0.01 and _nz.noise(p * 30) > -0.2 else iron(p, n, ao)
        SM = mat_of(stack)
        pipe(a, b, 0.056, SM, None, 14); turned(b, b + Z * 0.1, [(0, 0.058), (0.008, 0.074), (0.08, 0.074), (0.09, 0.066), (0.09, 0.05), (0.03, 0.044)], SM, None, 14)
        for z in (0.12, 0.34): bead([a.lerp(b, z / (b - a).length) + Vector((math.sin(q), math.cos(q), 0)) * 0.059 for q in (2 * math.pi * i / 14 for i in range(14))], 0.009, IRON, None)
    gz = eb + Vector((0, ED / 2 + 0.004, 0.135))                                                              # a pressure gauge
    def dial(p, n, ao):
        q = p - gz; dd = math.hypot(q.x, q.z)
        if n.y < 0.6 or dd > 0.036: return brass(p, n, ao)
        return C["ink"] if dd > 0.031 or abs(q.x * 0.7 - q.z) < 0.004 else C["stencil"]
    pipe(gz - Vector((0, 0.01, 0)), gz + Vector((0, 0.02, 0)), 0.044, mat_of(dial), None, 16)
    hoses = []
    def rubber(p, n, ao):
        s0, best = 0.0, (9.0, 0.0)
        for H in hoses:
            for a_, b_ in zip(H, H[1:]):
                d_, t_ = segd(p, a_, b_)
                if d_ < best[0]: best = (d_, s0 + t_ * (b_ - a_).length)
                s0 += (b_ - a_).length
        return C["ink"] if (best[1] * 42) % 1.0 < 0.32 else lit(C["rubberl"] if n.dot(L) > 0.35 else C["rubber"], n, ao, p=p)
    RUB = mat_of(rubber)
    # the breathing hose: over the right of the collar, down to a brass union on the breast
    un, uw = on((-0.225, -1, 1.62), (0, 1, 0)); tp, _ = on((-0.265, 0.02, 2.2), (0, 0, -1)); bk_, _ = on((-0.24, 0.2, 2.2), (0, 0, -1))
    hoses.append(bent([bz + Vector((-0.2, -0.09, 0.03)), bk_ + Vector((0, 0.03, 0.05)), tp + Z * 0.03, un + uw * 0.05 + Z * 0.05, un + uw * 0.015], 0.027, RUB, None))
    pipe(un - uw * 0.01, un + uw * 0.03, 0.04, BRASS, None, 12)

    # ---- the machine gun ----
    module("Weapon"); ga = (tuple(side), tuple(u), tuple(up))
    at = lambda t, h=0.0, w=0.0: g0 + u * t + up * h + side * w
    def gun(p, n, ao):
        q = p - g0; t, h, w = q.dot(u), q.dot(up), q.dot(side)
        if abs(w) > 0.065 and 0.2 < t < 0.33 and abs(h - 0.03) < 0.03: return C["ink"] if t < 0.206 or t > 0.324 or abs(h - 0.03) > 0.025 else brass(p, n, ao)   # the maker's plate
        return iron(p, n, ao)
    GUN = mat_of(gun)
    block(at(0.235, 0.03), (0.145, 0.33, 0.2), GUN, None, ga, 0.012)                                         # the receiver
    block(at(0.235, 0.138), (0.11, 0.2, 0.035), GUN, None, ga, 0.01)                                          # its feed cover
    block(at(0.05, 0.03), (0.095, 0.06, 0.14), IRON, None, ga, 0.012)                                          # the back plate
    for h in (0.075, -0.075): pipe(at(0.045, h * 0.8), at(-0.02, h), 0.013, IRON, None, 8)
    pipe(at(-0.01, -0.105), at(-0.01, 0.105), 0.021, STRAP, None, 10)                                           # the upright spade grip
    J0, J1 = 0.42, 1.04
    def jacket(p, n, ao):
        t = (p - g0).dot(u)
        if _nz.noise(p * 18) + 0.4 * _nz.noise(p * 80) > 0.6: return lit(C["rust"], n, ao, p=p)
        return lit(C["enginel"] if n.dot(L) > 0.5 else (C["engine"] if n.dot(L) > -0.2 else C["engined"]), n, ao, metal=True, p=p) if ao > 0.55 else C["soot"]
    a_ = at(J0, 0.035); JK = mat_of(jacket); ringj = lambda t, r0, r1, n=32: [a_ + u * t + (side * math.sin(q) + up * math.cos(q)) * (r1 if i % 4 in (2, 3) else r0) for i, q in enumerate(2 * math.pi * i / n for i in range(n))]
    loft([ringj(0.0, 0.125, 0.125), ringj(0.05, 0.125, 0.125), ringj(0.06, 0.125, 0.104), ringj(0.55, 0.125, 0.104), ringj(0.56, 0.125, 0.125), ringj(J1 - J0, 0.125, 0.125)], JK, None, sharp=30)   # the fluted water jacket
    for t in (0.02, 0.3, J1 - J0 - 0.02): turned(a_ + u * (t - 0.018), a_ + u * (t + 0.018), [(0, 0.125), (0.004, 0.136), (0.032, 0.136), (0.036, 0.125)], IRON, None, 24)
    e_ = a_ + u * (J1 - J0)
    turned(e_, e_ + u, [(0, 0.095), (0.025, 0.062), (0.03, 0.043), (0.07, 0.043), (0.075, 0.06), (0.17, 0.076), (0.175, 0.068), (0.175, 0.04), (0.1, 0.034)], IRON, None, 16)   # the barrel and its flared muzzle
    pipe(e_ - u * 0.08 + up * 0.12, e_ - u * 0.08 + up * 0.18, 0.011, IRON, None, 6); block(at(0.12, 0.17), (0.05, 0.012, 0.07), IRON, None, ga, 0.004)                      # sights
    pipe(a_ + u * 0.12 + up * 0.11, a_ + u * 0.12 + up * 0.15, 0.03, BRASS, None, 10)                          # the filler cap
    # the front handle, under the jacket: two posts and a bar for the left fist
    hb = fist["L"]; ho = (hb - a_) - u * (hb - a_).dot(u); hn = ho.normalized()
    for t in (-0.12, 0.12): pipe(hb + u * t, hb + u * t - hn * max(0.02, ho.length - 0.1), 0.014, IRON, None, 8)
    pipe(hb - u * 0.13, hb + u * 0.13, 0.02, STRAP, None, 10)
    # the ammunition box on its outer side and the belt into the feed
    ab = at(0.235, -0.09, 0.16)
    def box_(p, n, ao):
        q = p - ab; h, t, w = q.dot(up), q.dot(u), q.dot(side)
        if abs(h - 0.07) < 0.004: return C["ink"]
        if n.dot(side) > 0.6 and abs(h + 0.01) < 0.012 and abs(t) < 0.08: return lit(C["stencil"], n, ao, p=p)
        return steel(p, n, ao, max(0.0, min(0.125 - abs(t) if abs(n.dot(u)) < 0.7 else 1, 0.1 - abs(h) if abs(n.dot(up)) < 0.7 else 1) - 0.008))
    block(ab, (0.15, 0.25, 0.2), mat_of(box_), None, ga, 0.012); block(at(0.235, -0.04, 0.07), (0.05, 0.12, 0.05), IRON, None, ga, 0.006)
    blt = []
    bp = [ab + up * 0.09, ab + up * 0.17 + side * 0.005, at(0.235, 0.15, 0.125), at(0.235, 0.13, 0.05)]
    for i in range(3):
        for k in range(5): blt.append(bp[i].lerp(bp[i + 1], k / 5))
    for q in blt: pipe(q - u * 0.05, q + u * 0.035, 0.0125, BRASS, None, 6); pipe(q + u * 0.03, q + u * 0.06, 0.009, IRON, None, 6, 0.003)
    def paint(m, p, n, ao, tx, ty):
        f_ = FN.get(m.split(".")[0]); return f_(p, n, ao) if f_ else None
    PAINT = paint

def combat_medic():
    # Combat Medic (2026-11-10, eighth Principality figure, class A, 25 mm): an original WWI field medic in the setting's
    # genre, not a copy of any miniature or artwork. A peaked field cap (its crown in the seat colour) with a neck cloth
    # hanging behind, over a blank mannequin face; a short field tunic to mid-thigh with a long stained canvas apron
    # tied over it (detail pass: not the Rifleman's greatcoat); a tall wooden medical chest on the back; a
    # big canvas medi-kit bag on the left hip, slung from the right shoulder, the left hand resting on it; a bandolier of
    # glass vials across the chest; a white armband with a red patriarchal cross on the left sleeve; a pistol hanging in
    # the right hand, a misericordia (a thin mercy dagger) at the belt. Painted PSX look: ww1_paint for the tunic, webbing,
    # breeches, puttees, boots and gloves, the tunic skirt and apron laid over the body (Coat); the armband, the bag's strap
    # and the vial bandolier painted on the body; the bag's flap, buckles and cross, the chest's brass corners, lid and
    # cross, the neck cloth's folds painted on their solid shapes. Modules: Coat, Helmet (cap, neck cloth), Back (chest),
    # Hip (bag, dagger), Weapon (pistol), Accent (the cap's crown).
    global BODY_BUDGET, TEX_SIZES, PAINT, HEAD_SEGS, HEAD_RINGS
    BODY_BUDGET = 900; TEX_SIZES = {"Body": 1024, "Coat": 1024, "Back": 512, "Hip": 512}; HEAD_SEGS, HEAD_RINGS = 12, 9
    from mathutils import noise as _nz
    import bmesh as _bm
    def pose(r):
        # (2026-11-12, dynamic) running to a casualty: a long stride off the back toes, the pistol hand swung forward
        legs(r, L=(0.12, -0.32, 5), R=(-0.12, 0.26, 20), drop=0.02, heel={"R": 0.09})
        human.aim(r, "spine03", P(0, -0.13, 1.4))
        human.reach(r, "R", P(-0.27, -0.04, 1.12), P(-0.26, -0.28, 1.04)) # the pistol hand swung forward
        human.reach(r, "L", P(0.27, 0.04, 1.15), P(0.25, -0.1, 0.99))     # the left hand on the bag
    global TWIST, LOOK; TWIST, LOOK = -10, 18
    hands, hp, top = human_body(pose, dress=WW1_DRESS, head="mannequin", mitts="leather", shape="male-young-averagemuscle-minweight")
    surf = ww1_uniform(bands=False); toeless_feet()
    human_ = bpy.data.objects["human"]
    # (detail pass, 2026-11-10) not the Rifleman's bell-shaped greatcoat: a short field tunic skirt to mid-thigh, split
    # into tails at the front and back, and a long stained canvas apron tied over it at the front
    under = [o for o in MODULES["Body"] if o.name.startswith("cloth")]
    module("Coat")
    # both are laid out rigidly over the body (a short skirt over full breeches crumpled up in the cloth simulation):
    # each point ray-cast from outside and kept clear of the body, never further in than the row above, so they hang
    def laid(pts_rows, gap, m, thick, faces, rmin=0.0, rmax=9.0):   # rmax: hits further out (a hand, an arm held out) are ignored
        vs = []; prev = {}
        for j, row in enumerate(pts_rows):
            for i, (q_, d_) in enumerate(row):
                lim_ = rmax * d_.length; r_ = rmin * d_.length; d_ = d_.normalized()
                for c_ in (human_, *extra_):   # every surface crossing outward from the axis, up to rmax: the outermost counts
                    s0_ = q_.copy()
                    for _ in range(12):
                        ok, loc, *_ = c_.ray_cast(s0_, d_)
                        if not ok or (loc - q_).dot(d_) > lim_: break
                        r_ = max(r_, (loc - q_).dot(d_) + gap); s0_ = loc + d_ * 0.002
                r_ = max(r_, prev.get(i, 0.0)); prev[i] = r_; vs.append(tuple(q_ + d_ * r_))
        me = bpy.data.meshes.new("laid"); me.from_pydata(vs, [], faces)
        o = bpy.data.objects.new("laid", me); scn.collection.objects.link(o)
        for p_ in me.polygons: p_.use_smooth = True
        s_ = o.modifiers.new("sol", "SOLIDIFY"); s_.thickness = thick; s_.offset = 1.0; s_.use_rim = False
        return add(o, m)
    extra_ = under; SG, SR = 16, 3
    rows_ = [[(Vector((0, 0.005, 0.99 - 0.24 * j / SR)), Vector((math.sin(2 * math.pi * i / SG), -0.82 * math.cos(2 * math.pi * i / SG), 0))) for i in range(SG)] for j in range(SR + 1)]
    fs_ = [(j * SG + i, (j + 1) * SG + i, (j + 1) * SG + (i + 1) % SG, j * SG + (i + 1) % SG) for j in range(SR) for i in range(SG)]
    coat = laid(rows_, 0.016, "greatcoat", 0.011, fs_, rmin=0.165, rmax=0.27)
    for v in coat.data.vertices: v.co += Vector((v.co.x, v.co.y - 0.005, 0)).normalized() * 0.01 * max(0.0, (0.99 - v.co.z) / 0.24)   # a little flare to the hem
    for o in under: MODULES["Body"].remove(o); bpy.data.objects.remove(o)
    bpy.context.view_layer.update()
    extra_ = [coat]; AC, AR = 6, 6
    rows_ = [[(Vector((-0.12 + 0.24 * i / AC, -0.1, 0.975 - 0.42 * j / AR)), Vector((0.25 * (-1 + 2 * i / AC), -1, 0))) for i in range(AC + 1)] for j in range(AR + 1)]
    fs_ = [(j * (AC + 1) + i, j * (AC + 1) + i + 1, (j + 1) * (AC + 1) + i + 1, (j + 1) * (AC + 1) + i) for j in range(AR) for i in range(AC)]
    apron = laid(rows_, 0.02, "pale", 0.008, fs_)
    for v in apron.data.vertices:   # (2026-11-12) it hung like a board: soft folds deepening to the hem, which sags between them
        t = max(0.0, (0.975 - v.co.z) / 0.42)
        v.co.y -= 0.014 * t * (0.5 + 0.5 * math.sin(v.co.x * 52)); v.co.z += 0.012 * t * t * math.cos(v.co.x * 30)
    hem_c = hem_line(coat, 0.0, 0.005); apz = min(v.co.z for v in apron.data.vertices)
    module("Body")
    module("Helmet")
    # the peaked cap: a soft crown wider than the band, tipped back a little, a leather peak; the head under it trimmed
    heads = [o for o in MODULES["Body"] if o.data.materials and o.data.materials[0].name == "mannequin" and len(o.data.vertices) > 40]
    hd_ = max(heads, key=lambda o: max(v.co.z for v in o.data.vertices))
    vs = [v.co for v in hd_.data.vertices]
    lo = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs))); hi = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    c0 = (lo + hi) / 2; rw, rd = (hi.x - lo.x) / 2 + 0.008, (hi.y - lo.y) / 2 + 0.008
    zb = FACE_BOX["mid"].z + 0.04
    bm = _bm.new(); bm.from_mesh(hd_.data)
    _bm.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z > zb + 0.02], context='FACES')
    bm.to_mesh(hd_.data); bm.free()
    bpy.ops.mesh.primitive_cylinder_add(vertices=14, radius=1.0, depth=0.035, location=(c0.x, c0.y + 0.004, zb + 0.016))
    o = bpy.context.object; o.scale = (rw + 0.004, rd + 0.004, 1); add(o, "cloth")                       # the band
    bpy.ops.mesh.primitive_cone_add(vertices=14, radius1=1.0, radius2=1.22, depth=0.05, location=(c0.x, c0.y + 0.012, zb + 0.056))
    o = bpy.context.object; o.scale = (rw, rd, 1); o.rotation_euler = (math.radians(-8), 0, 0); add(o, "accent")   # the crown, tipped back
    box((c0.x, c0.y - rd - 0.026, zb - 0.002), (rw * 1.3, 0.055, 0.008), "leather", rot=(math.radians(18), 0, 0))   # the peak
    badge = Vector((c0.x, c0.y - rd - 0.006, zb + 0.016))
    module("Back")
    # the medical chest: a tall wooden box on the back, a lid, brass corners and a cross painted
    bk = surf(0.0, 1.2, front=False, out=0.0)
    mc = Vector((0, bk.y + 0.075, 1.27)); MW, MD, MH = 0.26, 0.13, 0.4   # tall: its top shows above the shoulders
    box(tuple(mc), (MW, MD, MH), "wood")
    box(tuple(mc + Vector((0, 0, MH / 2 + 0.015))), (MW + 0.02, MD + 0.02, 0.03), "wood")              # the lid
    module("Hip")
    # the medi-kit bag on the left hip, outside the coat; the misericordia at the front of the belt
    ok, at, *_ = coat.ray_cast(Vector((1.0, -0.02, 0.9)), Vector((-1, 0, 0)))
    bx = (at.x if ok else 0.2) + 0.05
    bag = Vector((bx, -0.03, 0.87)); BW, BD, BH = 0.09, 0.22, 0.17
    # a soft, rounded canvas satchel (not a box): a squashed tube lying front to back, its ends pinched, a flap over the top
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=1.0, depth=BD, location=tuple(bag), rotation=(math.pi / 2, 0, 0))
    o = bpy.context.object; o.scale = (BW / 2, BH / 2, 1.0)   # (local x, local y = world z after the turn, depth)
    bpy.context.view_layer.objects.active = o; bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    for v in o.data.vertices:   # the ends pinched in at the top, the bottom flattened
        e_ = abs(v.co.y) / (BD / 2)
        if v.co.z > 0: v.co.x *= 1 - 0.25 * e_
        v.co.z = max(v.co.z, -BH / 2 * 0.8)
    o.data.update(); add(o, "olive")
    box(tuple(bag + Vector((0.008, 0, BH / 2 - 0.035))), (BW * 0.5, BD * 0.86, 0.008), "olive", rot=(0, math.radians(-62), 0))   # the flap over its outer top
    bar(bag + Vector((-0.01, -0.045, BH / 2 - 0.005)), bag + Vector((-0.01, 0.045, BH / 2 - 0.005)), 0.008, "leather", sides=4)   # the carry handle
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.026, depth=0.05, location=tuple(surf(-0.12, 1.0, front=False, out=0.045)), rotation=(0, math.pi / 2, 0))
    roll = bpy.context.object; add(roll, "pale")                                                     # a rolled bandage strapped on the belt, behind the right hip
    rollc = roll.location.copy()
    dg = surf(0.06, 0.99, out=0.03)
    bar(dg + Vector((0, 0, 0.06)), dg - Vector((0, 0, 0.14)), 0.008, "iron", sides=4)                 # the thin blade's scabbard and grip
    bar(dg + Vector((-0.02, 0, 0.0)), dg + Vector((0.02, 0, 0.0)), 0.006, "brass", sides=3)
    module("Weapon")
    # the pistol hanging in the right fist, its barrel down along the hand
    fr, d = FISTS["R"]; f_ = Vector((0, -1, 0)); f_ = (f_ - d * f_.dot(d)).normalized()
    s0 = fr + f_ * 0.03
    bar(s0 - d * 0.03, s0 + d * 0.13, 0.018, "metal", sides=4); bar(s0 + d * 0.13, s0 + d * 0.16, 0.009, "metal", sides=5)
    bar(fr + f_ * 0.015, fr - f_ * 0.045, 0.015, "wood", sides=4)
    module("Body")
    # the coat skirt's front under the bag is hidden: nothing to remove (the bag sits outside it)
    print(f"MED c0={c0} zb={zb:.3f} bag={bag} chest={mc}")

    # ---- the paint ----
    C = generic_palette(coat="4a4636", coatd="2e2c22", coatl="625d48", tunic="4e4a38", tunicd="312f23", tunicl="68634c",
                        canvas="6a6a4c", canvasd="45452f", canvasl="86866a", arm="c8c0a8", armd="948c78", cross="7a1e18",
                        crossd="4e120e", vial="6e8a6a", viall="b8c8a8", amber="8a6a2a", cork="6a5236", hood="4e4a3a", hoodd="302d24")
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def pcross(u, v, s):   # a patriarchal cross of size s at (u across, v up): (inside, on its ink edge)
        def on(g): return abs(u) < 0.16 * s + g and abs(v) < 0.5 * s + g or abs(u) < 0.36 * s + g and abs(v + 0.05 * s) < 0.1 * s + g or abs(u) < 0.24 * s + g and abs(v - 0.27 * s) < 0.09 * s + g
        return on(0.0), on(0.12 * s)
    S0, S1 = Vector((-0.13, 1.47)), Vector((0.18, 0.95))     # the bag's strap: right shoulder to left hip (x, z)
    V0, V1 = Vector((0.12, 1.47)), Vector((-0.16, 1.0))      # the vial bandolier: left shoulder to right hip
    def band(x, z, a, b):
        d_ = b - a; t = max(0.0, min(1.0, (Vector((x, z)) - a).dot(d_) / d_.length_squared)); return (Vector((x, z)) - (a + d_ * t)).length, t
    def extra(base, p, n, ao):
        x, y, z = p.x, p.y, p.z
        r = plain_face(C, base, p, n, ao)
        if r is not None: return r
        if base == "greatcoat":   # the split tunic skirt: belted top, hemmed tails, a pocket flap each side, folds, mud
            if z > 0.972: return C["ink"] if z < 0.98 else lit(C["webbing"], n, ao, p=p)
            h = z - hem_c(p); a_ = math.degrees(math.atan2(x, -y)); ea_ = 180 - abs(a_)
            if h < 0.008 or ea_ < 2.5 and z < 0.88: return C["ink"]                                   # the hem and the back vent
            if h < 0.022 or ea_ < 6 and z < 0.88: return lit(C["coatd"], n, ao, p=p)                   # the turned hem and the vent's facing
            if 30 < abs(a_) < 75 and 0.86 < z < 0.94:                                                   # the skirt pockets' flaps, a button each
                if z < 0.868 or abs(abs(a_) - 30) < 2.5 or abs(abs(a_) - 75) < 2.5: return C["ink"]
                if abs(abs(a_) - 52) < 4 and abs(z - 0.88) < 0.01: return C["brassl"] if z > 0.88 else C["brass"]
                return lit(C["coatl"] if z > 0.925 else C["coat"], n, ao, p=p)
            if h < 0.06 and _nz.noise(Vector((x * 14, y * 14, z * 4))) > 0.15: return lit(C["coatd"].lerp(C["mud"], 0.55), n, ao, p=p)   # mud splashed up the tails
            f_ = (a_ / 32.0 + _nz.noise(Vector((x * 4, y * 4, z * 2))) * 0.25) % 1.0
            c = C["coatd"] if f_ < 0.1 else (C["coatl"] if f_ < 0.17 and n.dot(PSX_LIGHT) > 0.2 else C["coat"])
            return lit(c, n, max(ao, 0.6), p=p)
        if base == "pale" and (p - rollc).length < 0.06:   # the bandage roll: turns of gauze, a buckled strap round it
            if abs(p.x - rollc.x) < 0.007: return C["ink"] if abs(p.x - rollc.x) > 0.004 else C["leather"]
            return C["armd"] if (math.atan2(p.z - rollc.z, p.y - rollc.y) * 3) % 1.0 < 0.15 and n.dot((p - rollc).normalized()) < 0.9 else lit(C["arm"], n, ao, p=p)
        if base == "pale":   # the apron: stained canvas, a stitched hem, a red cross, a pocket with scissors, blood wiped down it
            q = Vector((x, z)); top_ = 0.975
            hz_ = apz
            if abs(x) > 0.118 or z < hz_ + 0.008: return C["ink"]
            if abs(x) > 0.106 or z < hz_ + 0.02: return lit(C["armd"], n, ao, p=p)                     # the stitched edges
            if z > top_ - 0.018: return lit(C["armd"], n, ao, p=p)                                      # the waist hem
            i_, e_ = pcross(x, z - 0.86, 0.15)
            if i_: return lit(C["cross"], n, ao, p=p)
            if e_: return lit(C["arm"], n, ao, p=p)
            if -0.1 < x < -0.02 and 0.66 < z < 0.74:                                                     # the pocket, scissors' bows above it
                if z > 0.732 or abs(x + 0.1) < 0.006 or abs(x + 0.02) < 0.006 or z < 0.666: return C["armd"].lerp(C["ink"], 0.5)
                return lit(C["arm"], n, ao, p=p)
            if -0.085 < x < -0.055 and 0.74 < z < 0.77 and math.hypot((x + 0.07) % 0.03 - 0.015, z - 0.755) < 0.011: return C["metall"] if z > 0.755 else C["metal"]
            b = psx_blood(C, p, 0.1 * max(0.0, (0.82 - z) / 0.3))
            if b is not None: return b
            if abs(math.sin(x * 70 + _nz.noise(p * 6) * 2)) < 0.12 and z < 0.82: return lit(C["armd"], n, ao, p=p)   # long creases down it
            return lit(C["arm"].lerp(C["mud"], 0.25 * max(0.0, (0.7 - z) / 0.15)) if n.dot(PSX_LIGHT) > -0.2 else C["armd"], n, ao, grime=0.25 * max(0.0, (0.7 - z) / 0.15), p=p)
        if base == "cloth" and (p - c0).length < 0.2:   # the cap band: dark, a brass cross badge at the front
            if (p - badge).length < 0.016 and n.y < -0.3:
                q = p - badge; i_, e_ = pcross(q.x, q.z, 0.03)
                if i_: return C["brassl"]
                if e_: return C["ink"]
            return C["ink"] if abs(z - zb - 0.016) > 0.014 else lit(C["clothd"], n, ao, p=p)
        if base == "leather" and (p - c0).length < 0.2: return lit(C["leatherl"] if n.z > 0.5 else C["leather"], n, ao, metal=True, p=p)   # the peak, a little shine
        if base == "wood" and (p - mc).length < 0.3:   # the chest: planks, brass corners, the lid's edge, a painted cross on the back
            q = p - mc
            if abs(q.z - MH / 2) < 0.006: return C["ink"]
            if abs(abs(q.x) - MW / 2) < 0.025 and abs(abs(q.z) - MH / 2) < 0.03 or q.z > MH / 2 and abs(abs(q.x) - MW / 2 - 0.01) < 0.02:
                return C["brassl"] if n.dot(PSX_LIGHT) > 0.3 else C["brass"]
            if abs(n.x) < 0.6 and abs(abs(q.x) - 0.1) < 0.014 and q.z < MH / 2:   # the carrying straps round the chest, a brass buckle each
                if abs(abs(q.x) - 0.1) > 0.009: return C["ink"]
                if n.y > 0.6 and abs(q.z + 0.12) < 0.016: return C["ink"] if abs(q.z + 0.12) > 0.011 else C["brassl"]
                return lit(C["leatherl"] if n.dot(PSX_LIGHT) > 0.3 else C["leather"], n, ao, p=p)
            if n.y > 0.6 and q.z < MH / 2:
                i_, e_ = pcross(q.x, q.z + 0.01, 0.2)
                if i_: return lit(C["cross"], n, ao, p=p)
                if e_: return lit(C["arm"], n, ao, p=p)
            if (q.z * 22) % 1.0 < 0.1: return C["woodd"]
            return lit(C["woodl"] if n.dot(PSX_LIGHT) > 0.6 else C["wood"], n, ao, grime=0.2, p=p)
        if base == "olive":   # the medi-kit satchel: canvas, a flap with a stitched edge, two buckled straps, a white disc with a red cross
            q = p - bag
            if abs(q.y) > BD / 2 - 0.008: return lit(C["canvasd"], n, ao, p=p) if abs(q.y) > BD / 2 - 0.003 else C["ink"]   # the pinched ends' seams
            if abs(abs(q.y) - 0.06) < 0.013 and n.x > 0.2:   # two leather straps over the flap, brass buckles
                if abs(abs(q.y) - 0.06) > 0.009: return C["ink"]
                if abs(q.z + 0.005) < 0.012: return C["ink"] if abs(q.z + 0.005) > 0.008 else (C["brassl"] if q.z > -0.005 else C["brass"])
                return lit(C["leatherl"] if n.dot(PSX_LIGHT) > 0.3 else C["leather"], n, ao, p=p)
            if n.x > 0.3 and abs(q.y) < 0.04 and abs(q.z + 0.03) < 0.04:   # the white disc with the red cross, low on the side
                dd_ = math.hypot(q.y, q.z + 0.03)
                if dd_ < 0.034:
                    i_, e_ = pcross(q.y, q.z + 0.03, 0.055)
                    return C["cross"] if i_ else C["arm"]
                if dd_ < 0.039: return C["ink"]
            if q.x > 0.01 and abs(q.z - 0.02) < 0.006: return C["ink"]                                    # the flap's edge, stitched just above
            if q.x > 0.01 and abs(q.z - 0.033) < 0.004: return C["canvasd"]
            if q.z < -BH / 2 * 0.8 + 0.006: return C["ink"]
            c = C["canvasl"] if n.dot(PSX_LIGHT) > 0.6 else (C["canvas"] if n.dot(PSX_LIGHT) > -0.1 else C["canvasd"])
            b = psx_blood(C, p, -0.05)
            return b if b is not None else lit(c, n, ao, grime=0.25, p=p)
        if base == "iron" and (p - dg).length < 0.2:   # the misericordia's scabbard: dark leather, a brass chape
            return C["brass"] if z < dg.z - 0.12 else lit(C["leather"], n, ao, p=p)
        if base != "tunic": return None
        side_, along, ad = psx_arm(p)
        on_arm = ad < 0.075 and (abs(x) > 0.16 or y < -0.16 or z > 1.41) and z > 1.0
        if on_arm:
            if side_ == "L" and 0.4 < along < 0.72:   # the armband: white, a red patriarchal cross on the outside
                if along < 0.43 or along > 0.69: return C["ink"]
                if n.x > 0.3:
                    q = p - (JOINTS["upperarm01.L"] + (JOINTS["lowerarm01.L"] - JOINTS["upperarm01.L"]) * 0.555)
                    i_, e_ = pcross(q.y, q.z, 0.085)
                    if i_: return C["cross"]
                return lit(C["arm"] if n.dot(PSX_LIGHT) > -0.2 else C["armd"], n, ao, p=p)
            return None
        if 0.965 < z < 1.04:   # a plain leather belt (no ammunition pouches on a medic), a brass clasp
            if z < 0.972 or z > 1.033: return C["ink"]
            if y < 0 and abs(x) < 0.026: return C["ink"] if abs(x) > 0.021 else (C["brassl"] if n.dot(PSX_LIGHT) > 0.4 else C["brass"])
            return lit(C["leatherl"] if abs(z - 1.0) < 0.004 else C["leather"], n, ao, p=p)
        if z < 1.04: return None
        # each strap has a solid ink edge about two texels wide (detail pass: thinner edges broke into speckle)
        dd, t = band(x, z, V0, V1)
        if dd < 0.04:   # the bandolier: a broad leather band, four corked glass vials in its loops on the front
            if dd > 0.028: return C["ink"]
            k = (t * 4) % 1.0
            if y < 0 and 0.22 < k < 0.78 and dd < 0.02:
                if k < 0.36: return C["cork"]
                c = C["amber"] if int(t * 4) % 2 else C["vial"]
                return C["viall"] if (k > 0.6 and dd < 0.012) else c
            return lit(C["leatherl"] if dd < 0.012 and n.dot(PSX_LIGHT) > 0.2 else C["leather"], n, ao, p=p)
        dd, t = band(x, z, S0, S1)
        if dd < 0.032:   # the bag's canvas strap, a brass slide buckle on the chest
            if dd > 0.021: return C["ink"]
            if y < 0 and abs(t - 0.3) < 0.05: return C["ink"] if abs(t - 0.3) > 0.033 else (C["brassl"] if dd < 0.01 else C["brass"])
            return lit(C["canvasl"] if dd < 0.009 else C["canvas"], n, ao, p=p)
        if z > NECK.z - 0.035: return None   # the collar: ww1_paint's
        if y < 0:   # the buttoned front, a pale field-dressing tag tied at the second button
            b = psx_dot(p, [Vector((0.0, y, bz)) for bz in (1.33, 1.23, 1.13)], C, 0.009)
            if b is not None: return b
            if 0.02 < x < 0.07 and 1.19 < z < 1.24: return C["ink"] if (z < 1.2 or z > 1.23 or x < 0.03 or x > 0.06) else lit(C["parchment"], n, ao, p=p)
        if abs(x) < 0.006 and y > 0: return C["tunicd"].lerp(C["ink"], 0.4)                          # the back seam
        return lit(C["tunicl"] if n.dot(PSX_LIGHT) > 0.7 else C["tunic"], n, ao, p=p)
    PAINT = ww1_paint(C, extra=extra, hips=False)
def holy_warrior():
    # Holy Warrior (2026-11-10, ninth Principality figure, class B, 32 mm): an original armoured zealot, WWI
    # trench-fantasy, not a copy of any miniature or artwork. A tall sugar-loaf great helm (no head under it) with a
    # brass cross over its face, a mail aventail to the shoulders; a steel cuirass with a clean gilt patriarchal cross
    # painted on the breast; layered pauldrons (their top plates in the seat colour), a prayer strip under a
    # red wax seal on the left; plated arms, gauntlets, solid knee cops, greaves and sabatons; a tabard front and back
    # from the belt (seat colour); standing vigil, both gauntlets on the crossguard of a two-handed blessed sword
    # resting point down before him. Painted PSX look: the smooth body painted texel by texel (the cuirass's ridge,
    # rivets, rolled neckline and holy symbol, the lames and couters of the arms, mail at the waist and behind the
    # knees, greaves, sabatons, grime); the helm's slit and breaths, the mail rings, the sword's fuller and engraved
    # scripture, the strip's text painted on their solid shapes. Modules: Helmet (helm, cross, aventail), Chest
    # (pauldrons, seal, knee cops), Weapon (sword), Accent (tabards, pauldron tops).
    global BODY_BUDGET, TEX_SIZES, PAINT; BODY_BUDGET = 1100; TEX_SIZES = {"Body": 1024, "Helmet": 512, "Chest": 512, "Weapon": 512}
    from mathutils import noise as _nz
    import bmesh as _bm
    def pose(r):
        # (2026-11-12, dynamic) no longer at vigil: stepping in with the sword in a high guard over the right shoulder
        legs(r, L=(0.14, -0.26, 5), R=(-0.17, 0.2, 40), drop=0.03)
        human.aim(r, "spine03", P(0, -0.05, 1.4))
        human.reach(r, "R", P(-0.4, -0.1, 1.28), P(-0.146, -0.19, 1.49))   # the upper hand, under the crossguard
        human.reach(r, "L", P(0.14, -0.26, 1.22), P(-0.127, -0.22, 1.4))   # the lower hand, across the chest
    global TWIST, LOOK; TWIST, LOOK = -14, 12
    hands, hp, top = human_body(pose, dress={"foot": "boots", "shin": "plate", "thigh": "plate", "torso": "plate"}, head="mannequin",
                                mitts="leather", shape="male-young-averagemuscle-averageweight")
    human_ = bpy.data.objects["human"]
    for v in human_.data.vertices:   # the cuirass's and the harness's bulk
        if 0.95 < v.co.z < 1.46: v.co += v.normal * 0.018
        elif 0.1 < v.co.z <= 0.95: v.co += v.normal * 0.008
    human_.data.update(); bpy.context.view_layer.update()
    toeless_feet()
    human_.data.update(); bpy.context.view_layer.update()
    nk = NECK.copy()
    module("Helmet")
    # the sugar-loaf great helm: a barrel from the chin to the brow, a tall cone to a blunt point; the head under it removed
    heads = [o for o in MODULES["Body"] if o.data.materials and o.data.materials[0].name == "mannequin"]
    hv = [v.co for o in heads for v in o.data.vertices]
    hi_z = max(v.z for v in hv); hd_ = max(heads, key=lambda o: len(o.data.vertices))
    hvs = [v.co for v in hd_.data.vertices]
    c0 = Vector(((min(v.x for v in hvs) + max(v.x for v in hvs)) / 2, (min(v.y for v in hvs) + max(v.y for v in hvs)) / 2, 0))
    for o in heads: MODULES["Body"].remove(o); bpy.data.objects.remove(o)                      # head and neck: nothing shows under a closed helm
    zs = FACE_BOX["mid"].z + 0.004; hb0, hb1 = nk.z + 0.03, hi_z + 0.02
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.128, depth=hb1 - hb0, end_fill_type='NOTHING', location=(c0.x, c0.y, (hb0 + hb1) / 2))
    o = bpy.context.object; o.scale = (1, 1.1, 1); add(o, "iron")
    bpy.ops.mesh.primitive_cone_add(vertices=12, radius1=0.128, radius2=0.02, depth=0.15, location=(c0.x, c0.y, hb1 + 0.075))
    o = bpy.context.object; o.scale = (1, 1.1, 1); add(o, "iron")
    fz = c0.y - 0.128 * 1.1 - 0.006
    box((c0.x, fz, (zs + hb1 + 0.06) / 2 - 0.03), (0.022, 0.012, hb1 + 0.06 - zs + 0.06), "brass")   # the cross's upright down the face
    box((c0.x, fz, zs + 0.05), (0.12, 0.012, 0.022), "brass")                                  # its arms, above the slit
    # the mail aventail: from the helm's foot out over the shoulders
    bpy.ops.mesh.primitive_cone_add(vertices=14, radius1=0.2, radius2=0.13, depth=0.12, end_fill_type='NOTHING', location=(c0.x, c0.y + 0.01, hb0 - 0.03))
    o = bpy.context.object; o.scale = (1, 0.88, 1); o.modifiers.new("sol", "SOLIDIFY").thickness = 0.01; add(o, "mail")
    module("Chest")
    shells = []
    for s, x in (("L", 1), ("R", -1)):   # layered pauldrons, the top plate in the seat colour
        sh_ = JOINTS["upperarm01." + s] + Vector((0.02 * x, 0, 0.06)); ad = (JOINTS["lowerarm01." + s] - JOINTS["upperarm01." + s]).normalized()
        ad = (ad + Vector((0.7 * x, 0, 0))).normalized()
        for k, (r_, L_, dz, m_) in enumerate(((0.125, 0.09, 0.0, "accent"), (0.115, 0.14, -0.01, "engplate"), (0.11, 0.18, -0.025, "engplate"))):   # engplate: painted apart from the body's plate
            o, fr_ = psx_shell(sh_ + Vector((0, 0, dz)) - ad * 0.05, ad, r_, L_, m_, ang=100 + 4 * k, n=9, rows=3, thick=0.012)
            if m_ != "accent": shells.append(fr_)
        if x > 0:   # a red wax seal and a prayer strip hanging from the left pauldron
            seal = sh_ + ad * 0.06 + Vector((0, -0.11, -0.05))
            sphere(tuple(seal), 0.022, "charge", (1, 0.5, 1), seg=8, rings=4)
            box(tuple(seal + Vector((0, 0.004, -0.09))), (0.035, 0.006, 0.16), "parchment")
    cops = []
    for s, x in (("L", 1), ("R", -1)):
        kj = JOINTS["lowerleg01." + s]
        ok, loc, *_ = human_.ray_cast(Vector((kj.x, -1.0, kj.z + 0.01)), Vector((0, 1, 0)))
        if not ok: continue
        c_ = loc + Vector((0, -0.008, 0)); sphere(tuple(c_), 1, "engplate", (0.06, 0.035, 0.065), seg=8, rings=5); cops.append(c_)
    module("Weapon")
    # the two-handed sword resting point down: the grip up through both fists, a wide crossguard below them, a long
    # straight blade to the ground, a disc pommel
    fc = (FISTS["R"][0] + FISTS["L"][0]) / 2
    gz = min(FISTS["R"][0].z, FISTS["L"][0].z) - 0.06                                            # the crossguard, under the lower fist
    sx_, sy_ = fc.x, fc.y
    bar(Vector((sx_, sy_, gz)), Vector((sx_, sy_, gz + 0.22)), 0.016, "leather", sides=6)       # the grip
    sphere((sx_, sy_, gz + 0.235), 0.03, "brass", (1, 0.45, 1), seg=8, rings=4)                 # the pommel
    box((sx_, sy_, gz), (0.24, 0.026, 0.026), "brass")                                          # the crossguard
    BL0 = gz - 0.015
    me = bpy.data.meshes.new("blade")
    w0, w1 = 0.034, 0.024
    me.from_pydata([(sx_ - w0, sy_, BL0), (sx_ + w0, sy_, BL0), (sx_ + w1, sy_, BL0 - 0.9), (sx_, sy_, BL0 - 0.96), (sx_ - w1, sy_, BL0 - 0.9)], [], [(0, 1, 2, 3, 4)])
    bl = bpy.data.objects.new("blade", me); scn.collection.objects.link(bl); bl.modifiers.new("sol", "SOLIDIFY").thickness = 0.01; add(bl, "blade")
    # (2026-11-12, dynamic) built point down as before (its painting is laid out that way), then turned whole about the
    # grip into a high guard over the right shoulder (WARP, after the bake)
    global WARP
    _piv = Vector((sx_, sy_, gz + 0.09)); _rot = Vector((0, 0, -1)).rotation_difference(Vector((-0.2, 0.35, 0.92)).normalized()).to_matrix()
    WARP = lambda name, q: _rot @ (q - _piv) + _piv if name == "Weapon" else q
    box((sx_, sy_ - 0.006, gz - 0.05), (0.03, 0.006, 0.07), "parchment")                     # a prayer strip bound under the guard
    module("Accent")
    # the tabard, front and back, from the belt to below the knees (detail pass, 2026-11-10): laid row by row close over
    # the thighs and knees (each row just clear of the frontmost leg at its height, easing back toward the body by at
    # most 3 cm per row, so it hangs from the knees rather than clinging to the shins), with soft folds across it
    # and a little flare and sway to the hem, not a flat board standing off the legs
    TC, TR, TL = 6, 8, 0.52
    for side in (-1, 1):
        vs, prev_ = [], None
        for j in range(TR + 1):
            z_ = 1.0 - TL * j / TR; t_ = j / TR; far = None
            for i in range(TC + 1):
                xq = (-0.115 + 0.23 * i / TC) * (1 + 0.15 * t_)
                ok, loc, *_ = human_.ray_cast(Vector((xq, side * 1.0, z_)), Vector((0, -side, 0)))
                if ok and abs(loc.y) < 0.3: far = loc.y if far is None else (max(far, loc.y) if side > 0 else min(far, loc.y))
            tgt = (far if far is not None else side * 0.1) + side * (0.03 if j == 0 else 0.016)
            yr = tgt if prev_ is None else (max(tgt, prev_ - 0.03) if side > 0 else min(tgt, prev_ + 0.03))
            prev_ = yr
            for i in range(TC + 1):
                u_ = i / TC; xq = (-0.115 + 0.23 * u_) * (1 + 0.15 * t_)
                fold = side * 0.016 * t_ * math.sin(u_ * math.pi * 3 + 0.6) + side * 0.008 * t_ * t_ * math.sin(u_ * math.pi * 1.0)   # folds, the hem swaying out
                vs.append((xq, yr + fold, z_ - (0.02 * t_ * t_ * math.sin(u_ * math.pi) if j == TR else 0.0)))
        fs = [(j * (TC + 1) + i, j * (TC + 1) + i + 1, (j + 1) * (TC + 1) + i + 1, (j + 1) * (TC + 1) + i) for j in range(TR) for i in range(TC)]
        me = bpy.data.meshes.new("tabard"); me.from_pydata(vs, [], fs if side < 0 else [f[::-1] for f in fs])
        o = bpy.data.objects.new("tabard", me); scn.collection.objects.link(o)
        for p_ in me.polygons: p_.use_smooth = True
        s_ = o.modifiers.new("sol", "SOLIDIFY"); s_.thickness = 0.008; s_.use_rim = False
        add(o, "accentcloth")
    module("Body")
    print(f"HW c0={c0} zs={zs:.3f} hb={hb0:.3f}-{hb1:.3f} guard={gz:.3f} fists={[FISTS[s][0] for s in FISTS]}")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(plate="62666a", plated="35383c", platel="9a9ea2", mail="3c3e42", maill="62646a",
                    blade="7e8286", bladel="b8bcc0", steel="8a8c90", sun="7a6024")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    # coherent plate shading (as the Mechanized Heavy Infantry's): light bands from a smoothed normal, radial from the
    # torso's or the nearer limb's axis, so the body's lumps no longer break the plate into dark blotches
    LIMBS = [(JOINTS[f"upperarm01.{s}"], JOINTS[f"lowerarm01.{s}"]) for s in ("L", "R")] + [(JOINTS[f"lowerarm01.{s}"], FISTS[s][0]) for s in ("L", "R")]         + [(JOINTS[f"upperleg01.{s}"], JOINTS[f"lowerleg01.{s}"]) for s in ("L", "R")] + [(JOINTS[f"lowerleg01.{s}"], JOINTS[f"foot.{s}"]) for s in ("L", "R")]
    ok_, yf_, *_ = human_.ray_cast(Vector((0, -1.0, 1.25)), Vector((0, 1, 0))); ok2_, yb_, *_ = human_.ray_cast(Vector((0, 1.0, 1.25)), Vector((0, -1, 0)))
    yc_ = ((yf_.y if ok_ else -0.14) + (yb_.y if ok2_ else 0.1)) / 2; ry_ = max(0.08, ((yb_.y if ok2_ else 0.1) - (yf_.y if ok_ else -0.14)) / 2)
    def bn(p, n):
        if 0.98 < p.z < 1.45 and psx_arm(p)[2] > 0.075: r = Vector((p.x / 0.2, (p.y - yc_) / ry_, 0))
        else:
            best = min(((segd(p, a_, b_), a_, b_) for a_, b_ in LIMBS), key=lambda e: e[0][0]); (d_, t_), a_, b_ = best
            if d_ > 0.16: return n   # not on a limb (the helm)
            ax_ = (b_ - a_).normalized(); r = p - (a_ + (b_ - a_) * t_); r -= ax_ * r.dot(ax_)
        if r.length < 1e-6: return n
        nz_ = n.z * 0.6; r.normalize(); r = r * math.sqrt(max(0.0, 1 - nz_ * nz_)) + Vector((0, 0, nz_))
        return (r * 0.85 + n * 0.15).normalized()
    def pl(p, n, ao, light=False):
        n = bn(p, n); ao = 1.0 if ao > 0.45 else 0.85   # the aventail's baked occlusion left black patches on the breast
        c = C["platel"] if (light or n.dot(PSX_LIGHT) > 0.72) else (C["plate"] if n.dot(PSX_LIGHT) > -0.3 else C["plated"])
        if p.z < 0.55 and _nz.noise(Vector((p.x * 14, p.y * 14, p.z * 2.0))) > 0.6: c = c.lerp(C["rust"], 0.3)   # kept bright: rust only low on the legs
        if _nz.noise(p * 11 + Vector((3, 3, 3))) > 0.7 and n.dot(PSX_LIGHT) > -0.1: c = c.lerp(C["platel"], 0.5)   # a few bright scuffs
        return lit(c, n, ao, metal=True, grime=0.4 * max(0.0, (0.45 - p.z) / 0.4), p=p)
    def mail(p, n, ao):   # mail in scalloped rows (a texel or more wide, no fine noise), each row lit along its top
        r_ = (p.z * 45 + 0.3 * abs(math.sin(math.atan2(p.x, -p.y) * 16))) % 1.0
        if r_ < 0.3: return C["ink"]
        return lit(C["maill"] if r_ > 0.7 and n.dot(PSX_LIGHT) > -0.2 else C["mail"], n, ao, metal=True, p=p)
    def pcross(u, v, s, g=0.0):   # inside a patriarchal cross of size s at (u across, v up), grown by g
        return abs(u) < 0.13 * s + g and abs(v) < 0.5 * s + g or abs(u) < 0.36 * s + g and abs(v + 0.02 * s) < 0.08 * s + g or abs(u) < 0.24 * s + g and abs(v - 0.26 * s) < 0.07 * s + g
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z
        if base == "iron":   # the helm: the slit, breaths, a rivet row round the brow, a light ridge
            q = p - Vector((c0.x, c0.y, 0)); a = math.degrees(math.atan2(q.x, -q.y))
            if abs(a) < 70 and abs(z - zs) < 0.011 and abs(q.x) > 0.014: return C["ink"]                 # the sight slit
            if abs(a) < 70 and 0.011 <= z - zs < 0.022 and abs(q.x) > 0.014: return lit(C["platel"], n, ao, metal=True, p=p)   # its lit brow
            if -62 < a < -14 and zs - 0.1 < z < zs - 0.03:                                              # breaths on the right cheek: three rows of slots
                if (z * 40) % 1.0 < 0.45 and abs(math.remainder(a, 12)) < 3.5: return C["ink"]
            if abs(z - (zs + 0.04)) < 0.012:   # a brass-riveted band round the brow
                dd = math.hypot(abs(math.remainder(a, 24)) * 0.0024, z - (zs + 0.04))
                if dd < 0.008: return C["brassl"] if z > zs + 0.04 else C["brass"]
                if dd < 0.012: return C["ink"]
            if abs(z - hb1) < 0.007: return C["ink"]                                                     # the seam to the cone
            if hb1 - 0.02 < z < hb1 - 0.007: return lit(C["platel"], n, ao, metal=True, p=p)            # the barrel's lit top edge
            if z > hb1 and abs(math.remainder(a, 90)) < 3.0: return lit(C["platel"] if math.remainder(a, 180) < 0 or abs(a) < 10 else C["plated"], n, ao, metal=True, p=p)   # the cone's welded ridges
            if z < hb0 + 0.012: return C["ink"]
            if z < hb0 + 0.04:   # the lower rim: a row of rivets for the aventail
                dd = math.hypot(abs(math.remainder(a, 20)) * 0.0024, z - (hb0 + 0.026))
                if dd < 0.007: return C["brassl"]
                if dd < 0.011: return C["ink"]
            return pl(p, n, ao)
        if base == "mail": return mail(p, n, ao)
        if base == "brass" or base == "gilt": return psx_kit(C, base, p, n, ao)
        if base == "charge": return C["chargel"] if n.dot(PSX_LIGHT) > 0.5 else C["charge"]
        if base == "parchment":
            if (z * 50) % 1.0 < 0.35 and abs(x - round(x / 0.03) * 0.03) < 0.009: return C["ink"]   # lines of script
            return C["parchment"] if n.dot(PSX_LIGHT) > -0.2 else C["parchmentd"]
        if base == "blade":   # the blade: bright edges, a dark fuller with engraved script, a little blood near the point
            if abs(x - sx_) < 0.006: return C["ink"] if (z * 50) % 1.0 < 0.35 and z > 0.2 else C["plated"]
            if z < 0.2:
                b = psx_blood(C, p, 0.1)
                if b is not None: return b
            return lit(C["bladel"] if abs(x - sx_) > 0.02 else C["blade"], n, ao, metal=True, p=p)
        if base == "engplate" and (min((p - c_).length for c_ in cops) < 0.09 if cops else False):   # a knee cop: rim, rivet
            c_ = min(cops, key=lambda c: (p - c).length); q = p - c_
            if abs(q.z) > 0.052 or abs(q.x) > 0.048: return C["ink"]
            if abs(q.z) > 0.04 or abs(q.x) > 0.036: return lit(C["giltl"] if q.z > 0 else C["gilt"], n, ao, metal=True, p=p)   # a gilt rim
            if math.hypot(q.x, q.z - 0.015) < 0.01: return C["brassl"]
            return pl(p, n, ao, light=q.z > 0.03)
        for fr_ in shells:   # a pauldron lame: a rolled rim, rivets
            t, a = fr_(p)
            if base == "engplate" and -0.08 < t < 1.08 and abs(a) < 118 and z > 1.2:
                if t > 0.88 or abs(a) > 96: return C["ink"] if t > 0.95 or abs(a) > 102 else lit(C["giltl"] if n.dot(PSX_LIGHT) > 0.2 else C["gilt"], n, ao, metal=True, p=p)   # gilt-edged
                if abs(t - 0.75) < 0.06 and (a / 20) % 1.0 < 0.3: return C["brassl"]
                return pl(p, n, ao)
        if base == "engplate": return pl(p, n, ao)
        if base == "leather" and segd(p, Vector((sx_, sy_, gz)), Vector((sx_, sy_, gz + 0.22)))[0] < 0.03:   # the grip, bound
            return C["ink"] if (z * 45) % 1.0 < 0.3 else lit(C["leatherl"], n, ao, p=p)
        if base not in ("plate", "boots", "leather"): return psx_kit(C, base, p, n, ao) or lit(C["metal"], n, ao, p=p)
        # ---- the armoured body ----
        for s_, (fc_, fd) in FISTS.items():   # steel gauntlets: finger lames, a flared cuff
            if (p - fc_).length < 0.075:
                along = (p - fc_).dot(fd)
                if along < -0.03: return C["ink"] if along > -0.04 else pl(p, n, ao, light=along > -0.055)
                if abs(along - 0.005) < 0.009: return C["brassl"] if ((p - fc_).z * 45) % 1.0 < 0.45 else C["ink"]   # knuckle rivets
                if (along * 40) % 1.0 < 0.3: return C["ink"]
                return pl(p, n, ao, light=(along * 40) % 1.0 < 0.55 and n.dot(PSX_LIGHT) > -0.2)
        if z < 0.15:   # sabatons: lames, a dark sole, mud caked over the toes
            if z < 0.022: return lit(C["sole"], n, ao, p=p)
            if z < 0.032 or (z * 26) % 1.0 < 0.2: return C["ink"]
            if z < 0.06 and _nz.noise(Vector((x * 18, y * 18, z * 6))) > -0.1: return lit(C["mud"].lerp(C["sole"], 0.3), n, ao, p=p)
            return pl(p, n, ao, light=(z * 26) % 1.0 < 0.36 and n.dot(PSX_LIGHT) > -0.2)
        side_, along, ad = psx_arm(p)
        on_arm = ad < 0.08 and (abs(x) > 0.17 or y < -0.17 or z > 1.43) and z > 0.98
        if on_arm:   # the breast just behind the forearms is not arm: the surface must face away from the arm's axis
            wr_ = FISTS[side_][0]; a_, b_ = (JOINTS["upperarm01." + side_], JOINTS["lowerarm01." + side_]) if along < 1.0 else (JOINTS["lowerarm01." + side_], wr_)
            _, t_ = segd(p, a_, b_); r_ = p - (a_ + (b_ - a_) * t_)
            on_arm = r_.length < 1e-6 or r_.normalized().dot(n) > 0.35 and (along >= 1.0 or abs(x) > 0.15)   # the upper arms reach forward past the breast
        if on_arm:   # rerebrace lames, a round couter with a brass boss, a vambrace with two brass bands
            if abs(along - 1.0) < 0.13:
                if abs(along - 1.0) > 0.11: return C["ink"]
                if math.hypot(*(p - JOINTS["lowerarm01." + side_]).to_2d()) < 0.02 and abs(along - 1.0) < 0.04: return C["brassl"]
                return pl(p, n, ao, light=abs(along - 1.0) < 0.04)
            if along < 1.0:   # the lames, each lit along its overlapping lower edge
                f_ = (along * 3) % 1.0
                if f_ < 0.13: return C["ink"]
                return pl(p, n, ao, light=f_ > 0.84)
            for b_ in (1.3, 1.7):
                if abs(along - b_) < 0.045: return C["ink"] if abs(along - b_) > 0.03 else (C["brassl"] if n.dot(PSX_LIGHT) > 0.2 else C["brass"])
            return pl(p, n, ao)
        if z < 0.98:   # the legs: mail at the hips and behind the knee, cuisses with a lit edge, greaves with a ridge and hinge rivets
            kz = JOINTS["lowerleg01.L"].z; lx = JOINTS["lowerleg01." + ("L" if x > 0 else "R")].x
            if z > 0.86: return mail(p, n, ao)
            if abs(z - kz) < 0.06 and n.y > 0.5: return mail(p, n, ao)
            if abs(z - 0.86) < 0.008: return C["ink"]
            if 0.838 < z <= 0.852: return lit(C["platel"], n, ao, metal=True, p=p)                      # the cuisse's rolled top
            if abs(z - (kz + 0.07)) < 0.007: return C["ink"]
            if abs(z - (kz - 0.08)) < 0.007: return C["ink"]                                             # the greave's top
            if abs(n.y) < 0.3 and abs(n.x) > 0.55 and z < kz - 0.08:   # its hinge: three rivets down the outside
                b_ = psx_dot(p, [Vector((x, y, kz - 0.14 - 0.09 * i_)) for i_ in range(3)], C, 0.009)
                if b_ is not None: return b_
            if n.y < -0.5 and abs(x - lx) < 0.011: return lit(C["platel"], n, ao, metal=True, p=p)     # the lit ridge,
            if n.y < -0.5 and 0.011 <= (x - lx) * (1 if x > 0 else -1) < 0.02: return lit(C["plated"], n, ao, metal=True, p=p)   # its shadow side
            return pl(p, n, ao)
        if z < 1.03:   # the sword belt: a brass buckle and studs
            if z < 0.986 or z > 1.026: return C["ink"]
            if y < 0 and abs(x) < 0.03: return C["ink"] if (abs(x) > 0.024 or z < 0.993 or z > 1.019) else (C["brassl"] if z > 1.006 else C["brass"])
            if abs(math.remainder(math.degrees(math.atan2(x, -y)), 30)) < 3: return C["brassl"] if z > 1.006 else C["brass"]
            return lit(C["leatherl"] if z > 1.016 else C["leather"], n, ao, p=p)
        top_ = nk.z + 0.01 - 2.5 * x * x   # high, so the aventail hides the mail above it
        if z > top_: return mail(p, n, ao)                                                            # mail above the neckline
        if z > top_ - 0.02: return lit(C["giltl"] if y < 0 and n.dot(PSX_LIGHT) > 0.2 else C["gilt"], n, ao, metal=True, p=p)   # its gilt trim
        if y < 0:   # the breastplate: a ridge, gilt-trimmed armholes, rivets, a clean gilt patriarchal cross, fauld lames below
            q = Vector((x, 0, z - 1.25))
            if pcross(q.x, q.z, 0.24): return C["giltl"] if n.dot(PSX_LIGHT) > 0.3 and q.x < 0 else C["gilt"]
            if pcross(q.x, q.z, 0.24, 0.011): return C["ink"]
            if z < 1.1:   # the fauld: two lames, each lit along its lower edge, riveted at the ends
                f_ = (z - 1.03) / 0.035 % 1.0
                if f_ < 0.25: return C["ink"]
                b = psx_dot(p, [Vector((sx * 0.12, y, 1.03 + 0.035 * (math.floor((z - 1.03) / 0.035) + 0.6))) for sx in (-1, 1)], C, 0.0085)
                if b is not None: return b
                return pl(p, n, ao, light=f_ < 0.42)
            if abs(z - 1.1) < 0.007: return C["ink"]
            b = psx_dot(p, [Vector((sx * 0.14, y, rz)) for sx in (-1, 1) for rz in (1.14, 1.24, 1.34)], C, 0.0085)
            if b is not None: return b
            if -0.012 < x < 0.0: return lit(C["platel"], n, ao, metal=True, p=p)                       # the ridge: lit on the light side,
            if 0.0 <= x < 0.009: return lit(C["plated"], n, ao, metal=True, p=p)                        # shadowed on the other
            if abs(abs(x) - 0.175) < 0.012 and z > 1.18: return C["gilt"] if abs(abs(x) - 0.175) < 0.007 else C["ink"]   # gilt trim at the armholes
            return pl(p, n, ao)
        if abs(n.x) > 0.8:   # the side straps, buckled
            for sz in (1.12, 1.28):
                if abs(z - sz) < 0.016:
                    if abs(z - sz) > 0.011: return C["ink"]
                    return C["brassl"] if abs(y) < 0.012 else lit(C["leather"], n, ao, p=p)
        if abs(x) < 0.012:   # the backplate's spine: a raised ridge, lit on one side
            return C["ink"] if abs(x) > 0.008 else lit(C["platel"] if x < 0 else C["plated"], n, ao, metal=True, p=p)
        if z < 1.1:   # the back fauld's lames
            f_ = (z - 1.03) / 0.035 % 1.0
            if f_ < 0.25: return C["ink"]
            return pl(p, n, ao, light=f_ < 0.42)
        if abs(z - 1.1) < 0.007: return C["ink"]
        return pl(p, n, ao)
    PAINT = paint

def heretic_trooper():
    # Heretic Trooper (2026-11-13, first figure of the Heretics, class A, 25 mm): an original renegade WWI infantryman in
    # the setting's genre, on the owner's Heretic references (2026-11-13), not a copy of any miniature or artwork.
    # Painted PSX look on the shared WWI service dress (ww1_paint) in grey-blue, the shins thick with pale wraps laid
    # round and round. A rust-red steel helm with a short peak and a flared skirt low over the ears and the nape, a daubed
    # mark on its front (Helmet, painted); the gas mask painted on the hood with pale glass lenses, its filter drum solid
    # and a ribbed hose down the left chest to a red canister on the belt (Chest, Hip). Rust-red lames painted over the
    # tunic's chest under two leather braces, a tall solid plaque with the mark high on the right breast (Chest). A thick
    # scarf round the neck falling as a ragged cape over the left shoulder and the back, in the seat colour (Accent).
    # Braced wide, a jagged saw-backed blade raised in the right hand (Weapon), a pistol with a drum under it levelled in
    # the left (Weapon2); a rust pauldron with two spikes on the sword shoulder (Chest); a skull and a bound pale effigy on
    # the belt (Hip); barbed wire wound round the right forearm and the helm, old blood and mud painted.
    # Reworked 2026-11-16 on the owner's word and twelve more references (the first version threw a stick grenade under a
    # bowl-shaped helm, thin in the leg and the neck). The same day, the owner: "more cool and edgy": the blade and
    # pistol instead of the rifle in both hands, a near-black uniform, lenses lit red, the pauldron, a longer torn cape.
    # Then, the owner: a faceless black-coated shock trooper with burning eyes, "but WW1": a long black greatcoat open at
    # the front (Robe), the lenses burning amber with their glow on the mask, a blackened helm, hunched over the rifle in
    # both hands again, the saw-backed blade hung at the right hip (Weapon2); no pistol.
    global BODY_BUDGET, TEX_SIZES, PAINT, HEAD_SEGS, HEAD_RINGS, ACCENT_PAINT
    BODY_BUDGET = 820; TEX_SIZES = {"Body": 1024, "Robe": 512, "Helmet": 512, "Weapon": 512, "Weapon2": 512, "Chest": 512, "Hip": 512}; HEAD_SEGS, HEAD_RINGS = 12, 9
    from mathutils import noise as _nz
    import bmesh as _bm
    import random as _random
    M.setdefault("effigy", mat("effigy", "c8b8a0", 0.6, 0))
    for k_ in ("pauldron", "sawblade", "eyepiece"): M.setdefault(k_, mat(k_, "7a7c80", 0.3, 18))
    for k_ in ("muzzle", "patch"): M.setdefault(k_, mat(k_, "4a4a44", 0.8, 0))
    def pose(r):
        legs(r, L=(0.16, -0.28, 10), R=(-0.18, 0.24, 34), drop=0.06, heel={"R": 0.05})
        human.aim(r, "spine03", P(0.0, -0.16, 1.4))                       # hunched over the rifle
        human.reach(r, "R", P(-0.34, 0.08, 1.18), P(-0.2, -0.14, 1.1))    # the right hand at the rifle's grip, by the hip
        human.reach(r, "L", P(0.3, -0.2, 1.18), P(0.08, -0.44, 1.2))      # the left under its fore-end, ahead
    global TWIST, LOOK; TWIST, LOOK = -12, 0   # no head turn: the mask's hose runs from the head to the belt
    hands, hp, top = human_body(pose, dress=WW1_DRESS, head="hood", mitts="leather", shape="male-young-averagemuscle-averageweight")
    human_ = bpy.data.objects["human"]
    for v in human_.data.vertices:   # the shins thick with wraps
        if 0.1 < v.co.z < 0.46: v.co += v.normal * 0.014 * math.sin(math.pi * (v.co.z - 0.1) / 0.36)
    ww1_uniform(bands=False)
    toeless_feet()
    module("Robe")   # the greatcoat's skirt: from the belt to the top of the wraps, open at the front
    coat = cloth_cone(0, 0, 0.99, 0.41, 0.17, 0.275, "robe", sy=0.85, keep=FRONT(15), ragged=0.05, rnd=_random.Random(1918), tris=200, thick=0.012, rows=9)
    HEM = hem_line(coat)
    module("Body")
    # the scarf and cape: a thick ring round the neck, then over the left shoulder and down the back, open on the right
    # and over the chest
    def scarf(a, z): a = math.remainder(a, 2 * math.pi); return z > NECK.z - 0.075 or a > 0.9 or a < -2.5
    cape = cloth_cone(NECK.x, NECK.y + 0.015, NECK.z + 0.05, 0.6, 0.085, 0.3, "accent", sy=0.9, keep=scarf, ragged=0.16, rnd=_random.Random(1917),
                      tris=300, mono=False, thick=0.02, segs=32, extra=(coat,))   # over the greatcoat: it showed through the hem
    # the cape's marks, in its baked shading (the owner, 2026-11-16: "add more details to cape"): mud up from the hem,
    # the shadows of its folds, stains, and the turns of the scarf round the neck
    nz0 = NECK.z
    def cape_marks(p):
        k = 0.7 + 0.3 * sstep((p.z - 0.62) / 0.3)                                         # mud and wet, dark at the hem
        k *= 1 - 0.26 * max(0.0, _nz.noise(Vector((p.x * 13, p.y * 13, p.z * 1.6))))       # folds, running down
        if _nz.noise(p * 8 + Vector((3, 1, 7))) > 0.42: k *= 0.82                         # stains
        if p.z > nz0 - 0.09 and math.sin((p.z - nz0) * 2 * math.pi / 0.045) < -0.2: k *= 0.8    # the scarf's turns
        return k
    ACCENT_PAINT = cape_marks
    def on_cape(a_, z_, out=0.014):   # a point just off the cape's outside (0.026 stood the patch off it) at that angle (0 the front, +pi/2 the left) and height
        u_ = Vector((math.sin(a_), -math.cos(a_), 0)); ok, at_, *_ = cape.ray_cast(Vector((NECK.x, NECK.y + 0.015, z_)) + u_, -u_)
        return at_ + u_ * out if ok else None
    fb = FACE_BOX; MC = fb["mid"] - fb["fwd"] * 0.048 - fb["up"] * 0.02   # the mask's centre, as ww1_painted_mask()
    mask = ww1_painted_mask(glow=True)   # leaves the Helmet module current
    dn = (fb["fwd"] * 0.85 - fb["up"] * 0.5).normalized(); DRUM = MASK   # the can's far end, where the hose leaves it
    # the helm: a dome, a short peak over the eyes, the skirt flared and low over the ears and the nape. Built in the
    # head's own frame and sized from the head (the owner, 2026-11-16: "make the helmet and the head look more natural
    # together", "the proportions are weird": it was level over a bowed head and twice the head's width).
    hd = [MODULES["Helmet"][0].matrix_world @ v.co - fb["mid"] for v in MODULES["Helmet"][0].data.vertices]   # the head, from eye level
    hw = max(abs(q.dot(fb["ax"])) for q in hd); f0, f1 = min(q.dot(fb["fwd"]) for q in hd), max(q.dot(fb["fwd"]) for q in hd)
    hd_, topu = (f1 - f0) / 2, max(q.dot(fb["up"]) for q in hd)   # half its depth, its crown above the eyes
    hc = fb["mid"] + fb["fwd"] * ((f0 + f1) / 2) + fb["up"] * 0.008   # the painter's origin: the crease is 0.062 above it
    n_ = 14; hv = []
    for j, (du, gap, k_) in enumerate(((-0.053, 0.042, 1.0), (0.062, 0.018, 1.0), (0.062 + (topu - 0.05) * 0.6, 0.018, 0.85), (topu + 0.012, 0.018, 0.5))):
        for k in range(n_):
            th = 2 * math.pi * k / n_; side_ = min(1.0, max(0.0, (abs(math.remainder(th, 2 * math.pi)) - math.radians(48)) / math.radians(30)))   # 0 at the front, 1 from the ears back
            u_ = du + (0.097 * (1 - side_) if j == 0 else 0.0)                    # the rim: at the brow in front, low from the ears back
            g_ = gap - (0.012 * (1 - side_) if j == 0 else 0.0)                   # the peak short, the skirt flared
            hv.append(tuple(hc + fb["ax"] * ((hw + g_) * k_ * math.sin(th)) + fb["fwd"] * ((hd_ + g_) * k_ * math.cos(th)) + fb["up"] * u_))
    hv.append(tuple(hc + fb["up"] * (topu + 0.027)))
    hf = [(j * n_ + k, j * n_ + (k + 1) % n_, (j + 1) * n_ + (k + 1) % n_, (j + 1) * n_ + k) for j in range(3) for k in range(n_)]
    hf += [(3 * n_ + k, 3 * n_ + (k + 1) % n_, 4 * n_) for k in range(n_)]
    me = bpy.data.meshes.new("helm"); me.from_pydata(hv, [], hf); me.validate()
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); me.update()   # facing out
    ho = bpy.data.objects.new("helm", me); scn.collection.objects.link(ho); ho.modifiers.new("sol", "SOLIDIFY").thickness = 0.012; add(ho, "helmet")
    skirts_ = [o for o in MODULES["Body"] if o.name.startswith("cloth")] + [coat]
    def surf(o_, d_, out=0.012):   # the outermost point of the body or the tunic skirt seen from o_ along d_
        best = None
        for ob in (human_, *skirts_):
            ok, at, *_ = ob.ray_cast(o_, d_)
            if ok and (best is None or (at - o_).length < (best - o_).length): best = at
        return (best if best is not None else o_ + d_ * 0.9) - d_ * out
    def front(x_, z_, out=0.0): return surf(Vector((x_, -1.0, z_)), Vector((0, 1, 0)), 0.0) + Vector((0, -out, 0))
    module("Hip")
    CAN = front(0.125, 0.97, 0.04)                                                         # the mask's red canister, left of the clasp
    bar(CAN - Vector((0, 0, 0.07)), CAN + Vector((0, 0, 0.07)), 0.036, "bomb", sides=8)
    bar(CAN + Vector((0, 0, 0.07)), CAN + Vector((0, 0, 0.095)), 0.016, "metal", sides=5)
    SK = front(-0.02, 0.9, 0.04)                                                           # a skull hung from the belt
    sphere(tuple(SK), 0.046, "bone", (0.85, 0.95, 1.05), seg=8, rings=6)
    EF = front(-0.12, 0.93, 0.03)                                                          # a pale effigy bound in red thread, hung by its neck
    sphere(tuple(EF + Vector((0, 0, 0.04))), 0.026, "effigy", seg=6, rings=4)
    box(tuple(EF + Vector((0, 0, -0.012))), (0.04, 0.03, 0.07), "effigy")
    module("Chest")
    # a field sign stitched to the cape's back: a rag of pale linen, the mark daubed on it
    PA, PZ, pa_, pz_ = 2.2, 1.13, 0.27, 0.1   # its centre (angle, height), half its width (angle) and height: clear of the fold at the cape's back edge
    grid = [[on_cape(PA + pa_ * (i - 1.5) / 1.5, PZ + pz_ * (j - 2) / 2) for i in range(4)] for j in range(5)]
    if all(q_ is not None for row_ in grid for q_ in row_):
        me = bpy.data.meshes.new("patch"); me.from_pydata([tuple(q_) for row_ in grid for q_ in row_], [], [(j * 4 + i, j * 4 + i + 1, (j + 1) * 4 + i + 1, (j + 1) * 4 + i) for j in range(4) for i in range(3)])
        bm = _bm.new(); bm.from_mesh(me)
        for f_ in bm.faces:   # facing out from the neck's axis
            c_ = f_.calc_center_median()
            if f_.normal.dot(Vector((c_.x - NECK.x, c_.y - NECK.y, 0))) < 0: f_.normal_flip()
        bm.to_mesh(me); bm.free(); me.update()
        po = bpy.data.objects.new("patch", me); scn.collection.objects.link(po); add(po, "patch")
    else: print("PATCH missed the cape")
    HOSE = hose([DRUM - dn * 0.02, DRUM + dn * 0.05 + Vector((0.02, 0, -0.03)), front(0.07, 1.33, 0.03), front(0.1, 1.2, 0.028),
                 front(0.125, 1.1, 0.03), CAN + Vector((0, 0, 0.09))], 0.019, "rubber", sides=5)
    PL = front(-0.095, 1.325, 0.014)                                                       # the tall plaque, high on the right breast
    box(tuple(PL), (0.085, 0.022, 0.15), "plate", rot=(0.14, 0, 0.05))
    PLR = arm_plates("R", ["pauldron"], plates=((0.012, 0.0, 0.11), (0.0, 0.06, 0.11)), room=0.02, cloth=(cape,))   # a rust pauldron on the right shoulder, two spikes (the scarf pressed in under it)
    for sa in (-28, 28):
        at_, u_ = plate_point(PLR[0], 0.55, sa, 0.04)
        bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.02, radius2=0.0, depth=0.09, location=tuple(at_), rotation=u_.to_track_quat('Z', 'Y').to_euler())
        add(bpy.context.object, "iron")
    module("Weapon")
    RH, hl = FISTS["R"][0], FISTS["L"][0]; d = (hl - RH).normalized()
    butt, muz = RH - d * 0.24, hl + d * 0.31; tip = muz + d * 0.15
    ww1_rifle(RH, hl, back=0.24, ahead=0.31, bayonet=0.15)   # its tip inside the 25 mm base
    module("Weapon2")
    # the blade, hung bare at the right hip: a heavy chopper, its edge bellied, its back cut into saw teeth
    BF = surf(Vector((-1.0, 0.03, 0.97)), Vector((1, 0, 0)), 0.03); bd = Vector((-0.1, 0.3, -0.95)).normalized()
    be = Vector((0.1, -1, -0.3)); be = (be - bd * be.dot(bd)).normalized()                 # the way its edge faces: ahead
    st = [(0.075, -0.014, 0.02), (0.14, -0.03, 0.03), (0.2, -0.012, 0.036), (0.27, -0.034, 0.044), (0.34, -0.014, 0.05),
          (0.41, -0.036, 0.054), (0.48, -0.014, 0.05), (0.55, -0.03, 0.036), (0.64, 0.004, 0.006)]   # along it, its back, its edge
    bv = [tuple(BF + bd * t_ + be * e_) for t_, eb, ee in st for e_ in (eb, ee)]
    me = bpy.data.meshes.new("saw"); me.from_pydata(bv, [], [(2 * k, 2 * k + 1, 2 * k + 3, 2 * k + 2) for k in range(len(st) - 1)])
    bo = bpy.data.objects.new("saw", me); scn.collection.objects.link(bo)
    sm = bo.modifiers.new("sol", "SOLIDIFY"); sm.thickness = 0.012; sm.offset = 0; add(bo, "sawblade")
    bar(BF - bd * 0.07, BF + bd * 0.07, 0.013, "leather", sides=4)
    bar(BF + bd * 0.07 - be * 0.045, BF + bd * 0.07 + be * 0.055, 0.011, "iron", sides=4)
    module("Body")
    C = psx_palette(**{**WW1, **KIT, **dict(tunic="262b31", tunicd="15181c", tunicl="3a424b", breeches="22262b", breechesd="131518",
                                           robe="23282e", robed="121418", robel="363d46", helmk="33312e", helmkl="4d4a45",
                                           puttee="6e654f", putteed="443d2e", pale="8c8268", effigy="c8b8a0", effigyd="8e8068", webbing="3e2f24", webbingd="241a12",
                                           webbingl="574333", cloth="4a4238", clothd="2e2922", clothl="5f5648",
                                           hood="403c34", hoodd="2b2822", mask="232523", maskd="131413", maskl="5a5e56", linen="9a9078", linend="6e6652", lens="ff8c1a", lensd="e86a0a", lensl="ffe08a",
                                           helm="5e3018", helmd="3a1c0e", helml="7c4426", can="7a2018", canl="a03426", rubber="2e302c")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def glyph(qx, qz, w_):   # the trooper's mark: an arrow driven downward, a dot each side
        return (abs(qx) < w_ and -0.03 < qz < 0.034) or (-0.032 < qz < -0.008 and abs(abs(qx) - (qz + 0.032)) < w_ * 0.9) \
            or math.hypot(abs(qx) - 0.02, qz - 0.012) < w_
    def detail(base, p, n, ao):   # this figure's own parts and painted marks (None: not here)
        x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        def lt(c_, metal=False, grime=0.0): return lit(c_, n, ao, metal, grime, p)
        def rusty(k_=0.6, runs=True):   # rust-red steel: chipped to bare metal, dark runs
            if _nz.noise(p * 55) > k_: return lt(C["metal"])
            if runs and _nz.noise(Vector((x * 40, y * 40, z * 8))) > 0.42: return lt(C["helmd"])
            return lt(C["helml"] if s_ > 0.6 else C["helm"])
        if base == "patch":   # pale linen, frayed dark at the edge, stitched on with black thread, the mark's arrow daubed in ink (no dots: with them it read as a face)
            pu = math.remainder(math.atan2(x - NECK.x, -(y - NECK.y - 0.015)) - PA, 2 * math.pi) / pa_; pv = (z - PZ) / pz_
            m_ = max(abs(pu), abs(pv))
            if m_ > 0.93: return lt(C["linend"])
            if m_ > 0.8 and m_ < 0.86 and (((pu if abs(pv) > abs(pu) else pv) * 4.5) % 1.0) < 0.55: return C["ink"]
            if (abs(pu) < 0.13 and -0.38 < pv < 0.5) or (-0.48 < pv < -0.1 and abs(abs(pu) - (pv + 0.48) * 0.8) < 0.12): return C["ink"] if _nz.noise(p * 60) > -0.5 else lt(C["linend"])
            if _nz.noise(p * 30) > 0.4: return lt(C["linend"])
            return lt(C["linen"])
        if base == "hood":   # the hood of proofed canvas, the black rubber face piece on it, the straps that hold it
            q = p - MC; a, u, f = q.dot(fb["ax"]), q.dot(fb["up"]), q.dot(fb["fwd"])
            if f > -0.01:
                dd = min(math.hypot(a - ex, u - 0.03) for ex in (-0.038, 0.038))
                e = (a / 0.088) ** 2 + ((u + 0.015) / 0.122) ** 2
                if e < 1.0:
                    if dd < 0.03: return C["ink"]                                            # under an eyepiece
                    if dd < 0.05: return C["mask"].lerp(C["lens"], 0.65 * (1 - (dd - 0.03) / 0.02))   # the lenses' glow thrown on the rubber
                    if e > 0.9: return C["ink"]
                    if e > 0.8: return lt(C["maskl"])                                        # its rolled edge
                    if abs(a) < 0.004 and u < -0.03: return C["ink"]
                    return lt(C["maskd"] if math.sin(a * 220 + u * 60) > 0.8 and abs(a) > 0.045 else C["mask"])
            for su in (0.04, -0.06):   # the straps round the head, a buckle on each side
                if abs(u - su) < 0.012 and f < 0.035:
                    if abs(f + 0.02) < 0.009 and abs(u - su) < 0.009: return C["brassl"] if s_ > 0.2 else C["brass"]
                    return C["ink"] if abs(u - su) > 0.008 else lt(C["leatherl"] if s_ > 0.5 else C["leather"])
            if abs(a) < 0.003 and f < 0: return lt(C["hoodd"])                               # the hood's seam down the back
            return lt(C["hoodd"] if _nz.noise(Vector((p.x * 30, p.y * 30, p.z * 90))) > 0.35 else C["hood"])
        r = mask(C, base, p, n, ao)   # the filter drum
        if r is not None: return r
        if base == "robe":   # the greatcoat: a turned front edge with a worn lip, folds, blood and mud to the hem
            a_ = abs(math.degrees(math.atan2(x, -y)))
            if a_ < 21 and z - HEM(p) > 0.03: return C["ink"] if a_ > 19.4 else lt(C["robel"])
            return psx_robe(C, "robe", p, n, ao, HEM, blood=0.3)
        if base == "helmet":   # rust, a dark rolled rim, a vent lug each side, the mark daubed pale on the front
            q = p - hc; th = math.atan2(q.dot(fb["ax"]), q.dot(fb["fwd"])); q = Vector((q.dot(fb["ax"]), -q.dot(fb["fwd"]), q.dot(fb["up"])))   # in the head's frame
            if n.dot(fb["up"]) < -0.3: return lt(C["helmd"])
            if abs(th) < 0.5 and 0.085 < q.z < 0.132 and glyph(th * 0.1 / 0.55, (q.z - 0.109) / 0.55, 0.007): return C["pale"] if _nz.noise(p * 70) > -0.35 else lt(C["helm"])
            if abs(abs(th) - 1.45) < 0.09 and abs(q.z - 0.075) < 0.011: return C["ink"] if math.hypot((abs(th) - 1.45) * 0.12, q.z - 0.075) > 0.007 else C["metall"]
            if abs(q.z - 0.064) < 0.004 and abs(th) > 0.9: return lt(C["helmd"])   # the crease where the skirt flares
            wz = q.z - 0.069 - 0.004 * math.sin(th * 9)   # barbed wire wound round the crown above the crease, twice
            for w0 in (0.0, 0.012):
                if abs(wz - w0) < 0.0035: return C["ironl"] if (th * 7 + w0 * 40) % 1.0 < 0.22 else C["ink"]
            if 1.9 < th < 2.6 and abs(((q.z - 0.06 - (th - 1.9) * 0.09) / 0.02) % 1.0 - 0.5) < 0.1 and 0.07 < q.z < 0.14: return C["metall"]   # three claw scores, bright
            if _nz.noise(p * 55) > 0.62: return lt(C["metal"])                       # blackened steel, chipped, rust running down it
            if _nz.noise(Vector((x * 40, y * 40, z * 8))) > 0.32: return lt(C["helm"])
            return lt(C["helmkl"] if s_ > 0.6 else C["helmk"])
        if base == "effigy":   # pale wax, red thread wound round it, two ink stitches for a face
            q = p - EF
            if q.z > 0.02: return C["ink"] if q.y < -0.012 and abs(q.z - 0.042) < 0.004 and 0.004 < abs(q.x) < 0.014 else lt(C["effigy"] if s_ > -0.1 else C["effigyd"])
            if ((q.z + q.x * 0.5) * 55) % 1.0 < 0.28: return C["charge"] if s_ > -0.2 else C["charged"]
            return lt(C["effigy"] if s_ > -0.1 else C["effigyd"])
        if base == "rubber":   # the hose, ribbed
            i_ = min(range(len(HOSE) - 1), key=lambda k: segd(p, HOSE[k], HOSE[k + 1])[0])
            return C["ink"] if (i_ + segd(p, HOSE[i_], HOSE[i_ + 1])[1]) % 1.0 < 0.35 else lt(C["rubber"])
        if base in ("bomb", "metal") and (p - CAN).length < 0.13:   # the canister: red paint, two pressed rims, a stencilled square
            t = z - CAN.z
            if base == "metal": return lt(C["metall"] if s_ > 0.4 else C["metal"], metal=True)
            if abs(n.z) > 0.7: return lt(C["helmd"])
            if abs(abs(t) - 0.045) < 0.005: return C["ink"]
            if n.y < -0.5 and abs(x - CAN.x) < 0.012 and abs(t) < 0.014: return C["bonel"] if abs(x - CAN.x) < 0.008 and abs(t) < 0.01 else C["ink"]
            if _nz.noise(p * 60) > 0.55: return lt(C["metal"], metal=True)
            return lt(C["canl"] if s_ > 0.55 else C["can"])
        if base == "plate" and (p - PL).length < 0.12:   # the plaque: a raised rim, four rivets, the mark scratched bright
            q = p - PL; e = max(abs(q.x) / 0.0425, abs(q.z) / 0.075)
            if n.y > -0.4: return lt(C["helmd"])
            if e > 0.92: return C["ink"]
            if e > 0.8: return lt(C["helml"] if q.z > 0 else C["helmd"])
            if math.hypot(abs(q.x) - 0.027, abs(q.z) - 0.055) < 0.005: return C["metall"]
            if glyph(q.x / 1.5, q.z / 1.5, 0.0042): return C["bonel"] if _nz.noise(p * 80) > -0.4 else C["helml"]
            return rusty(0.7)
        if base == "bone" and (p - SK).length < 0.08:   # the skull: sockets, nose and teeth to the front
            q = p - SK
            if q.y < -0.01:
                if min(math.hypot(q.x - ex, q.z - 0.008) for ex in (-0.016, 0.016)) < 0.011: return C["ink"]
                if abs(q.x) < 0.005 - (q.z + 0.02) * 0.3 and -0.02 < q.z < -0.006: return C["ink"]
                if q.z < -0.03 and (q.x * 110) % 1.0 < 0.3: return C["ink"]
            return psx_kit(C, "bone", p, n, ao)
        if base == "sawblade":   # black iron, a ground bright edge, wet blood up half of it
            q = p - BF; t = q.dot(bd); e = q.dot(be)
            ee = 0.02 + 0.034 * math.sin(min(1.0, max(0.0, (t - 0.075) / 0.5)) * math.pi * 0.75)
            if e > ee - 0.016:
                if t > 0.25 and _nz.noise(p * 34) > -0.25: return C["blood"] if _nz.noise(p * 60) > 0 else C["bloodd"]
                return lt(C["metall"], metal=True)
            if e > ee - 0.021: return C["ink"]
            if t > 0.4 and _nz.noise(p * 26) > 0.15: return C["bloodd"]
            return lt(C["irond"] if _nz.noise(p * 45) > 0.2 else C["iron"], metal=True)
        if base == "pauldron":   # rust, a dark rolled rim, a light edge above it, rivets round it
            r_ = plate_rim(p, PLR)
            if r_ is not None: return C["ink"] if r_ == "ink" else (lt(C["helml"]) if r_ == "edge" else C["metall"])
            return rusty(0.58)
        if base in ("wood", "metal", "iron") and segd(p, butt, tip)[0] < 0.06:   # the rifle
            t = (p - RH).dot(d)
            if base == "wood":
                if (p - butt).dot(d) < 0.016: return C["brassl"] if s_ > 0.3 else C["brass"]                   # the butt plate
                for tb in (0.4, (muz - RH).dot(d) - 0.13):                                                  # barrel bands
                    if abs(t - tb) < 0.011: return C["ink"] if abs(t - tb) > 0.008 else lt(C["metall"], metal=True)
                if abs(t + 0.13) < 0.004: return C["woodd"]                                                 # the stock's joint
                return psx_kit(C, base, p, n, ao)
            if base == "iron":   # the bayonet: a bright edge, old blood toward the point
                tt = (p - muz).dot(d)
                if tt > 0.1 and _nz.noise(p * 60) > -0.1: return C["blood"] if _nz.noise(p * 25) > 0 else C["bloodd"]
                return lt(C["ironl"], metal=True)
            return None
        if base == "tunic":
            sd, al, ad = psx_arm(p)
            on_arm = ad < 0.075 and (abs(x) > 0.16 or y < -0.16 or z > 1.41) and z > 1.0
            if sd == "R" and ad < 0.075 and 1.12 < al < 1.74:   # barbed wire wound round the right forearm
                fr = (al * 9.0) % 1.0
                if fr < 0.14: return C["ink"] if fr > 0.095 else lt(C["ironl"], metal=True)
                if fr < 0.3 and _nz.noise(p * 110) > 0.35: return C["ironl"]                                   # its barbs
                if 0.14 <= fr < 0.4 and _nz.noise(p * 45 + Vector((7, 0, 0))) > 0.5: return C["blood"]         # where they bite
            if not on_arm and 1.04 < z < 1.385 and abs(x) < 0.152:   # the cuirass: rust-red lames, front and back, riveted at the ends
                if abs(x) > 0.144 or z > 1.377: return C["ink"]
                if y < 0 and abs(abs(x) - 0.092) < 0.019: return C["ink"] if abs(abs(x) - 0.092) > 0.014 else lt(C["webbingl"] if s_ > 0.5 else C["webbing"])   # the braces
                fr = ((z - 1.04 + 0.03 * (x / 0.15) ** 2) / 0.086) % 1.0   # four lames, each drooping to the middle
                if fr < 0.075: return C["ink"]
                if fr < 0.16: return lt(C["helmd"])
                if fr > 0.9: return lt(C["helml"])
                if math.hypot(abs(x) - 0.128, (fr - 0.55) * 0.086) < 0.0065: return C["metall"] if fr > 0.55 else C["ink"]
                return rusty(0.66, runs=False)
        if base == "puttee" and z > 0.14 and _nz.noise(p * Vector((26, 26, 14)) + Vector((3, 1, 7))) < 0.5:   # the wraps, laid round and round, each lapping the next
            fr = ((z + 0.05 * x) / 0.04) % 1.0
            if fr < 0.14: return C["ink"]
            return lt(C["pale"] if fr > 0.8 else (C["putteed"] if fr < 0.3 else C["puttee"]))
        if base in ("tunic", "breeches", "puttee"):
            if z < 0.62:   # mud splashed up the legs, in blots, thicker low and on the knees
                k_ = (0.62 - z) / 0.45 + (0.25 if n.y < -0.4 else 0.0)
                if _nz.noise(p * Vector((26, 26, 14)) + Vector((3, 1, 7))) > 0.45 - k_ * 0.3: return lt(C["mud"] if _nz.noise(p * 40) > -0.3 else C["breechesd"].lerp(C["mud"], 0.5))
            elif z < 1.0:
                b = psx_blood(C, p, 0.1)   # old blood down the tunic's skirt
                if b is not None: return b
        return None
    PAINT = ww1_paint(C, extra=detail, satchel="cloth")

def heretic_priest():
    # Heretic Priest (2026-11-16, second figure of the Heretics, class B, 32 mm): an original figure on the owner's
    # Heretic references, not a copy of any miniature or artwork. Painted PSX look: a tall blade-shaped iron mitre closed
    # over the whole head (its only opening an inverted cross, lit red from inside, blood under it; a brass brow band and
    # front strip; no face, no head under it) with two great horns sweeping out and up and fire at its tip (Helmet); a
    # rust-red cuirass with a brass roundel, dark cloth sleeves, rust vambraces, bloodied gauntlets, a gorget, steel leg
    # armour (all painted on the body); a long black coat skirt open at the front, flames painted up from its ragged hem
    # and a ringed star on its back (Robe); rust pauldrons with a spike each and fangs of plate hanging from the rim
    # (Chest); a mantle round the shoulders in the seat colour (Accent). Striding, the right arm thrust out raising an
    # inverted cross of charred wood bound in wire (Weapon2), the left planting a tall staff topped by an iron ring with
    # a red-hot five-point star in it, point down (Weapon); a chained book, a brass triangle with an eye and a padlock
    # under it on the belt (Hip). More heretical since 2026-11-16 on the owner's word and further references.
    global BODY_BUDGET, TEX_SIZES, PAINT; BODY_BUDGET = 1000
    TEX_SIZES = {"Body": 1024, "Robe": 1024, "Helmet": 512, "Chest": 512, "Weapon": 512, "Weapon2": 512, "Hip": 512}
    from mathutils import noise as _nz
    import bmesh as _bm
    import random as _random
    for k_ in ("mitre", "pauldron", "horn", "greave", "ember", "fang", "sigil", "lock", "cross"): M.setdefault(k_, mat(k_, "7a7c80", 0.3, 18))   # told apart when painted
    def pose(r):
        legs(r, L=(0.13, -0.26, 8), R=(-0.14, 0.2, 28), heel={"R": 0.05})
        human.aim(r, "spine03", P(0, -0.08, 1.42))
        human.reach(r, "L", P(0.31, -0.04, 1.2), P(0.36, -0.24, 1.34))    # the staff planted ahead, left fist at the chest's height
        human.reach(r, "R", P(-0.3, -0.1, 1.3), P(-0.34, -0.4, 1.42))     # the right arm thrust out, commanding
    global TWIST, LOOK; TWIST, LOOK = 10, -14
    hands, hp, top = human_body(pose, dress={"foot": "boots", "shin": "greave", "thigh": "greave", "torso": "plate"}, head=None,
                                mitts="plate", shape="male-young-averagemuscle-averageweight")
    rnd = _random.Random(1666)
    human_ = bpy.data.objects["human"]
    for v in human_.data.vertices:   # the cuirass's bulk over the chest and back
        if 1.0 < v.co.z < 1.46: v.co += v.normal * 0.012
    toeless_feet()
    module("Robe")
    robe = cloth_cone(0, 0, 0.98, 0.2, 0.18, 0.27, "robe", sy=0.84, keep=FRONT(20), ragged=0.09, rnd=rnd, tris=220, thick=0.012, rows=10)
    hem = hem_line(robe)
    # the mantle in the seat colour, round the shoulders under the pauldrons
    mantle = cloth_cone(NECK.x, NECK.y, NECK.z + 0.01, NECK.z - 0.27, 0.1, 0.31, "accent", sy=0.84, ragged=0.05, rnd=rnd, tris=80, thick=0.01)
    module("Chest")
    # the pauldrons: three curved plates down each upper arm (psx_shell), the top one widest, a spike on it and fangs
    # hanging from the lowest lame's rim (the owner, 2026-11-17: "Shoulders on the priest need a quality check", then "the
    # pauldrons look like whoopy cushions": they were squashed spheres, first at fixed points off the raised arms)
    PL = []   # each plate, for its painted rim and rivets (arm_plates)
    for s_ in ("R", "L"):
        pl = arm_plates(s_, ["pauldron"], room=0.03, cloth=(mantle,)); PL += pl   # room for the mantle, pressed in under them
        fd = (pl[-1][1] + Vector((0, 0, -0.7))).normalized()
        for fa in (-50, 0, 50):   # fangs of plate hanging from the lowest lame's rim
            rim, _ = plate_point(pl[-1], 1.0, fa)
            bpy.ops.mesh.primitive_cone_add(vertices=3, radius1=0.026, radius2=0.0, depth=0.12, location=tuple(rim + fd * 0.06), rotation=fd.to_track_quat('Z', 'Y').to_euler())
            add(bpy.context.object, "fang")
        at_, u_ = plate_point(pl[0], 0.64, 0, 0.04); sp = (u_ + pl[0][1] * 0.25).normalized()   # the spike, standing on the top plate
        bpy.ops.mesh.primitive_cone_add(vertices=5, radius1=0.02, radius2=0.0, depth=0.09, location=tuple(at_), rotation=sp.to_track_quat('Z', 'Y').to_euler())
        add(bpy.context.object, "iron")
    module("Hip")
    def on_robe(x_, z_, d_):   # a point on the coat skirt at height z_, seen from outside along d_
        o_ = Vector((x_, 0, z_)) - d_ * 0.9; ok_, at_, *_ = robe.ray_cast(o_, d_)
        return at_ if ok_ else o_ + d_ * 0.7
    BOOK = on_robe(0, 0.84, Vector((1, 0.3, 0)).normalized()) + Vector((-0.034, -0.012, 0))   # a chained book on the right hip
    box(tuple(BOOK), (0.036, 0.066, 0.085), "leather", rot=(0, 0, math.radians(17)))
    bar(BOOK + Vector((0.012, 0.004, 0.042)), Vector((-0.165, 0.03, 0.97)), 0.005, "iron", sides=3)
    ok_, SK, *_ = human_.ray_cast(Vector((0.0, -1.0, 0.9)), Vector((0, 1, 0)))
    SK = (SK if ok_ else Vector((0, -0.12, 0.9))) + Vector((0, -0.022, 0))                 # a brass triangle, point down, at the coat's opening
    bpy.ops.mesh.primitive_cylinder_add(vertices=3, radius=0.066, depth=0.014, location=tuple(SK), rotation=(-math.pi / 2, 0, 0))
    add(bpy.context.object, "sigil")
    LK = SK + Vector((0, 0, -0.105))                                                       # a padlock on a chain under it
    box(tuple(LK), (0.044, 0.018, 0.048), "lock")
    bar(SK + Vector((0, 0, -0.06)), LK + Vector((0, 0, 0.02)), 0.005, "iron", sides=3)
    module("Helmet")
    # the mitre: one shell over the whole head, round at the chin and the brow, then flattening front to back into a
    # tall blade
    fb = FACE_BOX; centre = fb["mid"] - fb["fwd"] * 0.04
    rings = [(-0.15, 0.07, 0.078), (0.08, 0.084, 0.094), (0.29, 0.07, 0.036)]   # height, half-width across, half-depth
    APEX = 0.54
    n_ = 12; verts = []
    for u_, ra, rf in rings:
        verts += [tuple(centre + fb["up"] * u_ + fb["ax"] * (ra * math.cos(2 * math.pi * k / n_)) + fb["fwd"] * (rf * math.sin(2 * math.pi * k / n_))) for k in range(n_)]
    verts.append(tuple(centre + fb["up"] * APEX))
    nr = len(rings)
    faces = [(j * n_ + k, j * n_ + (k + 1) % n_, (j + 1) * n_ + (k + 1) % n_, (j + 1) * n_ + k) for j in range(nr - 1) for k in range(n_)]
    faces += [((nr - 1) * n_ + k, (nr - 1) * n_ + (k + 1) % n_, nr * n_) for k in range(n_)]
    faces.append(tuple(reversed(range(n_))))   # closed under the chin
    me = bpy.data.meshes.new("mitre"); me.from_pydata(verts, [], faces); me.validate()
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); me.update()   # facing out
    hm = bpy.data.objects.new("mitre", me); scn.collection.objects.link(hm); add(hm, "mitre")
    for sx in (-1, 1):   # the horns: out from the temples, then up and a little forward
        b_ = centre + fb["ax"] * (0.07 * sx) + fb["up"] * 0.05
        chain([b_, b_ + fb["ax"] * (0.1 * sx) - fb["up"] * 0.01, b_ + fb["ax"] * (0.19 * sx) + fb["up"] * 0.06 + fb["fwd"] * 0.02,
               b_ + fb["ax"] * (0.22 * sx) + fb["up"] * 0.2 + fb["fwd"] * 0.05], [0.032, 0.028, 0.019, 0.005], "horn", subdiv=1)
    AP = centre + fb["up"] * APEX   # fire at the mitre's tip
    for dx_, dz_, r_f, d_f in ((0, 0.05, 0.032, 0.18), (0.03, 0.0, 0.022, 0.11), (-0.028, 0.005, 0.02, 0.09)):
        bpy.ops.mesh.primitive_cone_add(vertices=3, radius1=r_f, radius2=0.0, depth=d_f, location=tuple(AP + fb["ax"] * dx_ + Vector((0, 0, dz_))))
        add(bpy.context.object, "ember")
    module("Weapon")
    # the staff, planted: a dark shaft through the left fist, an iron ring at its head with a five-point star in it
    fl, _ = FISTS["L"]
    low, high = Vector((fl.x + 0.02, fl.y - 0.05, 0.03 + GROUND)), Vector((fl.x - 0.02, fl.y + 0.03, 2.0))
    sd = (high - low).normalized()
    bar(low, high, 0.017, "wood", sides=5)
    RC = high + sd * 0.15; RR = 0.14                                                        # the ring's centre and radius
    side = Vector((1, 0, 0))
    bpy.ops.mesh.primitive_torus_add(major_radius=RR, minor_radius=0.012, major_segments=10, minor_segments=3, location=tuple(RC), rotation=(math.pi / 2, 0, 0))
    add(bpy.context.object, "iron")
    SPK = [RC + side * (RR * math.cos(math.radians(-90 + 72 * k))) + Vector((0, 0, RR * math.sin(math.radians(-90 + 72 * k)))) for k in range(5)]
    for k in range(5): bar(SPK[k], SPK[(k + 2) % 5], 0.014, "ember", sides=3)               # the star, its point down
    module("Weapon2")
    fr, fdr = FISTS["R"]; cu = (Vector((0, 0, 1)) + fdr * 0.25).normalized()                # an inverted cross, raised: the long arm up
    CA, CB, CX = fr - cu * 0.07, fr + cu * 0.4, fr + cu * 0.095
    bar(CA, CB, 0.022, "cross", sides=4)
    bar(CX - Vector((0.13, 0, 0)), CX + Vector((0.13, 0, 0)), 0.022, "cross", sides=4)
    module("Body")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(plate="46484c", plated="282a2e", platel="6c6e74", robe="201d21", robed="100f12",
                    robel="34303a", cross="2a1c12", crossl="45301f", boot="2a241d", bootl="463c30", helm="5e3018", helmd="3a1c0e", helml="7c4426",
                    hornc="a89a7a", hornd="5e5440", hornl="cfc2a0", ember="c42a14", emberl="ff8c3a", emberd="7a160a")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    nz_ = NECK.z
    def steel(c, n, ao, p, rust=0.45):   # dark plate: hard bands, a glint, rust streaks running down
        if _nz.noise(Vector((p.x * 40, p.y * 40, p.z * 5))) > rust: c = c.lerp(C["rustd"], 0.6)
        return lit(C["platel"] if c is C["plate"] and n.dot(PSX_LIGHT) > 0.72 else c, n, ao, metal=True, p=p)
    def rusty(n, ao, p, k_=0.62, runs=True):   # rust-red plate, chipped to bare metal
        s_ = n.dot(PSX_LIGHT)
        if _nz.noise(p * 55) > k_: return lit(C["metal"], n, ao, p=p)
        if runs and _nz.noise(Vector((p.x * 36, p.y * 36, p.z * 6))) > 0.5: return lit(C["helmd"], n, ao, p=p)
        return lit(C["helml"] if s_ > 0.6 else C["helm"], n, ao, p=p)
    def glyph(qx, qz, w_, k=1.0):   # the mark: an arrow driven downward, a dot each side
        return (abs(qx) < w_ and -0.03 * k < qz < 0.034 * k) or (-0.032 * k < qz < -0.008 * k and abs(abs(qx) - (qz + 0.032 * k)) < w_ * 0.9) \
            or math.hypot(abs(qx) - 0.02 * k, qz - 0.012 * k) < w_
    SP5 = [Vector((math.cos(math.radians(-90 + 72 * k)), math.sin(math.radians(-90 + 72 * k)), 0)) for k in range(5)]
    def star(qx, qz, R, w):   # a five-point star, its point down, in a ring
        r_ = math.hypot(qx, qz)
        if r_ > R * 1.2 + w: return False
        if abs(r_ - R * 1.13) < w: return True
        q = Vector((qx, qz, 0))
        return any(segd(q, SP5[k] * R, SP5[(k + 2) % 5] * R)[0] < w for k in range(5))
    def belt(x, y, z, n, ao, p):   # the leather belt over the coat's top, a brass buckle at the front
        if z < 0.96 or z > 1.026: return C["ink"]
        if y < 0 and abs(x) < 0.026:
            if abs(x) > 0.021 or abs(z - 0.993) > 0.026: return C["ink"]
            return C["dark"] if abs(x) < 0.009 and abs(z - 0.993) < 0.012 else (C["brassl"] if n.dot(PSX_LIGHT) > 0.4 else C["brass"])
        return lit(C["leatherl"] if abs(z - 0.993) < 0.004 else C["leather"], n, ao, p=p)
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        if base == "robe":
            if z > 0.955: return belt(x, y, z, n, ao, p)
            h_ = z - hem(p); a_ = math.degrees(math.atan2(x, -y))   # flames painted up from the hem, in pointed tongues
            T = 0.05 + 0.17 * (1 - abs(((a_ + 180) / 24) % 1.0 * 2 - 1)) * (0.65 + 0.45 * _nz.noise(Vector((a_ * 0.09, 3, 0))))
            if 0.028 < h_ < T:
                f_ = h_ / T
                return C["emberl"] if f_ < 0.3 else (C["ember"] if f_ < 0.68 else C["emberd"])
            if y > 0 and star(x, z - 0.68, 0.105, 0.008): return C["ember"] if _nz.noise(p * 40) > -0.45 else C["emberd"]   # the star on the back
            return psx_robe(C, "robe", p, n, ao, hem, blood=0.35)
        if base == "boots":   # sabatons: dark plate in lames, a dark sole, mud
            if z < 0.02: return lit(C["sole"], n, ao, p=p)
            if z < 0.06 and _nz.noise(p * 45) > 0.0: return lit(C["mud"], n, ao, p=p)
            if (y * 28) % 1.0 < 0.14 and n.z > 0.2: return C["ink"]
            return steel(C["plate"], n, ao, p, rust=0.4)
        if base == "greave":   # the legs: greaves with a ridge and two straps, knee cops, cuisses in lames
            if z < 0.44:
                for sz in (0.2, 0.36):
                    if abs(z - sz) < 0.012: return C["ink"] if abs(z - sz) > 0.008 else lit(C["leather"], n, ao, p=p)
                kx = JOINTS["lowerleg01.L" if x > 0 else "lowerleg01.R"].x
                if n.y < -0.6 and abs(x - kx) < 0.006: return lit(C["platel"], n, ao, metal=True, p=p)
                return steel(C["plate"], n, ao, p, rust=0.4)
            if z < 0.57:
                if z < 0.452 or z > 0.558: return C["ink"]
                if n.y < -0.3 and math.hypot(x - JOINTS["lowerleg01.L" if x > 0 else "lowerleg01.R"].x, z - 0.505) < 0.012: return C["brassl"]
                return steel(C["platel"] if s_ > 0.3 else C["plate"], n, ao, p, rust=0.5)
            fr_ = ((z - 0.57) / 0.085) % 1.0
            if fr_ < 0.09: return C["ink"]
            return steel(C["plated"] if fr_ < 0.2 else C["plate"], n, ao, p, rust=0.4)
        if base == "plate":   # the torso, arms and fists
            if min((p - FISTS[s][0]).length for s in FISTS) < 0.08:   # gauntlets: rust, a knuckle line
                s = "L" if (p - FISTS["L"][0]).length < (p - FISTS["R"][0]).length else "R"; fc, fd = FISTS[s]
                al = (p - fc).dot(fd)
                if abs(al - 0.012) < 0.004 or abs(al + 0.028) < 0.004: return C["ink"]
                if _nz.noise(p * 24) > -0.15: return C["blood"] if _nz.noise(p * 50) > 0 else C["bloodd"]   # wet to the wrists
                return rusty(n, ao, p)
            sd_, al, ad = psx_arm(p)
            if ad < 0.075 and (abs(x) > 0.16 or y < -0.16 or z > 1.41) and z > 1.0:   # the arms: cloth sleeves, rust vambraces
                if al > 1.22:
                    if al < 1.25 or al > 1.83: return C["ink"]
                    if abs(al - 1.54) < 0.012: return C["ink"] if abs(al - 1.54) > 0.008 else lit(C["leather"], n, ao, p=p)
                    return rusty(n, ao, p)
                c = C["robed"] if math.sin(al * 46 + ad * 70) > 0.72 else C["robe"]
                return lit(c, n, ao, p=p)
            if z > nz_ - 0.045:   # the gorget
                return C["ink"] if z < nz_ - 0.037 else steel(C["plate"], n, ao, p, rust=0.5)
            if z < 1.035: return belt(x, y, z, n, ao, p)
            if y < 0:   # the cuirass's front: a brass roundel with the mark, a keel, three faulds
                q = Vector((x, 0, z - 1.29)); r_ = q.length
                if r_ < 0.062:
                    if r_ > 0.054: return C["ink"]
                    if r_ > 0.044: return C["brassl"] if s_ > 0.3 else C["brass"]
                    if star(q.x, q.z, 0.034, 0.0045): return C["ink"]
                    return C["brassl"] if s_ > 0.55 else C["brass"]
                if abs(x) < 0.004: return lit(C["helmd"], n, ao, p=p)
            if z < 1.19:   # faulds, each drooping to the middle
                fr_ = ((z - 1.035 + 0.02 * (x / 0.15) ** 2) / 0.055) % 1.0
                if fr_ < 0.1: return C["ink"]
                if fr_ > 0.86: return lit(C["helml"], n, ao, p=p)
            if abs(z - 1.2) < 0.005: return C["ink"]
            if abs(abs(x) - 0.13) < 0.006 and abs(((z - 1.22) / 0.05) % 1.0 - 0.5) < 0.12 and z > 1.2: return C["metall"]   # rivets up the sides
            return rusty(n, ao, p, 0.68, runs=False)
        if base == "mitre":
            q = p - centre; a, u, f = q.dot(fb["ax"]), q.dot(fb["up"]), q.dot(fb["fwd"])
            if u < -0.135: return C["ink"]
            if f > 0.02:
                # the only opening: an inverted cross, lit from inside
                if (abs(a) < 0.008 and -0.098 < u < 0.048) or (abs(a) < 0.04 and abs(u + 0.05) < 0.008): return (*(C["emberl"] if abs(a) < 0.004 or abs(u + 0.05) < 0.004 else C["ember"]), 1.0)   # glowing (four values)
                if (abs(a) < 0.013 and -0.103 < u < 0.053) or (abs(a) < 0.045 and abs(u + 0.05) < 0.013): return C["ink"]
                if u > 0.1 and abs(a) < 0.022:   # the brass strip up the front, the mark on it
                    if abs(a) > 0.017: return C["ink"]
                    if glyph(a, u - 0.24, 0.0045, 0.8): return C["ink"]
                    return C["brassl"] if s_ > 0.3 else C["brass"]
            if abs(u - 0.085) < 0.017:   # the brow band, studded
                if abs(u - 0.085) > 0.013: return C["ink"]
                return C["brassl"] if (math.atan2(a, f) * 14 / (2 * math.pi)) % 1.0 < 0.3 or s_ > 0.55 else C["brass"]
            if f < -0.02 and abs(a) < 0.004: return C["ink"]   # the seam up the back
            if u > 0.1 and abs(f) < 0.006 and abs(a) > 0.02: return lit(C["platel"], n, ao, metal=True, p=p)   # the blade's edge
            if -0.135 < u < -0.06 and abs(a) < 0.05 and f > 0 and _nz.noise(Vector((a * 80, 0, u * 12))) > 0.2: return C["bloodd"]   # blood weeping from the cross
            return steel(C["plate"], n, ao, p, rust=0.38)
        if base == "horn":   # ridged horn, dark at the root, pale at the tip
            t = (p - centre).length
            if (t * 70) % 1.0 < 0.2: return lit(C["hornd"], n, ao, p=p)
            return lit(C["hornl"] if t > 0.26 and s_ > 0.2 else (C["hornc"] if t > 0.17 else C["hornd"].lerp(C["hornc"], 0.5)), n, ao, p=p)
        if base == "pauldron":   # rust plate: the inside dark, a dark rolled rim with a light edge above it, a row of rivets
            r_ = plate_rim(p, PL)
            if r_ is not None: return C["ink"] if r_ == "ink" else (lit(C["helml"], n, ao, p=p) if r_ == "edge" else C["metall"])
            return rusty(n, ao, p, 0.58)
        if base == "fang": return C["ink"] if n.z > 0.5 else rusty(n, ao, p, 0.5)
        if base == "sigil":   # the brass triangle: an ink edge, an open eye with a red iris
            q = p - SK
            if n.y > -0.5: return C["brass"] if n.y < 0.5 else C["ink"]
            e_ = math.hypot(q.x / 0.03, (q.z - 0.012) / 0.014)
            if e_ < 1.0:
                r_ = math.hypot(q.x, q.z - 0.012)
                return C["ink"] if r_ < 0.004 or e_ > 0.8 else ((*C["ember"], 1.0) if r_ < 0.01 else C["bonel"])   # the iris glowing
            if q.z > 0.026 or abs(q.x) > 0.049 - (0.026 - q.z) * 0.577: return C["ink"]
            return C["brassl"] if s_ > 0.3 else C["brass"]
        if base == "lock":   # the padlock: dark iron, a brass keyhole plate
            q = p - LK
            if n.y < -0.5 and abs(q.x) < 0.011 and abs(q.z) < 0.014: return C["ink"] if abs(q.x) < 0.003 and abs(q.z) < 0.008 else C["brass"]
            return steel(C["plate"], n, ao, p, rust=0.3)
        if base == "cross":   # charred wood, cracks still glowing, wire bound round the joint
            if (p - CX).length < 0.045 and ((p - CX).dot(Vector((1, 0, 1)).normalized()) * 90) % 1.0 < 0.3: return lit(C["ironl"], n, ao, metal=True, p=p)
            if _nz.noise(Vector((p.x * 60, p.y * 60, p.z * 14))) > 0.42: return (*C["ember"], 1.0)   # glowing
            return lit(C["crossl"] if _nz.noise(p * 30) > 0.25 else C["cross"], n, ao, p=p)
        if base == "ember":   # the arrow, red-hot: bright along its middle, dark scale at the edges
            if s_ > 0.0 and _nz.noise(p * 50) > -0.3: return (*C["emberl"], 1.0)   # glowing; the dark scale lit as a surface
            return (*C["ember"], 1.0) if _nz.noise(p * 70) > -0.55 else C["emberd"]
        if base == "wood":   # the staff: a leather grip at the fist, iron bands, a shod foot
            t = (p - low).dot(sd); tf = (fl - low).dot(sd)
            if abs(t - tf) < 0.09: return C["ink"] if ((t - tf) * 60) % 1.0 < 0.2 else lit(C["leather"], n, ao, p=p)
            if t < 0.08 or any(abs(t - tb) < 0.014 for tb in (0.6, 1.62, 1.9)): return lit(C["ironl"] if s_ > 0.4 else C["iron"], n, ao, metal=True, p=p)
            return psx_kit(C, base, p, n, ao)
        if base == "leather" and (p - BOOK).length < 0.09:   # the book: page edges, brass corners
            q = p - BOOK
            if abs(q.z) > 0.036 and abs(n.z) > 0.5: return C["parchment"] if (q.y * 200) % 1.0 > 0.25 else C["parchmentd"]
            if abs(q.z) > 0.03 and abs(q.y) > 0.022 and abs(n.x) > 0.5: return C["brassl"] if s_ > 0.3 else C["brass"]
            return lit(C["leatherl"] if s_ > 0.6 else C["leather"], n, ao, p=p)
        r = psx_kit(C, base, p, n, ao)
        return r if r is not None else lit(C.get(base, C["cloth"]), n, ao, p=p)
    PAINT = paint

def brand_sworn():
    # Brand-Sworn Heavy Infantry (2026-11-16, third figure of the Heretics, class B, 32 mm): an original figure on the
    # owner's Heretic references, not a copy of any miniature or artwork. Painted PSX look: a big man in rust-red plate
    # from head to foot. A closed barrel helm (no face, no head under it) whose face is a grille of upright slots lit red
    # from inside, a crest in the seat colour over it from brow to nape (Helmet, Accent); a cuirass with the house mark
    # (an arrow driven downward) branded into the breast, still glowing in its scorched ring; plated arms with steel
    # couters, bloodied gauntlets, a steel gorget, faulds, plated legs (all painted on the body); great round pauldrons
    # with spikes, the mark branded on top of each, knee cops and two hanging tassets (Chest); a red air tank on the back
    # with a ribbed hose to the helm's nape (Back); a skull at the belt (Hip); a ragged half-skirt in the seat colour
    # round the back of the hips (Accent). Lunging, a great bearded axe swung up over the right shoulder in both hands
    # (Weapon).
    global BODY_BUDGET, TEX_SIZES, PAINT; BODY_BUDGET = 1100
    TEX_SIZES = {"Body": 1024, "Helmet": 512, "Chest": 512, "Back": 512, "Weapon": 512, "Hip": 512}
    from mathutils import noise as _nz
    import bmesh as _bm
    import random as _random
    for k_ in ("greathelm", "pauldron", "greave", "axe", "tank", "tasset", "cop"): M.setdefault(k_, mat(k_, "7a7c80", 0.3, 18))   # told apart when painted
    def pose(r):
        legs(r, L=(0.17, -0.3, 6), R=(-0.2, 0.22, 42), drop=0.04)
        human.aim(r, "spine03", P(0, -0.07, 1.4))
        human.reach(r, "R", P(-0.42, 0.0, 1.38), P(-0.24, -0.14, 1.58))    # the upper hand, above the right shoulder
        human.reach(r, "L", P(0.2, -0.3, 1.2), P(-0.03, -0.3, 1.3))        # the lower hand, across the chest
    global TWIST, LOOK; TWIST, LOOK = -16, 0   # no turn of the head: the hose runs from the helm to the back
    hands, hp, top = human_body(pose, dress={"foot": "boots", "shin": "greave", "thigh": "greave", "torso": "plate"}, head=None,
                                mitts="plate", shape="male-young-maxmuscle-maxweight")
    rnd = _random.Random(95)
    human_ = bpy.data.objects["human"]
    for v in human_.data.vertices:   # the harness's bulk
        if 0.95 < v.co.z < 1.5: v.co += v.normal * 0.028
        elif 0.1 < v.co.z <= 0.95: v.co += v.normal * 0.01
    human_.data.update(); bpy.context.view_layer.update()
    toeless_feet()
    human_.data.update(); bpy.context.view_layer.update()
    # the half-skirt in the seat colour, round the back of the hips
    cloth_cone(0, 0, 1.0, 0.42, 0.22, 0.31, "accent", sy=0.85, keep=FRONT(75), ragged=0.1, rnd=rnd, tris=130, thick=0.012)
    module("Chest")
    PLS = {sx: arm_plates("L" if sx > 0 else "R", ["pauldron"], room=0.03, scale=1.25) for sx in (-1, 1)}   # great pauldrons of three plates
    for sx in (-1, 1):   # three spikes on each, one out over the arm, two on the shoulder
        for st, sa in ((0.7, 0), (0.3, -45), (0.3, 45)):
            at_, u_ = plate_point(PLS[sx][0], st, sa, 0.045)
            bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.022, radius2=0.0, depth=0.1, location=tuple(at_), rotation=u_.to_track_quat('Z', 'Y').to_euler())
            add(bpy.context.object, "iron")
    COPS = []
    for s in ("L", "R"):   # knee cops
        kj = JOINTS["lowerleg01." + s]
        ok_, loc, *_ = human_.ray_cast(Vector((kj.x, kj.y - 1.0, kj.z + 0.01)), Vector((0, 1, 0)))
        if ok_: c_ = loc + Vector((0, -0.012, 0)); sphere(tuple(c_), 1, "cop", (0.075, 0.045, 0.08), seg=8, rings=5); COPS.append(c_)
    for sx, tilt in ((1, -0.4), (-1, 0.15)):   # a tasset over each thigh, tilted with it
        ok_, loc, *_ = human_.ray_cast(Vector((0.11 * sx, -1.0, 0.88)), Vector((0, 1, 0)))
        if ok_: box(tuple(loc + Vector((0, -0.02, -0.02))), (0.15, 0.022, 0.22), "tasset", rot=(tilt, 0, 0))
    module("Hip")
    ok_, SK, *_ = human_.ray_cast(Vector((0.2, -1.0, 0.97)), Vector((0, 1, 0)))
    SK = (SK if ok_ else Vector((0.2, -0.14, 0.97))) + Vector((0, -0.05, 0))               # a skull at the belt, on the left hip
    sphere(tuple(SK), 0.05, "bone", (0.85, 0.95, 1.05), seg=8, rings=6)
    SK2, _ = plate_point(PLS[1][0], 0.7, 0, 0.1)                                            # another spitted on the left pauldron's outer spike
    sphere(tuple(SK2), 0.045, "bone", (0.85, 0.95, 1.05), seg=8, rings=5)
    module("Back")
    ok_, BK, *_ = human_.ray_cast(Vector((0.0, 1.0, 1.26)), Vector((0, -1, 0)))
    BK = (BK if ok_ else Vector((0, 0.15, 1.26))) + Vector((0, 0.08, 0))                   # the air tank, upright on the back
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.085, depth=0.3, location=tuple(BK)); add(bpy.context.object, "tank")
    sphere(tuple(BK + Vector((0, 0, 0.15))), 0.085, "tank", (1, 1, 0.55), seg=8, rings=4)
    module("Helmet")
    # the helm: one barrel over the whole head, a low dome on it
    fb = FACE_BOX; centre = fb["mid"] - fb["fwd"] * 0.04
    rings = [(-0.17, 0.09, 0.097), (-0.03, 0.11, 0.12), (0.1, 0.108, 0.116), (0.165, 0.082, 0.09)]   # height, half-width across, half-depth
    APEX = 0.2
    n_ = 12; verts = []
    for u_, ra, rf in rings:
        verts += [tuple(centre + fb["up"] * u_ + fb["ax"] * (ra * math.cos(2 * math.pi * k / n_)) + fb["fwd"] * (rf * math.sin(2 * math.pi * k / n_))) for k in range(n_)]
    verts.append(tuple(centre + fb["up"] * APEX))
    nr = len(rings)
    faces = [(j * n_ + k, j * n_ + (k + 1) % n_, (j + 1) * n_ + (k + 1) % n_, (j + 1) * n_ + k) for j in range(nr - 1) for k in range(n_)]
    faces += [((nr - 1) * n_ + k, (nr - 1) * n_ + (k + 1) % n_, nr * n_) for k in range(n_)]
    faces.append(tuple(reversed(range(n_))))   # closed under the chin
    me = bpy.data.meshes.new("helm"); me.from_pydata(verts, [], faces); me.validate()
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); me.update()   # facing out
    hm = bpy.data.objects.new("helm", me); scn.collection.objects.link(hm); add(hm, "greathelm")
    # the crest in the seat colour: a jagged fan from the brow over the top to the nape
    n_c = 9; cv = []
    for rr, flat_ in ((0.225, False), (0.1, True)):
        for k in range(n_c + 1):
            th = math.radians(25 + 170 * k / n_c)
            r_c = 0.1 if flat_ else rr + (0.04 if k % 2 else 0.0)
            cv.append(tuple(centre + fb["fwd"] * (math.cos(th) * r_c * 0.75) + fb["up"] * (0.02 + math.sin(th) * r_c)))
    me = bpy.data.meshes.new("crest"); me.from_pydata(cv, [], [(k, k + 1, n_c + 2 + k, n_c + 1 + k) for k in range(n_c)])
    cr = bpy.data.objects.new("crest", me); scn.collection.objects.link(cr)
    sm = cr.modifiers.new("sol", "SOLIDIFY"); sm.thickness = 0.03; sm.offset = 0; add(cr, "accent")
    module("Back")
    HA = centre - fb["fwd"] * 0.1 - fb["up"] * 0.11 + fb["ax"] * 0.045                      # the hose: from the helm's nape down to the tank's top
    hose([HA, HA - fb["fwd"] * 0.1 + Vector((0, 0, 0.03)), BK + Vector((0.05, 0.03, 0.27)), BK + Vector((0.05, 0, 0.17))], 0.02, "rubber", sides=5)
    module("Weapon")
    # the great axe, swung up over the right shoulder: the haft through both fists, a bearded bit, a back spike
    fR, fL = FISTS["R"][0], FISTS["L"][0]; d = (fR - fL).normalized()
    butt, tip = fL - d * 0.4, fR + d * 0.7
    bar(butt, tip, 0.024, "wood", sides=6)
    H = fR + d * 0.5
    c = Vector((-0.8, -0.55, 0.3)); c = (c - d * c.dot(d)).normalized()                       # the way the edge faces
    def flat(pts, name, th=0.016):
        me = bpy.data.meshes.new(name); me.from_pydata([tuple(H + d * a + c * b) for a, b in pts], [], [tuple(range(len(pts)))])
        o = bpy.data.objects.new(name, me); scn.collection.objects.link(o)
        sm = o.modifiers.new("sol", "SOLIDIFY"); sm.thickness = th; sm.offset = 0; return add(o, "axe")
    flat([(-0.08, 0.015), (-0.26, 0.25), (-0.14, 0.36), (0.0, 0.39), (0.14, 0.36), (0.26, 0.25), (0.08, 0.015)], "bit")
    flat([(-0.05, -0.015), (0.0, -0.2), (0.05, -0.015)], "spike")
    module("Body")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(plate="46484c", plated="282a2e", platel="6c6e74", boot="2a241d", bootl="463c30",
                    helm="5e3018", helmd="3a1c0e", helml="7c4426", ember="c42a14", emberl="ff8c3a", emberd="7a160a",
                    scorch="1c1412", can="7a2018", cand="4a120c", canl="9a3222", rubber="2a2622")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    nz_ = NECK.z
    def steel(c, n, ao, p, rust=0.45):   # dark plate: hard bands, a glint, rust streaks running down
        if _nz.noise(Vector((p.x * 40, p.y * 40, p.z * 5))) > rust: c = c.lerp(C["rustd"], 0.6)
        return lit(C["platel"] if c is C["plate"] and n.dot(PSX_LIGHT) > 0.72 else c, n, ao, metal=True, p=p)
    def rusty(n, ao, p, k_=0.62, runs=False):   # rust-red plate, chipped to bare metal
        s_ = n.dot(PSX_LIGHT)
        if _nz.noise(p * 55) > k_: return lit(C["metal"], n, ao, p=p)
        if runs and _nz.noise(Vector((p.x * 36, p.y * 36, p.z * 6))) > 0.5: return lit(C["helmd"], n, ao, p=p)
        return lit(C["helml"] if s_ > 0.6 else C["helm"], n, ao, p=p)
    def glyph(qx, qz, w_, k=1.0):   # the mark: an arrow driven downward, a dot each side
        return (abs(qx) < w_ and -0.03 * k < qz < 0.034 * k) or (-0.032 * k < qz < -0.008 * k and abs(abs(qx) - (qz + 0.032 * k)) < w_ * 0.9) \
            or math.hypot(abs(qx) - 0.02 * k, qz - 0.012 * k) < w_
    def brand(qx, qz, w_, k):   # the mark burned in: glowing, in scorched metal; None off it
        if glyph(qx, qz, w_, k): return (*(C["emberl"] if _nz.noise(Vector((qx * 90, qz * 90, 0))) > -0.1 else C["ember"]), 1.0)   # glowing (four values)
        if glyph(qx, qz, w_ * 2.3, k): return C["scorch"]
        return None
    def belt(x, y, z, n, ao, p):   # the leather belt, a brass buckle at the front
        if z < 0.96 or z > 1.026: return C["ink"]
        if y < 0 and abs(x) < 0.026:
            if abs(x) > 0.021 or abs(z - 0.993) > 0.026: return C["ink"]
            return C["dark"] if abs(x) < 0.009 and abs(z - 0.993) < 0.012 else (C["brassl"] if n.dot(PSX_LIGHT) > 0.4 else C["brass"])
        return lit(C["leatherl"] if abs(z - 0.993) < 0.004 else C["leather"], n, ao, p=p)
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        if base == "boots":   # sabatons: rust plate in lames, a dark sole, mud
            if z < 0.02: return lit(C["sole"], n, ao, p=p)
            if z < 0.06 and _nz.noise(p * 45) > 0.0: return lit(C["mud"], n, ao, p=p)
            if (y * 28) % 1.0 < 0.14 and n.z > 0.2: return C["ink"]
            return rusty(n, ao, p, 0.55)
        if base == "greave":   # the legs: greaves with two straps, cuisses in lames
            if z < 0.44:
                for sz in (0.2, 0.36):
                    if abs(z - sz) < 0.012: return C["ink"] if abs(z - sz) > 0.008 else lit(C["leather"], n, ao, p=p)
                return rusty(n, ao, p, 0.6, runs=True)
            if n.y < -0.35:   # the mark branded on each cuisse
                for s in ("L", "R"):
                    mq = p - (JOINTS["upperleg01." + s] * 0.45 + JOINTS["lowerleg01." + s] * 0.55)
                    b_ = brand(mq.x, mq.z, 0.0065, 1.3) if mq.length < 0.09 else None
                    if b_ is not None: return b_
            fr_ = ((z - 0.44) / 0.1) % 1.0
            if fr_ < 0.08: return C["ink"]
            if fr_ > 0.88: return lit(C["helml"], n, ao, p=p)
            return rusty(n, ao, p, 0.64)
        if base == "plate":   # the torso, arms and fists
            if min((p - FISTS[s][0]).length for s in FISTS) < 0.085:   # gauntlets: rust, a knuckle line, wet to the wrists
                s = "L" if (p - FISTS["L"][0]).length < (p - FISTS["R"][0]).length else "R"; fc, fd = FISTS[s]
                al = (p - fc).dot(fd)
                if abs(al - 0.012) < 0.004 or abs(al + 0.028) < 0.004: return C["ink"]
                if _nz.noise(p * 24) > 0.1: return C["blood"] if _nz.noise(p * 50) > 0 else C["bloodd"]
                return rusty(n, ao, p)
            sd_, al, ad = psx_arm(p)
            if ad < 0.095 and (abs(x) > 0.21 or y < -0.21 or z > 1.48) and z > 1.0:   # the arms: lames, a steel couter at the elbow
                if abs(al - 1.0) < 0.1: return C["ink"] if abs(al - 1.0) > 0.085 else steel(C["plate"], n, ao, p, rust=0.4)
                fr_ = (al * 4.0) % 1.0
                if fr_ < 0.07: return C["ink"]
                if fr_ > 0.9: return lit(C["helml"], n, ao, p=p)
                return rusty(n, ao, p, 0.62)
            if z > nz_ - 0.05:   # the gorget
                return C["ink"] if z < nz_ - 0.042 else steel(C["plate"], n, ao, p, rust=0.5)
            if z < 1.035: return belt(x, y, z, n, ao, p)
            if y < 0:   # the cuirass's front: the mark branded into the breast, a keel
                b_ = brand(x, z - 1.31, 0.009, 2.4)
                if b_ is not None: return b_
                if abs(x) < 0.004: return lit(C["helmd"], n, ao, p=p)
            if z < 1.2:   # faulds, each drooping to the middle
                fr_ = ((z - 1.035 + 0.02 * (x / 0.17) ** 2) / 0.055) % 1.0
                if fr_ < 0.1: return C["ink"]
                if fr_ > 0.86: return lit(C["helml"], n, ao, p=p)
            if abs(z - 1.21) < 0.005: return C["ink"]
            if y > 0 and abs(((z - 1.22) / 0.07) % 1.0) < 0.07: return C["ink"]   # the back plate in lames
            if abs(abs(x) - 0.15) < 0.007 and abs(((z - 1.22) / 0.05) % 1.0 - 0.5) < 0.12 and z > 1.21: return C["metall"]   # rivets up the sides
            return rusty(n, ao, p, 0.66)
        if base == "greathelm":
            q = p - centre; a, u, f = q.dot(fb["ax"]), q.dot(fb["up"]), q.dot(fb["fwd"])
            if u < -0.155: return C["ink"]
            if f > 0.02:
                if abs(a) < 0.066 and -0.09 < u < 0.04:   # the face: a steel plate, five upright slots lit from inside
                    k = ((a + 0.066) / 0.0264) % 1.0
                    if abs(a) > 0.06 or u > 0.034 or u < -0.084: return C["ink"]
                    if abs(k - 0.5) < 0.26 and -0.07 < u < 0.02: return (*(C["emberl"] if abs(k - 0.5) < 0.1 else C["ember"]), 1.0)   # glowing
                    if abs(k - 0.5) < 0.36 and -0.076 < u < 0.026: return C["ink"]
                    return steel(C["plated"], n, ao, p, rust=0.5)
                if abs(a) < 0.075 and abs(u - 0.052) < 0.011: return steel(C["platel"], n, ao, p, rust=0.6)   # the brow ridge
                if -0.15 < u < -0.09 and abs(a) < 0.06 and _nz.noise(Vector((a * 80, 0, u * 12))) > 0.25: return lit(C["helmd"], n, ao, p=p)   # soot running from the grille
                b_ = brand(a, u - 0.115, 0.0045, 0.75)   # the mark on the brow
                if b_ is not None: return b_
            if abs(u - 0.165) < 0.012:   # the band under the dome, studded
                if abs(u - 0.165) > 0.009: return C["ink"]
                return C["metall"] if (math.atan2(a, f) * 14 / (2 * math.pi)) % 1.0 < 0.3 else steel(C["plate"], n, ao, p, rust=0.5)
            if f < -0.02 and abs(a) < 0.004: return C["ink"]   # the seam up the back
            if abs(u + 0.03) < 0.004: return C["ink"]         # the joint round the middle
            return rusty(n, ao, p, 0.6, runs=True)
        if base == "pauldron":   # rust, a dark rolled rim, a light edge above it, rivets round it, the mark branded on top
            r_ = plate_rim(p, PLS[-1] + PLS[1])
            if r_ is not None: return C["ink"] if r_ == "ink" else (lit(C["helml"], n, ao, p=p) if r_ == "edge" else C["metall"])
            pl_, t_, a_, _, _ = plate_at(p, PLS[-1] + PLS[1])
            if n.z > 0.45 and any(pl_ is PLS[k][0] for k in (-1, 1)):   # on the top plate
                b_ = brand((t_ - 0.5) * pl_[5] * (1 if x > 0 else -1), math.radians(a_) * pl_[4], 0.008, 1.7)
                if b_ is not None: return b_
            return rusty(n, ao, p, 0.58, runs=True)
        if base == "cop":   # steel, a brass boss
            cq = min(COPS, key=lambda c_: (p - c_).length); q = p - cq
            if n.y < -0.3 and math.hypot(q.x, q.z) < 0.014: return C["brassl"]
            if abs(q.z) > 0.066: return C["ink"]
            return steel(C["platel"] if s_ > 0.3 else C["plate"], n, ao, p, rust=0.5)
        if base == "tasset":   # rust in three lames, an ink edge, a rivet row
            fr_ = ((z - 0.75) / 0.075) % 1.0
            if abs(n.y) < 0.5 or fr_ < 0.1: return C["ink"]
            if fr_ > 0.86: return lit(C["helml"], n, ao, p=p)
            if abs(fr_ - 0.5) < 0.1 and (x * 22) % 1.0 < 0.2: return C["metall"]
            return rusty(n, ao, p, 0.6, runs=True)
        if base == "tank":   # the air tank: red paint worn to rust, two steel bands
            q = p - BK
            if any(abs(q.z - b_) < 0.014 for b_ in (-0.1, 0.08)): return C["ink"] if any(abs(abs(q.z - b_) - 0.012) < 0.003 for b_ in (-0.1, 0.08)) else steel(C["plate"], n, ao, p, rust=0.5)
            if _nz.noise(p * 38) > 0.3: return lit(C["rust"] if _nz.noise(p * 80) > 0 else C["rustd"], n, ao, p=p)
            return lit(C["canl"] if s_ > 0.55 else (C["can"] if s_ > -0.2 else C["cand"]), n, ao, p=p)
        if base == "rubber":   # the hose, ribbed
            return C["ink"] if ((p.x * 0.6 + p.y + p.z * 1.2) * 75) % 1.0 < 0.3 else lit(C["rubber"], n, ao, p=p)
        if base == "axe":   # dark rusted iron, a ground bright edge, blood on it, the mark on the cheek
            q = p - H; cd, dd = q.dot(c), q.dot(d)
            if cd < 0.0: return steel(C["plate"], n, ao, p, rust=0.35)
            e_ = 0.39 - 0.14 * (dd / 0.26) ** 2
            if cd > e_ - 0.045:
                if _nz.noise(p * 30) > -0.05: return C["blood"] if _nz.noise(p * 55) > 0 else C["bloodd"]
                return lit(C["metall"], n, ao, metal=True, p=p)
            if cd > e_ - 0.052: return C["ink"]
            b_ = brand(dd, 0.19 - cd, 0.007, 1.6)   # its arrow toward the edge
            if b_ is not None: return b_
            return steel(C["plated"], n, ao, p, rust=0.25)
        if base == "wood":   # the haft: leather grips at the fists, iron bands under the head, a shod butt
            t = (p - butt).dot(d); L_ = (tip - butt).length
            for fc_ in (fR, fL):
                tf = (fc_ - butt).dot(d)
                if abs(t - tf) < 0.085: return C["ink"] if ((t - tf) * 60) % 1.0 < 0.2 else lit(C["leather"], n, ao, p=p)
            if t < 0.06 or t > L_ - 0.34: return lit(C["ironl"] if s_ > 0.4 else C["iron"], n, ao, metal=True, p=p)
            return psx_kit(C, base, p, n, ao)
        if base == "bone":   # the skulls: sockets, nose and teeth to the front
            q = p - (SK if (p - SK).length < (p - SK2).length else SK2)
            if q.y < -0.01:
                if min(math.hypot(q.x - ex, q.z - 0.008) for ex in (-0.018, 0.018)) < 0.012: return C["ink"]
                if abs(q.x) < 0.005 - (q.z + 0.02) * 0.3 and -0.022 < q.z < -0.006: return C["ink"]
                if q.z < -0.032 and (q.x * 110) % 1.0 < 0.3: return C["ink"]
            return psx_kit(C, "bone", p, n, ao)
        r = psx_kit(C, base, p, n, ao)
        return r if r is not None else lit(C.get(base, C["cloth"]), n, ao, p=p)
    PAINT = paint

def assault_beast():
    # Assault Beast (2026-11-17, a Heretic war-beast, class D, 50 mm): on the owner's references (a hunched, armoured
    # war-wolf), the mood and the kind of creature only; its helm, plates and pose are this project's own, not a copy of
    # any miniature or artwork. Painted PSX look. A hunched, long-armed beast on all fours, crouched on its toes, the spine and
    # neck thrust forward, both claws planted, the right a stride ahead (the owner, 2026-11-17: "posing on all 4s"). Dark matted fur over the
    # back and shoulders, raw red hide on the limbs (painted, Body); a long riveted iron muzzle-helm over the whole head,
    # straight and squared, with an open iron lower jaw, teeth along both edges, two short brow spikes and a plate on
    # each cheek (Helmet); breathing hoses from under the helm into a spiked iron collar with a broken chain (Chest);
    # curved rust plates on the shoulders, forearms and thighs (Chest, Hip); a ridge of fur tufts down the spine (Back);
    # long claws on hands and feet; a torn cloth in the seat colour down the back, seen from above (Accent).
    global BODY_BUDGET, TEX_SIZES, PAINT, TWIST, LOOK, WARP
    BODY_BUDGET = 1800; TWIST, LOOK = 0, 0
    TEX_SIZES = {"Body": 1024, "Helmet": 512, "Chest": 512, "Hip": 512, "Back": 512}
    from mathutils import noise as _nz
    import bmesh as _bm
    import random as _random
    for k_, c_ in (("fur", "2e3038"), ("hide", "8a3a30"), ("muzzle", "5e3018"), ("jaw", "4a2614"), ("tooth", "c8bca0"), ("claw", "2a2420"),
                   ("bplate", "5e3018"), ("collar", "3a3a3c"), ("tuft", "2e3038"), ("chain", "3a3a3c")):
        M.setdefault(k_, mat(k_, c_, 0.3, 18))   # told apart when painted
    def pose(r):
        legs(r, L=(0.22, 0.04, 24), R=(-0.21, 0.26, 32), drop=0.22, heel={"L": 0.11, "R": 0.13})   # crouched on its toes, the haunches up
        human.aim(r, "spine03", P(0, -0.6, 0.94))                           # the back thrust forward, level (on all fours, the owner, 2026-11-17)
        human.aim(r, "neck01", P(0, -0.95, 0.92))                           # the neck out ahead of it
        human.reach(r, "L", P(0.33, -0.46, 0.42), P(0.28, -0.6, 0.06))      # the left claw planted (drawn longer after painting)
        human.reach(r, "R", P(-0.33, -0.56, 0.42), P(-0.28, -0.74, 0.06))   # the right planted a stride ahead of it
    hands, hp, top = human_body(pose, coat=False, dress={"foot": "hide", "shin": "hide", "thigh": "hide", "torso": "fur"}, head=None,
                                mitts="hide", shape="male-young-maxmuscle-minweight")
    rnd = _random.Random(1871)
    human_ = bpy.data.objects["human"]
    for v in human_.data.vertices:   # the hunched bulk of the shoulders and the back under the fur
        if v.co.z > 0.75 and v.co.y > -0.25: v.co += v.normal * 0.02
    human_.data.update(); bpy.context.view_layer.update()
    toeless_feet("hide")
    human_.data.update(); bpy.context.view_layer.update()
    def surf(o_, d_, obs=None, out=0.0):   # the first hit on the body (or obs) from o_ along d_, `out` back off it
        best = None
        for ob in (obs or [human_]):
            ok, at, *_ = ob.ray_cast(o_, d_)
            if ok and (best is None or (at - o_).length < (best - o_).length): best = at
        return None if best is None else best - d_.normalized() * out
    # the torn cloth in the seat colour, hung from the collar down the back
    BACKN = surf(NECK + Vector((0, 0.5, 0.25)), Vector((0, -1, -0.5)).normalized()) or NECK
    cloth_panel([BACKN + Vector((0.11, 0.02, 0.0)), BACKN + Vector((-0.11, 0.02, 0.0))], 0.42, "accent", out=Vector((0, 0.45, 0.9)).normalized(),
                cols=4, rows=6, ragged=0.08, rnd=rnd, tris=60, bend=1.0)
    # ---- the muzzle-helm, in the head's own frame: along F from the back of the skull to the snout ----
    module("Helmet")
    F = (HEAD_AXIS * 0.35 + Vector((0, -1, -0.2))).normalized(); X = F.cross(Vector((0, 0, 1))).normalized(); U = X.cross(F).normalized()
    H0 = NECK + HEAD_AXIS * 0.05 - F * 0.02
    SEC = [(0.0, 0.125, 0.115, 0.0), (0.12, 0.12, 0.11, 0.0), (0.26, 0.085, 0.08, -0.012), (0.4, 0.055, 0.055, -0.03), (0.5, 0.03, 0.035, -0.045)]   # along, half-width, half-height, drop
    def ring(t, hw, hh, dz, n=8):   # a squared ring: corners cut, flat on top
        pts = []
        for k in range(n):
            a_ = 2 * math.pi * (k + 0.5) / n; cx, cy = math.cos(a_), math.sin(a_)
            sx_, sy_ = (abs(cx) ** 0.5) * (1 if cx >= 0 else -1), (abs(cy) ** 0.5) * (1 if cy >= 0 else -1)
            pts.append(H0 + F * t + X * (hw * sx_) + U * (hh * sy_ + dz))
        return pts
    hv = []
    for t, hw, hh, dz in SEC: hv += ring(t, hw, hh, dz)
    hv.append(H0 + F * 0.53 + U * -0.04)   # the snout's blunt tip
    nS = len(SEC)
    hf = [(j * 8 + k, j * 8 + (k + 1) % 8, (j + 1) * 8 + (k + 1) % 8, (j + 1) * 8 + k) for j in range(nS - 1) for k in range(8)]
    hf += [((nS - 1) * 8 + k, (nS - 1) * 8 + (k + 1) % 8, nS * 8) for k in range(8)]
    hf.append(tuple(reversed(range(8))))   # closed at the back of the skull
    me = bpy.data.meshes.new("muzzle"); me.from_pydata([tuple(v) for v in hv], [], hf); me.validate()
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); me.update()
    mz = bpy.data.objects.new("muzzle", me); scn.collection.objects.link(mz); add(mz, "muzzle")
    # the lower jaw: an iron trough under the snout, hinged at the back and dropped open
    J0 = H0 + F * 0.1 - U * 0.1; JD = (F - U * 0.28).normalized(); JX = X; JU = JX.cross(JD).normalized()
    jv = []
    for t, hw, d_ in ((0.0, 0.085, 0.05), (0.18, 0.07, 0.045), (0.34, 0.045, 0.035), (0.42, 0.022, 0.02)):
        for k, (a_, b_) in enumerate(((-1, 0), (-0.8, -1), (0.8, -1), (1, 0))):
            jv.append(J0 + JD * t + JX * (hw * a_) + JU * (d_ * b_))
    jf = [(j * 4 + k, j * 4 + k + 1, (j + 1) * 4 + k + 1, (j + 1) * 4 + k) for j in range(3) for k in range(3)]
    me = bpy.data.meshes.new("jaw"); me.from_pydata([tuple(v) for v in jv], [], jf)
    jo = bpy.data.objects.new("jaw", me); scn.collection.objects.link(jo); sm = jo.modifiers.new("sol", "SOLIDIFY"); sm.thickness = 0.014; add(jo, "jaw")
    TEETH, CHAINS = [], []   # the teeth as a chainsaw's: dense raked steel cutters on a chain along every jaw edge (the owner, 2026-11-17)
    for sx in (-1, 1):
        rims = [(lambda t: J0 + JD * t + JX * ((0.085 + (0.022 - 0.085) * t / 0.42) * sx * 0.93), (JU * 0.6 + JD * 0.8).normalized()),   # the jaw's rim, cutters raked forward
                (lambda t: H0 + F * (t + 0.1) + X * ((0.12 + (0.04 - 0.12) * (t + 0.1) / 0.45) * sx * 0.88) - U * (0.1 - 0.06 * (t + 0.1) / 0.5), (-U * 0.6 + F * 0.8).normalized())]   # the helm's lower edge
        for at, rk in rims:
            a0, a1 = at(0.03), at(0.38); CHAINS.append((a0, a1)); bar(a0, a1, 0.009, "chain", sides=5)
            for k in range(14):
                b0 = at(0.04 + 0.026 * k); TEETH.append(b0)
                bpy.ops.mesh.primitive_cone_add(vertices=3, radius1=0.009, radius2=0.0, depth=0.036, location=tuple(b0 + rk * 0.017), rotation=rk.to_track_quat('Z', 'Y').to_euler())
                add(bpy.context.object, "tooth")
    for sx in (-1, 1):   # two short brow spikes, raked back
        sp = (U * 0.8 - F * 0.6).normalized(); at_ = H0 + F * 0.12 + X * (0.07 * sx) + U * 0.11
        bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.02, radius2=0.0, depth=0.1, location=tuple(at_ + sp * 0.045), rotation=sp.to_track_quat('Z', 'Y').to_euler())
        add(bpy.context.object, "collar")
    CHEEK = []
    for sx in (-1, 1):   # a riveted plate on each cheek
        c_ = H0 + F * 0.17 + X * (0.118 * sx) - U * 0.01; CHEEK.append(c_)
        o_ = box(tuple(c_), (0.016, 0.11, 0.075), "muzzle"); o_.rotation_mode = 'QUATERNION'; o_.rotation_quaternion = Matrix((X, F, U)).transposed().to_quaternion()
    HK = 0.72   # the helm is built large and shrunk about the neck after painting (WARP), so its paint stays put
    # ---- the collar, the chain, the hoses ----
    module("Chest")
    CN = NECK - HEAD_AXIS * 0.01
    bpy.ops.mesh.primitive_torus_add(major_radius=0.12, minor_radius=0.025, major_segments=12, minor_segments=4, location=tuple(CN))
    o_ = bpy.context.object; o_.rotation_mode = 'QUATERNION'; o_.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(HEAD_AXIS); add(o_, "collar")
    cx_ = HEAD_AXIS.cross(Vector((1, 0, 0))).normalized(); cy_ = HEAD_AXIS.cross(cx_).normalized()
    for k in range(6):   # spikes round it
        a_ = 2 * math.pi * k / 6; u_ = cx_ * math.cos(a_) + cy_ * math.sin(a_)
        bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.014, radius2=0.0, depth=0.06, location=tuple(CN + u_ * 0.16), rotation=u_.to_track_quat('Z', 'Y').to_euler())
        add(bpy.context.object, "collar")
    lk = CN - cy_ * 0.14 + Vector((0, 0, -0.02)); dl = Vector((0.15, -0.3, -1)).normalized()   # the broken chain: four links hanging
    for k in range(4):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.02, minor_radius=0.006, major_segments=6, minor_segments=3, location=tuple(lk + dl * (0.032 * k)),
                                         rotation=(math.pi / 2 if k % 2 else 0, 0, 0.3))
        add(bpy.context.object, "collar")
    HOSES = []
    for sx in (-1, 1):   # breathing hoses: from under the helm into the collar
        a0 = H0 + (F * 0.06 + X * (0.07 * sx) - U * 0.1) * HK   # under the helm as WARP shrinks it
        HOSES.append(hose([a0, a0 - U * 0.08 + F * 0.03, CN + X * (0.1 * sx) - cy_ * 0.08 + Vector((0, 0, -0.04)), CN + X * (0.09 * sx) - cy_ * 0.02], 0.016, "rubber", sides=5))
    # ---- the plates: shoulders (arm_plates), forearms and thighs (curved plates along them) ----
    PLS = arm_plates("L", ["bplate"], room=0.02, scale=1.1) + arm_plates("R", ["bplate"], room=0.02, scale=1.1)
    SHELLS = []
    for s in ("L", "R"):   # a plate along the top of each forearm
        e_, w_ = JOINTS[f"lowerarm01.{s}"], FISTS[s][0] - FISTS[s][1] * 0.05; d_ = (w_ - e_).normalized()
        SHELLS.append(psx_shell(e_ + d_ * 0.03, d_, 0.055, (w_ - e_).length * 0.8, "bplate", ang=80, rows=2, taper=0.9, n=6)[1])
    module("Hip")
    for s in ("L", "R"):   # a plate over each thigh
        h_, k_ = JOINTS[f"upperleg01.{s}"], JOINTS[f"lowerleg01.{s}"]; d_ = (k_ - h_).normalized()
        SHELLS.append(psx_shell(h_ + d_ * 0.08, d_, 0.095, (k_ - h_).length * 0.6, "bplate", ang=75, rows=2, taper=0.9, n=6)[1])
    # ---- the claws, the fur ridge ----
    module("Chest")
    CLAWS = []
    for s in ("L", "R"):   # four long claws on each hand
        fc, fd = FISTS[s]; side = fd.cross(Vector((0, 0, 1))).normalized()
        for k in range(4):
            fw = Vector((fd.x, fd.y, 0)).normalized() if fd.xy.length > 0.2 else Vector((0, -1, 0))   # along the ground: the hands are planted
            cd = (fw + side * (0.45 * (k - 1.5) / 1.5) - Vector((0, 0, 0.15))).normalized(); b0 = fc + fd * 0.03 + side * (0.016 * (k - 1.5))
            bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.018, radius2=0.0, depth=0.16, location=tuple(b0 + cd * 0.07), rotation=cd.to_track_quat('Z', 'Y').to_euler())
            add(bpy.context.object, "claw"); CLAWS.append((b0, cd))   # long and thick enough to read at the table
    for s, sx in (("L", 1), ("R", -1)):   # three on each foot
        fj = JOINTS[f"foot.{s}"]
        sole = min(v.co.z for v in human_.data.vertices if (v.co.xy - fj.xy).length < 0.2 and v.co.z < fj.z)   # the foot's own lowest point
        front = min(v.co.y for v in human_.data.vertices if (v.co.xy - fj.xy).length < 0.2 and v.co.z < sole + 0.05)   # the foot's front edge
        toe = Vector((fj.x + 0.01 * sx, front + 0.012, sole + 0.011))   # on the ground at the toes, not below it or ahead of it
        for k in range(3):
            cd = Vector((0.25 * (k - 1), -1, 0.0)).normalized(); b0 = toe + Vector((0.025 * (k - 1), 0, 0))
            bpy.ops.mesh.primitive_cone_add(vertices=3, radius1=0.01, radius2=0.0, depth=0.07, location=tuple(b0 + cd * 0.03), rotation=cd.to_track_quat('Z', 'Y').to_euler())
            add(bpy.context.object, "claw"); CLAWS.append((b0, cd))
    module("Back")
    for k in range(9):   # a ridge of fur tufts down the spine, from the neck to the hips
        t = k / 8; q_ = NECK.lerp(HIPS + Vector((0, 0.02, 0.05)), t)
        at_ = surf(q_ + Vector((0, 0.35, 0.5)), Vector((0, -0.35, -0.5)).normalized())
        if at_ is None: continue
        up_ = (Vector((0, 0.5, 0.9)) + Vector((rnd.uniform(-0.25, 0.25), 0, 0))).normalized(); ht = 0.09 + 0.05 * math.sin(math.pi * t)
        bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.04, radius2=0.0, depth=ht, location=tuple(at_ + up_ * (ht * 0.4)), rotation=up_.to_track_quat('Z', 'Y').to_euler())
        add(bpy.context.object, "tuft")
    module("Body")
    print("BEAST hand L", round(FISTS["L"][0].z, 3), "R", round(FISTS["R"][0].z, 3), "ground", round(GROUND, 3))
    AJ = {s: (JOINTS[f"upperarm01.{s}"], JOINTS[f"lowerarm01.{s}"], FISTS[s][0]) for s in ("L", "R")}
    def warp(name, p):   # after painting: the helm shrunk about the neck; the arms drawn out long, the claws and plates with them
        if name == "Helmet": return H0 + (p - H0) * HK
        if name not in ("Body", "Chest"): return p
        q0 = p
        if name == "Chest":   # a claw moves whole, by its base's stretch (its tip may lie nearer the other arm)
            for b0, cd in CLAWS[:8]:
                if segd(p, b0, b0 + cd * 0.16)[0] < 0.03: q0 = b0; break
        s, al, ad = psx_arm(q0)
        if ad > 0.16 or al <= 0.0: return p
        j0, j1, j2 = AJ[s]
        q = p + (j1 - j0).normalized() * (0.07 * min(al, 1.0)) + (j2 - j1).normalized() * (0.19 * min(max(al - 1.0, 0.0), 1.0))
        return Vector((q.x, q.y, max(q.z, GROUND + 0.001)))   # the planted claws splay on the ground, not through it
    WARP = warp

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(fur="2e3038", furd="17181e", furl="4c5060", hide="6e2a22", hided="401410", hidel="8e3e32",
                    vein="3e1410", claw="2a2420", helm="5e3018", helmd="3a1c0e", helml="7c4426", rubber="2a2622", collar="3a3a3c", collarl="62625e")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def rusty(n, ao, p, k_=0.6):   # rust-red iron, chipped to bare metal, dark runs
        if _nz.noise(p * 55) > k_: return lit(C["metal"], n, ao, metal=True, p=p)
        if _nz.noise(Vector((p.x * 36, p.y * 36, p.z * 6))) > 0.45: return lit(C["helmd"], n, ao, p=p)
        return lit(C["helml"] if n.dot(PSX_LIGHT) > 0.6 else C["helm"], n, ao, p=p)
    def gore(p, k=0.0):   # blood, thick and dark, run down in streaks (round blobs read as spots)
        if _nz.noise(Vector((p.x * 22, p.y * 22, p.z * 5)) + Vector((7, 3, 1))) > 0.55 - k: return C["blood"] if _nz.noise(p * 70) > 0 else C["bloodd"]
        return None
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        if base in ("fur", "hide"):   # the body: matted fur over the back, shoulders and neck, raw hide on the limbs
            sd_, al, ad = psx_arm(p)
            furry = (base == "fur" and not (ad < 0.075 and al > 0.6)) or (z > 0.6 + GROUND and n.dot(Vector((0, 0.5, 0.86))) > 0.35 and ad > 0.06)
            if furry:
                st = _nz.noise(Vector((x * 70, y * 70, z * 12)))   # strands, combed down and back
                if st > 0.3: return lit(C["furl"], n, ao, p=p)
                if st < -0.35: return C["furd"]
                g_ = gore(p, -0.1)
                return g_ if g_ is not None else lit(C["fur"], n, ao, p=p)
            if _nz.noise(Vector((x * 26, y * 26, z * 60))) > 0.48: return C["vein"]   # veins and sinew down the limbs
            g_ = gore(p, 0.05 + (0.2 if min((p - FISTS[s][0]).length for s in FISTS) < 0.12 else 0.0))   # wettest on the claws' hands
            if g_ is not None: return g_
            if z < 0.15 + GROUND and _nz.noise(p * 40) > 0.1: return lit(C["mud"], n, ao, p=p)
            return lit(C["hidel"] if s_ > 0.6 else (C["hide"] if s_ > -0.1 else C["hided"]), n, ao, p=p)
        if base in ("muzzle", "jaw"):   # rust iron: rivet rows along the seams, a ridge down the top, blood round the teeth
            q = p - H0; t, a, u = q.dot(F), q.dot(X), q.dot(U)
            if base == "muzzle" and any((p - c_).length < 0.07 for c_ in CHEEK):   # a cheek plate: a dark rim, four rivets
                c_ = min(CHEEK, key=lambda c: (p - c).length); e_ = p - c_
                ef, eu = e_.dot(F), e_.dot(U)
                if abs(ef) > 0.048 or abs(eu) > 0.032: return C["ink"]
                if math.hypot(abs(ef) - 0.038, abs(eu) - 0.024) < 0.006: return C["metall"]
                return rusty(n, ao, p, 0.62)
            if base == "muzzle" and abs(a) < 0.008 and n.dot(U) > 0.4: return lit(C["helml"], n, ao, p=p)   # the ridge
            if base == "muzzle" and n.dot(U) > 0.3 and abs(((t - 0.04) / 0.11) % 1.0) < 0.06: return C["ink"]   # its plates' seams
            if abs(abs(a) - 0.06 + t * 0.07) < 0.006 and (t * 45) % 1.0 < 0.3: return C["metall"]   # rivets down each side
            if u < -0.04 or base == "jaw":
                g_ = gore(p, 0.2)
                if g_ is not None: return g_
            return rusty(n, ao, p, 0.58)
        if base == "tooth":   # a chainsaw's cutters: ground bright steel, dark at the root, blood caught in them
            b0 = min(TEETH, key=lambda b: (p - b).length)
            if (p - b0).length < 0.006: return C["ink"]
            if _nz.noise(p * 60) > 0.35: return C["blood"] if _nz.noise(p * 90) > 0 else C["bloodd"]
            return lit(C["metall"] if s_ > 0.2 else C["metal"], n, ao, metal=True, p=p)
        if base == "chain":   # the chain the cutters ride on: dark links, oil and blood
            a0, a1 = min(CHAINS, key=lambda c: segd(p, c[0], c[1])[0]); t = segd(p, a0, a1)[1] * (a1 - a0).length
            if (t * 38.0) % 1.0 < 0.25: return C["ink"]
            if _nz.noise(p * 50) > 0.4: return C["bloodd"]
            return lit(C["collarl"] if s_ > 0.5 else C["collar"], n, ao, metal=True, p=p)
        if base == "claw":   # black horn, worn pale at the edge, blood up from the tips
            b0, cd = min(CLAWS, key=lambda c: (p - c[0]).length); t = (p - b0).dot(cd)
            if t > 0.08 and _nz.noise(p * 50) > -0.2: return C["blood"] if _nz.noise(p * 80) > 0 else C["bloodd"]
            return lit(C["bonel"] if s_ > 0.5 else C["claw"], n, ao, p=p)
        if base == "bplate":   # rust plates: a dark rolled rim, a light edge, rivets
            r_ = plate_rim(p, PLS) if plate_at(p, PLS)[4] < 0.02 else None
            if r_ is None:
                for fr_ in SHELLS:
                    t, a = fr_(p)
                    if -0.05 < t < 1.05 and abs(a) < 82:
                        if t > 0.9 or t < 0.05 or abs(a) > 66: r_ = "ink" if t > 0.96 or t < 0.02 or abs(a) > 74 else "edge"
                        elif abs(t - 0.5) < 0.06 and (a / 20) % 1.0 < 0.3: r_ = "rivet"
                        break
            if r_ is not None: return C["ink"] if r_ == "ink" else (lit(C["helml"], n, ao, p=p) if r_ == "edge" else C["metall"])
            g_ = gore(p, -0.15)
            return g_ if g_ is not None else rusty(n, ao, p, 0.6)
        if base == "collar":   # black iron, a worn bright edge
            return lit(C["collarl"] if s_ > 0.6 else C["collar"], n, ao, metal=True, p=p)
        if base == "rubber":   # the hoses, ribbed
            return C["ink"] if ((p.x * 0.6 + p.y + p.z * 1.2) * 80) % 1.0 < 0.3 else lit(C["rubber"], n, ao, p=p)
        if base == "tuft":   # fur tufts: dark at the root, the tips lighter, matted with blood
            if _nz.noise(p * 40) > 0.4: return C["bloodd"]
            return lit(C["furl"] if _nz.noise(Vector((x * 60, y * 60, z * 20))) > 0.1 else C["fur"], n, ao, p=p)
        r = psx_kit(C, base, p, n, ao)
        return r if r is not None else lit(C.get(base, C["cloth"]), n, ao, p=p)
    PAINT = paint

def wretched():
    # Wretched (2026-11-17, Heretic line troop, class A, 25 mm): on the owner's references (scourged penitent slaves in
    # chains and rusted iron), the mood only; the helm, harness and pose are this project's own, not a copy of any
    # miniature or artwork. Painted PSX look. A gaunt, pale body, flayed and scourged, blood run down from the lash marks
    # (Body); a tall closed bucket helm of rust iron, flat-topped, a ridge down its face and a cross of breathing holes,
    # no face and no head under it (Helmet); chains wound crosswise over the bare torso and round the waist, padlocked at
    # the breastbone (Chest); rust bracers and greaves strapped on (Chest, Hip); a short sackcloth apron with an iron
    # plate on it and two chains hanging (Robe, Hip); bare feet; a seat-colour rag knotted over the left shoulder, seen
    # from above (Accent). Lurching forward, a nail-studded club held low in the right hand, the left clawing (Weapon).
    global BODY_BUDGET, TEX_SIZES, PAINT, TWIST, LOOK
    BODY_BUDGET = 1000; TWIST, LOOK = 10, 0
    TEX_SIZES = {"Body": 1024, "Robe": 512, "Helmet": 512, "Chest": 512, "Hip": 512, "Weapon": 512}
    from mathutils import noise as _nz
    import bmesh as _bm
    import random as _random
    for k_, c_ in (("flesh", "b49484"), ("bucket", "5e3018"), ("chain", "3a3a3c"), ("lock", "3a3a3c"), ("bracer", "5e3018"), ("sack", "6a5c46"),
                   ("apronplate", "5e3018"), ("nail", "55555a")):
        M.setdefault(k_, mat(k_, c_, 0.3, 18))   # told apart when painted
    def pose(r):
        legs(r, L=(0.13, -0.24, 10), R=(-0.12, 0.2, 24), drop=0.05, heel={"R": 0.05})   # a lurching stride
        human.aim(r, "spine03", P(0.0, -0.13, 1.42))                            # stooped forward
        human.reach(r, "R", P(-0.3, 0.06, 1.08), P(-0.25, 0.12, 0.86))          # the club low and back
        human.reach(r, "L", P(0.3, -0.18, 1.12), P(0.24, -0.38, 1.12))          # the left clawing ahead
    hands, hp, top = human_body(pose, coat=False, head=None, mitts="flesh", shape="male-young-averagemuscle-minweight", tris=1100,
                                dress={"foot": "flesh", "shin": "flesh", "thigh": "flesh", "torso": "flesh", "hand": "flesh"})   # bare to the skin
    rnd = _random.Random(1666)
    human_ = bpy.data.objects["human"]
    def surf(o_, d_, out=0.0):   # the body's surface seen from o_ along d_, `out` off it
        ok, at, *_ = human_.ray_cast(o_, d_.normalized())
        return None if not ok else at - d_.normalized() * out
    def wrap(z0, z1, a0, a1, n=10, out=0.012, sy=1.0):   # points round the torso from angle a0 at height z0 to a1 at z1 (0 = front, + = the left)
        pts = []
        for k in range(n + 1):
            t = k / n; a = math.radians(a0 + (a1 - a0) * t); z = z0 + (z1 - z0) * t; u = Vector((math.sin(a), -math.cos(a) * sy, 0))
            at = surf(Vector((0, 0, z)) + u * 0.6, -u, out)   # `out` back toward the outside
            if at is not None and at.xy.length < 0.2: pts.append(at)   # the torso, not an arm held out
        return pts
    # ---- the apron: sackcloth from the waist at the front ----
    module("Robe")
    W0 = surf(Vector((0, -0.6, 0.98)), Vector((0, 1, 0))) or Vector((0, -0.12, 0.98))
    apron = cloth_panel([W0 + Vector((0.1, -0.02, 0)), W0 + Vector((-0.1, -0.02, 0))], 0.34, "sack", cols=4, rows=6, ragged=0.05, rnd=rnd, tris=50, bend=1.0)
    module("Hip")
    ok_, AP, *_ = apron.ray_cast(Vector((0, -0.8, 0.86)), Vector((0, 1, 0)))
    AP = (AP if ok_ else W0 + Vector((0, -0.03, -0.12))) + Vector((0, -0.014, 0))
    box(tuple(AP), (0.11, 0.012, 0.13), "apronplate")                        # an iron plate on it
    HANG = []
    for sx in (-1, 1):   # two chains hanging from the waist, either side of the apron
        h0 = surf(Vector((0.13 * sx, -0.6, 0.97)), Vector((0, 1, 0)), 0.012) or Vector((0.13 * sx, -0.1, 0.97))
        pts = [h0, h0 + Vector((0.01 * sx, -0.02, -0.08)), h0 + Vector((0.005 * sx, -0.03, -0.18)), h0 + Vector((0.0, -0.02, -0.26))]
        HANG.append(pts); hose(pts, 0.009, "chain", sides=4)
    # ---- the greaves (Hip) and the bracers (Chest): curved rust plates strapped on ----
    SHELLS = []
    for s in ("L", "R"):
        k_, a_ = JOINTS[f"lowerleg01.{s}"], JOINTS[f"foot.{s}"]; d_ = (a_ - k_).normalized()
        SHELLS.append(psx_shell(k_ + d_ * 0.04 - Vector((0, 0.01, 0)), d_, 0.058, (a_ - k_).length * 0.72, "bracer", ang=110, rows=2, taper=0.85, n=7)[1])
    module("Chest")
    for s in ("L", "R"):
        e_, w_ = JOINTS[f"lowerarm01.{s}"], FISTS[s][0] - FISTS[s][1] * 0.05; d_ = (w_ - e_).normalized()
        SHELLS.append(psx_shell(e_ + d_ * 0.05, d_, 0.045, (w_ - e_).length * 0.72, "bracer", ang=120, rows=2, taper=0.9, n=7)[1])
    # ---- the chains round the torso, the padlock ----
    CHAINS = []
    for pts in (wrap(1.4, 1.02, 40, 400, n=10), wrap(1.4, 1.02, -40, -400, n=10), wrap(1.0, 1.0, 0, 360, n=9, out=0.014)):   # crosswise, twice, and round the waist
        if len(pts) > 3: CHAINS.append(pts); hose(pts, 0.015, "chain", sides=3)
    LK = surf(Vector((0, -0.6, 1.24)), Vector((0, 1, 0)), 0.03) or Vector((0, -0.14, 1.24))   # the padlock at the breastbone
    box(tuple(LK), (0.05, 0.022, 0.045), "lock")
    bpy.ops.mesh.primitive_torus_add(major_radius=0.016, minor_radius=0.005, major_segments=8, minor_segments=3, location=tuple(LK + Vector((0, 0, 0.03))), rotation=(math.pi / 2, 0, 0))
    add(bpy.context.object, "lock")
    # ---- the rag in the seat colour, knotted over the left shoulder ----
    SHL = JOINTS["upperarm01.L"]
    ta = surf(Vector((0.06, 0.0, 1.8)), Vector((0, 0, -1)), 0.012) or Vector((0.06, 0.0, NECK.z))       # along the top of the left shoulder, neck to arm
    tb = surf(Vector((SHL.x + 0.03, 0.0, 1.8)), Vector((0, 0, -1)), 0.012) or SHL + Vector((0.03, 0, 0.05))
    cloth_panel([ta + Vector((0, 0.02, 0)), tb + Vector((0, 0.02, 0))], 0.22, "accent", out=Vector((0, 0.8, 0.6)).normalized(), cols=4, rows=4, ragged=0.07, rnd=rnd, tris=36, bend=1.0)   # hung down the back
    # ---- the helm: a tall closed bucket over the head, in the head's own frame ----
    module("Helmet")
    fb = FACE_BOX; hc = fb["mid"] + fb["up"] * 0.01
    hd = [human_.matrix_world @ v.co - fb["mid"] for v in human_.data.vertices if (human_.matrix_world @ v.co - fb["mid"]).length < 0.16]
    hw = max([abs(q.dot(fb["ax"])) for q in hd] or [0.08]); hdp = max([abs(q.dot(fb["fwd"])) for q in hd] or [0.1])
    n_ = 12; rings = [(-0.24, 1.12), (-0.06, 1.04), (0.08, 1.0), (0.13, 0.92)]   # height above the eyes, size: down over the neck onto the shoulders
    hv = []
    for u_, k_ in rings:
        for k in range(n_):
            th = 2 * math.pi * k / n_
            hv.append(hc + fb["ax"] * ((hw + 0.02) * k_ * math.sin(th)) + fb["fwd"] * ((hdp * 0.62 + 0.02) * k_ * math.cos(th)) + fb["up"] * u_)
    hv.append(hc + fb["up"] * 0.135)
    hf = [(j * n_ + k, j * n_ + (k + 1) % n_, (j + 1) * n_ + (k + 1) % n_, (j + 1) * n_ + k) for j in range(3) for k in range(n_)]
    hf += [(3 * n_ + k, 3 * n_ + (k + 1) % n_, 4 * n_) for k in range(n_)]
    me = bpy.data.meshes.new("bucket"); me.from_pydata([tuple(v) for v in hv], [], hf); me.validate()
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); me.update()
    bo = bpy.data.objects.new("bucket", me); scn.collection.objects.link(bo); bo.modifiers.new("sol", "SOLIDIFY").thickness = 0.01; add(bo, "bucket")
    HF = hc + fb["fwd"] * (hdp * 0.62 + 0.022)   # the helm's face
    nr = box(tuple(HF + fb["fwd"] * 0.006 - fb["up"] * 0.06), (0.016, 0.014, 0.28), "bucket")   # the ridge down its face
    nr.rotation_mode = 'QUATERNION'; nr.rotation_quaternion = Matrix((fb["ax"], fb["fwd"], fb["up"])).transposed().to_quaternion()
    for o in [o for o in MODULES["Body"] if o is not human_ and o.data.materials and o.data.materials[0].name.startswith("hood")]:
        MODULES["Body"].remove(o); bpy.data.objects.remove(o)   # no head under the helm
    # ---- the club, held low in the right fist ----
    module("Weapon")
    fc, fd = FISTS["R"]; cdir = (fd * 0.3 + Vector((0.05, 0.5, -0.45))).normalized()
    c0, c1 = fc - cdir * 0.08, fc + cdir * 0.5
    bar(c0, fc + cdir * 0.28, 0.018, "wood", sides=6); bar(fc + cdir * 0.28, c1, 0.032, "wood", sides=6)   # the haft, thickening to the head
    side = cdir.cross(Vector((0, 0, 1))).normalized(); up2 = side.cross(cdir).normalized(); NAILS = []
    for k in range(10):   # nails driven through the head
        t = 0.32 + 0.016 * k; a = k * 2.4; u = side * math.cos(a) + up2 * math.sin(a); b0 = fc + cdir * t + u * 0.03; NAILS.append(b0)
        bpy.ops.mesh.primitive_cone_add(vertices=3, radius1=0.006, radius2=0.0, depth=0.04, location=tuple(b0 + u * 0.016), rotation=u.to_track_quat('Z', 'Y').to_euler())
        add(bpy.context.object, "nail")
    module("Body")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(flesh="b49484", fleshd="7e5e54", fleshl="d0b4a4", scar="7a3a30", helm="5e3018", helmd="3a1c0e",
                    helml="7c4426", sack="6a5c46", sackd="45391f", sackl="85765a", collar="3a3a3c", collarl="62625e")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def rusty(n, ao, p, k_=0.6):   # rust iron, chipped, dark runs
        if _nz.noise(p * 55) > k_: return lit(C["metal"], n, ao, metal=True, p=p)
        if _nz.noise(Vector((p.x * 36, p.y * 36, p.z * 6))) > 0.45: return lit(C["helmd"], n, ao, p=p)
        return lit(C["helml"] if n.dot(PSX_LIGHT) > 0.6 else C["helm"], n, ao, p=p)
    def blood(p, k=0.0):   # blood run down in streaks
        if _nz.noise(Vector((p.x * 24, p.y * 24, p.z * 5)) + Vector((2, 9, 4))) > 0.5 - k: return C["blood"] if _nz.noise(p * 70) > 0 else C["bloodd"]
        return None
    def links(p, pts):   # a chain's links along a run of points: dark gaps, worn bright tops
        i_ = min(range(len(pts) - 1), key=lambda k: segd(p, pts[k], pts[k + 1])[0]); d, t = segd(p, pts[i_], pts[i_ + 1])
        L_ = (i_ + t) * (pts[i_ + 1] - pts[i_]).length
        return d, (L_ * 42) % 1.0
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        if base == "flesh":   # the bare body: pale, flayed, lash marks across the back and chest, blood run from them
            if z < 0.07 + GROUND and _nz.noise(p * 40) > -0.2: return lit(C["mud"], n, ao, p=p)   # bare feet in mud
            lash = y > 0.02 and 0.95 < z < 1.45 and abs(((z + x * 0.6 + 0.02 * _nz.noise(p * 12)) * 22) % 1.0 - 0.5) < 0.05 and _nz.noise(p * 9 + Vector((5, 5, 5))) > -0.1   # the back, scourged
            if lash: return C["scar"] if _nz.noise(p * 30) > -0.3 else C["bloodd"]
            b_ = blood(p, 0.08 if 0.9 < z < 1.5 else -0.1)
            if b_ is not None: return b_
            if _nz.noise(p * 7 + Vector((3, 1, 2))) > 0.48: return lit(C["fleshd"].lerp(C["scar"], 0.4), n, ao, p=p)   # bruises
            return lit(C["fleshl"] if s_ > 0.62 else (C["flesh"] if s_ > -0.1 else C["fleshd"]), n, ao, grime=0.2, p=p)
        if base == "bucket":   # the helm: rust, a riveted band round the rim, a cross of breathing holes, blood down it
            q = p - hc; a, u, f = q.dot(fb["ax"]), q.dot(fb["up"]), q.dot(fb["fwd"])
            if u > 0.125 and n.dot(fb["up"]) > 0.5: return rusty(n, ao, p, 0.55)
            if abs(u + 0.225) < 0.014 or abs(u - 0.1) < 0.012:   # the bands, riveted
                if abs(abs(u + 0.225) - 0.012) < 0.003 or abs(abs(u - 0.1) - 0.01) < 0.003: return C["ink"]
                return C["metall"] if (math.atan2(a, f) * 12 / (2 * math.pi)) % 1.0 < 0.25 else lit(C["helmd"], n, ao, p=p)
            if f > 0.04:
                for ha, hu in ((0, 0.02), (-0.025, 0.0), (0.025, 0.0), (0, -0.025), (0, -0.05), (-0.05, 0.0), (0.05, 0.0)):   # the cross of holes
                    if math.hypot(a - ha, u - hu) < 0.0075: return C["ink"]
                if u < -0.02:
                    b_ = blood(p, 0.15)
                    if b_ is not None: return b_
            return rusty(n, ao, p, 0.6)
        if base in ("chain", "lock"):   # dark iron links, bright where worn, blood in them
            if base == "lock":
                if (p - LK).length < 0.03 and n.dot(Vector((0, -1, 0))) > 0.6 and abs(x - LK.x) < 0.004 and -0.012 < z - LK.z < 0.004: return C["ink"]   # the keyhole
                return lit(C["collarl"] if s_ > 0.5 else C["collar"], n, ao, metal=True, p=p)
            best = min((links(p, pts) for pts in CHAINS + HANG), key=lambda r: r[0])
            if best[1] < 0.22: return C["ink"]
            if _nz.noise(p * 50) > 0.45: return C["bloodd"]
            return lit(C["collarl"] if s_ > 0.4 and best[1] > 0.6 else C["collar"], n, ao, metal=True, p=p)
        if base == "bracer":   # rust plates: a dark rim, a light edge, two straps across, rivets
            for fr_ in SHELLS:
                t, a = fr_(p)
                if -0.05 < t < 1.05 and abs(a) < 124:
                    if t > 0.92 or t < 0.04 or abs(a) > 104: return C["ink"] if t > 0.97 or t < 0.015 or abs(a) > 112 else lit(C["helml"], n, ao, p=p)
                    if min(abs(t - 0.28), abs(t - 0.72)) < 0.06: return C["ink"] if min(abs(t - 0.28), abs(t - 0.72)) > 0.045 else lit(C["leather"], n, ao, p=p)
                    if abs(t - 0.5) < 0.05 and (a / 30) % 1.0 < 0.3: return C["metall"]
                    break
            b_ = blood(p, -0.1)
            return b_ if b_ is not None else rusty(n, ao, p, 0.6)
        if base == "apronplate":   # an iron plate: a dark rim, four rivets, a scratched arrow (the Heretic mark)
            q = p - AP
            if abs(q.x) > 0.048 or abs(q.z) > 0.058: return C["ink"]
            if math.hypot(abs(q.x) - 0.038, abs(q.z) - 0.048) < 0.006: return C["metall"]
            if (abs(q.x) < 0.004 and -0.03 < q.z < 0.03) or (-0.03 < q.z < -0.01 and abs(abs(q.x) - (q.z + 0.03)) < 0.004): return C["metall"]
            return rusty(n, ao, p, 0.62)
        if base == "sack":   # sackcloth: a coarse weave, a frayed hem, blood and mud low down
            if (int(x * 180) + int(z * 180)) % 2 == 0 and _nz.noise(p * 90) > 0.2: return lit(C["sackd"], n, ao, p=p)
            b_ = blood(p, 0.05)
            if b_ is not None: return b_
            return lit(C["sackl"] if s_ > 0.6 else C["sack"], n, ao, grime=0.3, p=p)
        if base == "nail":   # iron nails, dark with blood
            return C["bloodd"] if _nz.noise(p * 60) > 0.1 else lit(C["metall"], n, ao, metal=True, p=p)
        if base == "wood":   # the club: dark wood, a rag grip at the fist, blood on the head
            t = (p - fc).dot(cdir)
            if abs(t) < 0.06: return C["ink"] if ((t + (p - fc).dot(up2) * 0.3) * 70) % 1.0 < 0.2 else lit(C["leather"], n, ao, p=p)
            if t > 0.3:
                b_ = blood(p, 0.25)
                if b_ is not None: return b_
            return psx_kit(C, base, p, n, ao)
        r = psx_kit(C, base, p, n, ao)
        return r if r is not None else lit(C.get(base, C["cloth"]), n, ao, p=p)
    PAINT = paint

def night_commando():
    # Night Commando (2026-11-17, Heretic elite infiltrator, class B, 32 mm): on the owner's references (a gaunt stalker in
    # riveted bronze with a mail skirt and long bloody claws), the mood only; the helm, harness and pose are this
    # project's own, not a copy of any miniature or artwork. Painted PSX look. Crouched low and wide to spring, hunched
    # forward, the head thrust out, both long arms hanging ready. Bare grey arms, blood up to the elbows, clawed bare
    # feet, a bronze cuirass of lames painted on (Body); a closed bronze helm sweeping far back over the skull, riveted
    # seams, no eyes, a barred grille at the mouth (the owner, 2026-11-17: "no eyes") (Helmet); curved bronze pauldrons with round bosses
    # (Chest); bronze greaves (Hip); a hanging mail skirt front and back (Robe); a back plate with two glowing chemical
    # canisters, hoses up into the helm and three long needles raked back (Back); four long blade claws on each hand
    # (Weapon); a short seat-colour neck curtain hung from the helm's back, seen from above (Accent).
    global BODY_BUDGET, TEX_SIZES, PAINT, TWIST, LOOK, WARP
    BODY_BUDGET = 1200; TWIST, LOOK = 8, 0
    TEX_SIZES = {"Body": 1024, "Robe": 512, "Helmet": 512, "Chest": 512, "Hip": 512, "Back": 512, "Weapon": 256}
    from mathutils import noise as _nz
    import bmesh as _bm
    import random as _random
    for k_, c_ in (("skin", "5a6670"), ("cuirass", "7a5230"), ("legging", "2a2826"), ("helm", "7a5230"), ("grille", "3a3a3c"), ("bronze", "7a5230"),
                   ("mail", "4a4a4c"), ("vial", "55555a"), ("needle", "55555a"), ("blade", "3a3a3e"), ("claw", "2a2420")):
        M.setdefault(k_, mat(k_, c_, 0.3, 18))   # told apart when painted
    def pose(r):
        legs(r, L=(0.17, -0.13, 20), R=(-0.17, 0.15, 28), drop=0.07, heel={"R": 0.05})   # tall, knees bent, ready to spring (the owner: "much bulkier and taller")
        human.aim(r, "spine03", P(0.0, -0.3, 1.34))                            # hunched forward
        human.aim(r, "neck01", P(0.0, -0.38, 1.62))                          # the head thrust out
        human.reach(r, "L", P(0.36, -0.16, 1.1), P(0.34, -0.32, 0.8))          # both arms hanging forward, ready
        human.reach(r, "R", P(-0.36, -0.08, 1.12), P(-0.38, -0.26, 0.82))
    hands, hp, top = human_body(pose, coat=False, head=None, mitts="skin", shape="male-young-maxmuscle-averageweight", tris=1100,
                                dress={"foot": "skin", "shin": "legging", "thigh": "legging", "torso": "cuirass", "hand": "skin"})
    rnd = _random.Random(1917)
    human_ = bpy.data.objects["human"]
    for v in human_.data.vertices:   # bulk: a heavy chest and back under the cuirass, thick arms and thighs (the owner: "much bulkier")
        sd_, al_, ad_ = psx_arm(v.co)
        if ad_ < 0.09 and al_ > 0.15: v.co += v.normal * 0.014
        elif v.co.z > HIPS.z + 0.05: v.co += v.normal * (0.035 * sstep((v.co.z - HIPS.z - 0.05) / 0.2))
        elif v.co.z > GROUND + 0.35: v.co += v.normal * 0.016
    human_.data.update(); bpy.context.view_layer.update()
    toeless_feet("skin")
    human_.data.update(); bpy.context.view_layer.update()
    def surf(o_, d_, out=0.0, ob=None):   # the first hit on the body (or ob) from o_ along d_, `out` back off it
        ok, at, *_ = (ob or human_).ray_cast(o_, d_.normalized())
        return None if not ok else at - d_.normalized() * out
    TU = (NECK - HIPS).normalized(); XX = Vector((1, 0, 0)); BN = TU.cross(XX).normalized()   # the torso's up, and its back (out and up)
    # ---- the mail skirt, front and back, from the waist ----
    module("Robe")
    MAIL = []
    for sy in (-1, 1):
        w0 = surf(Vector((0, 0.6 * sy, 0.98)), Vector((0, -sy, 0))) or Vector((0, 0.12 * sy, 0.98))
        MAIL.append(cloth_panel([w0 + Vector((0.14, 0.02 * sy, 0)), w0 + Vector((-0.14, 0.02 * sy, 0))], 0.5, "mail", out=Vector((0, sy, 0)),
                                cols=7, rows=8, ragged=0.05, rnd=rnd, tris=170, bend=1.0))
        top_ = max(v.co.z for v in MAIL[-1].data.vertices)
        for v in MAIL[-1].data.vertices:   # pleats that deepen toward the hem
            v.co.y += sy * 0.012 * (0.5 + 0.5 * math.sin(v.co.x * 75 + sy)) * min(1.0, max(0.0, (top_ - v.co.z) / 0.18))
    # ---- the greaves (Hip): curved bronze plates down the shins ----
    module("Hip")
    SHELLS = []
    for s in ("L", "R"):
        k_, a_ = JOINTS[f"lowerleg01.{s}"], JOINTS[f"foot.{s}"]; d_ = (a_ - k_).normalized()
        SHELLS.append(psx_shell(k_ - d_ * 0.02 - Vector((0, 0.012, 0)), d_, 0.06, (a_ - k_).length * 0.8, "bronze", ang=110, rows=2, taper=0.85, n=7)[1])
    TASSET = []
    for s in ("L", "R"):   # tassets: bronze lames down the front and outside of each thigh, under the mail
        h_, k_ = JOINTS[f"upperleg01.{s}"], JOINTS[f"lowerleg01.{s}"]; d_ = (k_ - h_).normalized(); L_ = (k_ - h_).length
        for j in range(3):
            fr_ = psx_shell(h_ + d_ * (0.05 + L_ * 0.26 * j), d_, 0.1 - 0.008 * j, L_ * 0.3, "bronze", ang=95, rows=1, taper=0.95, n=7)[1]
            SHELLS.append(fr_); TASSET.append(fr_)
    # ---- the pauldrons (Chest): a domed cap over each shoulder, fitted to it by ray casting, two lames down the arm, a boss ----
    # (the owner, 2026-11-17: "pauldrons look bad"; arm_plates' plates, drawn out along the shoulder line, stood off the
    # shoulder as flat slabs on these hanging arms)
    module("Chest")
    DOMES, BOSS = [], []
    TH = (0, 16, 32, 48, 62, 76); NPH = 12
    def fit(c_, u_, room_, near=0.2):   # how far out along u_ from c_ the body reaches, plus room_ (near: rays from inside this)
        ok_, at_, *_ = human_.ray_cast(c_ + u_ * near, -u_)
        d_ = (at_ - c_).dot(u_) if ok_ else 0.0
        return max(d_, 0.03) + room_
    for s, sx in (("L", 1), ("R", -1)):
        j0, j1 = JOINTS[f"upperarm01.{s}"], JOINTS[f"lowerarm01.{s}"]; ad = (j1 - j0).normalized()
        pole = (Vector((sx * 0.55, 0, 0.8)) + ad * 0.3).normalized(); c_ = j0 - pole * 0.015 + Vector((-sx * 0.02, 0, 0))
        e1 = pole.cross(Vector((0, 1, 0))).normalized(); e2 = pole.cross(e1).normalized()
        dirs = [[(pole * math.cos(math.radians(th)) + (e1 * math.cos(2 * math.pi * k / NPH) + e2 * math.sin(2 * math.pi * k / NPH)) * math.sin(math.radians(th)))
                 for k in range(NPH)] for th in TH[1:]]
        raw = [[fit(c_, u, 0.018) for u in ring] for ring in dirs]
        rad = [r[:] for r in raw]
        for _ in range(3):   # smoothed round each ring and down the rings, never inside the body
            rad = [[max(raw[j][k], 0.5 * rad[j][k] + 0.25 * (rad[j][k - 1] + rad[j][(k + 1) % NPH])) for k in range(NPH)] for j in range(len(rad))]
            rad = [[max(raw[j][k], 0.6 * rad[j][k] + 0.4 * rad[max(j - 1, 0)][k]) for k in range(NPH)] for j in range(len(rad))]
        r0 = max(fit(c_, pole, 0.018), max(rad[0]))
        vs = [tuple(c_ + pole * r0)] + [tuple(c_ + dirs[j][k] * rad[j][k]) for j in range(len(dirs)) for k in range(NPH)]
        fs = [(0, 1 + k, 1 + (k + 1) % NPH) for k in range(NPH)]
        fs += [(1 + j * NPH + k, 1 + (j + 1) * NPH + k, 1 + (j + 1) * NPH + (k + 1) % NPH, 1 + j * NPH + (k + 1) % NPH) for j in range(len(dirs) - 1) for k in range(NPH)]
        me = bpy.data.meshes.new("dome"); me.from_pydata(vs, [], fs); me.validate()
        bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces)
        if bm.faces[0].normal.dot(bm.faces[0].calc_center_median() - c_) < 0: _bm.ops.reverse_faces(bm, faces=bm.faces)
        bm.to_mesh(me); bm.free()
        for p_ in me.polygons: p_.use_smooth = True
        o_ = bpy.data.objects.new("dome", me); scn.collection.objects.link(o_); sm = o_.modifiers.new("sol", "SOLIDIFY"); sm.thickness = 0.012; sm.offset = 1.0; add(o_, "bronze"); trim(o_, "bronze", lift=0.012, studs=True)
        DOMES.append((c_, pole))
        b_ = c_ + pole * (r0 + 0.004); BOSS.append(b_)   # the boss on its crown
        bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.026, depth=0.016, location=tuple(b_))
        o_ = bpy.context.object; o_.rotation_mode = 'QUATERNION'; o_.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(pole); add(o_, "bronze")
        L_ = (j1 - j0).length; sd = ad.cross(Vector((0, 0, 1))).normalized(); up = sd.cross(ad).normalized()
        for t0, ln in ((0.2, 0.24), (0.4, 0.24)):   # two lames down the outside of the upper arm, tucked under the cap and each other
            a0 = j0 + ad * (L_ * t0)
            r_ = max(fit(a0 + ad * (L_ * ln * 0.5), sd * math.sin(math.radians(a)) + up * math.cos(math.radians(a)), 0.016, 0.3) for a in (-80, -40, 0, 40, 80))
            SHELLS.append(psx_shell(a0, ad, r_ + (0.006 if t0 < 0.3 else 0.0), L_ * ln, "bronze", ang=100, rows=1, taper=0.97, n=7)[1])
    # ---- the helm: closed, sweeping far back over the skull, in the head's own frame ----
    module("Helmet")
    fb = FACE_BOX; hc = fb["mid"] + fb["up"] * 0.01
    hd = [human_.matrix_world @ v.co - fb["mid"] for v in human_.data.vertices if (human_.matrix_world @ v.co - fb["mid"]).length < 0.16]
    hw = max([abs(q.dot(fb["ax"])) for q in hd] or [0.08]); hdp = max([abs(q.dot(fb["fwd"])) for q in hd] or [0.1])
    RX, RF = (hw + 0.02) * 1.12, (hdp * 0.62 + 0.02) * 1.1   # large, as the references'
    rings = [(-0.12, 0.92, 0.95, 0.0), (-0.05, 1.0, 1.0, 0.0), (0.03, 1.02, 1.04, -0.01), (0.085, 0.96, 1.06, -0.025), (0.13, 0.8, 0.98, -0.045), (0.158, 0.5, 0.72, -0.06)]   # a rounded dome, a little swept back (the owner: "why is the head so long", "shorten it")   # up, across, front-back, set back
    n_ = 12; hv = []
    for u_, kx, kf, bk in rings:
        for k in range(n_):
            th = 2 * math.pi * k / n_
            hv.append(hc + fb["ax"] * (RX * kx * math.sin(th)) + fb["fwd"] * (RF * kf * math.cos(th) + bk) + fb["up"] * u_)
    hv.append(hc + fb["up"] * 0.168 - fb["fwd"] * 0.07)
    nR = len(rings)
    hf = [(j * n_ + k, j * n_ + (k + 1) % n_, (j + 1) * n_ + (k + 1) % n_, (j + 1) * n_ + k) for j in range(nR - 1) for k in range(n_)]
    hf += [((nR - 1) * n_ + k, (nR - 1) * n_ + (k + 1) % n_, nR * n_) for k in range(n_)]
    me = bpy.data.meshes.new("helm"); me.from_pydata([tuple(v) for v in hv], [], hf); me.validate()
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); me.update()
    for p_ in me.polygons: p_.use_smooth = True
    ho = bpy.data.objects.new("helm", me); scn.collection.objects.link(ho); ho.modifiers.new("sol", "SOLIDIFY").thickness = 0.01; add(ho, "helm")
    def front(u):   # the helm's front at height u (straight ahead)
        for (u0, _, f0, b0), (u1, _, f1, b1) in zip(rings, rings[1:]):
            if u0 <= u <= u1: t = (u - u0) / (u1 - u0); return RF * (f0 + (f1 - f0) * t) + b0 + (b1 - b0) * t
        return RF
    GR = []
    for k in range(-2, 3):   # the grille's bars over the mouth
        a_ = 0.018 * k; g0, g1 = hc + fb["ax"] * a_ + fb["up"] * -0.115, hc + fb["ax"] * a_ + fb["up"] * -0.035
        g0 += fb["fwd"] * (front(-0.115) + 0.004); g1 += fb["fwd"] * (front(-0.035) + 0.004); GR.append((g0, g1)); bar(g0, g1, 0.005, "grille", sides=4)
    for u_ in (-0.115, -0.035):   # and its frame across them
        f_ = front(u_) + 0.004; bar(hc + fb["ax"] * -0.048 + fb["up"] * u_ + fb["fwd"] * (f_ - 0.01), hc + fb["ax"] * 0.048 + fb["up"] * u_ + fb["fwd"] * (f_ - 0.01), 0.006, "grille", sides=4)
    for o in [o for o in MODULES["Body"] if o is not human_ and o.data.materials and o.data.materials[0].name.startswith("hood")]:
        MODULES["Body"].remove(o); bpy.data.objects.remove(o)   # no head under the helm
    HB = hc - fb["fwd"] * (RF * 1.05 + 0.02)   # the back of the helm, where the hoses go in
    # ---- the back plate, the canisters, the needles, the hoses ----
    module("Back")
    BK = surf(NECK.lerp(HIPS, 0.3) + BN * 0.5, -BN) or NECK.lerp(HIPS, 0.3) + BN * 0.12
    PK = BK + BN * 0.035
    pk = box(tuple(PK), (0.17, 0.05, 0.2), "bronze"); pk.rotation_mode = 'QUATERNION'; pk.rotation_quaternion = Matrix((XX, BN, TU)).transposed().to_quaternion()
    PB = (surf(PK - TU * 0.08 + BN * 0.3, -BN) or PK - TU * 0.08) + BN * 0.012   # a torn seat-colour cloth pinned on the back under the back plate, lying over the hunched back (it faces up: read from above)
    cv = []   # laid on the back, not hung: each row cast onto the body down the torso (a hung cloth stood off the hunched back)
    for j in range(6):
        for i in range(5):
            q_ = PB + XX * (0.085 - 0.0425 * i) * (1 - 0.15 * j / 5) - TU * (0.24 * j / 5 + (rnd.uniform(0.0, 0.05) if j == 5 else 0.0))
            cv.append(tuple(surf(q_ + BN * 0.3, -BN, 0.012) or q_))   # 0.012 off the back
    me = bpy.data.meshes.new("backcloth"); me.from_pydata(cv, [], [(j * 5 + i, (j + 1) * 5 + i, (j + 1) * 5 + i + 1, j * 5 + i + 1) for j in range(5) for i in range(4)])   # facing out
    bc = bpy.data.objects.new("backcloth", me); scn.collection.objects.link(bc); bc.modifiers.new("sol", "SOLIDIFY").thickness = 0.008; add(bc, "accentcloth")   # grown in toward the back
    CAN, NEEDLES = [], []
    for sx in (-1, 1):   # two canisters raked up and back over the shoulders
        c0 = PK + BN * 0.045 + XX * (0.055 * sx) + TU * 0.03; cd = (TU * 0.75 + BN * 0.5 + XX * (0.12 * sx)).normalized()
        bar(c0, c0 + cd * 0.15, 0.03, "vial", sides=8); CAN.append((c0, cd))
        h0 = c0 + cd * 0.02 - BN * 0.03; h3 = hc - fb["fwd"] * (RF * 0.9) - fb["up"] * 0.09 + fb["ax"] * (0.045 * sx)
        hose([h0, h0 + TU * 0.06 + BN * 0.03, h3 - fb["up"] * 0.04 + BN * 0.03, h3], 0.013, "rubber", sides=5)   # up into the helm's back
    for sx in (-1, 0, 1):   # three long needles raked back
        b0 = PK + BN * 0.03 + XX * (0.03 * sx) + TU * 0.06; nd = (TU * 0.55 + BN * 0.65 + XX * (0.45 * sx)).normalized(); L_ = 0.36 if sx else 0.42
        bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.009, radius2=0.0015, depth=L_, location=tuple(b0 + nd * (L_ / 2)), rotation=nd.to_track_quat('Z', 'Y').to_euler())
        add(bpy.context.object, "needle"); NEEDLES.append((b0, nd, L_))
    # ---- the claws: four long blades on each hand, three on each foot ----
    module("Weapon")
    CLAWS = []
    for s in ("L", "R"):
        fc, fd = FISTS[s]; side = fd.cross(Vector((0, 0, 1))).normalized()
        for k in range(4):
            cd = (fd * 0.55 + Vector((0, -0.25, -0.8)) + side * (0.35 * (k - 1.5) / 1.5)).normalized(); b0 = fc + fd * 0.035 + side * (0.014 * (k - 1.5))
            bpy.ops.mesh.primitive_cone_add(vertices=3, radius1=0.009, radius2=0.0, depth=0.17, location=tuple(b0 + cd * 0.085), rotation=cd.to_track_quat('Z', 'Y').to_euler())
            add(bpy.context.object, "blade"); CLAWS.append((b0, cd))
    for s, sx in (("L", 1), ("R", -1)):
        fj = JOINTS[f"foot.{s}"]
        sole = min(v.co.z for v in human_.data.vertices if (v.co.xy - fj.xy).length < 0.2 and v.co.z < fj.z)
        front_ = min(v.co.y for v in human_.data.vertices if (v.co.xy - fj.xy).length < 0.2 and v.co.z < sole + 0.05)
        toe = Vector((fj.x + 0.01 * sx, front_ + 0.012, sole + 0.011))
        for k in range(3):
            cd = Vector((0.25 * (k - 1), -1, 0.0)).normalized(); b0 = toe + Vector((0.022 * (k - 1), 0, 0))
            bpy.ops.mesh.primitive_cone_add(vertices=3, radius1=0.01, radius2=0.0, depth=0.06, location=tuple(b0 + cd * 0.026), rotation=cd.to_track_quat('Z', 'Y').to_euler())
            add(bpy.context.object, "claw"); CLAWS.append((b0, cd))
    module("Body")
    AJ = {s: (JOINTS[f"upperarm01.{s}"], JOINTS[f"lowerarm01.{s}"], FISTS[s][0]) for s in ("L", "R")}
    def warp(name, p):   # after painting: the arms drawn out long, the hand claws and the pauldrons with them
        if name not in ("Body", "Chest", "Weapon"): return p
        q0 = p
        if name == "Weapon":   # a claw moves whole, by its base's stretch
            for b0, cd in CLAWS[:8]:
                if segd(p, b0, b0 + cd * 0.17)[0] < 0.03: q0 = b0; break
            else: return p   # the feet's claws stay
        s, al, ad = psx_arm(q0)
        if ad > 0.16 or al <= 0.0: return p
        j0, j1, j2 = AJ[s]
        q = p + (j1 - j0).normalized() * (0.03 * min(al, 1.0)) + (j2 - j1).normalized() * (0.08 * min(max(al - 1.0, 0.0), 1.0))
        return Vector((q.x, q.y, max(q.z, GROUND + 0.001)))
    WARP = warp

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(skin="1c2630", skind="10161c", skinl="2c3844", vein="2e343c", bronze="40280f", bronzed="221407",
                    bronzel="62401c", verd="3a5c4a", legging="2a2826", leggingd="1a1918", leggingl="3c3a36", mailc="4a4a4c", maill="7a7a76",
                    acid="8fbf3a", acidl="c4e86a", lens="c0302a", lensl="ff6a40", rubber="2a2622", steel="55555a", steell="8a8a86", claw="2a2420")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def bronze(n, ao, p, k_=0.55):   # old bronze: verdigris in the hollows and runs, worn bright on the edges, dark grime
        if _nz.noise(Vector((p.x * 14, p.y * 14, p.z * 4)) + Vector((4, 1, 7))) > k_ + 0.05: return lit(C["verd"], n, ao, p=p)
        if _nz.noise(Vector((p.x * 70, p.y * 70, p.z * 7)) + Vector((2, 8, 3))) > 0.5: return lit(C["bronzed"], n, ao, p=p)   # grime run down it
        s_ = n.dot(PSX_LIGHT)
        return lit(C["bronzel"] if s_ > 0.6 else (C["bronze"] if s_ > -0.2 else C["bronzed"]), n, ao, metal=True, p=p)
    def blood(p, k=0.0):   # blood run down in streaks
        if _nz.noise(Vector((p.x * 24, p.y * 24, p.z * 5)) + Vector((6, 2, 8))) > 0.52 - k: return C["blood"] if _nz.noise(p * 70) > 0 else C["bloodd"]
        return None
    def rim(fr_list, p, wide=110):   # a curved plate's edge, straps, rivets ("ink" / "edge" / "rivet" / None)
        for fr_ in fr_list:
            t, a = fr_(p)
            if -0.05 < t < 1.05 and abs(a) < wide + 14:
                if t > 0.92 or t < 0.04 or abs(a) > wide - 6: return "ink" if t > 0.97 or t < 0.015 or abs(a) > wide + 2 else "edge"
                if abs(t - 0.5) < 0.05 and (a / 30) % 1.0 < 0.3: return "rivet"
                return None
        return None
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        if base in ("skin", "cuirass"):
            sd_, al, ad = psx_arm(p)
            if base == "skin" or (ad < 0.07 and al > 0.22):   # bare grey skin: arms, hands, feet; blood up to the elbows
                fd_ = min((p - FISTS[s][0]).length for s in FISTS)
                if z < 0.08 + GROUND and _nz.noise(p * 40) > -0.2: return lit(C["mud"], n, ao, p=p)
                if fd_ < 0.11 or (al > 1.25 and blood(p, 0.45 * min(1.0, (al - 1.25) / 0.6)) is not None):   # wet to the wrist, run up the forearm in streaks
                    return C["blood"] if _nz.noise(p * 60) > -0.1 else C["bloodd"]
                if _nz.noise(Vector((x * 30, y * 30, z * 70))) > 0.5: return C["vein"]
                return lit(C["skinl"] if s_ > 0.6 else (C["skin"] if s_ > -0.1 else C["skind"]), n, ao, grime=0.25, p=p)
            q = p - HIPS; t_ = q.dot(TU); bk = q.dot(BN)   # the cuirass, painted on: lames over the belly and the back, a ridged breastplate
            if t_ < 0.36 or bk > 0.02:   # lames: a dark seam, a bright rolled edge under it, a row of rivets
                band = (t_ * 26) % 1.0
                if band < 0.1: return C["ink"]
                if band < 0.2: return lit(C["bronzel"], n, ao, metal=True, p=p)
                if band > 0.84 and (x * 34 + 0.5) % 1.0 < 0.3: return C["metall"]
            else:
                if abs(x) < 0.007: return lit(C["bronzel"], n, ao, metal=True, p=p)   # the ridge
                if abs(x) < 0.012: return C["ink"]
                if abs(t_ - 0.385) < 0.012 and (x * 34) % 1.0 < 0.3: return C["metall"]
            b_ = blood(p, -0.12)
            return b_ if b_ is not None else bronze(n, ao, p, 0.58)
        if base == "legging":   # dark wrapped cloth, the wraps' edges
            if ((z * 40 + x * 6) % 1.0) < 0.14: return C["leggingd"]
            if z < 0.15 + GROUND and _nz.noise(p * 40) > 0.0: return lit(C["mud"], n, ao, p=p)
            return lit(C["leggingl"] if s_ > 0.6 else C["legging"], n, ao, grime=0.3, p=p)
        if base == "helm":   # bronze: riveted seams up from the rim, a ridge over the crown, a blank face, the grille's dark mouth
            q = p - hc; a, u, f = q.dot(fb["ax"]), q.dot(fb["up"]), q.dot(fb["fwd"])
            if f > 0.0:
                if abs(a) < 0.05 and -0.12 < u < -0.03: return C["ink"]   # behind the grille
                if u < -0.03:
                    b_ = blood(p, 0.2)
                    if b_ is not None: return b_
            if abs(a) < 0.008 and u > 0.04: return lit(C["bronzel"], n, ao, metal=True, p=p)   # the ridge
            th = (math.atan2(a, f) * 8 / (2 * math.pi)) % 1.0
            if f < 0.02 and min(th, 1 - th) < 0.03: return C["ink"]   # seams round the sides and back
            if f < 0.02 and min(th, 1 - th) < 0.07 and (u * 40) % 1.0 < 0.3: return C["metall"]   # their rivets
            if abs(u + 0.12) < 0.012: return C["metall"] if (math.atan2(a, f) * 14 / (2 * math.pi)) % 1.0 < 0.25 else lit(C["bronzed"], n, ao, p=p)   # the rim's band
            return bronze(n, ao, p, 0.6)
        if base == "grille":   # dark iron bars, worn bright
            return lit(C["metall"] if s_ > 0.4 else C["metal"], n, ao, metal=True, p=p)
        if base == "bronze":   # pauldrons, bosses, greaves, the back plate
            if any((p - b_).length < 0.032 for b_ in BOSS):   # a boss: a bright rim, a dark centre
                d_ = min((p - b_).length for b_ in BOSS)
                return C["ink"] if d_ < 0.007 else (lit(C["bronzel"], n, ao, metal=True, p=p) if d_ > 0.021 else bronze(n, ao, p, 0.7))
            dc, dp = min(DOMES, key=lambda d: (p - d[0]).length); q = p - dc
            if q.length < 0.2 and n.dot(q.normalized()) > 0.2:   # a shoulder cap: a rolled rim round its edge, a ring of rivets
                th = math.degrees(q.angle(dp)) if q.length > 1e-6 else 0.0
                e1 = dp.cross(Vector((0, 1, 0))).normalized(); ph = math.atan2(q.dot(dp.cross(e1)), q.dot(e1))
                r_ = ("ink" if th > 74 else "edge") if th > 69 else ("rivet" if abs(th - 56) < 2.5 and (ph * 12 / (2 * math.pi)) % 1.0 < 0.25 else None)
                if r_ is None and abs(th - 30) < 1.5: r_ = "ink"   # a raised band round the crown
            else: r_ = rim(SHELLS, p, 100)
            if r_ is not None: return C["ink"] if r_ == "ink" else (lit(C["bronzel"], n, ao, metal=True, p=p) if r_ == "edge" else C["metall"])
            if (p - PK).length < 0.16:   # the back plate: a riveted border
                q = p - PK
                if abs(abs(q.dot(XX)) - 0.075) < 0.006 or abs(abs(q.dot(TU)) - 0.09) < 0.006: return C["metall"] if ((q.dot(XX) + q.dot(TU)) * 40) % 1.0 < 0.35 else C["ink"]
            b_ = blood(p, -0.15)
            return b_ if b_ is not None else bronze(n, ao, p, 0.58)
        if base == "mail":   # mail: hanging rows of rings, dark in the pleats, rust and blood toward the hem
            r0 = z * 38; row = math.floor(r0); c0 = x * 38 + 0.5 * (row % 2)
            fx, fz = c0 % 1.0 - 0.5, r0 % 1.0 - 0.5; d_ = math.hypot(fx, fz)
            pleat = math.sin(x * 75 + (1 if y > 0 else -1)) * (1 if y > 0 else -1)
            if z < 0.62 + GROUND:
                b_ = blood(p, 0.0)
                if b_ is not None: return b_
            if _nz.noise(p * 11 + Vector((4, 1, 8))) > 0.3: return lit(C["bronzed"], n, ao, p=p)   # rust in patches
            if d_ < 0.2 and fz < 0.1: return C["ink"]
            if pleat < -0.55: return lit(C["mailc"].lerp(C["ink"], 0.45), n, ao, metal=True, p=p)   # solid ink here read as slits
            if pleat > 0.5 and fz > 0.05: return lit(C["maill"], n, ao, metal=True, p=p)
            return lit(C["mailc"], n, ao, metal=True, grime=0.2, p=p)
        if base == "vial":   # steel canisters: a glowing window down the side, a glowing cap, dark bands
            c0, cd = min(CAN, key=lambda c: segd(p, c[0], c[0] + c[1] * 0.15)[0]); t = (p - c0).dot(cd) / 0.15
            if t > 0.86: return (*C["acidl"], 1.0)   # glowing (four values)
            if abs(t - 0.1) < 0.04 or abs(t - 0.8) < 0.04: return C["ink"]
            w_ = (p - c0 - cd * (p - c0).dot(cd)).normalized()
            if 0.2 < t < 0.72 and w_.dot(BN) > 0.75: return (*(C["acidl"] if _nz.noise(p * 80) > 0.2 else C["acid"]), 1.0)
            return lit(C["steell"] if s_ > 0.5 else C["steel"], n, ao, metal=True, p=p)
        if base == "needle":   # bright steel, blood near the tip
            b0, nd, L_ = min(NEEDLES, key=lambda c: segd(p, c[0], c[0] + c[1] * c[2])[0])
            if (p - b0).dot(nd) > L_ * 0.75: return C["blood"] if _nz.noise(p * 70) > -0.2 else C["bloodd"]
            return lit(C["steell"] if s_ > 0.3 else C["steel"], n, ao, metal=True, p=p)
        if base == "blade":   # dark steel blades, a bright ground edge, blood thick from the tips
            b0, cd = min(CLAWS, key=lambda c: (p - c[0]).length); t = (p - b0).dot(cd)
            if t > 0.07 and _nz.noise(p * 50) > -0.35: return C["blood"] if _nz.noise(p * 80) > 0 else C["bloodd"]
            return lit(C["steell"] if s_ > 0.4 else C["steel"], n, ao, metal=True, p=p)
        if base == "claw":   # black horn toes, pale at the tips
            return lit(C["bonel"] if s_ > 0.5 else C["claw"], n, ao, p=p)
        if base == "rubber":   # the hoses, ribbed
            return C["ink"] if ((p.x * 0.6 + p.y + p.z * 1.2) * 80) % 1.0 < 0.3 else lit(C["rubber"], n, ao, p=p)
        r = psx_kit(C, base, p, n, ao)
        return r if r is not None else lit(C.get(base, C["cloth"]), n, ao, p=p)
    PAINT = paint

def chorister():
    # Chorister (2026-11-17, Heretic elite, class B, 32 mm): on the owner's references (a headless cantor in a dark cassock,
    # a blood sigil rising from the neck, a severed head held out), the mood only; the sigil, the kit and the pose are this
    # project's own, not a copy of any miniature or artwork. Painted PSX look. Headless: the neck a raw stump, and out of it
    # a branching sigil of blood, curling tendrils, faintly lit (Helmet); a long dark cassock to the ground, torn and
    # muddied at the hem (Robe, painted on above the waist); bandaged arms and hands (Body); a short shoulder cape in the
    # seat colour (Accent); an inverted cross on a cord over it (Chest); a rope belt hung with brass discs and a noose
    # (Hip); the left arm held out to the side, a severed head hanging from its fist by the hair, blood running from it
    # (Weapon2); a bloody knife held low in the right (Weapon).
    global BODY_BUDGET, TEX_SIZES, PAINT, TWIST, LOOK
    BODY_BUDGET = 1000; TWIST, LOOK = 6, 0
    TEX_SIZES = {"Body": 1024, "Robe": 1024, "Helmet": 512, "Chest": 512, "Hip": 512, "Weapon": 256, "Weapon2": 512}
    from mathutils import noise as _nz
    import random as _random
    for k_, c_ in (("cassock", "2a2c30"), ("wrap", "b8ab8a"), ("sigil", "a0140c"), ("hair", "2a2018"), ("gore", "6a0c08"), ("trophy", "b49a84"),
                   ("disc", "8a6a2a"), ("rope", "8a7450"), ("blade", "55555a"), ("brasscross", "8a6a2a")):
        M.setdefault(k_, mat(k_, c_, 0.3, 18))   # told apart when painted
    def pose(r):
        legs(r, L=(0.12, -0.12, 10), R=(-0.12, 0.12, 22), heel={"R": 0.03})   # standing, half a step
        human.aim(r, "spine03", P(0.0, -0.05, 1.45))                           # a slight stoop
        human.reach(r, "L", P(0.38, -0.02, 1.3), P(0.6, -0.08, 1.24))          # the left arm held out to the side, the head hanging from it
        human.reach(r, "R", P(-0.24, 0.0, 1.12), P(-0.27, -0.12, 0.93))        # the knife held low
    hands, hp, top = human_body(pose, coat=False, head=None, mitts="wrap", shape="male-young-averagemuscle-minweight", tris=1000,
                                dress={"foot": "cassock", "shin": "cassock", "thigh": "cassock", "torso": "cassock", "hand": "wrap"})
    rnd = _random.Random(1789)
    human_ = bpy.data.objects["human"]
    for v in human_.data.vertices:   # a wool cassock's fullness over the chest and waist, so its skirt starts flush (no ledge)
        sd_, al_, ad_ = psx_arm(v.co)
        if not (ad_ < 0.09 and al_ > 0.1) and 0.85 < v.co.z < NECK.z - 0.04: v.co += v.normal * (0.022 * sstep((v.co.z - 0.85) / 0.12))
    human_.data.update(); bpy.context.view_layer.update()
    toeless_feet("cassock")
    human_.data.update(); bpy.context.view_layer.update()
    for o in [o for o in MODULES["Body"] if o is not human_ and o.data.materials and o.data.materials[0].name.startswith("hood")]:
        MODULES["Body"].remove(o); bpy.data.objects.remove(o)   # no head
    def tube(pts, r0, r1, m, sides=3, sub=2):   # a light tapered tube through pts (Catmull-Rom), its rings carried along it
        import bmesh as _bm
        pts = [Vector(q) for q in pts]; sm = []
        for i in range(len(pts) - 1):
            p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
            for k in range(sub):
                t = k / sub; sm.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t))
        sm.append(pts[-1]); n_ = len(sm); vs = []
        d0 = (sm[1] - sm[0]).normalized(); nn = d0.orthogonal().normalized()
        for i, q in enumerate(sm):
            d = (sm[min(i + 1, n_ - 1)] - sm[max(i - 1, 0)]).normalized(); nn = (nn - d * nn.dot(d)).normalized(); bn = d.cross(nn)
            r = r0 + (r1 - r0) * i / (n_ - 1)
            vs += [tuple(q + (nn * math.cos(2 * math.pi * k / sides) + bn * math.sin(2 * math.pi * k / sides)) * r) for k in range(sides)]
        fs = [(i * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + (k + 1) % sides, (i + 1) * sides + k) for i in range(n_ - 1) for k in range(sides)]
        fs.append(tuple(range((n_ - 1) * sides, n_ * sides)))   # the tip closed
        me = bpy.data.meshes.new("tube"); me.from_pydata(vs, [], fs); me.validate()
        bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
        o = bpy.data.objects.new("tube", me); scn.collection.objects.link(o); return add(o, m)
    def cast(obs, o_, d_, out=0.0):   # the nearest hit on any of obs from o_ along d_, `out` back toward o_
        best = None; d_ = d_.normalized()
        for ob in obs:
            ok, at, *_ = ob.ray_cast(o_, d_)
            if ok and (best is None or (at - o_).length < (best - o_).length): best = at
        return None if best is None else best - d_ * out
    # ---- the cassock, to the ground, and the shoulder cape in the seat colour ----
    module("Robe")
    robe = cloth_cone(0, 0, 0.98, GROUND + 0.03, 0.15, 0.26, "robe", sy=0.84, ragged=0.05, rnd=rnd, tris=240, thick=0.012, rows=10)
    hem = hem_line(robe)
    # the shoulder cape: each vertex cast along a ray toward a point above the neck, so it lies over the shoulders and chest
    # as one smooth sheet (a draped cone either stood off them like a lampshade or crumpled round the neck)
    O_ = NECK + Vector((0, 0, 0.3)); NA, PH, DROP = 18, (12, 24, 36), (0.018, 0.04, 0.045, 0.045, 0.035)
    LIFT = (0.02, 0.008, 0.0)   # sloping down from a collar at the neck (flat, it read as a box)
    rows_ = []
    for ph in PH:   # over the shoulders: the first surface seen from above the neck
        row = []
        for k in range(NA):
            az = 2 * math.pi * k / NA
            d_ = (Vector((math.sin(az), -math.cos(az) * 0.9, 0)) * math.sin(math.radians(ph)) - Vector((0, 0, math.cos(math.radians(ph))))).normalized()
            at_ = cast([human_], O_, d_, 0.012); at_ = at_ if at_ is not None else O_ + d_ * 0.32
            u = Vector((at_.x - NECK.x, at_.y - NECK.y, 0))
            if u.length > 0.2:   # no further out than the shoulder (a ray along the raised arm ran out to the hand)
                top_ = Vector((NECK.x, NECK.y, O_.z)) + u.normalized() * 0.2
                at_ = cast([human_], top_, Vector((0, 0, -1)), -0.012) if cast([human_], top_, Vector((0, 0, -1))) is not None else top_ - Vector((0, 0, 0.3))
            row.append(at_ + Vector((0, 0, LIFT[len(rows_)])))
        rows_.append(row)
    for jd, dz in enumerate(DROP):   # then hanging straight down from the row above, just clear of the chest, back and arms
        row = []
        for k, q0 in enumerate(rows_[-1]):
            az = 2 * math.pi * k / NA
            dz_ = (dz + (rnd.uniform(-0.012, 0.01) if jd == len(DROP) - 1 else 0.0)) * max(0.1, min(1.0, 1.7 * (1 - max(0.0, math.sin(az)))))   # short over the raised left arm: it ends on the shoulder
            q = q0 - Vector((0, 0, dz_))
            ax_ = Vector((NECK.x, NECK.y, q.z)); u = Vector((q.x - NECK.x, q.y - NECK.y, 0)); r_ = u.length; u.normalize()
            h_ = cast([human_], ax_ + u * 0.6, -u)   # clear of the torso and the hanging right arm (not a limb far out)
            if h_ is not None and (h_ - ax_).length < 0.27: r_ = max(r_, (h_ - ax_).length + 0.012)
            row.append(ax_ + u * (r_ + (0.008 if jd == 0 else 0.0)))   # the first row a little out: a rounded shoulder edge
        rows_.append(row)
    cv_ = [tuple(q) for row in rows_ for q in row]; PH = rows_
    me = bpy.data.meshes.new("cape"); me.from_pydata(cv_, [], [(j * NA + k, (j + 1) * NA + k, (j + 1) * NA + (k + 1) % NA, j * NA + (k + 1) % NA) for j in range(len(PH) - 1) for k in range(NA)])
    import bmesh as _bm2
    bm = _bm2.new(); bm.from_mesh(me); _bm2.ops.recalc_face_normals(bm, faces=bm.faces)
    if bm.faces[0].normal.dot(bm.faces[0].calc_center_median() - NECK) < 0: _bm2.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    for p_ in me.polygons: p_.use_smooth = True
    cape = bpy.data.objects.new("cape", me); scn.collection.objects.link(cape); cape.modifiers.new("sol", "SOLIDIFY").thickness = 0.008; add(cape, "accentcloth")   # grown in toward the body
    # ---- the inverted cross on its cord, over the cape (Chest) ----
    module("Chest")
    CR = cast([cape, human_], Vector((0, -0.8, NECK.z - 0.09)), Vector((0, 1, 0)), 0.014) or Vector((0, -0.14, NECK.z - 0.09))   # wholly on the cape, above its hem
    CRU, CRD = CR + Vector((0, 0, 0.045)), CR - Vector((0, 0.004, 0.06))   # the long arm up, the cross-bar low: inverted
    bar(CRU, CRD, 0.009, "brasscross", sides=4); CRX = CR - Vector((0, 0.002, 0.035))
    bar(CRX - Vector((0.032, 0, 0)), CRX + Vector((0.032, 0, 0)), 0.009, "brasscross", sides=4)
    CORD = []
    for sx in (-1, 1):   # its cord, from round the neck down over the cape
        c0 = cast([cape, human_], Vector((0.05 * sx, -0.6, NECK.z + 0.005)), Vector((0, 1, 0)), 0.006) or NECK + Vector((0.05 * sx, -0.06, 0))
        cm = cast([cape, human_], Vector((0.03 * sx, -0.6, (c0.z + CRU.z) / 2)), Vector((0, 1, 0)), 0.006) or (c0 + CRU) / 2
        pts = [c0, cm, CRU + Vector((0.004 * sx, 0, 0.004))]; CORD.append(pts); tube(pts, 0.004, 0.004, "rope", sides=3, sub=2)
    # ---- the rope belt, the discs, the noose (Hip): laid on the cassock ----
    module("Hip")
    BZ = 0.95; BELT = []
    for k in range(17):
        a = 2 * math.pi * k / 16; u = Vector((math.sin(a), -math.cos(a), 0))
        BELT.append(cast([robe], Vector((0, 0, BZ)) + u * 0.6, -u, 0.01) or Vector((0, 0, BZ)) + u * 0.2)
    tube(BELT, 0.011, 0.011, "rope", sides=4, sub=1)
    DISCS = []
    for a_ in (-62, -30, 18, 44, 70):   # brass discs hung on the belt, round the front and sides
        a = math.radians(a_); u = Vector((math.sin(a), -math.cos(a), 0))
        at_ = cast([robe], Vector((0, 0, BZ - 0.035)) + u * 0.6, -u, 0.012) or Vector((0, 0, BZ - 0.035)) + u * 0.2
        bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.024, depth=0.008, location=tuple(at_))
        o_ = bpy.context.object; o_.rotation_mode = 'QUATERNION'; o_.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(u); add(o_, "disc")
        DISCS.append((at_, u))
    NOOSE = []   # the noose: a rope down the cassock's front from the belt, its loop at the bottom
    for z_ in (BZ - 0.01, BZ - 0.09, BZ - 0.17, BZ - 0.24):
        u = Vector((0.12, -1, 0)).normalized()
        NOOSE.append(cast([robe], Vector((0, 0, z_)) + u * 0.6, -u, 0.012) or Vector((0.02, -0.2, z_)))
    tube(NOOSE, 0.008, 0.008, "rope", sides=3, sub=2)
    NL = NOOSE[-1] - Vector((0, 0, 0.04)); un = (NOOSE[-1] - Vector((0, 0, NOOSE[-1].z))).normalized()
    bpy.ops.mesh.primitive_torus_add(major_radius=0.038, minor_radius=0.007, major_segments=8, minor_segments=3, location=tuple(NL))
    o_ = bpy.context.object; o_.rotation_mode = 'QUATERNION'; o_.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(un); add(o_, "rope")
    for k in range(3):   # the hangman's coils above the loop
        bpy.ops.mesh.primitive_torus_add(major_radius=0.012, minor_radius=0.005, major_segments=6, minor_segments=3, location=tuple(NOOSE[-1] + Vector((0, 0, 0.006 + 0.012 * k))))
        add(bpy.context.object, "rope")
    for o_ in [o for o in MODULES["Hip"]]:   # the noose's loop and coils lie on the cassock, not inside its flare
        o_.location += un * 0.004
    # ---- the sigil: branching tendrils of blood out of the neck (Helmet) ----
    module("Helmet")
    U, X, B = Vector((0, 0, 1)), Vector((1, 0, 0)), Vector((0, 1, 0))
    S0 = NECK + HEAD_AXIS * 0.035
    def S(x, b, u): return S0 + X * x + B * b + U * u
    STRANDS = [   # (points, radius at the root, at the tip): the stem, two arms, a low bar, a curl behind
        ([S(0, 0, -0.01), S(0.005, 0, 0.1), S(-0.008, 0, 0.2), S(0, 0, 0.29), S(0.03, 0, 0.33), S(0.055, 0, 0.31), S(0.05, 0, 0.28)], 0.02, 0.007),
        ([S(0, 0, 0.09), S(0.07, 0, 0.12), S(0.12, 0, 0.17), S(0.125, 0, 0.24), S(0.095, 0, 0.27), S(0.08, 0, 0.25)], 0.015, 0.006),
        ([S(0, 0, 0.14), S(-0.07, 0, 0.145), S(-0.11, 0, 0.1), S(-0.135, 0, 0.13), S(-0.13, 0, 0.21), S(-0.105, 0, 0.23)], 0.015, 0.006),
        ([S(-0.06, 0, 0.045), S(0, 0, 0.05), S(0.065, 0, 0.042), S(0.075, 0, 0.012)], 0.012, 0.006),
        ([S(0, 0, 0.18), S(0, 0.05, 0.21), S(0.01, 0.075, 0.26), S(-0.01, 0.06, 0.29)], 0.013, 0.005),
    ]
    SIG = []
    for pts, r0, r1 in STRANDS:
        n_ = len(pts); tube(pts, r0, r1, "sigil", sides=4, sub=2); SIG += [(pts[k], pts[k + 1]) for k in range(n_ - 1)]
    RG = S(-0.06, 0, 0.27)   # a small ring at the right arm's tip
    bpy.ops.mesh.primitive_torus_add(major_radius=0.022, minor_radius=0.006, major_segments=8, minor_segments=3, location=tuple(RG), rotation=(math.pi / 2, 0, 0))
    add(bpy.context.object, "sigil"); SIG.append((RG, RG))
    # ---- the severed head, hanging from the left fist by its hair (Weapon2) ----
    module("Weapon2")
    fl, fdl = FISTS["L"]; HC = fl - Vector((0, 0, 0.17))
    sphere(tuple(HC), 0.066, "trophy", scale=(0.92, 1.0, 1.22), seg=8, rings=6)
    HAIR = []
    for k in range(5):   # the hair, gathered in the fist, down to the crown
        a = 2 * math.pi * k / 5; o2 = Vector((math.cos(a) * 0.045, math.sin(a) * 0.045, 0))
        pts = [fl + o2 * 0.2, fl - Vector((0, 0, 0.05)) + o2 * 0.6, HC + Vector((0, 0, 0.07)) + o2 * 0.85]; HAIR.append(pts)
        tube(pts, 0.01, 0.016, "hair", sides=3, sub=2)
    DRIP = []
    for k, (dx, dy, L_) in enumerate(((0.01, -0.01, 0.12), (-0.02, 0.01, 0.07))):   # blood running from its neck
        d0 = HC + Vector((dx, dy, -0.075)); pts = [d0, d0 - Vector((0, 0, L_ * 0.5)), d0 - Vector((0, 0, L_))]; DRIP.append(pts)
        tube(pts, 0.014, 0.005, "gore", sides=3, sub=2)
    # ---- the knife, held low in the right fist (Weapon) ----
    module("Weapon")
    fr, fdr = FISTS["R"]; kd = (fdr * 0.35 + Vector((0, -0.45, -0.8))).normalized(); ks = kd.cross(Vector((0, 0, 1))).normalized(); kw = ks.cross(kd).normalized()
    bar(fr - kd * 0.05, fr + kd * 0.035, 0.011, "wood", sides=5)
    KB0 = fr + kd * 0.035
    kb = box(tuple(KB0 + kd * 0.075), (0.006, 0.026, 0.15), "blade"); kb.rotation_mode = 'QUATERNION'; kb.rotation_quaternion = Matrix((ks, kw, kd)).transposed().to_quaternion()
    bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.018, radius2=0.0, depth=0.05, location=tuple(KB0 + kd * 0.175), rotation=kd.to_track_quat('Z', 'Y').to_euler())
    o_ = bpy.context.object; o_.scale = (0.35, 1.0, 1.0); add(o_, "blade")
    module("Body")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(cassock="1c1d22", cassockd="0e0f12", cassockl="2e3038", wrap="a89a78", wrapd="6e624a", wrapl="cbbd98",
                    sigil="8a100a", sigill="e0281c", stump="5a1410", trophy="a08a72", trophyd="6a5646", hair="20180f", hairl="3a2c1c",
                    disc="7a5c22", discl="b08a3a", rope="7a6646", roped="4a3c26", blade="55555a", bladel="9a9a96")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def blood(p, k=0.0):   # blood run down in streaks
        if _nz.noise(Vector((p.x * 24, p.y * 24, p.z * 5)) + Vector((3, 6, 2))) > 0.52 - k: return C["blood"] if _nz.noise(p * 70) > 0 else C["bloodd"]
        return None
    def cloth(c, cd, cl, n, ao, p, s_):   # dark wool: weave, worn holes, grime
        if (int(p.x * 200) + int(p.z * 200)) % 2 == 0 and _nz.noise(p * 90) > 0.3: return lit(cd, n, ao, p=p)
        if _nz.noise(p * 14 + Vector((4, 4, 4))) > 0.62: return C["ink"]   # a moth-eaten hole
        return lit(cl if s_ > 0.62 else (c if s_ > -0.1 else cd), n, ao, p=p)
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        if base in ("cassock", "wrap"):
            sd_, al, ad = psx_arm(p)
            if base == "wrap" or (ad < 0.075 and al > 0.12):   # bandages wound round the arms and hands: diagonal wraps, dirt, blood at the hands
                fd_ = min((p - FISTS[s][0]).length for s in FISTS)
                if fd_ < 0.09:
                    b_ = blood(p, 0.3)
                    if b_ is not None: return b_
                t_ = (al * 7.0 + (p - JOINTS[f"upperarm01.{sd_}"]).dot(Vector((0, 1, 0))) * 6.0) % 1.0
                if t_ < 0.12: return lit(C["wrapd"], n, ao, p=p)
                if _nz.noise(p * 25) > 0.45: return lit(C["wrapd"].lerp(C["mud"], 0.5), n, ao, p=p)
                return lit(C["wrapl"] if s_ > 0.6 else C["wrap"], n, ao, grime=0.2, p=p)
            if z > NECK.z - 0.035 and (p - NECK).length < 0.09 and n.z > 0.2:   # the stump: raw, wet
                return C["stump"] if _nz.noise(p * 60) > -0.2 else C["bloodd"]
            b_ = blood(p, 0.1 if (z > NECK.z - 0.25 and y < 0) else -0.15)   # blood run down the front from the neck
            return b_ if b_ is not None else cloth(C["cassock"], C["cassockd"], C["cassockl"], n, ao, p, s_)
        if base == "robe":   # the cassock's skirt: long folds, blood thickening to the ragged hem, mud caked along it (psx_robe)
            return psx_robe(C, "cassock", p, n, ao, hem, blood=0.3)
        if base == "sigil":   # blood, wet and dark, lit from within along its middle (four values: glowing)
            if _nz.noise(p * 70) > -0.15 and s_ > -0.4: return (*(C["sigill"] if _nz.noise(p * 120) > 0.2 else C["sigil"]), 1.0)
            return C["bloodd"]
        if base in ("trophy",):   # the head: grey-yellow skin, the eyes sunk dark, the mouth open in a scream, blood from the neck
            q = p - HC; fw = -q.y
            if fw > 0.04:
                for ex in (-0.028, 0.028):
                    if math.hypot(q.x - ex, q.z - 0.02) < 0.016: return C["ink"]
                if abs(q.x) < 0.02 and -0.065 < q.z < -0.02: return C["ink"] if abs(q.x) < 0.014 and -0.06 < q.z < -0.026 else C["bloodd"]
            if q.z < -0.05:
                b_ = blood(p, 0.35)
                if b_ is not None: return b_
            return lit(C["trophy"] if s_ > -0.1 else C["trophyd"], n, ao, grime=0.3, p=p)
        if base == "hair":
            return lit(C["hairl"] if _nz.noise(Vector((x * 120, y * 120, z * 20))) > 0.2 else C["hair"], n, ao, p=p)
        if base == "gore":
            return C["blood"] if _nz.noise(p * 80) > -0.2 else C["bloodd"]
        if base in ("disc", "brasscross"):   # tarnished brass: a dark ring and a cut mark on each disc, verdigris
            if base == "disc":
                c0, u = min(DISCS, key=lambda d: (p - d[0]).length); q = p - c0
                if n.dot(u) > 0.6:
                    r_ = (q - u * q.dot(u)).length
                    if 0.016 < r_ < 0.019: return C["ink"]
                    w_ = u.cross(Vector((0, 0, 1))).normalized()
                    if r_ < 0.013 and (abs(q.dot(w_)) < 0.0025 or abs(q.z + 0.004) < 0.0025): return C["ink"]   # a cross cut in it
            if _nz.noise(p * 40) > 0.5: return lit(C["verd"] if "verd" in C else C["discl"], n, ao, p=p)
            return lit(C["discl"] if s_ > 0.55 else C["disc"], n, ao, metal=True, p=p)
        if base == "rope":   # hemp: a twist down it
            return lit(C["roped"], n, ao, p=p) if ((x * 0.7 + y * 0.7 + z) * 140) % 1.0 < 0.3 else lit(C["rope"], n, ao, grime=0.3, p=p)
        if base == "blade":   # a steel blade, a bright edge, blood thick on it
            if _nz.noise(p * 45) > -0.25: return C["blood"] if _nz.noise(p * 80) > 0 else C["bloodd"]
            return lit(C["bladel"] if s_ > 0.3 else C["blade"], n, ao, metal=True, p=p)
        r = psx_kit(C, base, p, n, ao)
        return r if r is not None else lit(C.get(base, C["cloth"]), n, ao, p=p)
    PAINT = paint

def _tube(pts, r0, r1, m, sides=3, sub=2):   # a light tapered tube through pts (Catmull-Rom), its tip closed (as the Chorister's)
    import bmesh as _bm
    pts = [Vector(q) for q in pts]; sm = []
    for i in range(len(pts) - 1):
        p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
        for k in range(sub):
            t = k / sub; sm.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t))
    sm.append(pts[-1]); n_ = len(sm); vs = []
    d0 = (sm[1] - sm[0]).normalized(); nn = d0.orthogonal().normalized()
    for i, q in enumerate(sm):
        d = (sm[min(i + 1, n_ - 1)] - sm[max(i - 1, 0)]).normalized(); nn = (nn - d * nn.dot(d)).normalized(); bn = d.cross(nn)
        r = r0 + (r1 - r0) * i / (n_ - 1)
        vs += [tuple(q + (nn * math.cos(2 * math.pi * k / sides) + bn * math.sin(2 * math.pi * k / sides)) * r) for k in range(sides)]
    fs = [(i * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + (k + 1) % sides, (i + 1) * sides + k) for i in range(n_ - 1) for k in range(sides)]
    fs.append(tuple(range((n_ - 1) * sides, n_ * sides)))
    me = bpy.data.meshes.new("tube"); me.from_pydata(vs, [], fs); me.validate()
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("tube", me); scn.collection.objects.link(o); return add(o, m)
def _cast(obs, o_, d_, out=0.0):   # the nearest hit on any of obs from o_ along d_, `out` back toward o_
    best = None; d_ = d_.normalized()
    for ob in obs:
        ok, at, *_ = ob.ray_cast(o_, d_)
        if ok and (best is None or (at - o_).length < (best - o_).length): best = at
    return None if best is None else best - d_ * out
def _cone(a, b, r1, r2, m, sides=8):   # a tapered cone from a (radius r1) to b (radius r2)
    a, b = Vector(a), Vector(b); v = b - a
    bpy.ops.mesh.primitive_cone_add(vertices=sides, radius1=r1, radius2=r2, depth=v.length, location=tuple((a + b) / 2))
    o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(v); return add(o, m)

def bombard_witch():
    # Bombard Witch (2026-12-16, Heretic elite, class B, 32 mm; ARTIFICIAL, Levitate, Infernal Bombs). On the owner's
    # references (a levitating figure in black, a tall horned helm, a pleated ruff, an etched cuirass, a long cape with a
    # cartridge strap, an aerial bomb floating over a raised hand), as cues only: the helm's swept horns, the patterns and
    # the pose are this project's own, and the bomb carries plain stencilled bands, no setting mark. Painted PSX look. No
    # head: an enclosed etched helm with two tall horns sweeping up and back (Helmet); a pleated ruff at the neck (Helmet);
    # an etched dark cuirass to a point at the waist, black sleeves (Body); a long black dress with a silver-etched hem,
    # floating clear of the ground on smoke (Robe); a long black cape open at the front, torn at its edge (Coat); a
    # seat-colour strap down the front with brass cartridges (Accent, Chest); an aerial bomb nose down over the raised right
    # fist, held up on a twist of fire (Weapon).
    global BODY_BUDGET, TEX_SIZES, PAINT, TWIST, LOOK
    BODY_BUDGET = 1000; TWIST, LOOK = -8, 6
    TEX_SIZES = {"Body": 1024, "Robe": 1024, "Coat": 1024, "Helmet": 512, "Chest": 256, "Weapon": 512}
    from mathutils import noise as _nz
    import random as _random
    import bmesh as _bm
    for k_, c_ in (("dress", "1e1c22"), ("witchplate", "2e2c2a"), ("sleeve", "18171a"), ("glove", "18171a"), ("cape", "1a191c"), ("helm", "2e2c2a"),
                   ("ruff", "2a2826"), ("bombw", "3a3c34"), ("fin", "3a3c34"), ("fire", "e08030"), ("smoke", "5a5a56"), ("cart", "8a6a2a")):
        M.setdefault(k_, mat(k_, c_, 0.3, 18))   # told apart when painted
    def pose(r):
        legs(r, L=(0.05, -0.04, 4), R=(-0.05, 0.05, 8), heel={"L": 0.04, "R": 0.05})      # feet together, toes down: hanging in the air
        human.aim(r, "spine03", P(0.0, 0.0, 1.47))                                        # upright, still
        human.reach(r, "R", P(-0.3, -0.06, 1.5), P(-0.27, -0.2, 1.76))                    # the right fist raised, the bomb over it
        human.reach(r, "L", P(0.24, -0.04, 1.16), P(0.32, -0.18, 1.0))                    # the left held out low, open to the side
    hands, hp, top = human_body(pose, coat=False, head=None, mitts="glove", shape="female-young-averagemuscle-minweight", tris=1000,
                                dress={"foot": "dress", "shin": "dress", "thigh": "dress", "torso": "witchplate", "hand": "glove"})
    rnd = _random.Random(1871)
    human_ = bpy.data.objects["human"]
    toeless_feet("dress")
    human_.data.update(); bpy.context.view_layer.update()
    fb = FACE_BOX; FM, FX, FU, FF = fb["mid"], fb["ax"], fb["up"], fb["fwd"]
    # ---- the dress, floating clear of the ground, and the smoke under it (Robe) ----
    module("Robe")
    robe = cloth_cone(0, 0.0, 0.98, GROUND + 0.14, 0.15, 0.24, "robe", sy=0.84, ragged=0.06, rnd=rnd, tris=260, thick=0.012, rows=10)
    hem = hem_line(robe)
    for k in range(9):   # a bank of smoke under the hem down to the ground, hiding the feet: she floats on it
        a = 2 * math.pi * k / 9 + rnd.uniform(-0.2, 0.2); rr = rnd.uniform(0.1, 0.16)
        c_ = Vector((math.sin(a) * rr, -math.cos(a) * rr * 0.85, GROUND + rnd.uniform(0.05, 0.08)))
        sphere(tuple(c_), rnd.uniform(0.07, 0.09), "smoke", scale=(1.0, 1.0, 0.7), seg=6, rings=4)
    for z_, s_ in ((0.07, 0.12), (0.15, 0.1)):   # and its heart, up into the skirt round the legs
        sphere((0, 0, GROUND + z_), s_, "smoke", scale=(1.0, 0.9, 0.8), seg=6, rings=4)
    hb_ = bpy.data.objects["human"]   # over each foot's toes, which hang forward: the body's front-most points low down, each side
    for sx in (1, -1):
        lows = [v.co for v in hb_.data.vertices if v.co.z < GROUND + 0.08 and v.co.x * sx > 0]
        if lows:
            toe = min(lows, key=lambda q: q.y)
            sphere((toe.x, toe.y - 0.015, GROUND + 0.05), 0.085, "smoke", scale=(1.0, 1.0, 0.75), seg=6, rings=4)   # its tip well inside
    for o_ in MODULES["Robe"]:
        if o_.data.materials[0].name.startswith("smoke"):   # resting on the ground, no lower
            lo = min((o_.matrix_world @ v.co).z for v in o_.data.vertices)
            o_.location.z += GROUND - lo
    # ---- the helm, its horns and the ruff (Helmet) ----
    module("Helmet")
    HC = FM - FF * 0.02; HC.z = NECK.z + 0.045 + 0.105   # resting on the ruff: its bottom just into the ruff's top (no neck between them, the owner)
    sphere(tuple(HC), 0.1, "helm", scale=(0.88, 0.95, 1.12), seg=12, rings=8)
    HORNS = []
    for sx in (-1, 1):   # tall horns from the crown, sweeping up, out and back
        r0 = HC + FU * 0.07 + FX * (0.045 * sx) - FF * 0.01
        pts = [r0, r0 + FU * 0.1 + FX * (0.04 * sx) - FF * 0.01, r0 + FU * 0.2 + FX * (0.085 * sx) - FF * 0.035,
               r0 + FU * 0.31 + FX * (0.125 * sx) - FF * 0.075, r0 + FU * 0.4 + FX * (0.15 * sx) - FF * 0.13]
        _tube(pts, 0.042, 0.003, "helm", sides=6, sub=2); HORNS.append(pts)
    RZ = NECK.z + 0.01; N_ = 22   # the ruff: a soft ring round the neck, its outer edge in deep pleats
    bpy.ops.mesh.primitive_torus_add(major_radius=0.07, minor_radius=0.03, major_segments=2 * N_, minor_segments=5, location=(NECK.x, NECK.y, RZ))
    ruff = bpy.context.object
    for v in ruff.data.vertices:
        q = v.co.copy(); a = math.atan2(q.x, -q.y); rr = math.hypot(q.x, q.y); d = rr - 0.07
        if d > 0: d *= 1.0 + 0.55 * math.cos(N_ * a)
        rr = 0.07 + d; v.co = Vector((math.sin(a) * rr, -math.cos(a) * rr, q.z * 1.15))
    ruff.data.update(); add(ruff, "ruff")

    # ---- the cape, open at the front, to the ground (Coat) ----
    module("Coat")
    # laid out by hand, not draped (a draped cape fell flat against the dress): each ring cast onto the shoulders, body and
    # dress from outside, never inside the ring above, then flaring out toward the ground in loose folds; open at the front
    # laid out by hand, not draped (a draped cape fell flat against the dress), as the Chorister's cape: its top rows cast
    # from above the neck onto the shoulders, then hanging down clear of the body and dress, flaring toward the ground in
    # loose folds; open at the front
    NA, RW = 42, 8; O_ = NECK + Vector((0, 0.01, 0.3)); rows_ = []
    angs = [math.radians(72) + (2 * math.pi - 2 * math.radians(72)) * i / NA for i in range(NA + 1)]   # angle 0 is the front: from the left shoulder round the back to the right (wider, its edges lay across the chest)
    AX = Vector((NECK.x, NECK.y + 0.01, 0))
    for jr, (rho, cap) in enumerate(((0.075, 0.012), (0.13, 0.03), (0.19, 0.06))):   # over the shoulders: dropped straight down onto them
        rs, zs = [], []
        for a in angs:
            u = Vector((math.sin(a), -math.cos(a) * 0.9, 0)).normalized(); top_ = AX + u * rho + Vector((0, 0, NECK.z + 0.3))
            at_ = _cast([human_], top_, Vector((0, 0, -1)), 0.012)
            z_ = NECK.z - 0.02 - 0.07 * jr if at_ is None else at_.z
            zs.append(min(z_, NECK.z - cap))   # never up the raised arm or the helm's neck
            rs.append(rho)
        for _ in range(3):   # smoothed round the cape, so no column jumps out of line
            zs = [zs[0]] + [(zs[k - 1] + 2 * zs[k] + zs[k + 1]) / 4 for k in range(1, len(zs) - 1)] + [zs[-1]]
        rows_.append([AX + Vector((math.sin(a), -math.cos(a) * 0.9, 0)).normalized() * r_ + Vector((0, 0, z_)) for a, r_, z_ in zip(angs, rs, zs)])
    Z0 = min(q.z for q in rows_[-1]) - 0.02; CZ1 = GROUND + 0.1; prev = [(q - Vector((NECK.x, NECK.y + 0.01, q.z))).length for q in rows_[-1]]
    for j in range(1, RW + 1):
        t = j / RW; z_ = Z0 + (CZ1 - Z0) * t; pts = []
        for i, a in enumerate(angs):
            u = Vector((math.sin(a), -math.cos(a) * 0.9, 0)).normalized(); ax = Vector((NECK.x, NECK.y + 0.01, z_))
            hit = _cast([human_, robe], ax + u * 0.7, -u, 0.0); r_ = prev[i]
            if hit is not None and (hit - ax).to_2d().length < 0.3: r_ = max(r_, (hit - ax).to_2d().length + 0.016)
            prev[i] = r_
            fl = r_ + 0.2 * t ** 1.6 + 0.045 * t * math.sin(7 * a)   # flaring, in folds
            pts.append(ax + u * fl + Vector((0, 0, rnd.uniform(0.0, 0.07) if j == RW else 0.0)))
        rows_.append(pts)
    RW = len(rows_) - 1
    cv_ = [tuple(q) for row in rows_ for q in row]; W_ = len(angs)
    me = bpy.data.meshes.new("cape"); me.from_pydata(cv_, [], [(j * W_ + i, j * W_ + i + 1, (j + 1) * W_ + i + 1, (j + 1) * W_ + i) for j in range(RW) for i in range(W_ - 1)])
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces)
    f0 = bm.faces[len(bm.faces) // 2]
    if f0.normal.dot(f0.calc_center_median() - Vector((NECK.x, NECK.y, f0.calc_center_median().z))) < 0: _bm.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    for p_ in me.polygons: p_.use_smooth = True
    cape = bpy.data.objects.new("cape", me); scn.collection.objects.link(cape); cape.modifiers.new("sol", "SOLIDIFY").thickness = 0.01; add(cape, "cape"); pleat(cape, 9, 0.012)
    # ---- the strap in the seat colour down the front, its cartridges (Accent, Chest) ----
    module("Body")
    sx_ = 0.06; ST = _cast([human_], Vector((sx_, -0.8, NECK.z - 0.09)), Vector((0, 1, 0)), 0.006) or Vector((sx_, -0.12, NECK.z - 0.09))
    strap = cloth_panel([ST - Vector((0.026, 0, 0)), ST + Vector((0.026, 0, 0))], 0.42, "accent", extra=(robe, ruff), cols=2, rows=10, tris=40, thick=0.006)
    module("Chest")
    CARTS = []
    for k in range(7):   # brass cartridges in loops down the strap
        z_ = ST.z - 0.04 - 0.055 * k
        at_ = _cast([strap], Vector((ST.x, -0.8, z_)), Vector((0, 1, 0)), 0.006)
        if at_ is None: continue
        bar(at_ - Vector((0.018, 0, 0)), at_ + Vector((0.018, 0, 0)), 0.006, "cart", sides=5); CARTS.append(at_)
    # ---- the aerial bomb over the raised fist, on a twist of fire (Weapon) ----
    module("Weapon")
    fr, fdr = FISTS["R"]; up = Vector((0, 0, 1))
    BR = 0.1                                   # a great bomb, near as long as her body
    BN = fr + up * 0.1 + fdr * 0.02           # the nose, just over the fist
    BT = BN + up * 0.5                         # the tail, high
    sphere(tuple(BN + up * BR), BR, "bombw", scale=(1.0, 1.0, 1.0), seg=12, rings=7)
    bar(BN + up * BR, BT - up * 0.06, BR, "bombw", sides=12)
    _cone(BT - up * 0.065, BT + up * 0.03, BR, 0.04, "bombw", sides=12)
    for a_ in (0, 90, 180, 270):   # the tail fins and their box
        a = math.radians(a_ + 45); u = Vector((math.cos(a), math.sin(a), 0))
        box(tuple(BT + up * 0.06 + u * 0.065), (0.09, 0.008, 0.13), "fin", rot=(0, 0, a))
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.085, depth=0.045, location=tuple(BT + up * 0.1), end_fill_type='NOTHING')
    o_ = bpy.context.object; o_.modifiers.new("sol", "SOLIDIFY").thickness = 0.006; add(o_, "fin")
    FIRE = []
    for k in range(3):   # fire twisting up from the fist to the nose
        ph = 2 * math.pi * k / 3; pts = []
        for i in range(6):
            t = i / 5; a = ph + t * 4.0; rr = 0.025 + 0.02 * math.sin(t * math.pi)
            pts.append(fr + fdr * 0.04 + (BN - fr - fdr * 0.04) * t + Vector((math.cos(a) * rr, math.sin(a) * rr, 0.02)))
        _tube(pts, 0.016, 0.004, "fire", sides=4, sub=2); FIRE.append(pts)
    module("Body")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(dress="18171c", dressd="0b0a0e", dressl="2a2830", robe="18171c", robed="0b0a0e", robel="2a2830",
                    cape="2c2a32", caped="17161b", capel="4a4652", plate="2a2826", plated="141312", platel="4a4642", etch="5e5a52", etchl="85807a",
                    sleeve="161519", sleevel="26242a", bombw="3a3c34", bombwd="22231e", bombwl="5a5c52", stencil="a09a82",
                    fire="ff9a30", firel="ffe080", smoke="6a6a66", smoked="54544f", smokel="86867f", cart="7a5c22", cartl="b08a3a")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def etched(p, n, ao, s_, dense=1.0):   # dark blackened steel etched with silver scrollwork
        q = p * 48
        f_ = abs(_nz.noise(q)) < 0.03 * dense or abs(_nz.noise(q * 0.5 + Vector((7, 1, 3)))) < 0.015 * dense
        if f_: return lit(C["etchl"] if s_ > 0.4 else C["etch"], n, ao, metal=True, p=p)
        return lit(C["platel"] if s_ > 0.7 else (C["plate"] if s_ > -0.2 else C["plated"]), n, ao, metal=True, p=p)
    def wool(k, n, ao, p, s_):   # black wool: a fine weave, worn patches, moth holes
        if (int(p.x * 220) + int(p.z * 220)) % 2 == 0 and _nz.noise(p * 90) > 0.3: return lit(C[k + "d"], n, ao, p=p)
        if _nz.noise(p * 16 + Vector((2, 7, 1))) > 0.66: return C["ink"]
        return lit(C[k + "l"] if s_ > 0.6 else (C[k] if s_ > -0.1 else C[k + "d"]), n, ao, p=p)
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        if base == "witchplate":   # the cuirass: etched plate to a point at the waist, its edges rimmed; black sleeves
            sd_, al, ad = psx_arm(p)
            if ad < 0.08 and al > 0.1: return wool("sleeve", n, ao, p, s_) if "sleeved" in C else lit(C["sleevel"] if s_ > 0.55 else C["sleeve"], n, ao, p=p)
            point = 0.98 + 0.06 * max(0.0, 1 - abs(x) / 0.12)   # the plate's lower edge, pointed at the front
            if y < 0 and z < point: return wool("dress", n, ao, p, s_)
            if y < 0 and z < point + 0.008: return lit(C["etchl"], n, ao, metal=True, p=p)
            if y < 0 and abs(x) < 0.005 and z < NECK.z - 0.05: return lit(C["etchl"], n, ao, metal=True, p=p)   # the ridge down the front
            return etched(p, n, ao, s_)
        if base == "glove": return lit(C["sleevel"] if s_ > 0.55 else C["sleeve"], n, ao, p=p)
        if base == "dress": return wool("dress", n, ao, p, s_)
        if base == "robe":   # the skirt: folds, a silver-etched band at the hem and a line down the front
            h = z - hem(p)
            if 0.03 < h < 0.15 and abs(_nz.noise(Vector((math.atan2(x, -y) * 3, 0, z * 40)))) < 0.12: return lit(C["etch"], n, ao, p=p)
            if 0.028 < h < 0.034 or 0.15 < h < 0.156: return lit(C["etch"], n, ao, p=p)
            if y < 0 and abs(x) < 0.006 and h > 0.15: return lit(C["etch"], n, ao, p=p)
            return psx_robe(C, "robe", p, n, ao, hem, blood=0.0)
        if base == "cape":   # the folds painted where they were built, a worn trim along the hem and the open front
            a = math.atan2(x - NECK.x, -(y - (NECK.y + 0.01)) / 0.9); f_ = math.sin(7 * a)
            if z < CZ1 + 0.13:
                if CZ1 + 0.085 < z < CZ1 + 0.1: return lit(C["etch"], n, ao, p=p)
                if z < CZ1 + 0.075 and _nz.noise(p * 30) > 0.25: return lit(C["caped"], n, ao, p=p)
            if abs(abs(a) - math.radians(76)) < 0.035: return lit(C["etch"], n, ao, p=p)
            if f_ > 0.72: return lit(C["capel"], n, ao, p=p)
            if f_ < -0.6: return C["ink"]
            return wool("cape", n, ao, p, s_)
        if base == "helm": return etched(p, n, ao, s_, 1.3)
        if base == "ruff":   # dark linen in tight pleats, the fold lines inked, the rim worn grey
            a = math.atan2(x - NECK.x, -(y - NECK.y)); f_ = (a * N_ / (2 * math.pi)) % 1.0
            if abs(f_ - 0.5) < 0.06: return C["ink"]   # the fold between two pleats
            r_ = math.hypot(x - NECK.x, y - NECK.y)
            return lit(C["etch"] if r_ > 0.1 and s_ > 0.3 else (C["platel"] if f_ < 0.5 else C["plate"]), n, ao, p=p)
        if base == "bombw":   # a cast aerial bomb: olive-grey, chipped, two stencilled bands, a seam
            q = p - BN; h_ = q.dot(up)
            if 0.3 < h_ < 0.32 or 0.34 < h_ < 0.36: return lit(C["stencil"], n, ao, p=p)
            if abs(h_ - BR) < 0.003: return C["ink"]
            if _nz.noise(p * 60) > 0.55: return lit(C["irond"], n, ao, metal=True, p=p)
            return lit(C["bombwl"] if s_ > 0.55 else (C["bombw"] if s_ > -0.2 else C["bombwd"]), n, ao, metal=True, p=p)
        if base == "fin": return lit(C["bombwl"] if s_ > 0.4 else C["bombwd"], n, ao, metal=True, p=p)
        if base == "fire": return (*(C["firel"] if _nz.noise(p * 90) > 0.0 else C["fire"]), 1.0)
        if base == "smoke":
            sw = _nz.noise(p * 34 + Vector((1, 5, 3)))
            return lit(C["smokel"] if sw > 0.1 and s_ > 0.3 else (C["smoke"] if sw > -0.3 else C["smoked"]), n, ao, p=p)
        if base == "cart": return lit(C["cartl"] if s_ > 0.4 else C["cart"], n, ao, metal=True, p=p)
        r = psx_kit(C, base, p, n, ao)
        return r if r is not None else lit(C.get(base, C["cloth"]), n, ao, p=p)
    PAINT = paint


def goetic_warlock():
    # Goetic Warlock (2026-12-16, Heretic mercenary, class C, 40 mm; ARTIFICIAL, DEMONIC, FEAR; Iron-Clawed Hands). On the
    # owner's references (a tall, stooped hulk in old bronze: a small bare skull in a gas mask sunk between huge flared
    # pauldrons with tall fins behind the head, a ribbed breastplate with two seal discs, very long spiked arms ending in
    # long jointed claws, lames over the thighs, a torn dark skirt), as cues only: the plates, patterns, claws and pose
    # are this project's own, and the seals are plain geometric signs. Painted PSX look. A bare skull with a muzzle and a
    # round filter (Helmet); a ribbed bronze cuirass painted on, armoured sleeves painted on (Body); huge domed pauldrons
    # with fins and spikes, two seal discs, a collar (Chest); greaves and thigh lames (Hip); a torn skirt (Robe); spikes
    # down both arms, long jointed claws on each hand, claws on the toes (Weapon); a torn sash in the seat colour (Accent).
    global BODY_BUDGET, TEX_SIZES, PAINT, TWIST, LOOK, WARP
    BODY_BUDGET = 1300; TWIST, LOOK = 6, 0
    TEX_SIZES = {"Body": 1024, "Robe": 512, "Helmet": 512, "Chest": 512, "Hip": 512, "Weapon": 512}
    from mathutils import noise as _nz
    import bmesh as _bm
    import random as _random
    for k_, c_ in (("flesh", "4a5058"), ("cuirass", "7a5230"), ("legging", "1e1e22"), ("bronze", "7a5230"), ("boot", "4a3418"), ("skull", "cfc4aa"),
                   ("filter", "3a3a3c"), ("spike", "5a4a38"), ("finger", "2a1410"), ("claw", "2a2420"), ("robe", "26303c"), ("disc", "7a5230")):
        M.setdefault(k_, mat(k_, c_, 0.3, 18))   # told apart when painted
    def pose(r):
        legs(r, L=(0.2, -0.14, 18), R=(-0.2, 0.2, 24), drop=0.03, heel={"R": 0.05})        # tall, one long stride, the knees only a little bent
        human.aim(r, "spine03", P(0.0, -0.3, 1.37))                                        # stooped far forward
        human.aim(r, "neck01", P(0.0, -0.44, 1.5))                                         # the head thrust forward between the shoulders
        human.reach(r, "L", P(0.47, -0.12, 1.07), P(0.42, -0.3, 0.75))                       # both long arms hanging down and a little out and forward
        human.reach(r, "R", P(-0.47, -0.06, 1.09), P(-0.42, -0.26, 0.77))
    hands, hp, top = human_body(pose, coat=False, head=None, mitts="finger", shape="male-young-maxmuscle-minweight", tris=1250,
                                dress={"foot": "boot", "shin": "legging", "thigh": "legging", "torso": "cuirass", "hand": "finger"})
    rnd = _random.Random(1666)
    human_ = bpy.data.objects["human"]
    for v in human_.data.vertices:   # bulk: a deep chest and back under the plate, heavy thighs
        sd_, al_, ad_ = psx_arm(v.co)
        if ad_ < 0.12 and al_ > 0.1: v.co += v.normal * 0.04
        elif v.co.z > HIPS.z + 0.05: v.co += v.normal * (0.04 * sstep((v.co.z - HIPS.z - 0.05) / 0.2))
        elif v.co.z > GROUND + 0.3: v.co += v.normal * 0.014
    human_.data.update(); bpy.context.view_layer.update()
    toeless_feet("boot")
    BOOTS = [o for o in MODULES["Body"] if o is not human_ and o.data.materials and o.data.materials[0].name.startswith("boot")]
    for o in BOOTS:   # heavy sabatons: each boot grown about its ankle, longer than it is wide
        sx_ = 1 if sum(v.co.x for v in o.data.vertices) > 0 else -1; an_ = JOINTS["foot.L" if sx_ > 0 else "foot.R"]
        for v in o.data.vertices:
            rel = v.co - an_; v.co = Vector((an_.x + rel.x * 1.3, an_.y + rel.y * 1.35 - 0.0, GROUND + (v.co.z - GROUND) * 1.25))
        o.data.update()
    human_.data.update(); bpy.context.view_layer.update()
    def surf(o_, d_, out=0.0, ob=None):   # the first hit on the body (or ob) from o_ along d_, `out` back off it
        ok, at, *_ = (ob or human_).ray_cast(o_, d_.normalized())
        return None if not ok else at - d_.normalized() * out
    TU = (NECK - HIPS).normalized(); XX = Vector((1, 0, 0)); BN = TU.cross(XX).normalized()   # the torso's up, and its back
    fb = FACE_BOX; FM, FX, FU, FF = fb["mid"], fb["ax"], fb["up"], fb["fwd"]
    # ---- the torn skirt (Robe): open at the front, long behind; a front strip between the thigh lames ----
    module("Robe")
    robe = cloth_cone(0, 0.04, HIPS.z + 0.03, GROUND + 0.1, 0.16, 0.3, "robe", sy=0.75, ragged=0.1, rnd=rnd, tris=300, thick=0.012, rows=9, keep=FRONT(46))
    hem = hem_line(robe, 0.0, 0.04)
    w0 = surf(Vector((0, -0.6, HIPS.z + 0.03)), Vector((0, 1, 0))) or Vector((0, -0.12, HIPS.z + 0.03))
    strip = cloth_panel([w0 + Vector((0.07, 0, 0)), w0 + Vector((-0.07, 0, 0))], 0.55, "robe", out=Vector((0, -1, 0)), extra=(robe,), cols=3, rows=7, ragged=0.07, rnd=rnd, tris=50, thick=0.008)
    # ---- the greaves and the thigh lames (Hip) ----
    module("Hip")
    SHELLS = []
    zb = HIPS.z + 0.03; fy_ = surf(Vector((0, -0.6, zb)), Vector((0, 1, 0))); by_ = surf(Vector((0, 0.6, zb)), Vector((0, -1, 0))); hx_ = surf(Vector((0.6, 0.0, zb)), Vector((-1, 0, 0)))
    if fy_ is not None and by_ is not None and hx_ is not None:   # a broad belt hiding the skirt's top edge, as wide as the hips
        bpy.ops.mesh.primitive_torus_add(major_radius=1.0, minor_radius=0.028, major_segments=16, minor_segments=5, location=(0, (fy_.y + by_.y) / 2 + 0.01, zb + 0.02))
        bo_ = bpy.context.object; bo_.scale = (hx_.x + 0.04, (by_.y - fy_.y) / 2 + 0.05, 1.0); add(bo_, "bronze")
    for s in ("L", "R"):
        k_, a_ = JOINTS[f"lowerleg01.{s}"], JOINTS[f"foot.{s}"]; d_ = (a_ - k_).normalized()
        SHELLS.append(psx_shell(k_ - d_ * 0.025 - Vector((0, 0.012, 0)), d_, 0.068, (a_ - k_).length * 0.85, "bronze", ang=112, rows=2, taper=0.85, n=7)[1])
        SHELLS.append(psx_shell(k_ - d_ * 0.07, d_, 0.075, 0.07, "bronze", ang=125, rows=1, taper=1.0, n=7)[1])   # the knee cap, a deeper plate over the joint
    for s in ("L", "R"):
        h_, k_ = JOINTS[f"upperleg01.{s}"], JOINTS[f"lowerleg01.{s}"]; d_ = (k_ - h_).normalized(); L_ = (k_ - h_).length
        for j in range(4):
            SHELLS.append(psx_shell(h_ + d_ * (0.04 + L_ * 0.2 * j), d_, 0.108 - 0.006 * j, L_ * 0.24, "bronze", ang=92, rows=1, taper=0.95, n=7)[1])
    # ---- the pauldrons, fins and seal discs (Chest) ----
    module("Chest")
    DOMES, DISCS = [], []
    TH = (0, 16, 32, 48, 62, 76); NPH = 12
    def fit(c_, u_, room_, near=0.2):   # how far out along u_ from c_ the body reaches, plus room_
        ok_, at_, *_ = human_.ray_cast(c_ + u_ * near, -u_)
        d_ = (at_ - c_).dot(u_) if ok_ else 0.0
        return max(d_, 0.03) + room_
    for s, sx in (("L", 1), ("R", -1)):
        j0, j1 = JOINTS[f"upperarm01.{s}"], JOINTS[f"lowerarm01.{s}"]; ad = (j1 - j0).normalized()
        pole = (Vector((sx * 0.6, 0, 0.8)) + ad * 0.3).normalized(); c_ = j0 - pole * 0.015 + Vector((-sx * 0.03, 0, 0.01))
        e1 = pole.cross(Vector((0, 1, 0))).normalized(); e2 = pole.cross(e1).normalized()
        dirs = [[(pole * math.cos(math.radians(th)) + (e1 * math.cos(2 * math.pi * k / NPH) + e2 * math.sin(2 * math.pi * k / NPH)) * math.sin(math.radians(th)))
                 for k in range(NPH)] for th in TH[1:]]
        raw = [[fit(c_, u, 0.07) for u in ring] for ring in dirs]   # standing well off the shoulder: huge
        rad = [r[:] for r in raw]
        for _ in range(3):   # smoothed round each ring and down the rings, never inside the body
            rad = [[max(raw[j][k], 0.5 * rad[j][k] + 0.25 * (rad[j][k - 1] + rad[j][(k + 1) % NPH])) for k in range(NPH)] for j in range(len(rad))]
            rad = [[max(raw[j][k], 0.6 * rad[j][k] + 0.4 * rad[max(j - 1, 0)][k]) for k in range(NPH)] for j in range(len(rad))]
        rad = [[v * (1.0 + 0.3 * (1 - j / (len(rad) - 1))) for v in ring] for j, ring in enumerate(rad)]   # fuller toward the crown
        r0 = max(fit(c_, pole, 0.08), max(rad[0]))
        vs = [tuple(c_ + pole * r0)] + [tuple(c_ + dirs[j][k] * rad[j][k]) for j in range(len(dirs)) for k in range(NPH)]
        fs = [(0, 1 + k, 1 + (k + 1) % NPH) for k in range(NPH)]
        fs += [(1 + j * NPH + k, 1 + (j + 1) * NPH + k, 1 + (j + 1) * NPH + (k + 1) % NPH, 1 + j * NPH + (k + 1) % NPH) for j in range(len(dirs) - 1) for k in range(NPH)]
        me = bpy.data.meshes.new("dome"); me.from_pydata(vs, [], fs); me.validate()
        bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces)
        if bm.faces[0].normal.dot(bm.faces[0].calc_center_median() - c_) < 0: _bm.ops.reverse_faces(bm, faces=bm.faces)
        bm.to_mesh(me); bm.free()
        for p_ in me.polygons: p_.use_smooth = True
        o_ = bpy.data.objects.new("dome", me); scn.collection.objects.link(o_); sm = o_.modifiers.new("sol", "SOLIDIFY"); sm.thickness = 0.014; sm.offset = 1.0; add(o_, "bronze"); trim(o_, "bronze", lift=0.014, bead=0.01)
        DOMES.append((c_, pole, r0))
        # the fin: a tall wing curving round the side and back of the head, flaring up and out, its inside toward the head
        fv = []; FR, FC = 7, 5; cx_, cy_ = NECK.x, NECK.y + 0.03
        for jr in range(FR + 1):
            v_ = jr / FR; a0 = math.radians(-14 + 38 * v_ ** 1.4); a1 = math.radians(78 - 38 * v_ ** 1.4); Rr = 0.14 + 0.07 * v_
            for ic in range(FC + 1):
                an = a0 + (a1 - a0) * ic / FC
                fv.append((cx_ + sx * Rr * math.cos(an), cy_ + Rr * 0.8 * math.sin(an), NECK.z + 0.01 + 0.34 * v_ - 0.03 * math.sin(math.pi * ic / FC)))
        me = bpy.data.meshes.new("fin"); me.from_pydata(fv, [], [(j * (FC + 1) + i, j * (FC + 1) + i + 1, (j + 1) * (FC + 1) + i + 1, (j + 1) * (FC + 1) + i) for j in range(FR) for i in range(FC)])
        bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces)
        f0_ = bm.faces[len(bm.faces) // 2]
        if f0_.normal.dot(f0_.calc_center_median() - Vector((cx_, cy_, f0_.calc_center_median().z))) < 0: _bm.ops.reverse_faces(bm, faces=bm.faces)   # facing out
        bm.to_mesh(me); bm.free()
        for p_ in me.polygons: p_.use_smooth = True
        o_ = bpy.data.objects.new("fin", me); scn.collection.objects.link(o_); o_.modifiers.new("sol", "SOLIDIFY").thickness = 0.012; add(o_, "bronze")
        # a seal disc on the chest, fitted onto the breastplate by ray casting
        dp = surf(Vector((sx * 0.085, -0.6, NECK.z - 0.1)), Vector((0, 1, 0)), 0.004) or Vector((sx * 0.085, -0.12, NECK.z - 0.1))
        bpy.ops.mesh.primitive_cylinder_add(vertices=14, radius=0.034, depth=0.012, location=tuple(dp), rotation=(math.pi / 2, 0, 0)); add(bpy.context.object, "disc"); DISCS.append(dp)
    # the collar: a thick bronze ring round the neck under the skull
    bpy.ops.mesh.primitive_torus_add(major_radius=0.078, minor_radius=0.026, major_segments=16, minor_segments=5, location=(NECK.x, NECK.y - 0.005, NECK.z - 0.012))
    add(bpy.context.object, "bronze")
    for s in ("L", "R"):   # a thick bronze gauntlet over each wrist and the back of the hand
        fc, fd = FISTS[s]; wr = fc - fd * 0.045
        _cone(wr - fd * 0.16, fc + fd * 0.03, 0.075, 0.052, "bronze", sides=8)
    # ---- the skull, its muzzle and filter (Helmet): small, sunk between the pauldrons ----
    module("Helmet")
    HC = FM + FU * 0.004
    FA = FU.cross(FF).normalized()
    if FA.x < 0: FA = -FA
    _tube([NECK - FU * 0.03, (NECK + HC) / 2 - FU * 0.03, HC - FU * 0.055], 0.052, 0.042, "flesh", sides=8, sub=2)   # the neck, a thick dark cord of sinew from the collar to the skull
    sphere(tuple(HC), 1, "skull", scale=(0.066, 0.092, 0.092), seg=12, rings=8)   # (a sphere's axes are the world's: the head frame is near them, the face looking along -y)
    sphere(tuple(HC - FU * 0.068 + FF * 0.02), 1, "skull", scale=(0.048, 0.05, 0.056), seg=8, rings=5)   # the jaw
    MZ0 = HC - FU * 0.05 + FF * 0.075; MZ1 = HC - FU * 0.052 + FF * 0.145
    _cone(MZ0, MZ1, 0.05, 0.034, "filter", sides=8)   # the muzzle of the mask
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.031, depth=0.03, location=tuple(MZ1 + FF * 0.012))   # the round filter on its tip
    o_ = bpy.context.object; o_.rotation_mode = 'QUATERNION'; o_.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(FF); add(o_, "filter")
    for t_ in (0.15, 0.5, 0.85):   # ribs pressed round the muzzle
        bpy.ops.mesh.primitive_torus_add(major_radius=0.05 - 0.016 * t_, minor_radius=0.0055, major_segments=12, minor_segments=5, location=tuple(MZ0.lerp(MZ1, t_)))
        o_ = bpy.context.object; o_.rotation_mode = 'QUATERNION'; o_.rotation_quaternion = Vector((0, 0, 1)).rotation_difference((MZ1 - MZ0).normalized()); add(o_, "filter")
    for sg in (-1, 1):   # a squat side filter off each cheek of the muzzle
        c0 = MZ0.lerp(MZ1, 0.3) + FA * (0.034 * sg) - FU * 0.008; cd = (FA * (0.8 * sg) + FF * 0.45 - FU * 0.4).normalized()
        bar(c0, c0 + cd * 0.05, 0.026, "filter", sides=10)
        bpy.ops.mesh.primitive_torus_add(major_radius=0.025, minor_radius=0.005, major_segments=10, minor_segments=4, location=tuple(c0 + cd * 0.048))
        o_ = bpy.context.object; o_.rotation_mode = 'QUATERNION'; o_.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(cd); add(o_, "filter")
    # ---- the sash in the seat colour (Accent) ----
    module("Accent")
    sz = surf(Vector((0.1, -0.6, HIPS.z + 0.06)), Vector((0, 1, 0))) or Vector((0.1, -0.12, HIPS.z + 0.06))
    cloth_panel([sz + Vector((0.035, -0.01, 0)), sz + Vector((-0.035, -0.01, 0))], 0.42, "accent", out=Vector((0, -1, 0)), extra=(robe, strip), cols=2, rows=7, ragged=0.05, rnd=rnd, tris=36, thick=0.006)
    # ---- spikes down the arms, long jointed claws, claws on the toes (Weapon) ----
    module("Weapon")
    REG = []   # everything solid that rides an arm: (its points from the base out), so the long-arm warp moves it whole
    for s, sx in (("L", 1), ("R", -1)):
        j0, j1 = JOINTS[f"upperarm01.{s}"], JOINTS[f"lowerarm01.{s}"]; fc, fd = FISTS[s]; wr = fc - fd * 0.045
        for al, ln in ((0.55, 0.1), (0.85, 0.12), (1.2, 0.12), (1.45, 0.14), (1.7, 0.12), (1.9, 0.1)):   # alternating out and back
            ax_ = j0 + (j1 - j0) * al if al <= 1 else j1 + (wr - j1) * (al - 1)
            side = Vector((sx * 0.8, 0.35 * (1 if int(al * 10) % 2 else -1), 0.1 + 0.15 * (al > 1))).normalized()
            b0 = ax_ + side * 0.045; cd = side
            _cone(b0, b0 + cd * ln, 0.014, 0.0, "spike", sides=4); REG.append((b0, [b0, b0 + cd * ln]))
        for sd_, ln in ((0.15, 0.2), (0.5, 0.22)):   # tall spikes off the shoulders (the dome's top)
            c_, pole, r0 = DOMES[0 if s == "L" else 1]
            b0 = c_ + (pole * 0.8 + Vector((sx * 0.5, sd_ - 0.3, 0.2)).normalized() * 0.55).normalized() * (r0 * 0.9)
            cd = (Vector((sx * 0.5, sd_ * 0.2 - 0.12 + (0.0 if sd_ < 0.3 else 0.5), 1.0))).normalized()
            _cone(b0 - cd * 0.01, b0 + cd * ln, 0.022, 0.0, "spike", sides=5); REG.append((b0, [b0, b0 + cd * ln]))
        # four long fingers and a thumb: three joints each, curling down and in at the tip
        sdv = fd.cross(Vector((0, 0, 1))).normalized() * -sx   # across the hand, out from the body: the thumb inside, the little finger out
        inw = Vector((-sx, -0.15, -0.2)).normalized()   # palms face the body: the tips hook in (the owner, 2026-12-25: they were flipped outwards)
        for k in range(5):
            f_ = (k - 1.5) / 1.5 if k < 4 else -2.0                 # across the hand (the thumb on the inside)
            ln = (0.38, 0.42, 0.4, 0.34, 0.26)[k]
            b0 = fc + fd * 0.03 + sdv * (0.03 * f_) - Vector((0, 0.012, 0.0))
            dn = Vector((0, -0.12, -1.0)).normalized(); fw = (fd * 0.6 + dn * 0.6 + Vector((0, -0.2, 0.0)) + sdv * (-0.4 * f_)).normalized()
            p1 = b0 + fw * (ln * 0.38); p2 = p1 + (fw * 0.6 + dn * 0.6 + inw * 0.45 + sdv * (-0.15 * f_)).normalized() * (ln * 0.34)
            p3 = p2 + (dn * 0.35 + inw).normalized() * (ln * 0.34)
            _tube([b0, p1, p2, p3], 0.019 if k < 4 else 0.022, 0.002, "finger", sides=3, sub=2); REG.append((b0, [b0, p1, p2, p3]))
    TOES = []
    for s, sx in (("L", 1), ("R", -1)):
        fj = JOINTS[f"foot.{s}"]; bt = [o for o in BOOTS if (sum(v.co.x for v in o.data.vertices) > 0) == (sx > 0)][0]
        sole = min(v.co.z for v in bt.data.vertices); front_ = min(v.co.y for v in bt.data.vertices)
        toe = Vector((sum(v.co.x for v in bt.data.vertices if v.co.y < front_ + 0.03) / max(1, sum(1 for v in bt.data.vertices if v.co.y < front_ + 0.03)), front_ + 0.012, sole + 0.02))
        for k in range(3):
            cd = Vector((0.25 * (k - 1), -1, -0.05)).normalized(); b0 = toe + Vector((0.03 * (k - 1), 0, 0))
            bpy.ops.mesh.primitive_cone_add(vertices=3, radius1=0.015, radius2=0.0, depth=0.1, location=tuple(b0 + cd * 0.045), rotation=cd.to_track_quat('Z', 'Y').to_euler())
            add(bpy.context.object, "claw"); TOES.append((b0, cd))
    module("Body")
    AJ = {s: (JOINTS[f"upperarm01.{s}"], JOINTS[f"lowerarm01.{s}"], FISTS[s][0]) for s in ("L", "R")}
    K1, K2 = 0.06, 0.2
    def stretch(q0):   # the long arms: how far the point q0 (on an arm) moves down it
        s, al, ad = psx_arm(q0)
        if ad > 0.2 or al <= 0.0: return Vector((0, 0, 0))
        j0, j1, j2 = AJ[s]
        return (j1 - j0).normalized() * (K1 * min(al, 1.0)) + (j2 - j1).normalized() * (K2 * min(max(al - 1.0, 0.0), 1.0))
    def warp(name, p):   # after painting: the arms drawn out long, what rides them with them
        if name not in ("Body", "Chest", "Weapon"): return p
        q0 = p
        if name == "Weapon":   # a spike or a finger moves whole, by its base's stretch; the toes stay
            for b0, pts in REG:
                if min(segd(p, a_, c_)[0] for a_, c_ in zip(pts, pts[1:])) < 0.03: q0 = b0; break
            else: return p
        d_ = stretch(q0)
        if name != "Weapon":
            s, al, ad = psx_arm(q0)
            if ad > 0.16: return p
        q = p + d_
        return Vector((q.x, q.y, max(q.z, GROUND + 0.001)))
    WARP = warp

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(flesh="3a4048", fleshd="22262c", fleshl="565e68", bronze="40280f", bronzed="221407", bronzel="62401c",
                    verd="2e5c50", verdl="4a8a78", legging="1e1e22", leggingd="121216", leggingl="302e34", robe="1e2832", robed="10161c", robel="34424e",
                    skull="b8ac90", skulld="86795e", skulll="e0d4b8", hole="0a0808", ember="ff5a20", filter="3a3a3e", filterl="6a6a70",
                    finger="241010", fingerd="120808", claw="2a2420", spike="55402a", spiked="2a1e12", spikel="8a6c44", boot="3a2812", bootd="1e140a", bootl="5a3e1c")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def bronze(n, ao, p, k_=0.55):   # old bronze: verdigris in the hollows and runs, worn bright on the edges, dark grime, fine etched lines
        q = p * 52
        if abs(_nz.noise(q)) < 0.028: return lit(C["bronzel"], n, ao, metal=True, p=p)   # etched scrollwork
        if _nz.noise(Vector((p.x * 14, p.y * 14, p.z * 4)) + Vector((4, 1, 7))) > k_ + 0.08: return lit(C["verdl"] if _nz.noise(p * 60) > 0.4 else C["verd"], n, ao, p=p)
        if _nz.noise(Vector((p.x * 70, p.y * 70, p.z * 7)) + Vector((2, 8, 3))) > 0.52: return lit(C["bronzed"], n, ao, p=p)
        s_ = n.dot(PSX_LIGHT)
        return lit(C["bronzel"] if s_ > 0.6 else (C["bronze"] if s_ > -0.2 else C["bronzed"]), n, ao, metal=True, p=p)
    def blood(p, k=0.0):
        if _nz.noise(Vector((p.x * 24, p.y * 24, p.z * 5)) + Vector((6, 2, 8))) > 0.56 - k: return C["blood"] if _nz.noise(p * 70) > 0 else C["bloodd"]
        return None
    def rim(fr_list, p, wide=110):   # a curved plate's edge, rivets ("ink" / "edge" / "rivet" / None)
        for fr_ in fr_list:
            t, a = fr_(p)
            if -0.05 < t < 1.05 and abs(a) < wide + 14:
                if t > 0.9 or t < 0.05 or abs(a) > wide - 6: return "ink" if t > 0.97 or t < 0.015 or abs(a) > wide + 2 else "edge"
                if abs(t - 0.5) < 0.05 and (a / 30) % 1.0 < 0.3: return "rivet"
                return None
        return None
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        if base == "cuirass":
            sd_, al, ad = psx_arm(p)
            if ad < 0.13 and al > 0.12:   # the armoured sleeves: plates in bands down the arm, a ridge along the outside, dark joints
                band = (al * (7.0 if al < 1.0 else 5.0)) % 1.0
                if band < 0.09 or (0.97 < al < 1.05): return C["ink"]
                if band < 0.17: return lit(C["bronzel"], n, ao, metal=True, p=p)
                if band > 0.86 and (al * 60) % 1.0 < 0.3: return C["bronzel"]
                b_ = blood(p, -0.1) if al > 1.3 else None
                return b_ if b_ is not None else bronze(n, ao, p, 0.6)
            q = p - HIPS; t_ = q.dot(TU); bk = q.dot(BN)   # the cuirass: ribs painted over the chest, lames over the belly and the back
            if t_ < 0.3 or bk > 0.02:
                band = (t_ * 24) % 1.0
                if band < 0.1: return C["ink"]
                if band < 0.2: return lit(C["bronzel"], n, ao, metal=True, p=p)
                if band > 0.84 and (x * 34 + 0.5) % 1.0 < 0.3: return C["bronzel"]
            else:
                if abs(x) < 0.008: return lit(C["bronzel"], n, ao, metal=True, p=p)   # the breastbone
                if abs(x) < 0.014: return C["ink"]
                rb = (t_ * 15) % 1.0   # ribs curving down and out from it
                if abs(x) > 0.02 and (rb + abs(x) * 2.2) % 1.0 < 0.14: return C["ink"] if (rb + abs(x) * 2.2) % 1.0 < 0.06 else lit(C["bronzel"], n, ao, metal=True, p=p)
            b_ = blood(p, -0.14)
            return b_ if b_ is not None else bronze(n, ao, p, 0.58)
        if base == "legging":   # dark wrapped cloth, the wraps' edges
            if ((z * 40 + x * 6) % 1.0) < 0.14: return C["leggingd"]
            if z < 0.15 + GROUND and _nz.noise(p * 40) > 0.0: return lit(C["mud"], n, ao, p=p)
            return lit(C["leggingl"] if s_ > 0.6 else C["legging"], n, ao, grime=0.3, p=p)
        if base == "boot":   # a heavy sabaton: lames over the toes and the instep, a dark sole
            if z < GROUND + 0.02: return C["ink"]
            if (y * 36) % 1.0 < 0.12: return C["ink"]
            if (y * 36) % 1.0 < 0.2: return lit(C["bootl"], n, ao, metal=True, p=p)
            if z < 0.1 + GROUND and _nz.noise(p * 40) > 0.1: return lit(C["mud"], n, ao, p=p)
            return lit(C["bootl"] if s_ > 0.5 else (C["boot"] if s_ > -0.2 else C["bootd"]), n, ao, metal=True, p=p)
        if base == "skull":   # old bone: sockets with an ember, a nose hole, cheek hollows, a sigil on the brow
            q = p - HC; a, u, f = q.dot(FX), q.dot(FU), q.dot(FF)
            if f > 0.03:
                for sx_ in (-1, 1):
                    d_ = math.hypot((a - 0.03 * sx_) / 0.021, (u - 0.014) / 0.024)
                    if d_ < 0.35: return (*C["ember"], 1.0)   # a burning point in the socket (four values: glowing)
                    if d_ < 1.0: return C["hole"]
                if math.hypot(a / 0.011, (u + 0.026) / 0.02) < 1.0: return C["hole"]
                r_ = math.hypot(a, u - 0.066)   # the sigil: a ring with a triangle in it, drawn on the brow
                if abs(r_ - 0.022) < 0.0025 or abs(a) < 0.002 and abs(u - 0.066) < 0.02: return C["ink"]
                for k in range(3):
                    a0 = math.radians(90 + 120 * k); a1 = math.radians(90 + 120 * (k + 1)); r0 = 0.019
                    p0 = (r0 * math.cos(a0), 0.066 - r0 * math.sin(a0)); p1 = (r0 * math.cos(a1), 0.066 - r0 * math.sin(a1))
                    dx, dy = p1[0] - p0[0], p1[1] - p0[1]; L2 = dx * dx + dy * dy; t_ = max(0.0, min(1.0, ((a - p0[0]) * dx + (u - p0[1]) * dy) / L2))
                    if math.hypot(a - (p0[0] + dx * t_), u - (p0[1] + dy * t_)) < 0.0016: return C["ink"]
            if _nz.noise(p * 90) > 0.6: return lit(C["skulld"], n, ao, p=p)
            return lit(C["skulll"] if s_ > 0.55 else (C["skull"] if s_ > -0.1 else C["skulld"]), n, ao, grime=0.25, p=p)
        if base == "filter":   # the mask: dark rubber and iron, bands, a bright rim on the filter
            q = p - HC; f = q.dot(FF)
            if f > 0.15: return C["ink"] if (math.hypot(q.dot(FX), q.dot(FU) + 0.052) * 120) % 1.0 < 0.3 else lit(C["filterl"], n, ao, metal=True, p=p)
            if (f * 50) % 1.0 < 0.12: return C["ink"]
            return lit(C["filterl"] if s_ > 0.55 else C["filter"], n, ao, metal=True, p=p)
        if base == "bronze":   # pauldrons, fins, greaves, lames, the collar
            for c_, pole, r0 in DOMES:
                q = p - c_
                if q.length < 0.26 and n.dot(q.normalized()) > 0.2:   # a shoulder cap: a rolled rim, a ring of rivets, a band round the crown
                    th = math.degrees(q.angle(pole)) if q.length > 1e-6 else 0.0
                    e1 = pole.cross(Vector((0, 1, 0))).normalized(); ph = math.atan2(q.dot(pole.cross(e1)), q.dot(e1))
                    r_ = ("ink" if th > 74 else "edge") if th > 69 else ("rivet" if abs(th - 56) < 2.5 and (ph * 14 / (2 * math.pi)) % 1.0 < 0.25 else None)
                    if r_ is None and abs(th - 30) < 1.5: r_ = "ink"
                    if r_ is not None: return C["ink"] if r_ == "ink" else (lit(C["bronzel"], n, ao, metal=True, p=p) if r_ == "edge" else C["bronzel"])
                    return bronze(n, ao, p, 0.6)
            r_ = rim(SHELLS, p, 100)
            if r_ is not None: return C["ink"] if r_ == "ink" else (lit(C["bronzel"], n, ao, metal=True, p=p) if r_ == "edge" else C["bronzel"])
            b_ = blood(p, -0.15)
            return b_ if b_ is not None else bronze(n, ao, p, 0.58)
        if base == "disc":   # a brass seal: a rim, a ring, a triangle and a cross-bar drawn in it
            d_ = min(DISCS, key=lambda c: (p - c).length); q = p - d_; r_ = math.hypot(q.x, q.z)
            if r_ > 0.03: return lit(C["bronzel"], n, ao, metal=True, p=p)
            if abs(r_ - 0.022) < 0.0018 or abs(q.x) < 0.0016 and abs(q.z) < 0.022 or abs(q.z + 0.006) < 0.0016 and abs(q.x) < 0.02: return C["ink"]
            return bronze(n, ao, p, 0.7)
        if base == "robe": return psx_robe(C, "robe", p, n, ao, hem, blood=0.25, cx=0.0, cy=0.04)
        if base == "spike":   # dark horn-iron spikes, a bright point
            return lit(C["spikel"] if s_ > 0.4 else C["spike"], n, ao, metal=True, p=p)
        if base == "finger":   # black bone, blood thick toward the tips
            t_ = min((p - FISTS[s_k][0]).length for s_k in FISTS) / 0.2   # how far from the hand: the tips are bloody
            if t_ > 0.5 and _nz.noise(p * 60) > -0.4 + 0.5 * (1 - min(t_, 1.0)): return C["blood"] if _nz.noise(p * 90) > 0 else C["bloodd"]
            return lit(C["fingerd"] if s_ < 0.3 else C["finger"], n, ao, p=p)
        if base == "claw":   # black horn toes, pale at the tips; also the hands' fists
            return lit(C["bonel"] if s_ > 0.55 else C["claw"], n, ao, p=p)
        r = psx_kit(C, base, p, n, ao)
        return r if r is not None else lit(C.get(base, C["cloth"]), n, ao, p=p)
    PAINT = paint


def sin_eater():
    # Sin Eater (2026-12-17, Heretic mercenary, class D, 50 mm; DEMONIC, FEAR, STRONG, TOUGH; Tenderiser Maul). On the
    # owner's references (a squat, huge brute in dark plate: a closed bucket helm with short spikes and a toothed, bloody
    # mouth, great flared pauldrons, a studded round cuirass with two round ports, a mail apron hung with skulls, spiked
    # gauntlets on a long studded maul, a torn cape), as cues only: the plates, studs and pose are this project's own, and
    # no setting mark is drawn. Painted PSX look. A closed bucket helm with four short spikes (Helmet); a studded cuirass
    # and plated arms and legs painted on (Body); flared pauldrons, thigh plates, knee cops with spikes, a gorget, two
    # chest ports, spiked gauntlet knuckles (Chest); a belt, a mail apron with skulls hung on it (Hip); a torn cape (Coat);
    # the maul: a long haft, a studded block head, a knob (Weapon); a strip hung from the belt in the seat colour (Accent).
    global BODY_BUDGET, TEX_SIZES, PAINT, TWIST, LOOK
    BODY_BUDGET = 1300; TWIST, LOOK = 0, 0
    TEX_SIZES = {"Body": 1024, "Helmet": 512, "Chest": 512, "Hip": 512, "Weapon": 512, "Coat": 512}
    from mathutils import noise as _nz
    import bmesh as _bm
    import random as _random
    for k_, c_ in (("plate", "5a5c60"), ("gauntlet", "5a5c60"), ("sabaton", "3a342c"), ("helm", "62646a"), ("pauldron", "6a6c70"), ("spike", "7a7c80"),
                   ("skull", "cfc4aa"), ("maul", "5a3030"), ("haft", "4a3a2c"), ("capec", "46485a"), ("mail", "6e7076"), ("belt", "2a2220")):
        M.setdefault(k_, mat(k_, c_, 0.3, 18))   # told apart when painted
    def pose(r):
        legs(r, L=(0.26, -0.12, 24), R=(-0.26, 0.1, 28), drop=0.1)                              # a wide, braced squat
        human.aim(r, "spine03", P(0.0, -0.15, 1.22))                                              # hunched forward
        human.aim(r, "neck01", P(0.0, -0.2, 1.37))                                                # the head sunk between the shoulders, level
        human.reach(r, "R", P(-0.46, -0.1, 0.9), P(-0.36, -0.42, 0.84))                          # the right fist out in front, wide on the haft, at the belly
        human.reach(r, "L", P(0.4, -0.12, 0.9), P(0.12, -0.46, 0.86))                            # the left fist across the belly
    hands, hp, top = human_body(pose, coat=False, head=None, mitts="gauntlet", shape="male-young-maxmuscle-maxweight", tris=1250,
                                dress={"foot": "sabaton", "shin": "plate", "thigh": "plate", "torso": "plate", "hand": "gauntlet"})
    rnd = _random.Random(1217)
    human_ = bpy.data.objects["human"]
    for v in human_.data.vertices:   # bulk: a deep chest and back, heavy arms and thighs
        sd_, al_, ad_ = psx_arm(v.co)
        if ad_ < 0.12 and al_ > 0.1: v.co += v.normal * 0.05
        elif v.co.z > HIPS.z + 0.02: v.co += v.normal * (0.06 * sstep((v.co.z - HIPS.z - 0.02) / 0.2))
        elif v.co.z > GROUND + 0.25: v.co += v.normal * 0.03
    human_.data.update(); bpy.context.view_layer.update()
    toeless_feet("sabaton")
    BOOTS = [o for o in MODULES["Body"] if o is not human_ and o.data.materials and o.data.materials[0].name.startswith("sabaton")]
    for o in BOOTS:   # heavy sabatons, grown about each ankle
        sx_ = 1 if sum(v.co.x for v in o.data.vertices) > 0 else -1; an_ = JOINTS["foot.L" if sx_ > 0 else "foot.R"]
        for v in o.data.vertices:
            rel = v.co - an_; v.co = Vector((an_.x + rel.x * 1.45, an_.y + rel.y * 1.4, GROUND + (v.co.z - GROUND) * 1.6))
        o.data.update()
    human_.data.update(); bpy.context.view_layer.update()
    def surf(o_, d_, out=0.0, ob=None):   # the first hit on the body from o_ along d_, `out` back off it
        ok, at, *_ = (ob or human_).ray_cast(o_, d_.normalized())
        return None if not ok else at - d_.normalized() * out
    TU = (NECK - HIPS).normalized(); XX = Vector((1, 0, 0)); BN = TU.cross(XX).normalized()
    fb = FACE_BOX; FM, FX, FU, FF = fb["mid"], fb["ax"], fb["up"], fb["fwd"]
    # ---- the belt and the mail apron with its skulls (Hip) ----
    module("Hip")
    zb = HIPS.z + 0.04; fy_ = surf(Vector((0, -0.8, zb)), Vector((0, 1, 0))); by_ = surf(Vector((0, 0.8, zb)), Vector((0, -1, 0))); hx_ = surf(Vector((0.8, 0.0, zb)), Vector((-1, 0, 0)))
    fy_ = fy_ if fy_ is not None else Vector((0, -0.15, zb)); by_ = by_ if by_ is not None else Vector((0, 0.15, zb)); hx_ = hx_ if hx_ is not None else Vector((0.2, 0, zb))
    bpy.ops.mesh.primitive_torus_add(major_radius=1.0, minor_radius=0.034, major_segments=16, minor_segments=5, location=(0, (fy_.y + by_.y) / 2 + 0.01, zb + 0.02))
    bo_ = bpy.context.object; bo_.scale = (hx_.x + 0.05, (by_.y - fy_.y) / 2 + 0.06, 1.0); add(bo_, "belt")
    apron = cloth_panel([Vector((0.12, fy_.y - 0.03, zb - 0.01)), Vector((-0.12, fy_.y - 0.03, zb - 0.01))], 0.34, "mail", out=Vector((0, -1, 0)), cols=4, rows=6, ragged=0.03, rnd=rnd, tris=70, thick=0.008)
    SKC = []
    for k, (sx_, sz_) in enumerate(((-0.06, 0.0), (0.0, 0.0), (0.06, 0.0), (-0.03, -0.065), (0.03, -0.065), (-0.06, -0.13), (0.0, -0.13), (0.06, -0.13))):
        c_ = Vector((sx_, fy_.y - 0.075, zb - 0.045 + sz_)); SKC.append(c_)
        sphere(tuple(c_), 1, "skull", scale=(0.026, 0.028, 0.03), seg=6, rings=4)
    # ---- pauldrons, thigh plates, knee cops, gorget, chest ports, knuckles (Chest) ----
    module("Chest")
    # the pauldrons: a great domed shell over each shoulder, fitted to the body by ray casting, with a rolled rim, a ring of rivets and
    # spikes on the crown; a deep plate hangs over the upper arm under it
    DOMES = []; NPH = 12; TH = (0, 14, 30, 46, 60, 72)
    PLS = {}   # (the dome alone: a plate over the arm stood off it like a wing)
    def fit(c_, u_, room_, near=0.2):   # how far out along u_ from c_ the body reaches, plus room_
        ok_, at_, *_ = human_.ray_cast(c_ + u_ * near, -u_)
        d_ = (at_ - c_).dot(u_) if ok_ else 0.0
        return max(d_, 0.03) + room_
    for sx in (-1, 1):
        sn = "L" if sx > 0 else "R"; j0, j1 = JOINTS[f"upperarm01.{sn}"], JOINTS[f"lowerarm01.{sn}"]; ad = (j1 - j0).normalized()
        pole = (Vector((sx * 0.85, 0, 0.4)) + ad * 0.45).normalized(); c_ = j0 - pole * 0.015 + Vector((sx * 0.02, 0, 0.0))
        e1 = pole.cross(Vector((0, 1, 0))).normalized(); e2 = pole.cross(e1).normalized()
        dirs = [[(pole * math.cos(math.radians(th)) + (e1 * math.cos(2 * math.pi * k / NPH) + e2 * math.sin(2 * math.pi * k / NPH)) * math.sin(math.radians(th)))
                 for k in range(NPH)] for th in TH[1:]]
        raw = [[fit(c_, u, 0.055) for u in ring] for ring in dirs]
        rad = [r[:] for r in raw]
        for _ in range(3):
            rad = [[max(raw[j][k], 0.5 * rad[j][k] + 0.25 * (rad[j][k - 1] + rad[j][(k + 1) % NPH])) for k in range(NPH)] for j in range(len(rad))]
            rad = [[max(raw[j][k], 0.6 * rad[j][k] + 0.4 * rad[max(j - 1, 0)][k]) for k in range(NPH)] for j in range(len(rad))]
        rad = [[v * (1.0 + 0.12 * (1 - j / (len(rad) - 1)) + (0.06 if j == len(rad) - 1 else 0.0)) for v in ring] for j, ring in enumerate(rad)]   # fuller toward the crown, the rim flared out
        r0 = max(fit(c_, pole, 0.06), max(rad[0]))
        vs = [tuple(c_ + pole * r0)] + [tuple(c_ + dirs[j][k] * rad[j][k]) for j in range(len(dirs)) for k in range(NPH)]
        fs = [(0, 1 + k, 1 + (k + 1) % NPH) for k in range(NPH)]
        fs += [(1 + j * NPH + k, 1 + (j + 1) * NPH + k, 1 + (j + 1) * NPH + (k + 1) % NPH, 1 + j * NPH + (k + 1) % NPH) for j in range(len(dirs) - 1) for k in range(NPH)]
        me = bpy.data.meshes.new("dome"); me.from_pydata(vs, [], fs); me.validate()
        bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces)
        if bm.faces[0].normal.dot(bm.faces[0].calc_center_median() - c_) < 0: _bm.ops.reverse_faces(bm, faces=bm.faces)
        bm.to_mesh(me); bm.free()
        for p_ in me.polygons: p_.use_smooth = True
        o_ = bpy.data.objects.new("dome", me); scn.collection.objects.link(o_); sm = o_.modifiers.new("sol", "SOLIDIFY"); sm.thickness = 0.016; sm.offset = 1.0; add(o_, "pauldron"); trim(o_, "pauldron", lift=0.016, bead=0.01)
        DOMES.append((c_, pole, r0, e1))
        for ang_, ln_ in ((0, 0.1), (38, 0.075), (-38, 0.075)):   # a spike on the crown and one each side of it
            dd = (pole * math.cos(math.radians(ang_)) + e1 * math.sin(math.radians(ang_))).normalized()
            b0 = c_ + dd * (r0 * 0.97); _cone(b0 - dd * 0.012, b0 + dd * ln_, 0.024, 0.0, "spike", sides=4)
    SHELLS = []
    for s in ("L", "R"):
        h_, k_ = JOINTS[f"upperleg01.{s}"], JOINTS[f"lowerleg01.{s}"]; d_ = (k_ - h_).normalized(); L_ = (k_ - h_).length
        for j in range(3):
            SHELLS.append(psx_shell(h_ + d_ * (0.03 + L_ * 0.26 * j), d_, 0.125 - 0.006 * j, L_ * 0.3, "pauldron", ang=95, rows=1, taper=0.96, n=7)[1])
        kc = k_ + Vector((0, -0.06, 0.0)); sphere(tuple(kc), 1, "pauldron", scale=(0.09, 0.06, 0.085), seg=8, rings=5)   # the knee cop
        _cone(kc + Vector((0, -0.04, 0)), kc + Vector((0, -0.11, 0.0)), 0.03, 0.0, "spike", sides=4)                   # and its spike
    bpy.ops.mesh.primitive_torus_add(major_radius=0.11, minor_radius=0.038, major_segments=16, minor_segments=5, location=(NECK.x, NECK.y - 0.005, NECK.z - 0.02))
    add(bpy.context.object, "pauldron")   # the gorget
    PORTS = []
    for sx_ in (-1, 1):   # two round ports on the breastplate
        dp = surf(Vector((sx_ * 0.1, -0.8, NECK.z - 0.13)), Vector((0, 1, 0)), 0.004) or Vector((sx_ * 0.1, -0.15, NECK.z - 0.13))
        bpy.ops.mesh.primitive_torus_add(major_radius=0.028, minor_radius=0.011, major_segments=10, minor_segments=4, location=tuple(dp), rotation=(math.pi / 2, 0, 0)); add(bpy.context.object, "spike"); PORTS.append(dp)
    for s in ("L", "R"):   # a spiked knuckle guard round each fist
        fc, fd = FISTS[s]
        sphere(tuple(fc), 1, "pauldron", scale=(0.062, 0.062, 0.062), seg=8, rings=5)
        for k in range(7):
            a_ = 2 * math.pi * k / 7; nd = fd.orthogonal().normalized(); bd = fd.cross(nd).normalized(); rd_ = (nd * math.cos(a_) + bd * math.sin(a_))
            _cone(fc + rd_ * 0.05, fc + rd_ * 0.1, 0.014, 0.0, "spike", sides=3)
    # ---- the helm: a closed bucket with four short spikes (Helmet) ----
    module("Helmet")
    FX, FU, FF = Vector((1, 0, 0)), Vector((0, 0, 1)), Vector((0, -1, 0))   # a level helm, pushed forward: its face looks ahead, not down at the ground
    centre = NECK + Vector((0, -0.04, 0.058))
    HS = 1.3
    rings = [(u_ * HS, ra * HS, rf * HS) for u_, ra, rf in ((-0.12, 0.112, 0.12), (-0.02, 0.14, 0.15), (0.065, 0.135, 0.145), (0.12, 0.105, 0.115))]
    APEX = 0.165 * HS; n_ = 14; verts = []
    for u_, ra, rf in rings:
        verts += [tuple(centre + FU * u_ + FX * (ra * math.cos(2 * math.pi * k / n_)) + FF * (rf * math.sin(2 * math.pi * k / n_))) for k in range(n_)]
    verts.append(tuple(centre + FU * APEX)); nr = len(rings)
    faces = [(j * n_ + k, j * n_ + (k + 1) % n_, (j + 1) * n_ + (k + 1) % n_, (j + 1) * n_ + k) for j in range(nr - 1) for k in range(n_)]
    faces += [((nr - 1) * n_ + k, (nr - 1) * n_ + (k + 1) % n_, nr * n_) for k in range(n_)]
    faces.append(tuple(reversed(range(n_))))
    me = bpy.data.meshes.new("helm"); me.from_pydata(verts, [], faces); me.validate()
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); me.update()
    for p_ in me.polygons: p_.use_smooth = True
    hm = bpy.data.objects.new("helm", me); scn.collection.objects.link(hm); add(hm, "helm")
    for k in range(4):   # four short spikes round the crown, leaning out
        a_ = math.radians(45 + 90 * k); dd = (FX * math.cos(a_) * 0.6 + FF * math.sin(a_) * 0.6 + FU * 0.55).normalized()
        b0 = centre + FU * (0.135 * HS) + FX * (0.075 * HS * math.cos(a_)) + FF * (0.08 * HS * math.sin(a_))
        _cone(b0 - dd * 0.01, b0 + dd * 0.09, 0.02, 0.0, "spike", sides=4)
    # ---- the cape (Coat): from the shoulders down the back, torn at its edge ----
    module("Coat")
    cape = cloth_cone(0, NECK.y + 0.02, NECK.z - 0.03, HIPS.z - 0.2, 0.2, 0.3, "capec", sy=0.95, ragged=0.1, rnd=rnd, tris=260, thick=0.01, rows=8, keep=FRONT(75), extra=(apron,), mono=False)
    # ---- a strip in the seat colour from the belt (Accent) ----
    module("Accent")
    cloth_panel([Vector((0.2, fy_.y + 0.01, zb - 0.01)), Vector((0.13, fy_.y - 0.015, zb - 0.01))], 0.36, "accent", out=Vector((0, -1, 0)), extra=(apron,), cols=2, rows=7, ragged=0.04, rnd=rnd, tris=36, thick=0.006)
    # ---- the maul: haft through both fists, a studded block head, a knob (Weapon) ----
    module("Weapon")
    fR, fL = FISTS["R"][0], FISTS["L"][0]; d = (fR - fL).normalized()
    butt, tip = fL - d * 0.2, fR + d * 0.5
    bar(butt, tip, 0.024, "haft", sides=6)
    sphere(tuple(butt), 1, "maul", scale=(0.04, 0.04, 0.04), seg=6, rings=4)
    H = fR + d * 0.46; cdir = Vector((0, -1, 0)); cdir = (cdir - d * cdir.dot(d)).normalized(); e2 = d.cross(cdir).normalized()   # the block's striking faces look along cdir
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=tuple(H)); hb_ = bpy.context.object
    mat3 = Matrix((d, e2, cdir)).transposed(); hb_.rotation_mode = 'QUATERNION'; hb_.rotation_quaternion = mat3.to_quaternion(); hb_.scale = (0.2, 0.22, 0.22); add(hb_, "maul")
    for sgn in (1, -1):   # a 3 x 3 grid of pyramid studs on each striking face
        for i in (-1, 0, 1):
            for j in (-1, 0, 1):
                b0 = H + cdir * (0.11 * sgn) + d * (0.06 * i) + e2 * (0.06 * j)
                _cone(b0 - cdir * 0.004 * sgn, b0 + cdir * 0.04 * sgn, 0.026, 0.0, "spike", sides=4)
    module("Body")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(plate="4a4c52", plated="26282c", platel="74767c", rustd="3a2418", metal="8a8c90",
                    capec="3c3e50", capecd="22232e", capecl="585a70", hole="0a0808", mailc="6a6c72", mailcd="2a2b2f", belt="2a2220", beltd="14100f", beltl="4a3a34",
                    sabaton="2e2822", sabatond="18140f", sabatonl="4a4036", skull="b8ac90", skulld="86795e", skulll="e0d4b8", maulc="4a2424", maulcd="2a1414", maulcl="6a3434")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def blood(p, k=0.0):
        if _nz.noise(Vector((p.x * 24, p.y * 24, p.z * 5)) + Vector((6, 2, 8))) > 0.56 - k: return C["blood"] if _nz.noise(p * 70) > 0 else C["bloodd"]
        return None
    def steel(n, ao, p, bl=-0.1):   # dark plate: blood splashes, rust streaks, chips to bare metal
        s_ = n.dot(PSX_LIGHT); b_ = blood(p, bl)
        if b_ is not None: return b_
        if _nz.noise(Vector((p.x * 40, p.y * 40, p.z * 5))) > 0.5: return lit(C["rustd"], n, ao, p=p)
        if _nz.noise(p * 55) > 0.64: return lit(C["metal"], n, ao, p=p)
        return lit(C["platel"] if s_ > 0.6 else (C["plate"] if s_ > -0.2 else C["plated"]), n, ao, metal=True, p=p)
    def rimmed(fr_list, p, wide=100):
        for fr_ in fr_list:
            t, a = fr_(p)
            if -0.05 < t < 1.05 and abs(a) < wide + 14:
                if t > 0.9 or t < 0.05 or abs(a) > wide - 6: return "ink" if t > 0.97 or t < 0.015 or abs(a) > wide + 2 else "edge"
                if abs(t - 0.5) < 0.05 and (a / 30) % 1.0 < 0.3: return "rivet"
                return None
        return None
    def stud(x_, z_, k=26.0):   # a hex grid of round studs: the stud's lit centre, its dark ring, or None
        gz = z_ * k; gx = x_ * k + (0.5 if int(math.floor(gz)) % 2 else 0.0)
        r_ = math.hypot(gx % 1.0 - 0.5, gz % 1.0 - 0.5)
        return "hi" if r_ < 0.2 else ("ink" if r_ < 0.3 else None)
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        if base in ("plate", "gauntlet"):
            sd_, al, ad = psx_arm(p)
            if base == "gauntlet" or (ad < 0.14 and al > 0.12):   # plated sleeves: bands, studs along the outside
                if base == "plate":
                    band = (al * (6.0 if al < 1.0 else 5.0)) % 1.0
                    if band < 0.09 or 0.97 < al < 1.05: return C["ink"]
                    if band < 0.17: return lit(C["platel"], n, ao, metal=True, p=p)
                    if band > 0.86 and (al * 60) % 1.0 < 0.3: return C["platel"]
                b_ = blood(p, -0.05) if (al > 1.2 or base == "gauntlet") else None
                return b_ if b_ is not None else steel(n, ao, p)
            if z > HIPS.z - 0.03:   # the cuirass: lames over the belly, studs over the chest, a seam down the front
                t_ = (p - HIPS).dot(TU)
                if t_ < 0.2:
                    band = (t_ * 22) % 1.0
                    if band < 0.1: return C["ink"]
                    if band < 0.2: return lit(C["platel"], n, ao, metal=True, p=p)
                else:
                    if abs(x) < 0.006: return C["ink"]
                    st_ = stud(x, z)
                    if st_ == "hi": return lit(C["metal"], n, ao, metal=True, p=p)
                    if st_ == "ink": return C["ink"]
                return steel(n, ao, p, -0.18)
            if (z * 13) % 1.0 < 0.08: return C["ink"]   # legs: plate in bands, a bright lip
            if (z * 13) % 1.0 < 0.15: return lit(C["platel"], n, ao, metal=True, p=p)
            return steel(n, ao, p, -0.08)
        if base == "sabaton":
            if z < GROUND + 0.02: return C["ink"]
            if (y * 34) % 1.0 < 0.12: return C["ink"]
            if z < 0.1 + GROUND and _nz.noise(p * 40) > 0.1: return lit(C["mud"], n, ao, p=p)
            return lit(C["sabatonl"] if s_ > 0.5 else (C["sabaton"] if s_ > -0.2 else C["sabatond"]), n, ao, metal=True, p=p)
        if base == "helm":   # a bucket helm: a brow band, a grinning toothed mouth black-red inside, two small eyes, blood below
            q = p - centre; a = q.dot(FX); u = q.dot(FU); f = q.dot(FF)
            if f > 0.03:
                for sx_ in (-1, 1):
                    if math.hypot(a - 0.045 * sx_, u - 0.03) < 0.016: return C["hole"]
                lo = -0.085 + 0.022 * (1 - min(1.0, abs(a) / 0.066) ** 2); hi = lo + 0.05
                if abs(a) < 0.066 and lo < u < hi:
                    if abs(abs(a) - 0.066) < 0.004: return C["ink"]
                    if (u > hi - 0.016 or u < lo + 0.016) and (a * 62) % 1.0 < 0.62: return lit(C["bonel"], n, ao, p=p)   # a row of teeth above and below
                    return C["bloodd"] if _nz.noise(p * 50) > -0.2 else C["hole"]
                if abs(a) < 0.07 and -0.15 < u < lo and _nz.noise(Vector((a * 80, u * 14, 3))) > -0.2: return C["blood"] if _nz.noise(p * 80) > 0 else C["bloodd"]   # blood running down from the mouth
            if 0.07 < u < 0.085: return C["ink"] if abs(u - 0.0775) > 0.004 else lit(C["platel"], n, ao, metal=True, p=p)   # a brow band
            if abs(u - 0.0775) < 0.004 and 0 < (a * 40) % 1.0 < 0.25: return C["platel"]
            return steel(n, ao, p, -0.05)
        if base == "pauldron":   # pauldron plates, thigh plates, cops, gorget: rolled rims and rivets
            r_ = None
            for c_, pole, r0, e1 in DOMES:
                q = p - c_
                if q.length < 0.3 and n.dot(q.normalized()) > 0.2:   # the shell: a rolled rim, a ring of rivets, a band round the crown
                    th = math.degrees(q.angle(pole)) if q.length > 1e-6 else 0.0
                    ph = math.atan2(q.dot(pole.cross(e1)), q.dot(e1))
                    t_ = ("ink" if th > 76 else "edge") if th > 70 else ("rivet" if abs(th - 56) < 2.5 and (ph * 14 / (2 * math.pi)) % 1.0 < 0.3 else None)
                    if t_ is None and abs(th - 30) < 1.5: t_ = "ink"
                    if t_ is not None: return C["ink"] if t_ == "ink" else (lit(C["platel"], n, ao, metal=True, p=p) if t_ == "edge" else C["platel"])
                    return steel(n, ao, p, -0.1)
            for sx in PLS:
                pr_ = plate_rim(p, PLS[sx]) if (p - PLS[sx][0][0]).length < 0.45 else None
                if pr_ is not None:
                    r_ = pr_; break
            if r_ is None: r_ = rimmed(SHELLS, p, 100)
            if r_ is not None: return C["ink"] if r_ == "ink" else (lit(C["platel"], n, ao, metal=True, p=p) if r_ == "edge" else C["platel"])
            return steel(n, ao, p, -0.1)
        if base == "spike": return lit(C["metal"] if s_ > 0.3 else C["plate"], n, ao, metal=True, p=p) if blood(p, -0.25) is None else blood(p, -0.25)
        if base == "skull":
            c_ = min(SKC, key=lambda c: (p - c).length); q = p - c_
            if q.y < -0.01 and math.hypot(abs(q.x) - 0.011, q.z - 0.004) < 0.0065: return C["hole"]
            b_ = blood(p, -0.2)
            if b_ is not None: return b_
            return lit(C["skulll"] if s_ > 0.55 else (C["skull"] if s_ > -0.1 else C["skulld"]), n, ao, grime=0.2, p=p)
        if base == "mail":   # rings of mail: a lit ring and a dark gap on a staggered grid, blood in the lower half
            gz = z * 64; gx = x * 64 + (0.5 if int(math.floor(gz)) % 2 else 0.0); r_ = math.hypot(gx % 1.0 - 0.5, gz % 1.0 - 0.5)
            b_ = blood(p, -0.05) if z < HIPS.z else None
            if b_ is not None: return b_
            return lit(C["mailc"], n, ao, metal=True, p=p) if 0.18 < r_ < 0.42 else C["mailcd"]
        if base == "belt":
            return lit(C["beltl"] if s_ > 0.5 else (C["belt"] if s_ > -0.2 else C["beltd"]), n, ao, p=p)
        if base == "maul":   # the block: dark red-black iron, blood thick on the faces
            b_ = blood(p, 0.1)
            if b_ is not None: return b_
            return lit(C["maulcl"] if s_ > 0.5 else (C["maulc"] if s_ > -0.2 else C["maulcd"]), n, ao, metal=True, p=p)
        if base == "haft":   # a long iron-bound haft: dark bands at intervals
            t_ = (p - fL).dot(d)
            if (t_ * 14) % 1.0 < 0.14: return C["ink"]
            return lit(C["beltl"] if s_ > 0.55 else C["belt"], n, ao, p=p)
        if base == "capec":   # a torn dark cape: long folds, blood spatter, a darker edge toward the hem
            f_ = _nz.noise(Vector((x * 14, y * 14, z * 5)) + Vector((3, 1, 2)))
            b_ = blood(p, -0.1)
            if b_ is not None: return b_
            if z < HIPS.z - 0.26: return lit(C["capecd"], n, ao, p=p)
            return lit(C["capec"].lerp(C["capecl"] if f_ > 0 else C["capecd"], min(1.0, abs(f_) * 1.2)), n, ao, p=p)
        r = psx_kit(C, base, p, n, ao)
        return r if r is not None else lit(C.get(base, C["cloth"]), n, ao, p=p)
    PAINT = paint


def scripture_guardian():
    # Scripture Guardian (2026-12-17, Heretic mercenary, class C, 40 mm; GOLEM). On the owner's references (a tall hooded mass of
    # wet blue-grey cloth with a crown of dripping candles and two crosses, a small porcelain mask with a gilt sun-ray crown at
    # its side on a thin neck, pale thin arms hugging a huge gilt scroll-case and holding up a bleeding icon book, gilt icon
    # plaques and lanterns hung on the cloak), as cues only: the shapes, runes and pose are this project's own, and no
    # setting mark is drawn. Painted PSX look. A mask, neck, collar, sun-ray crown with a cross (Helmet); thin pale arms, the
    # cloak's inside (Body); the long cloak to the ground (Robe); a tall hump of dripping cloth behind the head, candles with
    # flames, two crosses (Back); icon plaques, lanterns, the icon book with its blood (Chest); the scroll-case (Weapon).
    global BODY_BUDGET, TEX_SIZES, PAINT, TWIST, LOOK
    BODY_BUDGET = 1100; TWIST, LOOK = 0, 0
    TEX_SIZES = {"Body": 1024, "Robe": 1024, "Helmet": 512, "Chest": 512, "Back": 1024, "Weapon": 1024}
    from mathutils import noise as _nz
    import bmesh as _bm
    import random as _random
    for k_, c_ in (("flesh", "9a90a8"), ("cloakc", "3a5260"), ("face", "d8d4cc"), ("gilt", "9a7a32"), ("ironc", "4a4642"), ("wax", "c8d4d8"), ("flame", "ffaa30"),
                   ("book", "5a4a32"), ("bloodm", "8a1812"), ("robe", "3a5260"), ("case", "b08a30")):
        M.setdefault(k_, mat(k_, c_, 0.3, 18))   # told apart when painted
    def pose(r):
        legs(r, L=(0.13, -0.05, 8), R=(-0.13, 0.04, 10), drop=0.0)
        human.aim(r, "spine03", P(0.0, -0.1, 1.38))
        human.aim(r, "neck01", P(0.0, -0.15, 1.45))
        human.reach(r, "L", P(0.4, -0.12, 1.12), P(0.1, -0.4, 1.0))      # the left hand hugs the scroll-case low down
        human.reach(r, "R", P(-0.42, -0.12, 1.2), P(-0.3, -0.38, 1.28))   # the right hand up at the icon book
    hands, hp, top = human_body(pose, coat=False, head=None, mitts="flesh", shape="male-young-minmuscle-minweight", tris=900,
                                dress={"foot": "robe", "shin": "robe", "thigh": "robe", "torso": "flesh", "hand": "flesh"})
    rnd = _random.Random(1218)
    human_ = bpy.data.objects["human"]
    for v in human_.data.vertices:   # gaunt but long: arms thin, the trunk narrow under the cloak
        sd_, al_, ad_ = psx_arm(v.co)
        if ad_ < 0.12 and al_ > 0.1: v.co -= v.normal * 0.006
    human_.data.update(); bpy.context.view_layer.update()
    toeless_feet("robe")
    def surf(o_, d_, out=0.0, ob=None):
        ok, at, *_ = (ob or human_).ray_cast(o_, d_.normalized())
        return None if not ok else at - d_.normalized() * out
    NX, NY, NZ = NECK.x, NECK.y, NECK.z
    # ---- the long cloak to the ground (Robe) ----
    module("Robe")
    robe = cloth_cone(0, NY + 0.02, NZ - 0.04, GROUND + 0.03, 0.29, 0.56, "robe", sy=0.9, ragged=0.1, rnd=rnd, tris=520, thick=0.012, rows=11)
    hem = hem_line(robe, 0.0, NY + 0.02)
    # ---- the hump of dripping cloth behind the head, the candles and the crosses (Back) ----
    module("Back")
    HZ0, HZ1 = NZ - 0.28, NZ + 0.54; HC = Vector((0.0, NY + 0.08, 0.0)); NR = 16; NJ = 14; vs = []
    def hump(t, a):   # the hump's surface at height fraction t, angle a: full over the shoulders, tapering, a rounded top
        base_ = 0.23 + 0.14 * math.sin(min(t / 0.3, 1.0) * math.pi / 2)
        taper_ = 1 - 0.55 * max(0.0, (t - 0.3) / 0.7) ** 1.1
        dome_ = math.sqrt(max(0.0, 1 - max(0.0, (t - 0.8) / 0.2) ** 2))
        r_ = base_ * taper_ * dome_ * (1 + 0.07 * math.sin(6 * a + 2.5 * t) + 0.035 * math.sin(11 * a - 4 * t))
        return Vector((HC.x + r_ * math.cos(a), HC.y + 0.03 * t + 0.8 * r_ * math.sin(a), HZ0 + (HZ1 - HZ0) * t))
    for j in range(NJ + 1):
        t = j / NJ * 0.985
        for k in range(NR): vs.append(tuple(hump(t, 2 * math.pi * k / NR) + Vector((rnd.uniform(-0.008, 0.008), rnd.uniform(-0.008, 0.008), 0))))
    top_c = len(vs); vs.append(tuple(Vector((HC.x, HC.y + 0.03, HZ1 + 0.005))))
    fs = [(j * NR + k, j * NR + (k + 1) % NR, (j + 1) * NR + (k + 1) % NR, (j + 1) * NR + k) for j in range(NJ) for k in range(NR)]
    fs += [(NJ * NR + k, NJ * NR + (k + 1) % NR, top_c) for k in range(NR)]
    me = bpy.data.meshes.new("hump"); me.from_pydata(vs, [], fs); me.validate()
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    for p_ in me.polygons: p_.use_smooth = True
    ho = bpy.data.objects.new("hump", me); scn.collection.objects.link(ho); add(ho, "cloakc")
    CANDLES = []
    for k in range(24):   # candles standing on the hump's top and shoulders, some tall, some stubs, a flame each
        t = rnd.uniform(0.6, 0.95) if k < 16 else rnd.uniform(0.3, 0.55); a = rnd.uniform(0.0, 2 * math.pi)
        b0 = hump(t, a) * (1.0 if t > 0.95 else 1.0); ln = rnd.uniform(0.04, 0.1)
        bar(b0 - Vector((0, 0, 0.01)), b0 + Vector((0, 0, ln)), 0.014, "wax", sides=5)
        _cone(b0 + Vector((0, 0, ln)), b0 + Vector((0, 0, ln + 0.034)), 0.011, 0.0, "flame", sides=4); CANDLES.append(b0 + Vector((0, 0, ln)))
    top = hump(1.0, 0.0) + Vector((0, 0, 0)); top = Vector((HC.x, HC.y + 0.03, HZ1))
    for base_, tip_, w_ in ((top + Vector((0.0, 0, -0.03)), top + Vector((0.03, 0, 0.24)), 0.012), (top + Vector((0.1, 0.0, -0.1)), top + Vector((0.27, 0.0, 0.1)), 0.011)):   # two crosses, one leaning
        bar(base_, tip_, w_, "ironc", sides=5); ax_ = (tip_ - base_).normalized(); mid_ = base_ + (tip_ - base_) * 0.72; cr_ = Vector((ax_.z, 0, -ax_.x)).normalized()
        bar(mid_ - cr_ * 0.075, mid_ + cr_ * 0.075, w_, "ironc", sides=5)
        for q_ in (tip_, mid_ - cr_ * 0.075, mid_ + cr_ * 0.075): sphere(tuple(q_), 0.019, "ironc", seg=6, rings=4)
    # ---- the mask, its thin neck and the sun-ray crown (Helmet) ----
    module("Helmet")
    MS = 1.25; MC = Vector((NX - 0.13, NY - 0.25, NZ + 0.02))
    _tube([Vector((NX - 0.03, NY - 0.02, NZ - 0.03)), (Vector((NX - 0.03, NY - 0.02, NZ - 0.03)) + MC - Vector((0, 0, 0.075))) / 2, MC - Vector((0, 0, 0.075))], 0.036, 0.03, "flesh", sides=6, sub=2)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.075, minor_radius=0.024, major_segments=12, minor_segments=5, location=tuple(MC - Vector((0, 0, 0.095)))); add(bpy.context.object, "gilt")   # the collar of gilt beads
    sphere(tuple(MC), 1, "face", scale=(0.075 * MS, 0.062 * MS, 0.1 * MS), seg=10, rings=7)
    sphere(tuple(MC - Vector((0, 0.017, 0.098))), 1, "face", scale=(0.052 * MS, 0.05 * MS, 0.05 * MS), seg=8, rings=5)   # the chin
    bpy.ops.mesh.primitive_torus_add(major_radius=0.113, minor_radius=0.016, major_segments=14, minor_segments=4, location=tuple(MC + Vector((0, 0.012, 0.069)))); add(bpy.context.object, "gilt")   # the crown's band
    for k in range(11):   # a sunburst of rays fanned behind and above the head
        an = math.radians(-85 + 17 * k); d_ = Vector((math.sin(an), 0.25, math.cos(an))).normalized(); b0 = MC + Vector((0, 0.05, 0.075)) + d_ * 0.105
        _cone(b0, b0 + d_ * (0.17 + (0.06 if k % 2 else 0.0)), 0.022, 0.0, "gilt", sides=4)
    bar(MC + Vector((0, 0.025, 0.16)), MC + Vector((0, 0.025, 0.34)), 0.02, "gilt", sides=5); bar(MC + Vector((-0.075, 0.025, 0.29)), MC + Vector((0.075, 0.025, 0.29)), 0.02, "gilt", sides=5)   # a cross on top
    # ---- the icon book held up, its blood; icon plaques and lanterns hung on the cloak (Chest) ----
    module("Chest")
    hr = hands["R"] if "R" in hands else FISTS["R"][0]
    BK = FISTS["R"][0] + Vector((-0.07, -0.07, 0.12))
    box(tuple(BK + Vector((0, 0.021, 0))), (0.21, 0.012, 0.28), "book")               # back board
    box(tuple(BK + Vector((0.006, 0.0, 0))), (0.19, 0.03, 0.262), "wax")              # the pages
    box(tuple(BK + Vector((0, -0.021, 0))), (0.21, 0.012, 0.28), "book")              # front board
    box(tuple(BK + Vector((-0.102, 0.0, 0))), (0.016, 0.054, 0.284), "book")          # the spine
    box(tuple(BK + Vector((0, -0.029, 0))), (0.15, 0.006, 0.21), "gilt")              # the gilt icon panel
    box(tuple(BK + Vector((0, -0.034, 0.01))), (0.022, 0.006, 0.15), "ironc"); box(tuple(BK + Vector((0, -0.034, 0.045))), (0.1, 0.006, 0.022), "ironc")   # a cross on it
    for cx_, cz_ in ((0.1, 0.138), (-0.1, 0.138), (0.1, -0.138), (-0.1, -0.138)): box(tuple(BK + Vector((cx_, -0.021, cz_))), (0.036, 0.016, 0.036), "gilt")   # corner caps
    for dx in (-0.045, 0.0, 0.05):   # three drips of blood off the book's lower edge
        _tube([BK + Vector((dx, -0.02, -0.15)), BK + Vector((dx, -0.03, -0.22 - 0.05 * abs(dx * 10))), BK + Vector((dx, -0.03, -0.3 - 0.06 * (dx > 0)))], 0.012, 0.007, "bloodm", sides=4, sub=2)
    module("Accent")   # a long ribbon in the seat colour hung from the book's lower edge
    cloth_panel([BK + Vector((0.075, -0.03, -0.17)), BK + Vector((0.045, -0.03, -0.17))], 0.4, "accent", out=Vector((0, -1, 0)), extra=(robe,), cols=2, rows=8, ragged=0.03, rnd=rnd, tris=40, thick=0.006)
    module("Chest")
    PLAQ = []
    for sx_, z_ in ((-0.14, 1.05), (0.17, 0.95), (-0.08, 0.8), (0.12, 0.7), (-0.02, 0.6), (0.17, 0.52)):   # gilt icon plaques flush on the cloak's front
        at_ = surf(Vector((sx_, -0.9, z_)), Vector((0, 1, 0)), 0.004, robe)
        if at_ is None: continue
        box(tuple(at_), (0.07, 0.012, 0.11), "gilt"); PLAQ.append(at_)
        sphere(tuple(at_ + Vector((0, 0.0, 0.065))), 0.014, "gilt", seg=5, rings=3)
    for sdir, z_ in ((1, 0.82), (-1, 0.74)):   # a lantern on a short chain at each side
        at_ = surf(Vector((sdir * 0.9, 0.0, z_)), Vector((-sdir, 0, 0)), 0.004, robe)
        if at_ is None: continue
        bar(at_, at_ - Vector((0, 0, 0.07)), 0.005, "gilt", sides=4); lc = at_ + Vector((sdir * 0.03, 0, -0.12))
        box(tuple(lc), (0.05, 0.05, 0.075), "gilt"); sphere(tuple(lc), 1, "flame", scale=(0.016, 0.016, 0.022), seg=5, rings=3)
        _cone(lc + Vector((0, 0, 0.037)), lc + Vector((0, 0, 0.085)), 0.04, 0.0, "gilt", sides=4)
    # ---- the scroll-case held across the body (Weapon) ----
    module("Weapon")
    fL = FISTS["L"][0]
    A = Vector((NX + 0.27, NY - 0.1, NZ + 0.12)); fLb = fL + Vector((0, 0.08, 0)); B = fLb + (fLb - A).normalized() * 0.52
    ax = (B - A).normalized(); L_ = (B - A).length
    bar(A, B, 0.068, "case", sides=10)
    for end_, sgn in ((A, -1), (B, 1)):   # domed caps, a finial on the top one
        sphere(tuple(end_), 1, "case", scale=(0.08, 0.08, 0.08), seg=10, rings=6)
    _cone(A - ax * 0.05, A - ax * 0.17, 0.03, 0.0, "gilt", sides=6)
    for t_ in (0.1, 0.9):   # bands near the ends
        c_ = A + ax * (L_ * t_); bpy.ops.mesh.primitive_torus_add(major_radius=0.071, minor_radius=0.012, major_segments=10, minor_segments=4, location=tuple(c_))
        o_ = bpy.context.object; o_.rotation_mode = 'QUATERNION'; o_.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(ax); add(o_, "gilt")
    module("Body")

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(flesh="9a90a8", fleshd="6a6078", fleshl="c0b8cc", cloakc="3a5260", cloakcd="1e2e38", cloakcl="5a7886", robe="34505e", robed="1a2c36", robel="587888",
                    face="d8d4cc", faced="a09a90", facel="f0ece4", hole="0a0808", wax="c8d4d8", waxd="8a9aa4", waxl="eef4f4", flame="ffaa30", ironc="4a4642", ironcd="26231f", ironcl="7a746c",
                    book="5a4a32", bookd="32281a", casec="b08a30", casecd="6a4e14", casecl="e0c060", verd="3a6a58")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def gold(n, ao, p, k_=0.62):   # gilt: bright on the lit side, darker in the hollows, verdigris, scratches
        s_ = n.dot(PSX_LIGHT)
        if _nz.noise(Vector((p.x * 36, p.y * 36, p.z * 36))) > k_: return lit(C["verd"], n, ao, p=p)
        if _nz.noise(p * 80) > 0.7: return lit(C["giltd"], n, ao, p=p)
        return lit(C["giltl"] if s_ > 0.5 else (C["gilt"] if s_ > -0.2 else C["giltd"]), n, ao, metal=True, p=p)
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        if base == "flesh":   # pale thin arms and hands: grey-violet, veins, a few stitches
            if ((p - JOINTS["lowerarm01.R"]).length < 0.2 or (p - JOINTS["lowerarm01.L"]).length < 0.2) and _nz.noise(p * 90) > 0.62: return lit(C["fleshd"], n, ao, p=p)
            b_ = psx_blood(C, p, -0.05)
            if b_ is not None and z > 1.0: return b_
            return lit(C["fleshl"] if s_ > 0.55 else (C["flesh"] if s_ > -0.15 else C["fleshd"]), n, ao, grime=0.1, p=p)
        if base == "robe": return psx_robe(C, "robe", p, n, ao, hem, blood=0.2, cx=0.0, cy=NY + 0.02)
        if base == "cloakc":   # the hump: wet cloth, wax running down it in long drips
            hh = (z - HZ0) / (HZ1 - HZ0)
            if hh > 0.4:
                dr = _nz.noise(Vector((x * 55, y * 55, z * 0.7)))
                if dr > 0.5 - 0.75 * (hh - 0.4) - (0.3 if hh > 0.9 else 0.0): return lit(C["wax"] if _nz.noise(p * 60) > -0.1 else C["waxl"], n, ao, p=p) if n.dot(PSX_LIGHT) > -0.3 else lit(C["waxd"], n, ao, p=p)
            b_ = psx_blood(C, p, 0.0)
            if b_ is not None and _nz.noise(p * 8) > 0.2: return b_
            fd_ = _nz.noise(Vector((x * 13, y * 13, z * 0.9)))   # long folds down the cloth
            return lit(C["cloakcl"] if (s_ > 0.55 and fd_ > -0.1) else (C["cloakcd"] if (s_ < -0.15 or fd_ < -0.35) else C["cloakc"]), n, ao, grime=0.2, p=p)
        if base == "wax":
            return lit(C["waxl"] if s_ > 0.3 else C["wax"], n, ao, p=p)
        if base == "flame":
            return (255, 190, 60, 1.0) if False else (*C["flame"], 1.0)   # a burning point (four values: glowing)
        if base == "face":   # porcelain: dark sockets, a slit mouth, red tears
            q = (p - MC) / MS; a = q.x; u = q.z; f = -q.y
            if f > 0.02:
                for sx_ in (-1, 1):
                    if math.hypot((a - 0.026 * sx_) / 0.015, (u - 0.012) / 0.011) < 1.0: return C["hole"]
                    if abs(a - 0.026 * sx_) < 0.005 and -0.07 < u < 0.0 and _nz.noise(Vector((a * 120, u * 9, 1))) > -0.4: return C["blood"] if _nz.noise(p * 90) > 0 else C["bloodd"]
                if abs(a) < 0.018 and abs(u + 0.043) < 0.003: return C["ink"]
                if abs(a) < 0.004 and -0.025 < u < 0.0: return C["faced"]
            return lit(C["facel"] if s_ > 0.55 else (C["face"] if s_ > -0.1 else C["faced"]), n, ao, p=p)
        if base == "gilt": return gold(n, ao, p)
        if base == "ironc": return lit(C["ironcl"] if s_ > 0.5 else (C["ironc"] if s_ > -0.2 else C["ironcd"]), n, ao, metal=True, p=p)
        if base == "book":   # an old board cover, a dark icon with a bleeding wound
            b_ = psx_blood(C, p, 0.15)
            if b_ is not None and abs(p.x - BK.x) < 0.1: return b_
            return lit(C["bookd"] if s_ < 0.2 else C["book"], n, ao, p=p)
        if base == "bloodm": return lit(C["blood"] if s_ > 0 else C["bloodd"], n, ao, p=p)
        if base == "case":   # the scroll-case: gilt, red bands near the ends, rows of small runes along it
            t_ = (p - A).dot(ax) / L_; q_ = p - A - ax * (t_ * L_); e1_ = ax.cross(Vector((0, 0, 1))).normalized(); e2_ = ax.cross(e1_).normalized()
            ph = math.atan2(q_.dot(e2_), q_.dot(e1_))
            if t_ < 0.06 or t_ > 0.94: return lit(C["charge"] if s_ > 0 else C["charged"], n, ao, p=p) if 0.01 < abs(t_ - (0.04 if t_ < 0.5 else 0.96)) < 0.05 else gold(n, ao, p)
            if 0.12 < t_ < 0.88 and ((t_ * 11) % 1.0) < 0.35 and ((ph * 5 / (2 * math.pi)) % 1.0) < 0.3: return C["ink"]
            return gold(n, ao, p, 0.7)
        r = psx_kit(C, base, p, n, ao)
        return r if r is not None else lit(C.get(base, C["cloth"]), n, ao, p=p)
    PAINT = paint


def barbed_wire_banshee():
    # Barbed Wire Banshee (2026-12-17, Heretic, class B, 32 mm, instead of a Chorister). On the owner's references (a
    # hooded wraith leaning forward over a heap of sandbags, a faceless dark cowl with glowing eyes, a long shroud that
    # tears into ragged flame-tipped tatters, barbed wire writhing round it in long loops, a spear, a leaning gravestone),
    # as cues only: the shapes, the wire and the pose are this project's own and no setting mark is drawn. Painted PSX
    # look. A lofted cowl whose tip streams back (Helmet); thin grey arms (Body); the shroud tearing into tatters over the
    # cairn of sandbags it rises from, its hem burning (Robe); long loops of barbed wire (Back); a gravestone, stakes and
    # the sandbags (Chest); a wired spear (Weapon); a rag tied under the blade (Accent).
    global BODY_BUDGET, TEX_SIZES, PAINT, TWIST, LOOK
    BODY_BUDGET = 1000; TWIST, LOOK = 6, -6
    TEX_SIZES = {"Body": 1024, "Robe": 1024, "Helmet": 1024, "Back": 1024, "Chest": 1024, "Weapon": 512}
    from mathutils import noise as _nz
    import random as _random
    import bmesh as _bm
    for k_, c_ in (("shroud", "2a3240"), ("hoodc", "232a38"), ("tatter", "2a3240"), ("wire", "4a3430"), ("barb", "7a746a"), ("bag", "6a6244"), ("tomb", "6a6e68"),
                   ("post", "3a4a3a"), ("shaft", "3a2e22"), ("blade", "8a8e92"), ("armc", "8a92a0"), ("ember", "ff7a20")):
        M.setdefault(k_, mat(k_, c_, 0.3, 18))   # told apart when painted
    def pose(r):
        legs(r, L=(0.07, 0.02, 4), R=(-0.07, 0.05, 6), heel={"L": 0.05, "R": 0.05})       # the feet together, down in the cairn
        human.aim(r, "spine03", P(0.0, -0.22, 1.37))                                       # leaning far forward over its prey
        human.aim(r, "neck01", P(0.0, -0.37, 1.43))
        human.reach(r, "R", P(-0.34, -0.14, 1.08), P(-0.3, -0.42, 1.02))                   # the right fist low and forward on the spear
        human.reach(r, "L", P(0.42, -0.1, 1.34), P(0.55, -0.42, 1.5))                      # the left hand clawing up and out
    hands, hp, top = human_body(pose, coat=False, head=None, mitts="flesh", shape="male-young-minmuscle-minweight", tris=900,
                                dress={"foot": "shroud", "shin": "shroud", "thigh": "shroud", "torso": "shroud", "hand": "armc"})
    rnd = _random.Random(1217)
    human_ = bpy.data.objects["human"]
    for v in human_.data.vertices:   # starved thin arms
        sd_, al_, ad_ = psx_arm(v.co)
        if ad_ < 0.12 and al_ > 0.1: v.co -= v.normal * 0.007
    human_.data.update(); bpy.context.view_layer.update()
    toeless_feet("shroud")
    def surf(o_, d_, out=0.0, ob=None):
        ok, at, *_ = (ob or human_).ray_cast(o_, d_.normalized())
        return None if not ok else at - d_.normalized() * out
    def spl(pts, n):   # Catmull-Rom through pts, n samples a span
        pts = [Vector(q) for q in pts]; out = []
        for i in range(len(pts) - 1):
            p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
            for k in range(n):
                t = k / n; out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t))
        out.append(pts[-1]); return out
    def frames(sm):
        d0 = (sm[1] - sm[0]).normalized(); nn = d0.orthogonal().normalized(); res = []
        for i, q in enumerate(sm):
            d = (sm[min(i + 1, len(sm) - 1)] - sm[max(i - 1, 0)]).normalized(); nn = (nn - d * nn.dot(d)).normalized(); res.append((q, d, nn, d.cross(nn)))
        return res
    def ribbon(pts, w0, w1, m, n=3, thick=0.006, ragged=0.0, side=None):
        # a flat torn strip along pts, its width w0 -> w1, two thin shells (no rim), the far end ragged
        sm = spl(pts, n); fr = frames(sm); vs = []; N_ = len(sm)
        sd = side if side is not None else Vector((1, 0, 0))
        for i, (q, d, nn, bn) in enumerate(fr):
            w = (w0 + (w1 - w0) * i / (N_ - 1)) * (1 + (rnd.uniform(-ragged, ragged) if ragged else 0.0))
            e = (sd - d * sd.dot(d)).normalized(); vs += [tuple(q - e * w), tuple(q + e * w)]
        fs = [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(N_ - 1)]
        me = bpy.data.meshes.new("rib"); me.from_pydata(vs, [], fs); me.validate()
        bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
        o = bpy.data.objects.new("rib", me); scn.collection.objects.link(o)
        sol = o.modifiers.new("sol", "SOLIDIFY"); sol.thickness = thick; sol.use_rim = False; sol.offset = 0.0
        for p_ in me.polygons: p_.use_smooth = True
        return add(o, m)
    def wire(pts, r=0.015, gap=0.06, m="wire", twist=0.016, n=4):
        # barbed wire: a twisted strand with a pair of crossed barbs every `gap`
        sm = spl(pts, n); fr = frames(sm); cs = []; acc = 0.0
        for i, (q, d, nn, bn) in enumerate(fr):
            a = i * 1.7
            cs.append(q + (nn * math.cos(a) + bn * math.sin(a)) * twist)
        _tube(cs, r, r * 0.8, m, sides=4, sub=1)
        for i in range(1, len(fr)):
            acc += (fr[i][0] - fr[i - 1][0]).length
            if acc >= gap:
                acc = 0.0; q, d, nn, bn = fr[i]; ang = rnd.uniform(0, math.pi)
                for s_ in (0, math.pi / 2):
                    e = nn * math.cos(ang + s_) + bn * math.sin(ang + s_)
                    _cone(q - e * 0.038, q + e * 0.038, 0.008, 0.0, "barb", sides=3)
    NX, NY, NZ = NECK.x, NECK.y, NECK.z
    fb = FACE_BOX; FM = fb["mid"]
    # ---- the cairn of sandbags it rises from, and a gravestone (Chest) ----
    module("Chest")
    bags = []
    for k, (bx, by, bz, bs, ba) in enumerate(((0.0, 0.08, 0.05, 1.0, 20), (0.2, 0.0, 0.05, 0.95, -35), (-0.2, 0.02, 0.05, 1.0, 55), (0.04, -0.17, 0.05, 0.95, 8),
                                              (0.1, 0.1, 0.15, 0.9, -15), (-0.1, -0.02, 0.17, 0.9, 40), (0.0, -0.05, 0.25, 0.85, 0))):
        o_ = sphere((bx, by, GROUND + bz + 0.035), 0.13 * bs, "bag", scale=(1.25, 0.8, 0.58), seg=8, rings=5)
        o_.rotation_euler = (0.1 * math.sin(k), 0.08 * math.cos(k), math.radians(ba)); bags.append(o_)
    box((0.26, -0.14, GROUND + 0.13), (0.05, 0.05, 0.2), "post", rot=(0, math.radians(-12), math.radians(20)))     # wire stakes with an eye
    box((-0.27, -0.18, GROUND + 0.14), (0.05, 0.05, 0.22), "post", rot=(0, math.radians(10), math.radians(-25)))
    for sx_, sy_, sz_ in ((0.26, -0.14, 0.2), (-0.27, -0.18, 0.21)):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.03, minor_radius=0.008, major_segments=8, minor_segments=4, location=(sx_, sy_, GROUND + sz_), rotation=(math.radians(90), 0, 0)); add(bpy.context.object, "post")
    tb = Vector((-0.32, 0.12, GROUND + 0.03))   # a leaning gravestone behind, its top arched, a cracked cross against it
    box(tuple(tb + Vector((0, 0, 0.14))), (0.17, 0.035, 0.26), "tomb", rot=(math.radians(-8), math.radians(10), math.radians(14)))
    sphere(tuple(tb + Vector((0.012, 0, 0.275))), 1, "tomb", scale=(0.085, 0.02, 0.07), seg=10, rings=5)
    # ---- the shroud, tearing into tatters over the cairn (Robe) ----
    module("Robe")
    def keep_(a, z):
        a_ = abs(math.remainder(a, 2 * math.pi)); zb = GROUND + 0.1
        return z > zb + 0.1 * abs(math.sin(3.5 * a_ + 0.6)) ** 1.5
    robe = cloth_cone(0, NY + 0.0, NZ - 0.2, GROUND + 0.06, 0.23, 0.36, "robe", sy=0.88, ragged=0.04, rnd=rnd, tris=1800, thick=0.01, rows=22, keep=keep_)
    SH = lambda z: 0.17 * max(0.0, (NZ - 0.2 - z) / (NZ - 0.2 - GROUND)) ** 1.3 * (1 - 0.6 * max(0.0, (NZ - 0.2 - z) / (NZ - 0.2 - GROUND)) ** 3)   # the shroud trails back as the figure leans forward
    for v in robe.data.vertices: v.co.y += SH(v.co.z)
    hem = hem_line(robe, 0.0, NY + 0.08)
    # long tatters streaming back and down from the hem and the shoulders, burning at their tips
    TAT = []
    for k in range(12):
        a = math.radians(rnd.choice([-1, 1]) * rnd.uniform(75, 178)); r0 = 0.3
        st = Vector((math.sin(a) * r0 * 0.95, NY - math.cos(a) * r0 * 0.8, GROUND + rnd.uniform(0.34, 0.62))); st.y += SH(st.z)
        ln = rnd.uniform(0.4, 0.62); bk = Vector((math.sin(a) * rnd.uniform(0.08, 0.2), rnd.uniform(0.24, 0.42), 0))
        pts = [st - Vector((0, 0, 0.03)), st + Vector((bk.x * 0.5, 0.06 + bk.y * 0.3, -ln * 0.25)), st + Vector((bk.x, 0.12 + bk.y * 0.7, -ln * 0.55)),
               st + Vector((bk.x * 1.2, 0.1 + bk.y, -ln * 0.85)), st + Vector((bk.x * 1.3, 0.08 + bk.y * 1.1, -ln))]
        for q_ in pts: q_.z = max(q_.z, GROUND + 0.09)
        ribbon(pts, 0.085, 0.008, "tatter", ragged=0.25, side=Vector((math.cos(a), math.sin(a) * 0.4, 0)).normalized()); TAT.append(pts)
    el = JOINTS["lowerarm01.L"].copy(); ua = JOINTS["upperarm01.L"].copy()   # a torn sleeve hanging from the raised left arm
    for k, off in enumerate((0.0, 0.05)):
        ribbon([ua.lerp(el, 0.5) + Vector((0.02, 0.03 * k, 0.0)), el + Vector((0.07 + off, 0.06, -0.08)), el + Vector((0.1 + off, 0.12, -0.26)), el + Vector((0.08 + off, 0.2, -0.44 - 0.06 * k))],
               0.06, 0.008, "tatter", ragged=0.2, side=Vector((0, 1, 0)))
    # ---- the cowl (Helmet): a lofted hood, its tip streaming back, a dark hollow where the face is ----
    module("Helmet")
    HC = FM.copy(); HC.z = NZ + 0.1
    cl = [Vector((NX, NY + 0.06, NZ - 0.3)), Vector((NX, NY + 0.02, NZ - 0.09)), HC + Vector((0, 0.01, -0.07)), HC + Vector((0, 0.0, 0.0)), HC + Vector((0, 0.045, 0.09)),
          HC + Vector((0, 0.13, 0.15)), HC + Vector((0, 0.25, 0.15)), HC + Vector((0, 0.36, 0.1))]
    RAD = [0.21, 0.265, 0.185, 0.14, 0.12, 0.1, 0.06, 0.0]
    sm = spl(cl, 6); fr = frames(sm); NR = 16; vs = []; Ns = len(sm)
    def radius(t):
        x = t * (len(RAD) - 1); i = min(int(x), len(RAD) - 2); f = x - i; return RAD[i] * (1 - f) + RAD[i + 1] * f
    for i, (q, d, nn, bn) in enumerate(fr):
        t = i / (Ns - 1); r_ = radius(t)
        lat = Vector((1, 0, 0)); lat = (lat - d * lat.dot(d)).normalized(); dep = d.cross(lat)
        for k in range(NR):
            a = 2 * math.pi * k / NR; o_ = lat * math.cos(a) * r_ + dep * math.sin(a) * r_ * 0.88
            fa = max(0.0, -o_.y / max(r_, 1e-6))                      # how far it faces front
            if 0.22 < t < 0.62 and fa > 0.4: o_ *= 1.0 - 0.34 * ((fa - 0.4) / 0.6) * math.sin(math.pi * (t - 0.22) / 0.4)   # the hollow
            if t > 0.55: o_.x *= 1.0 - 0.3 * (t - 0.55)
            vs.append(tuple(q + o_ + Vector((rnd.uniform(-0.004, 0.004), rnd.uniform(-0.004, 0.004), rnd.uniform(-0.004, 0.004)))))
    fs = [(i * NR + k, i * NR + (k + 1) % NR, (i + 1) * NR + (k + 1) % NR, (i + 1) * NR + k) for i in range(Ns - 1) for k in range(NR)]
    me = bpy.data.meshes.new("cowl"); me.from_pydata(vs, [], fs); me.validate()
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    for p_ in me.polygons: p_.use_smooth = True
    co_ = bpy.data.objects.new("cowl", me); scn.collection.objects.link(co_); add(co_, "hoodc")
    # the cowl's cloak edge: two ragged tails off its back, streaming
    for sx in (-1, 1):
        ribbon([HC + Vector((0.09 * sx, 0.08, -0.04)), HC + Vector((0.13 * sx, 0.2, -0.06)), HC + Vector((0.18 * sx, 0.36, -0.14)), HC + Vector((0.2 * sx, 0.52, -0.3))],
               0.034, 0.004, "hoodc", ragged=0.2, side=Vector((0, 0, 1)))
    # ---- the wired spear (Weapon) ----
    module("Weapon")
    fR = FISTS["R"][0]; dR = FISTS["R"][1]
    a_ = fR - Vector((0.0, -0.1, 0.2)) * 0.9 - Vector((0, 0, 0)); a_ = fR + Vector((0.1, 0.5, -0.36))     # the butt back and down
    b_ = fR + Vector((-0.08, -0.52, 0.36))                                                                      # the head forward and up
    ax = (b_ - a_).normalized(); Ls = (b_ - a_).length
    bar(a_, b_, 0.011, "shaft", sides=6)
    _cone(b_ - ax * 0.02, b_ + ax * 0.27, 0.045, 0.0, "blade", sides=4)   # a leaf blade
    box(tuple(b_ - ax * 0.03), (0.07, 0.07, 0.012), "blade", rot=(0, 0, 0))
    bar(b_ - ax * 0.05, b_ - ax * 0.02, 0.02, "barb", sides=6)
    for t_ in (0.2, 0.5):   # wire wound round the shaft
        c_ = a_ + ax * (Ls * t_)
    WSP = [a_ + ax * (Ls * (0.15 + 0.62 * i / 20)) + (Vector((0.026 * math.cos(i * 1.9), 0, 0.026 * math.sin(i * 1.9)))) for i in range(21)]
    module("Back")
    # ---- barbed wire (Back): long loops writhing out from the hands, shoulders and hood, ending in curls ----
    WIRES = []
    fL = FISTS["L"][0]
    def loop(st, pts_rel, r=0.015):
        pts = [st] + [st + q * 0.72 for q in pts_rel]; WIRES.append(pts); wire(pts, r=r)
    loop(fL + Vector((0, 0.02, 0)), [Vector((0.1, 0.06, 0.12)), Vector((0.24, 0.16, 0.22)), Vector((0.32, 0.2, 0.06)), Vector((0.26, 0.08, -0.1)), Vector((0.14, 0.04, -0.04)), Vector((0.12, 0.12, 0.04))])
    loop(fL + Vector((0.0, 0.02, 0.0)), [Vector((0.0, 0.14, 0.08)), Vector((-0.1, 0.3, 0.2)), Vector((-0.22, 0.34, 0.34)), Vector((-0.34, 0.26, 0.4)), Vector((-0.36, 0.14, 0.3)), Vector((-0.28, 0.14, 0.26))])
    loop(fR + Vector((0, 0.02, 0)), [Vector((-0.1, 0.08, 0.0)), Vector((-0.24, 0.05, 0.14)), Vector((-0.34, 0.1, 0.04)), Vector((-0.38, 0.22, -0.12)), Vector((-0.28, 0.28, -0.2)), Vector((-0.2, 0.22, -0.14))])
    sh_ = surf(Vector((0.5, 0.1, NZ - 0.02)), Vector((-1, 0, 0)), -0.01, robe) or Vector((0.2, 0.1, NZ))
    loop(sh_, [Vector((0.08, 0.14, 0.1)), Vector((0.16, 0.3, 0.2)), Vector((0.1, 0.46, 0.26)), Vector((0.0, 0.5, 0.16)), Vector((-0.03, 0.42, 0.08))])
    sh2 = surf(Vector((-0.5, 0.15, NZ - 0.12)), Vector((1, 0, 0)), -0.01, robe) or Vector((-0.2, 0.15, NZ - 0.1))
    loop(sh2, [Vector((-0.08, 0.16, -0.08)), Vector((-0.16, 0.34, -0.16)), Vector((-0.22, 0.46, -0.3)), Vector((-0.14, 0.52, -0.38))])
    # wire coiled round the waist, round the base stakes and across the gravestone and bags
    for zz, ph in ((GROUND + 0.42, 0.0), (GROUND + 0.28, 1.0)):
        ring = [Vector((0.3 * math.sin(a + ph), NY - 0.27 * math.cos(a + ph), zz + 0.03 * math.sin(2 * a + ph))) for a in [i * 0.55 for i in range(12)]]
        WIRES.append(ring); wire(ring, r=0.01, gap=0.09)
    wire([Vector((0.26, -0.14, GROUND + 0.2)), Vector((0.12, -0.28, GROUND + 0.1)), Vector((-0.05, -0.3, GROUND + 0.18)), Vector((-0.2, -0.28, GROUND + 0.12)), Vector((-0.27, -0.18, GROUND + 0.21))], r=0.01)
    wire([Vector((0.26, -0.14, GROUND + 0.2)), Vector((0.36, 0.0, GROUND + 0.14)), Vector((0.3, 0.2, GROUND + 0.2)), Vector((0.0, 0.3, GROUND + 0.14)), Vector((-0.2, 0.26, GROUND + 0.16)), Vector((-0.3, 0.12, GROUND + 0.22))], r=0.01)
    module("Weapon"); wire(WSP, r=0.008, gap=0.07, twist=0.0)
    module("Accent")
    cloth_panel([a_ + ax * (Ls * 0.82) + Vector((0.01, 0, 0)), a_ + ax * (Ls * 0.82) + Vector((0.1, 0, 0))], 0.34, "accent", out=Vector((1, 0, 0)), cols=3, rows=10, ragged=0.07, rnd=rnd, tris=40, thick=0.006)
    module("Body")
    for k, sp in enumerate((-0.5, -0.17, 0.17, 0.5)):   # long claws on the left hand, spread
        d_ = Vector((sp * 0.5, -1.0, 0.25 + 0.15 * abs(sp))).normalized(); _cone(fL + d_ * 0.02, fL + d_ * 0.13, 0.012, 0.0, "armc", sides=4)

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(shroud="2e3848", shroudd="161c28", shroudl="4a586c", tatter="2e3848", tatterd="161c28", tatterl="4a586c", hoodc="2a3242", hoodcd="12161e", hoodcl="48566a",
                    armc="8a92a0", armcd="565e6c", armcl="b0b8c4", wire="4e3a34", wired="261a16", wirel="7a5a48", barb="8e877a", barbd="4a453e", bag="6a6244", bagd="3e3a26", bagl="8a8058",
                    tomb="6a6e68", tombd="3e423e", tombl="8a8e86", post="3a4a3a", postd="1e281e", shaft="3a2e22", shaftd="1e1610", blade="9a9ea2", bladed="505458", ember="ff7a20", embed="c83a10",
                    hole="050508", eye="ff5a18", moss="3e5a34")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def flame_fade(p, n, ao, base_k, t):   # the hem burning: slate to red to orange, charred holes, glowing embers at the very edge
        if t <= 0.02: return None
        c = C[base_k].lerp(C["charged"], min(1.0, t * 1.5)) if t < 0.5 else C["charge"].lerp(C["embed"], (t - 0.5) * 1.6)
        if t > 0.88 and _nz.noise(p * 60) > 0.3: return (*C["ember"], 1.0)
        if t > 0.35 and _nz.noise(p * 40 + Vector((3, 3, 3))) > 0.62: return C["hole"]
        return lit(c, n, ao, p=p)
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; x, y, z = p.x, p.y, p.z; s_ = n.dot(PSX_LIGHT)
        if base == "armc":   # grey, bloodless arms and claws
            return lit(C["armcl"] if s_ > 0.55 else (C["armc"] if s_ > -0.15 else C["armcd"]), n, ao, grime=0.15, p=p)
        if base in ("shroud", "robe"):
            aa = math.atan2(p.x, -(p.y - NY - 0.08)); thr = GROUND + 0.4 + 0.16 * abs(math.sin(4.0 * aa + 0.7)) ** 0.7 + 0.05 * _nz.noise(Vector((aa * 3, 0, 0)))
            t = max(0.0, min(1.0, (thr - p.z) / 0.2)) if base == "robe" else 0.0
            fl = flame_fade(p, n, ao, "shroud", t) if base == "robe" else None
            if fl is not None: return fl
            fd = _nz.noise(Vector((x * 14, y * 14, z * 1.1)))
            b_ = psx_blood(C, p, 0.05)
            if b_ is not None and base == "robe" and _nz.noise(p * 6) > 0.4: return b_
            return lit(C["shroudl"] if (s_ > 0.55 and fd > -0.15) else (C["shroudd"] if (s_ < -0.15 or fd < -0.4) else C["shroud"]), n, ao, grime=0.2, p=p)
        if base == "tatter":   # the streamers: burning from about the knee down
            t = max(0.0, min(1.0, (GROUND + 0.62 - z) / 0.4)) ** 0.9
            fl = flame_fade(p, n, ao, "tatter", t)
            if fl is not None: return fl
            return lit(C["tatterl"] if s_ > 0.5 else (C["tatter"] if s_ > -0.15 else C["tatterd"]), n, ao, grime=0.2, p=p)
        if base == "hoodc":   # the cowl: wet dark cloth; in front a black hollow with two ember eyes
            q = p - HC
            if q.y < -0.04 and (q.x / 0.066) ** 2 + ((q.z + 0.005) / 0.1) ** 2 < 1.0:
                for sx_ in (-1, 1):
                    if math.hypot((q.x - 0.036 * sx_) / 0.018, (q.z - 0.012) / 0.011) < 1.0: return (*C["eye"], 1.0)
                    if math.hypot((q.x - 0.036 * sx_) / 0.03, (q.z - 0.012) / 0.02) < 1.0: return C["embed"] * 0.5
                return C["hole"]
            fd = _nz.noise(Vector((x * 16, y * 6, z * 12)))
            return lit(C["hoodcl"] if (s_ > 0.55 and fd > -0.1) else (C["hoodcd"] if (s_ < -0.15 or fd < -0.4) else C["hoodc"]), n, ao, grime=0.15, p=p)
        if base == "wire": return lit(C["wirel"] if s_ > 0.5 else (C["wire"] if s_ > -0.2 else C["wired"]), n, ao, metal=True, p=p)
        if base == "barb": return lit(C["barb"] if s_ > -0.1 else C["barbd"], n, ao, metal=True, p=p)
        if base == "bag":   # old sandbags: sacking, mud, moss
            if _nz.noise(p * 14) > 0.55: return lit(C["moss"], n, ao, p=p)
            if abs(math.sin(p.x * 70 + p.z * 40)) > 0.97: return C["bagd"]
            return lit(C["bagl"] if s_ > 0.5 else (C["bag"] if s_ > -0.15 else C["bagd"]), n, ao, grime=0.35, p=p)
        if base == "tomb":
            if _nz.noise(p * 10) > 0.5: return lit(C["moss"], n, ao, p=p)
            return lit(C["tombl"] if s_ > 0.5 else (C["tomb"] if s_ > -0.15 else C["tombd"]), n, ao, grime=0.2, p=p)
        if base == "post": return lit(C["post"] if s_ > -0.1 else C["postd"], n, ao, metal=True, grime=0.2, p=p)
        if base == "shaft": return lit(C["shaft"] if s_ > 0 else C["shaftd"], n, ao, p=p)
        if base == "blade": return lit(C["blade"] if s_ > 0.1 else C["bladed"], n, ao, metal=True, p=p)
        r = psx_kit(C, base, p, n, ao)
        return r if r is not None else lit(C.get(base, C["cloth"]), n, ao, p=p)
    PAINT = paint


def pilgrim():
    # Pilgrim (an original figure, not used by any unit): a tall pointed iron hood over the whole head (eye slit,
    # riveted rim, a cross) on a ragged sackcloth hood, a long torn robe caked in mud, a rope belt with a rosary, a
    # tabard (seat colour) with a bone cross, rag-wrapped bare feet, a nail-studded club raised in the right hand and an
    # iron cross held out in the left.
    def pose(r):
        human.reach(r, "R", P(-0.3, -0.02, 1.12), P(-0.3, -0.24, 1.3))
        human.reach(r, "L", P(0.25, -0.16, 1.08), P(0.14, -0.36, 1.18))
    hands, hp, top = human_body(pose, dress={"foot": "skin", "shin": "rags", "thigh": "robe", "torso": "robe"})
    import random; rnd = random.Random(1916)
    robe_and_tabard(rnd)
    # sackcloth hood over the shoulders, then the pointed iron hood
    c = Vector((hp.x, hp.y - 0.03, top.z))
    bpy.ops.mesh.primitive_cone_add(vertices=14, radius1=0.24, radius2=0.11, depth=0.2, end_fill_type='NOTHING', location=(c.x, c.y, 1.42))
    h = bpy.context.object; h.scale = (1, 0.85, 1); h.modifiers.new("sol", "SOLIDIFY").thickness = 0.01; add(h, "rags")
    # narrow and tall: a close-fitting iron hood (oval, just wider than the head) rising straight to the crown, then a
    # long spike
    base = top.z - 0.34; crown = top.z + 0.01; tip = top.z + 0.42
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.112, depth=crown - base, location=(c.x, c.y, (base + crown) / 2))
    o = bpy.context.object; o.scale = (1, 1.18, 1); add(o, "iron")
    bpy.ops.mesh.primitive_cone_add(vertices=12, radius1=0.112, radius2=0.0, depth=tip - crown, location=(c.x, c.y, (crown + tip) / 2))
    cap = bpy.context.object; cap.scale = (1, 1.18, 1); add(cap, "iron")
    bpy.ops.mesh.primitive_torus_add(major_radius=0.115, minor_radius=0.012, major_segments=12, minor_segments=4, location=(c.x, c.y, base + 0.01))
    bpy.context.object.scale = (1, 1.18, 1); add(bpy.context.object, "metal")
    for a in range(8):   # rivets round the rim
        ang = a * math.pi / 4
        sphere((c.x + math.cos(ang)*0.118, c.y + math.sin(ang)*0.139, base + 0.03), 0.008, "brass", seg=4, rings=3)
    ez = top.z - 0.12   # eye slit, with a cross above it
    box((c.x, c.y - 0.128, ez), (0.12, 0.03, 0.024), "dark")
    box((c.x, c.y - 0.125, ez + 0.1), (0.02, 0.02, 0.11), "brass"); box((c.x, c.y - 0.122, ez + 0.12), (0.075, 0.02, 0.02), "brass")
    # club: a short shaft and a heavy head bound with iron and studded with nails
    hr = hands["R"]; d = (Vector((-0.25, -0.35, 1.0))).normalized()
    head = hr + d*0.3
    bar(hr - d*0.1, head, 0.022, "wood")
    bar(head - d*0.03, head + d*0.2, 0.055, "wood", sides=8)
    bar(head + d*0.03, head + d*0.08, 0.06, "iron", sides=8)
    for i in range(10):
        ang = i * 2.4; along = 0.06 + (i % 3) * 0.045
        side = d.cross(Vector((math.cos(ang), math.sin(ang), 0))).normalized()
        p = head + d*(along + 0.02)
        bar(p + side*0.045, p + side*0.095, 0.008, "metal", sides=4)
    # iron cross held out in the left hand
    hl = hands["L"] + Vector((0, -0.03, 0))
    bar(hl - Vector((0, 0, 0.1)), hl + Vector((0, 0, 0.3)), 0.022, "iron", sides=4)
    bar(hl + Vector((-0.12, 0, 0.17)), hl + Vector((0.12, 0, 0.17)), 0.022, "iron", sides=4)

exec(compile(open(os.path.join(HERE, "figures_court.py")).read(), os.path.join(HERE, "figures_court.py"), "exec"), globals())   # the Court's: COURT
exec(compile(open(os.path.join(HERE, "figures_court_praetor.py")).read(), os.path.join(HERE, "figures_court_praetor.py"), "exec"), globals())
for f_ in ("figures_sultanate.py", "figures_sultanate_sapper.py", "figures_sultanate_janissary.py", "figures_sultanate_assassin.py", "figures_sultanate_alchemist.py", "figures_sultanate_brazen_bull.py", "figures_sultanate_lion.py", "figures_cult_plague_thrall.py", "figures_sultanate_mamluk_faris.py", "figures_cult_plague_knight.py", "figures_cult_plague_hound.py", "figures_cult_fly_herald.py", "figures_cult_amalgam.py"): exec(compile(open(os.path.join(HERE, f_)).read(), f_, "exec"), globals())   # figures in files of their own, written in this one's names
exec(compile(open(os.path.join(HERE, "figures_pilgrims_anti_tank_hunter.py")).read(), "figures_pilgrims_anti_tank_hunter.py", "exec"), globals())
exec(compile(open(os.path.join(HERE, "figures_pilgrims_ammunition_monk.py")).read(), "figures_pilgrims_ammunition_monk.py", "exec"), globals())
exec(compile(open(os.path.join(HERE, "figures_pilgrims_battlefield_sister.py")).read(), "figures_pilgrims_battlefield_sister.py", "exec"), globals())
exec(compile(open(os.path.join(HERE, "figures_pilgrims_observer.py")).read(), "figures_pilgrims_observer.py", "exec"), globals())
exec(compile(open(os.path.join(HERE, "figures_pilgrims_witchburner.py")).read(), "figures_pilgrims_witchburner.py", "exec"), globals())
exec(compile(open(os.path.join(HERE, "figures_cult_corpse_guard.py")).read(), "figures_cult_corpse_guard.py", "exec"), globals())
exec(compile(open(os.path.join(HERE, "figures_cult_bloated_lord.py")).read(), "figures_cult_bloated_lord.py", "exec"), globals())
exec(compile(open(os.path.join(HERE, "figures_sultanate_yuzbasi.py")).read(), "figures_sultanate_yuzbasi.py", "exec"), globals())
exec(compile(open(os.path.join(HERE, "figures_mercenary_combat_biologist.py")).read(), "figures_mercenary_combat_biologist.py", "exec"), globals())
{**COURT, **FIG_SULTANATE, **FIG_CULT, "anti-tank-hunter": anti_tank_hunter, "ammunition-monk": ammunition_monk, "battlefield-sister": battlefield_sister, "observer": observer, "witchburner": witchburner, "rifleman": rifleman, "skirmisher": skirmisher, "shield": shield, "standard": standard, "pilgrim": pilgrim, "trench-pilgrim": trench_pilgrim, "stigmatic-nun": stigmatic_nun, "ecclesiastic-prisoner": ecclesiastic_prisoner, "war-prophet": war_prophet, "castigator": castigator, "reliquary-walker": reliquary_walker, "sanctified-giant": sanctified_giant, "yeoman": yeoman, "shock-trooper": shock_trooper, "lieutenant": lieutenant, "blind-marksman": blind_marksman, "trench-cleric": trench_cleric, "combat-engineer": combat_engineer, "mechanized-heavy-infantry": mechanized_heavy_infantry, "combat-medic": combat_medic, "holy-warrior": holy_warrior, "heretic-trooper": heretic_trooper, "heretic-priest": heretic_priest, "brand-sworn-heavy-infantry": brand_sworn, "assault-beast": assault_beast, "wretched": wretched, "night-commando": night_commando, "chorister": chorister, "bombard-witch": bombard_witch, "goetic-warlock": goetic_warlock, "sin-eater": sin_eater, "scripture-guardian": scripture_guardian, "barbed-wire-banshee": barbed_wire_banshee}[role]()
def join(objs, name):
    for o in objs:
        bpy.context.view_layer.objects.active = o
        for mdf in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=mdf.name)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join()
    o = bpy.context.object; o.name = name; o.data.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return o
def tris(o): return sum(len(p.vertices)-2 for p in o.data.polygons)
def only(o):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
OBJS = {name: join(parts, name) for name, parts in MODULES.items() if parts}
B, A = OBJS["Body"], OBJS["Accent"]
# the body's budget: 1,400 triangles alone, 1,000 when the equipment is in modules (docs/art-pipeline.md)
BUDGET = BODY_BUDGET or (1400 if len(OBJS) == 2 else 1000)
only(B); t = tris(B); r = BUDGET / t
while t > BUDGET:   # the head and hands ("head" group) are kept as they are
    d = B.modifiers.new("d","DECIMATE"); d.ratio = r; d.vertex_group = "head"; d.invert_vertex_group = True
    bpy.ops.object.modifier_apply(modifier="d"); t = tris(B); r = BUDGET / t * 0.98
scn.render.engine = 'CYCLES'; scn.cycles.device = 'CPU'; scn.render.bake.margin = 4   # a wider margin, so no tiny UV island samples an unbaked (black) texel
if GROUND > 0:   # the leg landmarks the painters read, lowered as the painted leg points are (legs_down, below)
    for k_ in JOINTS:
        if k_.startswith(("lowerleg", "foot")): JOINTS[k_] = JOINTS[k_] - Vector((0, 0, GROUND * (1 - sstep((JOINTS[k_].z - 0.5) / 0.4))))
# The seat-colour parts' own definition (2026-11-17, the owner: "all the cloaks need to have more definition in them.
# right now they are just flat red or blue"): a grey texture the client multiplies with the seat colour (and with the
# Accent's baked shading in its vertex colours), so the colour stays the seat's and only its light and dark are painted.
# Cloth (its material "accentcloth": draped, a sash, a pennant, a tabard) gets folds down its hang, weave, stitched seams, a
# turned and stitched hem, a frayed edge, stains, blood and mud low down; a solid part (a helmet, a plate, a cap) grain,
# scuffs and grime. Kept light: 1.0 is the plain seat colour.
HEM = None
def accent_cloth(m, p, n, ao, tx, ty):
    from mathutils import noise as nz
    if not m.startswith("accentcloth"):   # a solid part
        g = 0.95 * (1 + 0.035 * nz.noise(p * 140))
        if nz.noise(p * 30 + Vector((5, 2, 9))) > 0.55: g *= 0.8                       # scuffs
        if nz.noise(Vector((p.x * 40, p.y * 40, p.z * 6))) > 0.5: g *= 0.86             # grime run down it
        return (g, g, g)
    f = nz.noise(Vector((p.x * 16, p.y * 16, p.z * 2.2)))                               # folds, long down the hang
    g = 0.88 + 0.22 * f                                                                  # the troughs dark, the ridges lit
    if -0.06 < f < 0.0: g *= 0.7                                                         # the crease at the bottom of a fold
    elif f > 0.35: g = 1.0                                                               # light caught on the ridge
    g *= 1 + 0.04 * nz.noise(p * 150)                                                    # weave
    a_ = (math.atan2(p.x, -p.y) * 0.2 / 0.2) % 1.0                                       # panels sewn together down the hang (closer, a shoulder cape read as a web)
    if abs(a_ - 0.5) < 0.035: g *= 0.62
    elif abs(a_ - 0.5) < 0.07 and (p.z * 140) % 1.0 < 0.45: g *= 0.72                   # their stitching
    d = HEM.find(p)[2] if HEM is not None else 1.0
    if d < 0.006: g *= 0.5                                                               # the frayed edge
    elif d < 0.03:                                                                       # the turned hem, stitched
        g *= 0.78
        if abs(d - 0.022) < 0.0025 and ((p.x + p.y + p.z) * 170) % 1.0 < 0.5: g *= 0.55
    if nz.noise(p * 9 + Vector((3, 7, 1))) > 0.5: g *= 0.82                              # stains
    if nz.noise(p * 45) > 0.62: g *= 0.55                                                # blood
    k_ = max(0.0, (0.6 - p.z) / 0.45)
    if k_ > 0 and nz.noise(p * Vector((14, 14, 8)) + Vector((2, 7, 1))) > 0.5 - k_ * 0.4: g *= 0.62   # mud up from the ground
    g = max(0.3, min(1.0, g)); g += (1 - g) * (ACCENT_LIFT(p) if ACCENT_LIFT is not None else 0.0); return (g, g, g)
DENSITY = int(os.environ.get("FIG_DENSITY") or globals().get("DENSITY_OF") or (TEX_SIZES or {}).get("density", 900))   # (a figure may ask for less, and a quick look at the paint)
def drawn_scale():   # inches as the game draws them (client/assets/catalog.json) to one metre of the build
    import json
    zs = [v_.co.z for o_ in OBJS.values() for v_ in o_.data.vertices]; tall = 1.1
    if BARE: return 0.70   # (a man's: its own entry's height is with the weapon it was sculpted with)
    try:
        for e_ in json.load(open(os.path.join(HERE, "..", "..", "client", "assets", "catalog.json")))["entries"].values():
            if isinstance(e_, dict) and e_.get("file") == f"units/{role}.glb": tall = e_.get("height", 1.1)
    except OSError: pass
    return tall / (max(zs) - min(zs))
SCALE_DRAWN = drawn_scale()
for name, o in OBJS.items():
    only(o)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.quads_convert_to_tris()
    if name == "Accent":   # the cloth's edges, for its hems: open edges, and the sharp rim of a cloth solidified with one
        from collections import Counter
        from mathutils.kdtree import KDTree
        bpy.ops.object.mode_set(mode='OBJECT'); me_ = o.data
        cl_ = {i_ for i_, m_ in enumerate(me_.materials) if m_.name.startswith("accentcloth")}
        fk_ = {}
        for p_ in me_.polygons:
            if p_.material_index in cl_:
                for k in p_.edge_keys: fk_.setdefault(k, []).append(p_.normal)
        pts_ = []
        for (a0, b0), ns_ in fk_.items():
            if len(ns_) == 1 or ns_[0].dot(ns_[1]) < 0.17:   # open, or folded sharper than 80 degrees: a rim (not a lofted cape's rings)
                va, vb = me_.vertices[a0].co, me_.vertices[b0].co; n_ = max(1, int((vb - va).length / 0.004))
                pts_ += [va.lerp(vb, i_ / n_) for i_ in range(n_ + 1)]
        if pts_:
            HEM = KDTree(len(pts_))
            for i_, q_ in enumerate(pts_): HEM.insert(q_, i_)
            HEM.balance()
        bpy.ops.object.mode_set(mode='EDIT')
    # packed tight (2026-11-12): the default packing left half the texture empty, so painted lines fell under a texel
    bpy.ops.uv.smart_project(angle_limit=math.radians(globals().get("UV_ANGLE", 60)), island_margin=0.03)
    # The sheet's size follows what it covers (2026-12-23): at least DENSITY texels to an inch of the figure as drawn, so a
    # sleeve is as crisp as a buckle (before, one size a module: from 200 to 6,000 texels an inch); never under the old size.
    area = sum(p_.area for p_ in o.data.polygons) or 1e-9
    # (a figure's own say on its largest sheets)
    most = TEX_CAP.get(name) or TEX_MOST.get(name) or (TEX_SIZES or {}).get("most", {}).get(name, 2048)
    size = 64 if os.environ.get("FIG_FAST") else (TEX_SIZES or {}).get(name, 512 if name in ("Body", "Accent") else 256)
    if size > 64 and tris(o) > 2500: size = max(size, min(TEX_MOST.get(name, 2048), 1024))
    if os.environ.get("FIG_DRAFT"): size = 512   # a quick look, painted
    for try_ in range(4):
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(rotate=True, margin_method='FRACTION', margin=6 / size, shape_method='CONCAVE')
        bpy.ops.object.mode_set(mode='OBJECT')
        uv_ = o.data.uv_layers.active.data; filled = 0.0
        for p_ in o.data.polygons:
            a_, b_, c_ = [uv_[l_].uv for l_ in p_.loop_indices][:3]; filled += abs((b_ - a_).cross(c_ - a_)) / 2
        dense = size * math.sqrt(filled / area) / SCALE_DRAWN
        if size == 64 or dense >= DENSITY * 0.97 or size >= most or os.environ.get("FIG_DRAFT"): print(f"TEXTURE {role} {name} {size} px, {dense:.0f} texels an inch", flush=True); break
        size = min(most, math.ceil(size * DENSITY / dense / 128) * 128)
    img = bpy.data.images.new(f"{role}-{name}", size, size, alpha=True); img.generated_color = (0, 0, 0, 0)   # alpha 0 marks unbaked texels
    for m in o.data.materials:
        tn = m.node_tree.nodes.new("ShaderNodeTexImage"); tn.image = img; m.node_tree.nodes.active = tn
    def pixels():
        a_ = np.empty(size * size * 4, np.float32); img.pixels.foreach_get(a_); return a_
    scn.cycles.samples = 1 if role in COURT else 8; bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}); col = pixels()
    scn.cycles.samples = 12 if role in COURT else 32; bpy.ops.object.bake(type='AO'); ao = pixels()
    px = (np.round((col * (0.55 + 0.45 * ao)) ** (1 / 2.2) * 31) / 31) ** 2.2   # 15-bit colour
    px[3::4] = 1.0
    ao = ao.astype(float)[::4].tolist()   # the painters read one value a texel, as plain numbers
    # a face smaller than a texel in the UV map is never baked, or samples another island's bleed, and reads as a
    # black blot (the Lieutenant's face, 2026-11-03): its texels, and any unbaked texel, take its material's own colour
    uvl = o.data.uv_layers.active.data
    def uvs(p): return [uvl[l].uv for l in p.loop_indices]
    def texels(p):
        us = uvs(p)
        x0, x1 = int(min(u.x for u in us) * size), int(max(u.x for u in us) * size)
        y0, y1 = int(min(u.y for u in us) * size), int(max(u.y for u in us) * size)
        return [(min(y, size - 1) * size + min(x, size - 1)) for x in range(x0, x1 + 1) for y in range(y0, y1 + 1)]
    def covers(p):   # does any texel centre fall inside the face (a thin sliver may have area and still cover none)
        a, b, c = uvs(p)[:3]
        d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y)
        if abs(d) < 1e-12: return False
        for t in texels(p):
            u = Vector((((t % size) + 0.5) / size, ((t // size) + 0.5) / size))
            l1 = ((b.y - c.y) * (u.x - c.x) + (c.x - b.x) * (u.y - c.y)) / d; l2 = ((c.y - a.y) * (u.x - c.x) + (a.x - c.x) * (u.y - c.y)) / d
            if l1 >= 0 and l2 >= 0 and l1 + l2 <= 1: return True
        return False
    for p in o.data.polygons:
        tiny = not covers(p)
        holes = texels(p) if tiny else [t for t in texels(p) if col[t * 4 + 3] < 0.5]
        if not holes: continue
        ramp = next((n for n in o.data.materials[p.material_index].node_tree.nodes if n.type == 'VALTORGB'), None)
        if ramp is None: continue
        e0, e1 = ramp.color_ramp.elements[0].color, ramp.color_ramp.elements[1].color
        # the material's own colour, in the image's sRGB values (as the baked texels are), then cut to 15-bit like them
        srgb = [((e0[c] + e1[c]) / 2) ** (1 / 2.2) for c in range(3)]
        rgb = [(round(s ** (1 / 2.2) * 31) / 31) ** 2.2 for s in srgb]
        for t in holes: px[t * 4:t * 4 + 3] = rgb
    paint_ = accent_cloth if name == "Accent" else PAINT
    if paint_ is not None and not os.environ.get("FIG_FAST"):   # painted: each texel coloured from the surface point it maps to, then grown 4 texels past each island (FIG_FAST: a quick unpainted build, to check a pose)
        # (2026-12-23) every other texel takes the colour at its middle; one between them whose four neighbours agree takes
        # their mean, else its own; and a texel that differs from a neighbour (a line, a rim, a stitch) becomes the mean of
        # its middle and two samples more, all inside its faces, so an edge is whole and clean, not a row of dashes. A texel
        # with no sample inside any face takes one from just outside.
        V, names, out_ = o.data.vertices, [m_.name for m_ in o.data.materials], [None] * (size * size)
        acc = {}; inside = set(); legs_down = GROUND > 0 and name in ("Body", "Boots")
        fold_ = o.data.attributes.get("fold")
        for pass_ in (0, 1, 2):
          if pass_ == 2:   # the texels to look at closer
            flat = np.full((size * size, 3), np.nan, np.float32)
            for t_, c_ in enumerate(out_):
                if c_ is not None: flat[t_] = c_[:3]
            flat = flat.reshape(size, size, 3); edge = np.zeros((size, size), bool)
            for ax_ in (0, 1):
                df = np.nanmax(np.abs(np.diff(flat, axis=ax_)), axis=2, initial=0.0) > 0.05
                if ax_ == 0: edge[1:] |= df; edge[:-1] |= df
                else: edge[:, 1:] |= df; edge[:, :-1] |= df
            edge = edge.reshape(-1).tolist(); del flat
          for p in o.data.polygons:
            a, b, c = [Vector((u.x * size, u.y * size)) for u in uvs(p)]
            d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y)
            if abs(d) < 1e-9: continue
            vs = [V[i].co for i in p.vertices]; ns = [V[i].normal for i in p.vertices]; mn = names[p.material_index]
            def at(ux, uy, tol):
                l1 = ((b.y - c.y) * (ux - c.x) + (c.x - b.x) * (uy - c.y)) / d; l2 = ((c.y - a.y) * (ux - c.x) + (a.x - c.x) * (uy - c.y)) / d
                l3 = 1 - l1 - l2
                if min(l1, l2, l3) < tol: return None
                pt = vs[0] * l1 + vs[1] * l2 + vs[2] * l3
                if legs_down: pt.z -= GROUND * (1 - sstep((pt.z - 0.5) / 0.4))   # a legs() stance: the legs painted as if the feet stood on the plain floor
                r_ = paint_(mn, pt, (ns[0] * l1 + ns[1] * l2 + ns[2] * l3).normalized(), ao[t], tx, ty)
                if fold_ is None or len(r_) > 3: return r_
                i0, i1, i2 = p.vertices[0], p.vertices[1], p.vertices[2]
                f_ = fold_.data[i0].value * l1 + fold_.data[i1].value * l2 + fold_.data[i2].value * l3
                k_ = 1.0 + (0.2 if f_ > 0 else 0.34) * f_
                return (min(1.0, r_[0] * k_), min(1.0, r_[1] * k_), min(1.0, r_[2] * k_))
            for ty in range(max(0, int(min(a.y, b.y, c.y))), min(size, int(max(a.y, b.y, c.y)) + 1)):
                for tx in range(max(0, int(min(a.x, b.x, c.x))), min(size, int(max(a.x, b.x, c.x)) + 1)):
                    t = ty * size + tx
                    if pass_ < 2:
                        if (tx + ty) % 2 != pass_ or t in inside: continue
                        if pass_ == 1 and 0 < tx < size - 1 and 0 < ty < size - 1:   # all round it painted, and alike
                            q0, q1, q2, q3 = out_[t - 1], out_[t + 1], out_[t - size], out_[t + size]
                            if q0 and q1 and q2 and q3 and len(q0) == len(q1) == len(q2) == len(q3) == 3 and t - 1 in inside and t + 1 in inside and t - size in inside and t + size in inside \
                               and all(max(q0[k], q1[k], q2[k], q3[k]) - min(q0[k], q1[k], q2[k], q3[k]) < 0.05 for k in (0, 1, 2)):
                                out_[t] = tuple((q0[k] + q1[k] + q2[k] + q3[k]) / 4 for k in (0, 1, 2)); inside.add(t); continue
                        r_ = at(tx + 0.5, ty + 0.5, 0.0)
                        if r_ is not None: out_[t] = r_; inside.add(t)
                        elif out_[t] is None: out_[t] = at(tx + 0.5, ty + 0.5, -0.05)
                        continue
                    if not edge[t]: continue
                    for sx, sy in ((0.25, 0.3), (0.75, 0.7)):
                        r_ = at(tx + sx, ty + sy, 0.0)
                        if r_ is None: continue
                        s_ = acc.get(t)
                        if s_ is None:
                            q0 = out_[t] if t in inside else (0.0, 0.0, 0.0); s_ = acc[t] = [q0[0], q0[1], q0[2], int(t in inside), int(len(q0) > 3)]
                        s_[0] += r_[0]; s_[1] += r_[1]; s_[2] += r_[2]; s_[3] += 1; s_[4] += len(r_) > 3
        # a painter marks a texel that glows by returning four values (2026-11-16, the Heretic Trooper's lenses): the
        # texel's alpha is then 0.5, and the client's figure shader draws it at its own colour, unlit and ungraded
        for t, s_ in acc.items(): out_[t] = (s_[0] / s_[3], s_[1] / s_[3], s_[2] / s_[3]) + ((1.0,) if s_[4] * 2 > s_[3] else ())
        todo = [t for t in range(size * size) if out_[t] is None]
        for _ in range(4):
            grow = {}
            for t in todo:
                if out_[t] is None:
                    for q in (t - 1, t + 1, t - size, t + size):
                        if 0 <= q < size * size and out_[q] is not None: grow[t] = out_[q]; break
            for t, c in grow.items(): out_[t] = c
        BAYER = (0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5)   # PSX ordered dither, then 15-bit colour
        for t, c in enumerate(out_):
            if c is None: continue
            dz = (BAYER[(t // size % 4) * 4 + t % 4] / 16 - 0.47) / 31
            px[t * 4:t * 4 + 3] = [round(max(0.0, min(1.0, c[k] + dz)) * 31) / 31 for k in range(3)]
            if len(c) > 3: px[t * 4 + 3] = 0.5
    img.pixels.foreach_set(px.astype(np.float32)); img.update(); img.pack()
    m = bpy.data.materials.new(f"{role}{name}"); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Roughness"].default_value = 1.0
    tn = m.node_tree.nodes.new("ShaderNodeTexImage"); tn.image = img; tn.interpolation = 'Closest'
    m.node_tree.links.new(tn.outputs["Color"], b.inputs["Base Color"])
    o.data.materials.clear(); o.data.materials.append(m)
# Accent: its grey texture (above), the seat colour the client's
only(A)
# Its shading is in its vertex colours (2026-11-12), which the client multiplies with the seat colour: the hard light
# bands of psx_lit, darker where other parts stand close (rays cast from each vertex), so it is no longer one flat patch.
def accent_shading():
    from mathutils.bvhtree import BVHTree
    from mathutils import noise as _nz
    import random
    dg = bpy.context.evaluated_depsgraph_get()
    trees = [BVHTree.FromObject(o, dg) for o in OBJS.values()]
    rnd = random.Random(7); dirs = [Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized() for _ in range(40)]
    me = A.data; occ = []
    for v in me.vertices:
        ds = [d for d in dirs if d.dot(v.normal) > 0.25]
        hit = sum(1 for d in ds if any(t.ray_cast(v.co + v.normal * 0.004 + d * 0.004, d, 0.12)[0] is not None for t in trees))
        occ.append(hit / max(1, len(ds)))
    col = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
    for l in me.loops:
        s = me.corner_normals[l.index].vector.dot(PSX_LIGHT); v = me.vertices[l.vertex_index]
        k = (1.0 if s > 0.62 else (0.86 if s > 0.0 else 0.7)) * (1 - 0.45 * occ[l.vertex_index]) * (1 + 0.05 * _nz.noise(v.co * 20))
        if ACCENT_PAINT is not None: k *= ACCENT_PAINT(v.co)
        col.data[l.index].color = (min(1.0, k) ** 2.2,) * 3 + (1.0,)   # linear, as glTF stores it
    me.color_attributes.active_color = col
accent_shading()
def dynamic_warp():
    # TWIST and LOOK: the shoulders turned against the hips (rising from the hips to the chest) and the head turned on the
    # neck (the head, its gear and what lies close round the neck's axis), as a smooth warp of the finished figure, so
    # the painted torso and every strapped-on part turn with it. A weapon or shield turns whole, with the fist nearest it.
    tw, lk = math.radians(TWIST), math.radians(LOOK)
    def twist(p, z): return Matrix.Rotation(tw * sstep((z - 0.95) / 0.45), 3, 'Z') @ (p - HIPS) + HIPS
    for name, o in OBJS.items():
        vs = o.data.vertices
        if name.startswith(("Weapon", "Shield")) and FISTS:
            az = min((min((v.co - f[0]).length for v in vs), f[0].z) for f in FISTS.values())[1]
            for v in vs: v.co = twist(v.co, az)
            continue
        whole = o.data.attributes.get("headrigid")
        for i, v in enumerate(vs):
            p = v.co
            if lk and name in ("Body", "Helmet", "Accent"):
                e = p - NECK; t = e.dot(HEAD_AXIS); rad = (e - HEAD_AXIS * t).length
                w_ = 1.0 if whole is not None and whole.data[i].value > 0.5 else sstep(t / 0.07) * sstep((0.26 - rad) / 0.08)
                p = Matrix.Rotation(lk * w_, 3, HEAD_AXIS) @ e + NECK
            v.co = twist(p, p.z)
        o.data.update()
if WARP is not None:
    for name, o in OBJS.items():
        for v in o.data.vertices: v.co = WARP(name, v.co)
if TWIST or LOOK: dynamic_warp()
# scale to the game's 1.2 tall, feet at 0, centred
ALL = list(OBJS.values())
def settle(k):
    # Nothing floats (2026-11-17, the owner: "Make sure their clothing sits naturally and correctly on their body no
    # floating"): each loose piece of a part (a strap, a pouch, a bell, a cloth with its solidified twin shell) that
    # touches nothing within 0.008 is moved straight toward the nearest other piece until 0.002 short of it (in the
    # game's units, the figure 1.2 tall; k turns them into the build's). A move shorter than the gap cannot push it into
    # anything; its painted texture goes with it. The body never moves. Run before the scaling, so the height stays 1.2.
    from mathutils.bvhtree import BVHTree
    gap, short = 0.008 * k, 0.002 * k
    groups = []   # (object, vertex indices)
    for o in ALL:
        me = o.data; nb = [[] for _ in me.vertices]
        for e in me.edges: a, b = e.vertices; nb[a].append(b); nb[b].append(a)
        seen = [False] * len(me.vertices); comps = []
        for s0 in range(len(me.vertices)):
            if seen[s0]: continue
            st, c = [s0], []; seen[s0] = True
            while st:
                i = st.pop(); c.append(i)
                for j in nb[i]:
                    if not seen[j]: seen[j] = True; st.append(j)
            comps.append(c)
        cen = [sum((me.vertices[i].co for i in c), Vector()) / len(c) for c in comps]; used = set()
        for i, c in enumerate(comps):   # a cloth's two shells (solidify without a rim) move as one piece
            if i in used: continue
            g = list(c)
            for j in range(i + 1, len(comps)):
                if j not in used and len(comps[j]) == len(c) and (cen[i] - cen[j]).length < 0.02 * k: g += comps[j]; used.add(j); break
            groups.append((o, g))
    def tree(o, g):
        gs = set(g); m = {i: k for k, i in enumerate(g)}
        return BVHTree.FromPolygons([o.data.vertices[i].co.copy() for i in g], [[m[i] for i in p.vertices] for p in o.data.polygons if p.vertices[0] in gs])
    trees = [tree(o, g) for o, g in groups]; moved = 0
    for k, (o, g) in enumerate(groups):
        if o is B: continue
        best, to = 9.0, None
        for j, tr in enumerate(trees):
            if j == k: continue
            for i in g:
                h = tr.find_nearest(o.data.vertices[i].co, best)
                if h[0] is not None and h[3] < best: best, to = h[3], h[0] - o.data.vertices[i].co
        if to is not None and best >= gap:
            d = to.normalized() * (best - short)
            for i in g: o.data.vertices[i].co += d
            trees[k] = tree(o, g); moved += 1; print(f"SETTLE {o.name} {len(g)} verts moved {(best - short) / k:.3f}")
    for o in ALL: o.data.update()
    print(f"SETTLE {moved} pieces moved")
settle((max((o.matrix_world @ v.co).z for o in ALL for v in o.data.vertices) - min((o.matrix_world @ v.co).z for o in ALL for v in o.data.vertices)) / 1.2)
low = min((o.matrix_world @ v.co).z for o in ALL for v in o.data.vertices)
for o in ALL:
    for v in o.data.vertices: v.co.z -= low
top = max((o.matrix_world @ v.co).z for o in ALL for v in o.data.vertices)
for o in ALL:
    for v in o.data.vertices: v.co *= 1.2 / top
allp = [(o.matrix_world @ v.co) for o in ALL for v in o.data.vertices]
w = max(max(p.x for p in allp)-min(p.x for p in allp), max(p.y for p in allp)-min(p.y for p in allp))
# feet: how far the body's lowest point stands above the figure's (0: the feet are on the ground, not held up by a part hanging lower)
print(f"FIG {role} " + " ".join(f"{n}={tris(o)}" for n, o in OBJS.items()) + f" total={sum(tris(o) for o in ALL)} height={max(p.z for p in allp):.3f} raw={top:.3f} width={w:.3f} feet={min(v.co.z for v in B.data.vertices):.3f}")
HULLED = ("mechanized-heavy-infantry", "combat-biologist", "ammunition-monk", "yuzbasi", "battlefield-sister", "observer", "witchburner", "brazen-bull", "alchemical-lion", "plague-thrall", "corpse-guard", "plague-hound", "fly-herald", "bloated-lord", "amalgam")   # no man's body in them: hulls over joints set by hand
def rig_figure(k, low):
    # Ragdoll skeleton: eleven bones on the main body's posed joints, carried through the same warps, turn and scaling as
    # every vertex (WARP, TWIST/LOOK on the body, the floor and the 1.2 scale), so the finished figure is unchanged at
    # rest. Each vertex is bound to its two nearest bones, blended by distance (rigid near the middle of a bone, soft at a
    # joint); headgear goes with the head, a held weapon or shield with the nearer forearm, a back piece with the chest.
    tw, lk = math.radians(TWIST), math.radians(LOOK)
    def warp(p):
        if WARP is not None: p = WARP("Body", p)
        if TWIST or LOOK:
            if lk:
                e = p - NECK; t = e.dot(HEAD_AXIS); rad = (e - HEAD_AXIS * t).length
                p = Matrix.Rotation(lk * sstep(t / 0.07) * sstep((0.26 - rad) / 0.08), 3, HEAD_AXIS) @ e + NECK
            p = Matrix.Rotation(tw * sstep((p.z - 0.95) / 0.45), 3, 'Z') @ (p - HIPS) + HIPS
        return Vector((p.x, p.y, p.z - low)) * k
    J = {n: warp(v.copy()) for n, v in RIG_PTS.items()}
    if role == "reliquary-walker":   # its head is the tabernacle and spire: up to the spire's tip
        J["headtop"] = Vector((J["neck"].x, J["neck"].y, max(v.co.z for v in OBJS["Helmet"].data.vertices)))
    mid = J["hips"].lerp(J["neck"], 0.45)
    bones = {   # name: (head, tail, parent)
        "pelvis": (J["hips"], mid, None), "chest": (mid, J["neck"], "pelvis"), "head": (J["neck"], J["headtop"], "chest")}
    for s_ in ("L", "R"):
        wrist = J[f"wrist.{s_}"]; fore = wrist - J[f"lowerarm01.{s_}"]
        bones[f"upperarm.{s_}"] = (J[f"upperarm01.{s_}"], J[f"lowerarm01.{s_}"], "chest")
        bones[f"lowerarm.{s_}"] = (J[f"lowerarm01.{s_}"], wrist + fore.normalized() * fore.length * 0.35, f"upperarm.{s_}")
        bones[f"upperleg.{s_}"] = (J[f"upperleg01.{s_}"], J[f"lowerleg01.{s_}"], "pelvis")
        bones[f"lowerleg.{s_}"] = (J[f"lowerleg01.{s_}"], Vector((J[f"foot.{s_}"].x, J[f"foot.{s_}"].y, 0.0)), f"upperleg.{s_}")
    # tip bones (no weights) where the head, hands and feet end: the file keeps only where each bone starts, so the game
    # finds the top of the head, the hands and the feet from these
    for n, par in (("headtip", "head"), ("hand.L", "lowerarm.L"), ("hand.R", "lowerarm.R"), ("foot.L", "lowerleg.L"), ("foot.R", "lowerleg.R")):
        h = bones[par][1]; bones[n] = (h, h + (h - bones[par][0]).normalized() * 0.02, par)
    ad = bpy.data.armatures.new("Ragdoll"); arm = bpy.data.objects.new("Ragdoll", ad); bpy.context.collection.objects.link(arm)
    bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    for n, (h, t, _) in bones.items():
        eb = ad.edit_bones.new(n); eb.head = h; eb.tail = t if (t - h).length > 1e-4 else h + Vector((0, 0, 0.01))
    for n, (_, _, par) in bones.items():
        if par: ad.edit_bones[n].parent = ad.edit_bones[par]
    bpy.ops.object.mode_set(mode='OBJECT')
    def seg(p, a, b):
        ab = b - a; t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9))); return (a + ab * t - p).length
    def whole(o, n):
        g = o.vertex_groups.new(name=n); g.add(list(range(len(o.data.vertices))), 1.0, 'REPLACE')
    for name, o in OBJS.items():
        for g in list(o.vertex_groups): o.vertex_groups.remove(g)
        if name.startswith("Helmet"):
            whole(o, "head")
        elif name.startswith(("Weapon", "Shield")) and role not in WEAPON_PER_VERTEX:
            c = sum((v.co for v in o.data.vertices), Vector()) / max(1, len(o.data.vertices))
            near = min(("L", "R"), key=lambda s_: min((v.co - J[f"wrist.{s_}"]).length for v in o.data.vertices))
            whole(o, f"lowerarm.{near}")
        elif name.startswith("Back"):
            whole(o, "chest")
        else:
            weighted = {n: b for n, b in bones.items() if n not in ("headtip", "hand.L", "hand.R", "foot.L", "foot.R")}
            groups = {n: o.vertex_groups.new(name=n) for n in weighted}
            if RIG_SKIN is not None and name in RIG_SKIN[1]: names_, share_ = RIG_SKIN[0](np.array([list(v.co / k + Vector((0, 0, low))) for v in o.data.vertices]))
            ride_ = o.data.attributes.get("bone")   # plates that ride one bone, or two half and half (ride())
            for v in o.data.vertices:
                r_ = int(round(ride_.data[v.index].value)) if ride_ else 0
                if r_:
                    on_ = RIG_BONES[r_ - 1].split("+")
                    for n in on_:   # ("a+b": half each; "a:0.7+b:0.3": so much of each)
                        n, _, k_ = n.partition(":"); groups[n].add([v.index], float(k_) if k_ else 1 / len(on_), 'REPLACE')
                    continue
                if RIG_SKIN is not None and name in RIG_SKIN[1]:
                    for n, w_ in zip(names_, share_[v.index]):
                        if w_ > 0: groups[n].add([v.index], float(w_), 'REPLACE')
                    continue
                d = sorted((seg(v.co, h, t), n) for n, (h, t, _) in weighted.items() if not ("arm" in n and (name in RIG_OFF_ARMS or (role in COURT and name in ("Accent", "Robe")))))   # (hanging cloth is not the arm's that rests by it)
                (d0, n0), (d1, n1) = d[0], d[1]
                # the nearer bone has it alone unless the second is nearly as close (a joint): then a smooth blend
                w1 = max(0.0, 1 - (d1 - d0) / max(0.02, d0 * 0.6)) * 0.5
                groups[n0].add([v.index], 1 - w1, 'REPLACE')
                if w1 > 0.001: groups[n1].add([v.index], w1, 'REPLACE')
        o.parent = arm
        m = o.modifiers.new("Ragdoll", "ARMATURE"); m.object = arm
    print(f"RIG {role} bones={len(bones)} " + " ".join(f"{n}=({h.x:.2f},{h.y:.2f},{h.z:.2f})" for n, (h, _, _) in bones.items()))
    # The skeleton fits the figure: every weighted bone runs through the body (its middle within 0.08 of a body vertex, on
    # the figure 1.2 tall; 0.12 for the pelvis and chest, inside the trunk) and has body vertices of its own.
    hulls = [o for n, o in OBJS.items() if not n.startswith(("Weapon", "Shield", "Back"))] if role in HULLED or role in COURT else [B]   # (it is all hulls, its trunk and helm in nodes of their own)
    bv = [v.co.copy() for o in hulls for v in o.data.vertices]
    owned = {n: 0 for n in bones}
    for o in hulls:
        for v in o.data.vertices:
            if v.groups: owned[o.vertex_groups[max(v.groups, key=lambda g: g.weight).group].name] += 1
    for n, (h, t, _) in bones.items():
        if n in ("headtip", "hand.L", "hand.R", "foot.L", "foot.R"): continue
        # (the pelvis and chest run through the middle of the trunk, so the surface is up to its half-depth away)
        m = (h + t) / 2; near = min((m - v).length for v in bv); most = (0.24 if role in HULLED else 0.12) if n in ("pelvis", "chest") else (0.115 if role in ("sin-eater", *HULLED) else 0.08)   # (the Sin Eater's thighs are as thick as a man is wide)
        print(f"RIGCHECK {role} {n} near={near:.3f} owned={owned[n]} {'OK' if near < most and owned[n] > 0 else 'BAD'}")
if role in RAGDOLL and RIG_PTS:
    rig_figure(1.2 / top, low)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.gltf(filepath=f"{outdir}/{role}{'-bare' if BARE else ''}.glb", export_format='GLB', export_yup=True, export_vertex_color='ACTIVE')   # the Accent's shading
# the Blender source, for review or hand edits (docs/art-pipeline.md): saved only when asked
if os.environ.get("FIG_BLEND"):
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.environ["FIG_BLEND"], f"{role}.blend"), compress=True)

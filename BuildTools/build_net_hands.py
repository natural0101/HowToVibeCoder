"""Rebuild the first-person net from the hero's existing open and cylindrical grips.

Run with Python + NumPy + Pillow. Preserve both donors, skin UVs, wardrobe names and
external textures. Inputs are glTF Y-up; the palm frame below uses
Unity's mirrored X so its dimensions can be checked against WeaponSystem.
"""
from pathlib import Path
import json
import struct
import sys
import numpy as np
from PIL import Image


MODELS = Path(__file__).resolve().parents[1] / "Assets/Models/Weapons"
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "Development"))
from net_grip import curl, nail_plates
from net_signet import signet
MIRROR = np.array([-1., 1., 1.])
PALM = np.array([.18, -.15, .62])


def read(name):
    data = (MODELS / f"fps_hands_{name}.glb").read_bytes()
    size, tag = struct.unpack_from("<I4s", data, 12)
    assert tag == b"JSON" and data[24+size:28+size] == b"BIN\0"
    return json.loads(data[20:20+size]), data[28+size:]


def smooth(a, b, x):
    t = np.clip((x-a)/(b-a), 0, 1)
    return t*t*(3-2*t)


def conform(p):
    # The donor thumb and pads already oppose one another along Z.
    # Close the open palm against the 13.2 mm wrap, without pinching
    # the thumb web. Fit the signet only after the final curl.
    delta = p - PALM
    r = np.linalg.norm(delta[:, :2], axis=1)
    ray = delta[:, :2] / r[:, None]
    grip = smooth(.091, .049, r)
    front = smooth(.036, .008, delta[:, 2])
    side = smooth(-.55, .88, ray[:, 0])
    closed = side * (.35 + .65*front)
    # Smooth positive clamp: keep a continuous tangent across the gripping pads.
    pad = (np.logaddexp((r-.014)/.002, 0) - np.logaddexp((r-.028)/.002, 0)) * .002
    shrink = (.00040 + pad*(.08 + .71*closed))*grip
    out = p.copy()
    out[:, :2] -= ray * shrink[:, None]

    # Re-centre the wrist within the donor's elliptical shirt cuff and
    # restore volume lost to the bend. The cuff and sleeve are untouched.
    axis = np.array([-.67744, .43837, .59069])
    radial = np.array([-.62442, -.76717, -.14678])
    rel = p - [.267, -.2056, .556]
    along = rel @ axis
    cross = rel - along[:, None]*axis
    return out + smooth(.067, .009, along)[:, None]*(.232*cross + .0045*radial)


# Pivot at the wrist, not at the palm. Bring the elbow back towards the
# body so the sleeve cannot end in the frame during a forward scoop.
WRIST = PALM + np.array([.041, -.020, -.026])
COS, SIN = np.cos(np.deg2rad(17)), np.sin(np.deg2rad(17))
FLEX = np.array([[COS, 0., SIN], [0., 1., 0.], [-SIN, 0., COS]])


def thumb_vertices(p, faces):
    # The donor thumb and index already overlap. A positional falloff alone
    # moves both pads. Isolate the thumb along its own mesh up to the web.
    xyz, ids = np.unique(p, axis=0, return_inverse=True)
    links = ids.ravel()[faces]
    allowed = xyz[:, 0] < PALM[0] + .016
    selected = np.zeros(len(xyz), dtype=bool)
    selected[np.argmax(xyz[:, 2])] = True
    while True:
        count = selected.sum()
        selected[links[selected[links].any(axis=1)].ravel()] = True
        selected &= allowed
        if selected.sum() == count:
            break
    assert 400 < count < 1200, "thumb web not isolated"
    return selected[ids.ravel()]


def grip(p, thumb):
    q = PALM + curl((conform(p)-PALM)*1000)*.001
    q[:, 2] += .0016*thumb*smooth(.012, -.012, q[:, 0]-PALM[0])
    rel = q - WRIST
    along = rel @ np.array([.67744, -.43837, -.59069])
    # Seat the dorsal tendons and the short carpal fold above the cuff.
    # Both follow the wrist section, not the camera or the texture atlas.
    across = rel @ np.array([-.38882, .46827, -.79344])
    dorsal = rel @ np.array([.62442, .76717, .14678])
    exposed = smooth(.003, .021, dorsal)
    tendons = sum(np.exp(-((across - t)/.0048)**2) for t in (-.014, 0., .013))
    fold = np.exp(-((along-.010-.15*across)/.0055)**2)
    relief = exposed*(.00085*tendons*np.exp(-((along+.015)/.019)**2) - .00155*fold)
    rel += relief[:, None]*np.array([.62442, .76717, .14678])
    q = WRIST + rel
    # Full rotation before the cuff. Ease across the wrist, not the knuckles.
    return q + smooth(-.019, .031, along)[:, None]*(rel @ FLEX.T - rel)


def verify(p, q, triangles):
    def normals(x):
        a, b, c = x[triangles].transpose(1, 0, 2)
        return np.cross(b-a, c-a)

    assert np.all((normals(p)*normals(q)).sum(axis=1) > 0), "collapsed or inverted face"
    # Project each triangle onto the grip cross-section. No face may cover
    # the shaft centre or put even the middle of an edge through the wrap.
    edges = (q-PALM)[triangles, :2]
    diff = np.roll(edges, -1, axis=1) - edges
    side = edges[:, :, 0]*diff[:, :, 1] - edges[:, :, 1]*diff[:, :, 0]
    assert not np.any((side > 0).all(axis=1) | (side < 0).all(axis=1))
    t = -(edges*diff).sum(axis=2) / np.maximum((diff*diff).sum(axis=2), 1e-20)
    nearest = np.linalg.norm(edges + t.clip(0, 1)[:, :, None]*diff, axis=2).min()
    assert nearest > .01325, f"grip intersection: {nearest}"


def complexion(path, uv, skin, normals, donor):
    """Sample the existing studio complexion without bleeding black atlas gutters."""
    with Image.open(path) as image:
        atlas = np.asarray(image.convert("RGB"))
    h, w = atlas.shape[:2]
    dx, dy = np.meshgrid(np.arange(-2, 3), np.arange(-2, 3))
    x, y = (uv * [w, h]).astype(int).T
    samples = atlas[(y[:, None]+dy.ravel()) % h, (x[:, None]+dx.ravel()) % w]
    valid = samples[:, :, 0] > 100

    # The donor atlas includes the old signet's contact shadow, no longer
    # under the resized band. Fill its footprint in donor millimetres via
    # the same adjacent skin edges used for missing UVs.
    x, y, z = donor.T
    under_band = (x > 1.) & (x < 14.5) & (y > 18.) & (z > -25.) & (z < -3.)
    valid[under_band] = False
    count = valid.sum(1)
    sampled = (samples * valid[:, :, None]).sum(1)

    # Weld the colour at UV seams. Use a ratio against the Fair preset
    # because the wardrobe multiplies the current skin colour at runtime.
    p, faces = skin
    _, weld = np.unique(p, axis=0, return_inverse=True)
    weld = weld.ravel()
    weight = np.bincount(weld, count)
    srgb = np.stack([np.bincount(weld, c)/np.maximum(weight, 1) for c in sampled.T], axis=1)
    # A few entire UV islands are in a black gutter. Extend only
    # along adjacent skin triangles, never across anatomical gaps.
    a = faces.ravel()
    b = np.roll(faces, -1, axis=1).ravel()
    while np.any(weight == 0):
        edge = (weight[weld[a]] == 0) & (weight[weld[b]] > 0)
        assert np.any(edge), "skin UV island disconnected from the atlas"
        dst, src = weld[a[edge]], weld[b[edge]]
        np.add.at(srgb, dst, srgb[src])
        np.add.at(weight, dst, 1)
        srgb[dst] /= weight[dst, None]
    srgb = srgb[weld]
    fair = np.array([232., 194., 166.])
    color = ((srgb+14.025)/(fair+14.025))**2.4

    # Shallow, warm contact shadow in the actual curled creases. The
    # back of the hand and lit knuckle ridges keep their baked tone.
    delta = p[b]-p[a]
    delta /= np.maximum(np.linalg.norm(delta, axis=1, keepdims=True), 1e-8)
    shade = np.maximum(0., np.sum(normals[a]*delta, axis=1))
    mean = np.bincount(weld[a], shade) / np.maximum(1, np.bincount(weld[a]))
    crease = smooth(.02, .38, mean[weld])
    color *= 1 - crease[:, None]*[.18, .24, .26]
    # Subtle warmth over the tense knuckles, preserved under every tint.
    knuckle = smooth(15, 27, p[:, 1])*smooth(0, 12, p[:, 0])*smooth(39, 20, p[:, 0])
    color *= 1 - knuckle[:, None]*[0., .09, .12]
    return np.clip(color, 0., 1.)


def build():
    out = dict(asset={"version": "2.0", "generator": "HTVC net hand fit"}, scene=0,
               scenes=[dict(name="Scene", nodes=[0, 1])], nodes=[], meshes=[],
               materials=[], textures=[], images=[], samplers=[], accessors=[], bufferViews=[])
    blob = bytearray()

    for donor, hand in (("bare", "Left"), ("belt", "Right")):
        doc, binary = read(donor)
        node = next(n for n in doc["nodes"] if n["name"] == hand)
        mesh = doc["meshes"][node["mesh"]]
        out["nodes"].append(dict(name=hand, mesh=len(out["meshes"])))
        out["meshes"].append(mesh)
        for texture in doc["textures"]:
            texture["source"] += len(out["images"])
            texture["sampler"] += len(out["samplers"])
        for mat in doc["materials"]:
            for item in (mat.get("normalTexture"), mat["pbrMetallicRoughness"].get("baseColorTexture")):
                if item is not None:
                    item["index"] += len(out["textures"])
        for key in ("images", "textures", "samplers"):
            out[key].extend(doc[key])

        def copy_accessor(i, replacement=None):
            ac = doc["accessors"][i].copy()
            view = doc["bufferViews"][ac["bufferView"]].copy()
            assert "byteStride" not in view and not ac.get("byteOffset")
            start = view.get("byteOffset", 0)
            blob.extend(bytes(-len(blob) % 4))
            view["byteOffset"] = len(blob)
            if replacement is None:
                blob.extend(binary[start:start+view["byteLength"]])
            else:
                ac["count"] = len(replacement)
                view["byteLength"] = replacement.nbytes
                if "min" in ac:
                    ac["min"] = replacement.min(axis=0).tolist()
                    ac["max"] = replacement.max(axis=0).tolist()
                blob.extend(replacement.tobytes())
            ac["bufferView"] = len(out["bufferViews"])
            out["bufferViews"].append(view)
            out["accessors"].append(ac)
            return len(out["accessors"]) - 1

        def data(i):
            ac = out["accessors"][i]
            dtype = {5123: "<u2", 5125: "<u4", 5126: "<f4"}[ac["componentType"]]
            view = out["bufferViews"][ac["bufferView"]]
            return np.ndarray((view["byteLength"] // np.dtype(dtype).itemsize // 3, 3),
                              dtype=dtype, buffer=blob, offset=view["byteOffset"])

        skin = jewellery = None
        rgb_layout = mesh["primitives"][0]["attributes"]["POSITION"]
        colors = None
        for part in mesh["primitives"]:
            mat = doc["materials"][part["material"]].copy()
            name = mat["name"]
            mat["name"] = name + "_" + hand
            part["material"] = len(out["materials"])
            out["materials"].append(mat)
            attrs = part["attributes"]
            if hand == "Right" and name in ("nail", "gold", "onyx"):
                assert skin is not None
                if name == "nail":
                    verts, norms, uv, faces = nail_plates(*skin)
                    # Nail tint comes from GameAppearance, not from the donor's skin texture.
                    mat.pop("normalTexture", None)
                    mat["pbrMetallicRoughness"].pop("baseColorTexture", None)
                else:
                    if jewellery is None:
                        jewellery = signet(*skin)
                    verts, norms, uv, faces = jewellery[name]
                    # Do not sample the old skin atlas on the new metal / stone UVs.
                    mat.pop("normalTexture", None)
                    gold = name == "gold"
                    mat["pbrMetallicRoughness"] = dict(
                        baseColorFactor=[1., .54, .12, 1.] if gold else [.015, .034, .043, 1.],
                        metallicFactor=.75 if gold else .05, roughnessFactor=.28 if gold else .17)
                q = PALM + verts*.001
                verify(q, q, faces)
                assert doc["accessors"][part["indices"]]["componentType"] == 5123
                part["indices"] = copy_accessor(part["indices"], faces.astype("<u2").reshape(-1, 1))
                for key, values in (("POSITION", q*MIRROR), ("NORMAL", norms*MIRROR), ("TEXCOORD_0", uv)):
                    attrs[key] = copy_accessor(attrs[key], values.astype("<f4"))
                continue
            part["indices"] = copy_accessor(part["indices"])
            for semantic in attrs:
                attrs[semantic] = copy_accessor(attrs[semantic])

            if hand == "Right":
                p = data(attrs["POSITION"]) * MIRROR
                flesh = name == "fps_skin"
                # The entire tailoring assembly follows the wrist rigidly.
                if flesh:
                    thumb = thumb_vertices(p, data(part["indices"]))
                    q = grip(p, thumb)
                else:
                    rel = p + np.array([-.01178, .01348, .01373]) - WRIST
                    q = WRIST + rel @ FLEX.T
                if name == "fps_skin":
                    skin = (q-PALM)*1000, data(part["indices"]).copy()
                verify(p, q, data(part["indices"]))
                data(attrs["POSITION"])[:] = q * MIRROR

                if not flesh:
                    n = data(attrs["NORMAL"]) * MIRROR
                    data(attrs["NORMAL"])[:] = (n @ FLEX.T) * MIRROR
                    continue

                # Inverse transpose of the local deformation, retaining the
                # donor's baked hard edges and smooth normals across UV seams.
                eps = 1e-6
                jac = np.stack([(grip(p+e, thumb)-grip(p-e, thumb))/(2*eps) for e in np.eye(3)*eps], axis=1)
                assert np.all(np.linalg.det(jac) > 0)
                n = np.linalg.solve(jac, (data(attrs["NORMAL"])*MIRROR)[:, :, None])[:, :, 0]
                normals = n / np.linalg.norm(n, axis=1, keepdims=True)
                data(attrs["NORMAL"])[:] = MIRROR * normals
                tex = mat["pbrMetallicRoughness"].pop("baseColorTexture")["index"]
                atlas = MODELS / out["images"][out["textures"][tex]["source"]]["uri"]
                uv_view = out["bufferViews"][out["accessors"][attrs["TEXCOORD_0"]]["bufferView"]]
                uv = np.ndarray((len(q), 2), dtype="<f4", buffer=blob, offset=uv_view["byteOffset"]).copy()
                colors = complexion(atlas, uv, skin, normals, (p-PALM)*1000)

        if hand == "Right":
            # glTFast batches primitives and expects a consistent colour attribute.
            for part in mesh["primitives"]:
                attrs = part["attributes"]
                # Preserve the donor wrap and winding. glTF already mirrors X;
                # a second reflection turns the forearm across the handle.
                bounds = out["accessors"][attrs["POSITION"]]
                bounds["min"] = data(attrs["POSITION"]).min(axis=0).tolist()
                bounds["max"] = data(attrs["POSITION"]).max(axis=0).tolist()
                count = bounds["count"]
                dress = out["materials"][part["material"]]["name"] != "fps_skin_Right"
                rgb = np.ones((count, 3)) if dress else colors
                attrs["COLOR_0"] = copy_accessor(rgb_layout, rgb.astype("<f4"))

    for image in out["images"]:
        assert (MODELS / image["uri"]).is_file(), image
    blob.extend(bytes(-len(blob) % 4))
    out["buffers"] = [{"byteLength": len(blob)}]
    header = json.dumps(out, separators=(",", ":"), allow_nan=False).encode()
    header += b" " * (-len(header) % 4)
    content = (struct.pack("<4sIII4s", b"glTF", 2, 28+len(header)+len(blob), len(header), b"JSON")
               + header + struct.pack("<I4s", len(blob), b"BIN\0") + blob)
    (MODELS / "fps_hands_net.glb").write_bytes(content)


if __name__ == "__main__":
    build()

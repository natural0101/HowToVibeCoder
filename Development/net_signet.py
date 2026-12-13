"""Seamless gold signet with an inset cabochon. Palm-relative millimetres, Unity axes."""
import numpy as np


def section(triangles, x, rays):
    """First skin hit from inside the ring finger, excluding the more distant digits."""
    tri = triangles[(triangles[:, :, 0].min(1) <= x) & (triangles[:, :, 0].max(1) >= x)]
    a, b, c = tri.transpose(1, 0, 2)
    e, f = b-a, c-a
    delta = np.array([x, 22.4, -12.7])-a
    normal = np.cross(e, f)
    det = rays @ normal.T
    inv = np.divide(1., det, out=np.zeros_like(det), where=det != 0)
    u = (rays @ np.cross(delta, f).T)*inv
    v = (rays @ np.cross(e, delta).T)*inv
    distance = -np.sum(delta*normal, axis=1)*inv
    hit = (u >= -1e-8) & (v >= -1e-8) & (u+v <= 1+1e-8) & (distance > 0)
    r = np.where(hit, distance, np.inf).min(1)
    assert r.min() > 5 and r.max() < 12, "invalid finger section"
    return r


def crosses(source, target):
    """Test actual mesh edges, not just vertices. Bounds cull unrelated triangle pairs."""
    edges = np.concatenate((source[:, [0, 1]], source[:, [1, 2]], source[:, [2, 0]]))
    lo, hi = target.min(1), target.max(1)
    def dot(x, y):
        return np.einsum("ij,ij->i", x, y)

    for start in range(0, len(edges), 128):
        span = edges[start:start+128]
        i, j = np.nonzero(((span.min(1)[:, None] <= hi) & (span.max(1)[:, None] >= lo)).all(2))
        if not len(i):
            continue
        a, b, c = target[j].transpose(1, 0, 2)
        p, q = span[i].transpose(1, 0, 2)
        d, e, f = q-p, b-a, c-a
        n = np.cross(e, f)
        det = dot(n, d)
        inv = np.divide(1., det, out=np.zeros_like(det), where=det != 0)
        t = dot(n, a-p)*inv
        u = dot(d, np.cross(p-a, f))*inv
        v = dot(d, np.cross(e, p-a))*inv
        if ((det != 0) & (t >= 0) & (t <= 1) & (u >= 0) & (v >= 0) & (u+v <= 1)).any():
            return True
    return False


def signet(skin, faces):
    # The donor ring was already buried before curling. Rebuild around the finished
    # digit in one periodic grid. The dark inlay shares the gold rim's boundary.
    tri = skin[faces]
    count = 64
    angle = np.arange(count)*(2*np.pi/count)
    rays = np.column_stack((np.zeros(count), np.cos(angle), np.sin(angle)))
    up = rays[:, 1]
    near = np.minimum(np.arange(count), count-np.arange(count))
    # Centre the stone over the dorsal surface, not in the gap between fingers.
    xs = np.array([-3.2, -3., -2.6, -2.15, -1.78, -1., 0., 1., 1.78, 2.15, 2.6, 3., 3.2])-5.
    finger = np.array([section(tri, x, rays) for x in xs])
    r = finger + .095
    # Taper the underside for the handle and model a gently pitched signet face.
    top = np.clip((up-.53)/.305, 0, 1)
    top = top*top*(3-2*top)
    plane = (8.85+.36*(xs[:, None]+5.))/np.maximum(up, .5)
    outside = (r+.86+.8*up.clip(0)**3)*(1-top)+plane*top
    # The centre is slightly domed, with a bright shoulder and a narrow gold bevel.
    ix = np.abs(np.arange(len(xs))-len(xs)//2)[:, None]
    outside += np.where((ix <= 2) & (near <= 3), .43-.12*((ix/2)**2+(near/3)**2), 0)
    outside += np.where((ix <= 4) & (near <= 5) & ((ix == 4) | (near == 5)), .14, 0)
    r[[0, -1]] += .16
    outside[[0, -1]] -= .21
    assert (outside-r).min() > .40, "band too thin"
    # Both lips are rolled. Traverse the outside left to right, then the bore in reverse.
    radii = np.vstack((outside, r[::-1]))
    stations = np.concatenate((xs, xs[::-1]))
    xyz = np.array([0., 22.4, -12.7]) + radii[:, :, None]*rays
    xyz[:, :, 0] = stations[:, None]
    grid = np.arange(len(stations)*count).reshape(-1, count)
    a = grid.ravel()
    b = np.roll(grid, -1, 0).ravel()
    c = np.roll(grid, -1, 1).ravel()
    d = np.roll(np.roll(grid, -1, 1), -1, 0).ravel()
    # Hand vertices are mirrored along X on export to glTF. Reverse winding here.
    rings = np.vstack((np.column_stack((a,b,d)), np.column_stack((a,d,c))))
    row, col = np.divmod(rings[:, 0], count)
    stone = (row >= 3) & (row < 9) & ((col < 4) | (col >= count-4))

    vertices = xyz.reshape(-1, 3)
    p, q, t = vertices[rings].transpose(1, 0, 2)
    normal = np.cross(t-p, q-p)
    size = np.linalg.norm(normal, axis=1)
    assert size.min() > .01, "degenerate signet"
    normals = np.zeros_like(vertices)
    for i in range(3):
        np.add.at(normals, rings[:, i], normal/size[:, None])
    normals /= np.linalg.norm(normals, axis=1, keepdims=True)
    assert (normals[rings]*normal[:, None]).sum(2).min() > 0, "inverted signet normal"

    # Check both directions: the band may also meet an adjacent finger.
    body = vertices[rings]
    local = tri[((tri.min(1) <= vertices.max(0)) & (tri.max(1) >= vertices.min(0))).all(1)]
    assert not crosses(body, local) and not crosses(local, body), "ring intersects skin"
    # Sample the inscribed polygon halfway between rays, not only the fitted vertices.
    mid = .5*(xyz[len(xs):][::-1]+np.roll(xyz[len(xs):][::-1], -1, 1))
    v = mid - np.column_stack((xs, np.full(len(xs), 22.4), np.full(len(xs), -12.7)))[:, None]
    d = np.linalg.norm(v, axis=2)
    gap = d-np.array([section(tri, x, direction) for x, direction in zip(xs, v/d[:, :, None])])
    assert gap.min() > .01 and gap[1:-1].max() < .25, "signet floats or penetrates"
    print(f"Signet: bore clearance {gap[1:-1].min():.3f}..{gap[1:-1].max():.3f} mm, no skin intersections")

    def part(selection):
        unique, indices = np.unique(rings[selection].ravel(), return_inverse=True)
        uv = np.column_stack((unique%count/count, (unique//count)/len(stations)))
        return vertices[unique], normals[unique], uv, indices.reshape(-1, 3)

    return {"gold": part(~stone), "onyx": part(stone)}

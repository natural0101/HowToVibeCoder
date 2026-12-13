"""Right-hand net grip, in millimetres around the shaft. Called by BuildTools/build_net_hands.py."""
import numpy as np


def smooth(a, b, x):
    t = np.clip((x-a)/(b-a), 0, 1)
    return t*t*(3-2*t)


def curl(p):
    x, y, z = p.T
    r = np.hypot(x, y)
    # Compress the palm against the grip, preserving the dorsal knuckles.
    w = smooth(36, 21, r)*smooth(-21, 3, y)*smooth(7, 22, x)*smooth(-58, -39, z)
    pad = .3*(np.logaddexp((r-13.53)/.3, 0) - np.logaddexp((r-22.)/.3, 0))
    radius = r - w*pad*(.51+.13*smooth(0, 20, z))
    # Curl progressively from index to pinkie; keep thumb web and cuff fixed.
    bend = smooth(1.85, 3.2, np.arctan2(-x, y)+np.pi/2)
    bend *= smooth(-26, -13, y)*smooth(9, 0, x)*smooth(30, 13, z)
    angle = np.deg2rad(6+11*smooth(8, -38, z))*bend
    cs, sn = np.cos(angle)*radius/r, np.sin(angle)*radius/r
    return np.column_stack((x*cs-y*sn, y*cs+x*sn, z))


def dorsal_surface(skin, faces, y, z):
    """First triangle hit from the back of each distal phalanx, NOT its pad."""
    t = skin[faces]
    t = t[(t[:, :, 0].min(1) < -12) & (t[:, :, 1].min(1) < y.max())
          & (t[:, :, 1].max(1) > y.min()) & (t[:, :, 2].min(1) < z.max())
          & (t[:, :, 2].max(1) > z.min())]
    a, b, c = t.transpose(1, 0, 2)
    e, f = b-a, c-a
    det = e[:, 1]*f[:, 2]-f[:, 1]*e[:, 2]
    inv = np.divide(1., det, out=np.zeros_like(det), where=det != 0)
    dy, dz = y[:, None]-a[:, 1], z[:, None]-a[:, 2]
    u = (dy*f[:, 2]-dz*f[:, 1])*inv
    v = (dz*e[:, 1]-dy*e[:, 2])*inv
    hit = (det != 0) & (u >= 0) & (v >= 0) & (u+v <= 1)
    assert hit.any(1).all(), "nail outside skin"
    return np.where(hit, a[:, 0]+u*e[:, 0]+v*f[:, 0], np.inf).min(1)


def nail_plates(skin, faces):
    """The donor's nail normals pointed into the shaft. Refit all four plates."""
    n = 13
    u, v = np.meshgrid(np.linspace(-1, 1, n), np.linspace(-1, 1, n))
    s = u*np.sqrt(1-.48*v*v)
    t = v*np.sqrt(1-.48*u*u)
    i = np.arange(n*n).reshape(n, n)[:-1, :-1].ravel()
    # Winding in glTF, before Unity mirrors X.
    triangles = np.vstack([np.column_stack((i, i+1, i+n+1)), np.column_stack((i, i+n+1, i+n))])
    out = []
    # Centre (Z,Y), half length / width, rotation around shaft.
    for z0, y0, length, width, degrees in [(-34., 5., 3.8, 3.35, 16.), (-16., 1.4, 4.7, 4.1, 11.),
                                            (3., .7, 4.8, 4.1, 6.), (24., 4.5, 4.4, 3.9, 1.)]:
        phi = np.deg2rad(degrees)
        rot = np.array([[np.cos(phi), np.sin(phi), 0], [-np.sin(phi), np.cos(phi), 0], [0., 0., 1.]])
        y = (y0+s*length).ravel()
        z = (z0+t*width).ravel()
        x = dorsal_surface(skin@rot.T, faces, y, z)
        x -= .125+.18*((1-u**2)*(1-v**2)).ravel()
        plate = np.column_stack((x, y, z))
        cent = plate[triangles].mean(1)
        gap = dorsal_surface(skin@rot.T, faces, cent[:, 1], cent[:, 2])-cent[:, 0]
        assert gap.min() > 0 and gap.max() < .35
        out.append(plate@rot)
    p = np.concatenate(out)
    dz, dy = np.gradient(p.reshape(4, n, n, 3), axis=(1, 2))
    normals = np.cross(dz, dy).reshape(-1, 3)
    normals /= np.linalg.norm(normals, axis=1, keepdims=True)
    assert ((normals[:, :2]*p[:, :2]).sum(1) > 0).all()
    uv = np.tile(.5+.025*np.column_stack((u.ravel(), v.ravel())), (4, 1))
    return p, normals, uv, np.vstack([triangles+k*n*n for k in range(4)])

"""East archive task alcove, measured from the face of the steel wall. Blender 5.1."""
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from office_joinery import finish, slab, export

reveal = finish("Folded gunmetal", (.033, .045, .052), .42, .47)
liner = finish("Honed mineral", (.286, .265, .227), .64)
brass = finish("Satin reveal", (.55, .316, .107), .38, .68)
oak = finish("Roasted ash", (.194, .083, .037), .56)
end = finish("End grain", (.115, .052, .023), .53)

# The 38 mm projecting wall band is behind the splashback. Front at 52 mm,
# 43 mm clear to both the coffee cabinet and the bank of archive drawers.
slab((0, -.021, 1.182), (3.976, .044, 2.354), reveal, .004)
for station in (-1, 0, 1):
    x = station*1.168
    slab((x, -.0475, 1.238), (1.162, .009, 2.224), liner, .003)
    slab((x, -.048, .075), (1.162, .012, .094), reveal)
    slab((x, -.054, .115), (1.162, .004, .008), brass, .001)

# Vertical fins carry the hood without touching the service surfaces. Bronze on
# the outer edge only: pockets of shade keep the service lettering dominant.
for side in (-1, 1):
    for i in range(5):
        x = side*(1.787 + .043*i)
        slab((x, -.0585, 1.239), (.031, .035, 2.24), oak if i%2 else end)
    slab((side*1.975, -.094, 1.181), (.034, .192, 2.356), reveal, .006)
    slab((side*1.975, -.191, 1.209), (.011, .004, 2.275), brass, .001)
    slab((side*1.975, -.510, 2.327), (.034, .66, .064), reveal, .005)
    # Discreet louvres over the task lights, with recessed dark shadow lines.
    slab((side*1.165, -.054, 2.216), (1.058, .009, .167), reveal, .004)
    for i in range(6):
        slab((side*1.165, -.066, 2.156 + i*.024), (1.037, .025, .013), end, .002)

export("Floor4_CAD/f4_service_liner.glb")

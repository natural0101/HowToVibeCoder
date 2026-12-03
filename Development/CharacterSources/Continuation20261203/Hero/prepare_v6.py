from pathlib import Path
S=Path(__file__).parent
p=S/'build_fingers.py';code=p.read_text()
code=code.replace("G=S/'grip_candidate';G.mkdir(exist_ok=True)","G=S/'grip_candidate/rig_rest_v6';G.mkdir(exist_ok=True)")
needle="    dest=mapping.get(bone,side+'Hand')"
assert needle in code
code=code.replace(needle,"    # MPFB source includes a tiny left-middle weight on a right-index vertex.\n    # Side-isolated modules must never inherit a contralateral bone.\n    if not bone.endswith('.L' if side=='Left' else '.R'):continue\n"+needle)
(S/'build_fingers_v6.py').write_text(code)

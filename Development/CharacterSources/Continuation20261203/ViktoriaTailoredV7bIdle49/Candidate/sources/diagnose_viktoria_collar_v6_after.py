from pathlib import Path
S=Path(__file__).parent
code=(S/'diagnose_viktoria_collar_v6.py').read_text().replace("BASE/'viktoria_idle49_v1_20261203/Viktoria_LOD0_Idle.blend'","BASE/'viktoria_collar_v6_20261203/Viktoria_LOD0_Idle.blend'").replace("'construction_diagnosis.json'","'construction_diagnosis_v6.json'")
exec(compile(code,str(S/'diagnose_viktoria_collar_v6.py'),'exec'))

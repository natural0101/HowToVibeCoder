import os
from pathlib import Path
os.environ['TAXELLE_ASSET']='f2_taxelle_felt_arch'
source=Path(__file__).with_name('generate.py')
exec(compile(source.read_text(),str(source),'exec'))
